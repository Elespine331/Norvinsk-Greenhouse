using System.Buffers;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Obj=UnityEngine.Object;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

// Independent of the EFT icon cache. The factory gets a standalone resource
// only for one of the exact greenhouse tpl IDs. No vanilla icons are rewritten.
internal static class PackArt {
    internal const int RawPotato=501, GoldGranules=502;
    private static readonly Dictionary<string,int> Keys=BuildKeys();
    private static Dictionary<string,int> BuildKeys(){
        var ids=new Dictionary<string,int>(StringComparer.Ordinal){
            ["676700000000000000000075"]=75,["676800000000000000000091"]=91,
            ["676900000000000000000501"]=RawPotato,["676900000000000000000502"]=GoldGranules
        };
        for(int crop=0;crop<FarmSpecies.Count;crop++)
            for(int grade=1;grade<=3;grade++)
                ids.Add(FarmSpecies.ItemId(crop,grade),FarmSpecies.ArtKey(crop,grade));
        for(int dish=101;dish<=111;dish++)
            ids.Add("676900000000000000000"+dish.ToString(System.Globalization.CultureInfo.InvariantCulture),dish);
        return ids;
    }
    private static int Key(string tpl)=>tpl?.Length==24?Keys.GetValueOrDefault(tpl,-1):-1;
    private static bool CropKey(int key)=>key is >=1 and <=83 or >=201 and <=233;
    private static bool IsChoice(int key)=>CropKey(key) && key%10==3;
    internal static int EdibleKey(string tpl) {
        int k=Key(tpl);
        return k is >=101 and <=111 || (CropKey(k) && k%10 is 2 or 3) ? k : -1;
    }
    // Index the embedded archives without duplicating their mesh and image
    // payloads on the managed heap. Only the small inventory icons stay hot.
    private readonly record struct Slice(string Resource,long Position,int Length){
        internal Stream Open(){
            var stream=typeof(PackArt).Assembly.GetManifestResourceStream(Resource)
                ??throw new InvalidDataException(Resource);
            stream.Position=Position;
            return stream;
        }
        internal Il2CppStructArray<byte> Image(){
            using var stream=Open();
            var data=new Il2CppStructArray<byte>(Length);
            stream.ReadExactly(data.AsSpan());
            return data;
        }
    }
    private sealed class Entry {
        public byte[] Icon;
        public Slice Atlas,Mesh,Normal,Surface;
        public ItemIcon Resource;
        public bool Failed;
    }
    private static Dictionary<int,Entry> entries;
    private static bool initialized, warning;
    private static int uiThread;
    private static Harmony plugin;
    private static Entry ReadEntry(BinaryReader reader,bool extended,string resource){
        var stream=reader.BaseStream;
        int Length(){
            int n=reader.ReadInt32();
            if(n<0||n>4*1024*1024||n>stream.Length-stream.Position)throw new InvalidDataException("Produce.ghp length");
            return n;
        }
        Slice Read(){
            int n=Length();
            var slice=new Slice(resource,stream.Position,n);
            stream.Position+=slice.Length;
            return slice;
        }
        return new Entry{Icon=reader.ReadBytes(Length()),Atlas=Read(),Mesh=Read(),Normal=extended?Read():default,Surface=extended?Read():default};
    }
    private static Entry LoadSupplement(Stream stream,int key,string resource){
        using var reader=new BinaryReader(stream);
        if(reader.ReadInt32()!=0x39414847 || reader.ReadInt32()!=1 || reader.ReadInt32()!=key)
            throw new InvalidDataException("Supplement header or item ID");
        var item=ReadEntry(reader,true,resource);
        if(stream.Position!=stream.Length || item.Icon.Length==0 || item.Mesh.Length==0 || item.Atlas.Length==0 ||
           item.Normal.Length==0 || item.Surface.Length==0)throw new InvalidDataException("Supplement contents");
        return item;
    }
    // Only read the index and inventory sprites at startup. The new choice
    // meshes use the same charts as their common grade, with separate geometry.
    private static void AddHarvest(Dictionary<int,Entry> loaded){
        const string resource="Greenhouse.Harvest13";
        using var data=typeof(PackArt).Assembly.GetManifestResourceStream(resource)
            ??throw new InvalidDataException(resource);
        using var reader=new BinaryReader(data);
        if(reader.ReadInt32()!=0x39414847 || reader.ReadInt32()!=16)throw new InvalidDataException(resource);
        var extra=new Dictionary<int,Entry>();
        for(int i=0;i<16;i++){
            int key=reader.ReadInt32();
            if(!Keys.ContainsValue(key) || loaded.ContainsKey(key) || key is not (>=108 and <=111 or >=201 and <=233))
                throw new InvalidDataException("Unexpected harvest key");
            var entry=ReadEntry(reader,true,resource);
            if(entry.Icon.Length==0 || entry.Mesh.Length==0)throw new InvalidDataException(resource);
            extra.Add(key,entry);
        }
        if(data.Position!=data.Length)throw new InvalidDataException(resource);
        foreach(var (key,entry) in extra){
            if(IsChoice(key)){
                var common=extra[key-1];
                entry.Atlas=common.Atlas;entry.Normal=common.Normal;entry.Surface=common.Surface;
            }
            if(entry.Atlas.Length==0||entry.Normal.Length==0||entry.Surface.Length==0)
                throw new InvalidDataException(resource);
        }
        foreach(var (key,entry) in extra)loaded.Add(key,entry);
    }
    internal static void Install() {
        if(initialized)return;
        initialized=true;
        uiThread=Environment.CurrentManagedThreadId;
        try {
            using var stream=typeof(PackArt).Assembly.GetManifestResourceStream("Greenhouse.Produce08");
            if(stream==null){Plugin.Journal.LogWarning("Greenhouse art archive absent, using native previews.");return;}
            using var reader=new BinaryReader(stream);
            int version=reader.ReadInt32(),count=reader.ReadInt32();
            bool extended=version==0x39414847 && count==35;
            if(!extended && !(version==0x38414847 && count==29))throw new InvalidDataException("Produce.ghp version");
            var loaded=new Dictionary<int,Entry>();
            for(int i=0;i<count;i++){
                int key=reader.ReadInt32();
                loaded.Add(key,ReadEntry(reader,extended,"Greenhouse.Produce08"));
            }
            if(stream.Position!=stream.Length)throw new InvalidDataException("Unexpected trailing item data");
            // An absent or damaged supplement must not take the original market offline.
            void AddSupplement(int key,string name){
                try{
                    using var data=typeof(PackArt).Assembly.GetManifestResourceStream("Greenhouse."+name);
                    if(data==null)throw new InvalidDataException(name+".ghp not embedded");
                    loaded.Add(key,LoadSupplement(data,key,"Greenhouse."+name));
                }catch(Exception ex){Plugin.Journal.LogWarning(name+" art fallback: "+ex.GetBaseException().Message);}
            }
            AddSupplement(RawPotato,"RawPotato");
            AddSupplement(GoldGranules,"GoldGranules");
            AddSupplement(107,"Borscht");
            try{AddHarvest(loaded);}
            catch(Exception ex){Plugin.Journal.LogWarning("Harvest art fallback: "+ex.GetBaseException().Message);}
            entries=loaded;
            var target=AccessTools.Method(typeof(ItemViewFactory),nameof(ItemViewFactory.LoadItemIcon),
                new[]{typeof(Item),typeof(int),typeof(bool)});
            if(target==null||target.ReturnType!=typeof(ItemIcon))throw new MissingMethodException("ItemViewFactory.LoadItemIcon");
            plugin=new Harmony(Plugin.Id+".market");
            plugin.Patch(target,prefix:new HarmonyMethod(typeof(PackArt),nameof(Icon)));
            Plugin.Journal.LogInfo($"Greenhouse item icons loaded: {loaded.Count}");
            MealInHands.CheckBindings();
        }catch(Exception ex){
            Plugin.Journal.LogWarning("Greenhouse icon fallback: "+ex.GetBaseException().Message);
        }
    }
    private static Texture2D Decode(Il2CppStructArray<byte> data,bool mipmaps,bool linear=false,int interior=0) {
        var texture=new Texture2D(2,2,TextureFormat.RGBA32,mipmaps,linear,false);
        try {
            if(!ImageConversion.LoadImage(texture,data,interior==0))
                throw new InvalidDataException("Greenhouse texture");
            if(interior!=0)RootPortion.Interior(texture,interior);
            texture.wrapMode=TextureWrapMode.Clamp;
            texture.filterMode=mipmaps?FilterMode.Trilinear:FilterMode.Bilinear;
            return texture;
        }catch{Obj.Destroy(texture);throw;}
    }
    internal static Texture2D LoadPlantBadge(){
        const string name="Greenhouse.PlantBadge";
        using var input=typeof(PackArt).Assembly.GetManifestResourceStream(name)
            ??throw new InvalidDataException(name);
        var png=new Il2CppStructArray<byte>(input.Length);
        input.ReadExactly(png.AsSpan());
        return Decode(png,true);
    }
    private static bool Icon(Item __0,ref ItemIcon __result){
        if(__0==null||entries==null||Environment.CurrentManagedThreadId!=uiThread)return true;
        return ResolveIcon(__0,null,ref __result);
    }
    // Use the same ItemIcon as the manufacturing row, even when its crop isn't in the open list.
    internal static bool IconsReady=>entries!=null;
    internal static Sprite SlotIcon(string template){
        ItemIcon icon=null;
        return entries==null||Environment.CurrentManagedThreadId!=uiThread||
            ResolveIcon(null,template,ref icon)?null:icon.Sprite;
    }
    private static bool ResolveIcon(Item source,string template,ref ItemIcon __result){
        Entry e=null;
        try{
            int key=Key(template??source.StringTemplateId);
            if(key<0||!entries.TryGetValue(key,out e)||e.Failed)return true;
            if(e.Resource==null||e.Resource.Sprite==null){
                Texture2D tex=Decode((Il2CppStructArray<byte>)e.Icon,true);
                Sprite sprite=null;
                try {
                    string label="GH market "+key.ToString("D2");
                    tex.name=label;
                    tex.hideFlags=HideFlags.DontSave;
                    // EFT sets native size from Sprite.rect, not pixelsPerUnit. The
                    // authored PNG has already been filtered to the full cell footprint.
                    // Inventory rotation happens later, so portrait items stay portrait.
                    const int cell=63;
                    int w=key is 22 or 23 or 101 or 105 or 106 or 107 or 108 or 110 ? 2*cell : cell;
                    int h=key is 22 or 23 or 31 or 32 or 33 or 42 or 43 or 82 or 83 or 91 or RawPotato ? 2*cell : cell;
                    if(tex.width!=w||tex.height!=h)
                        throw new InvalidDataException($"{label} expected {w}x{h}, received {tex.width}x{tex.height}");
                    sprite=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                    if(sprite==null)throw new InvalidOperationException("Sprite.Create returned null");
                    sprite.name=label;sprite.hideFlags=HideFlags.DontSave;
                    e.Resource=new ItemIcon(unchecked((int)0xb87e0000)+key,false){Sprite=sprite};
                    Plugin.Trace($"{label} icon {tex.width}x{tex.height}");
                }catch{
                    if(sprite!=null)Obj.Destroy(sprite);
                    Obj.Destroy(tex);throw;
                }
            }
            __result=e.Resource;
            return false;
        }catch(Exception ex){
            if(e!=null)e.Failed=true;
            if(!warning){warning=true;Plugin.Journal.LogWarning("Market icon defaulted: "+ex);}
            return true;
        }
    }
    // Borrowed PNG bytes, used only by the local management panel.
    internal static byte[] PanelIcon(int key)=>entries!=null && entries.TryGetValue(key,out var entry)?entry.Icon:null;
    internal static bool CanPreview(string tpl){
        int key=Key(tpl);
        return key>0&&entries!=null&&entries.ContainsKey(key);
    }

    // A temporary, camera-oriented child of the native inspection preview.
    // Native renderers, not the inventory model, are only masked while inspected.
    // The owning inspector disposes the child and restores all masks on release.
    internal sealed class Preview {
        private readonly List<MeshRenderer> hidden=new();
        private GameObject child;
        private ModelAssets assets;
        internal GameObject Root=>child;
        internal ModelAssets Resources=>assets;
        internal void Release(){
            try{
                if(child!=null){child.SetActive(false);Obj.Destroy(child);}
            }finally{
                child=null;
                try{
                    foreach(var r in hidden){
                        try{if(r!=null)r.forceRenderingOff=false;}
                        catch(Exception ex){Plugin.Journal.LogWarning("Greenhouse inspection release: "+ex.Message);}
                    }
                }finally{
                    hidden.Clear();
                    ModelAssets.Return(ref assets);
                }
            }
        }
        internal bool Build(GameObject source,Camera cam,string code){
            int key=Key(code);
            bool choice=IsChoice(key);
            if(!entries.TryGetValue(choice && key<90?key-1:key,out var e)||e.Mesh.Length==0)return false;
            var shader=Shader.Find("Standard");
            if(shader==null)return false;
            List<MeshRenderer> visible=new();
            Bounds bounds=default;
            int layer=source.layer;
            foreach(var renderer in source.GetComponentsInChildren<MeshRenderer>(false)){
                if(renderer==null||!renderer.enabled||renderer.forceRenderingOff)continue;
                var b=renderer.bounds;
                if(b.size.sqrMagnitude<1e-10f)continue;
                if(visible.Count==0){bounds=b;layer=renderer.gameObject.layer;}else bounds.Encapsulate(b);
                visible.Add(renderer);
            }
            float diagonal=bounds.size.magnitude;
            if(visible.Count==0||!float.IsFinite(diagonal)||diagonal<=0)return false;
            var t=source.transform;
            float span=diagonal*(key is 31 or 91 or 32 or 33 or 42 or 43 or 82 or 83 or 101 or 105 or 106 or 107 or 108 or 110 or RawPotato?.70f:.565f);
            var facing=cam.transform.rotation*(key is >=101 and <=111 or 232 or 233?Quaternion.Euler(23f,-5f,-5f):Quaternion.Euler(-7f,11f,3f));
            var x=t.InverseTransformVector(facing*Vector3.right*span);
            var y=t.InverseTransformVector(facing*Vector3.up*span);
            var z=t.InverseTransformVector(facing*Vector3.back*span);
            int n=Create(e,shader,key,choice,t,t.InverseTransformPoint(bounds.center),layer,x,y,z,false);
            child.SetActive(true);
            foreach(var r in visible){
                hidden.Add(r);r.forceRenderingOff=true;
            }
            Plugin.Trace($"{child.name} preview layer={layer} native={source.name} size={bounds.size} span={span:F4} vertices={n} mapped={assets.Normal!=null} contacts={assets.Contact!=null}");
            return true;
        }

        // Use the same authored mesh, surface maps and contacts for the player's
        // food. The animation's own transform supplies the basis and lifetime.
        internal Material InHand(int key,Transform anchor,Vector3 center,int layer,
                                 Vector3 x,Vector3 y,Vector3 z) {
            bool choice=IsChoice(key);
            if(entries==null || !entries.TryGetValue(choice && key<90?key-1:key,out var e) || e.Mesh.Length==0)return null;
            var shader=Shader.Find("Standard");
            if(shader==null)return null;
            Create(e,shader,key,choice,anchor,center,layer,x,y,z,true);
            return assets.Skin;
        }

        private int Create(Entry e,Shader shader,int key,bool choice,Transform t,
                           Vector3 center,int layer,Vector3 x,Vector3 y,Vector3 z,bool held) {
            static V Basis(Vector3 v)=>new(v.x,v.y,v.z);
            string label=(held?"GH meal ":"GH pack ")+key.ToString("D2");
            var fit=new ModelAssets.Fit(key,held,Basis(x),Basis(y),Basis(z));
            assets=ModelAssets.Take(fit);
            if(assets.Mesh==null){
                if(held && MealSurface.Applies(key))BuildDish(e,shader,fit,choice,label);
                else BuildMesh(e,shader,fit,choice,label);
            }
            if(held)return assets.Mesh.vertexCount;
            child=new GameObject(label);child.SetActive(false);child.layer=layer;
            child.transform.SetParent(t,false);
            child.transform.localPosition=center;
            child.AddComponent<MeshFilter>().sharedMesh=assets.Mesh;
            var display=child.AddComponent<MeshRenderer>();
            display.sharedMaterial=assets.Skin;
            display.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return assets.Mesh.vertexCount;
        }
        private static (int N,int M,bool Mapped) ReadMeshHeader(Entry e,BinaryReader reader){
            int n=reader.ReadInt32(),m=reader.ReadInt32();
            bool mapped=e.Normal.Length>0 && e.Surface.Length>0;
            if(n<=0||n>65535||m<3||m%3!=0||8L+(mapped?21L:20L)*n+2L*m!=e.Mesh.Length)
                throw new InvalidDataException("Produce mesh layout");
            return (n,m,mapped);
        }
        private void BuildDish(Entry e,Shader shader,ModelAssets.Fit fit,bool choice,string label){
            int key=fit.Key;
            using var reader=new BinaryReader(e.Mesh.Open());
            var (n,m,mapped)=ReadMeshHeader(e,reader);
            bool rampNeeded=mapped && (key is 32 or 33 or 101 or >=103 and <=107);
            assets.Portions=MealSurface.Read(key,reader.BaseStream,n,m,fit.X,fit.Y,fit.Z,rampNeeded);
            assets.Mesh=assets.Portions[0];
            if(assets.Skin==null)BuildSurface(e,shader,true,choice,label,mapped,rampNeeded,key);
            assets.Complete(n,m);
        }
        private void BuildMesh(Entry e,Shader shader,ModelAssets.Fit fit,bool choice,string label){
            var (key,held,x,y,z)=fit;
            using var reader=new BinaryReader(e.Mesh.Open());
            var (n,m,mapped)=ReadMeshHeader(e,reader);
            // Unity only receives the compact portions. Reuse managed staging
            // space for the larger source lot, never an IL2CPP array per mesh.
            Vector3[] xyz=null;
            Vector2[] st=null;
            int[] indices=null;
            try{
                var pos=held?null:new Il2CppStructArray<Vector3>(n);
                var tex=held?null:new Il2CppStructArray<Vector2>(n);
                var vertices=held?(xyz=ArrayPool<Vector3>.Shared.Rent(n)).AsSpan(0,n):pos.AsSpan();
                var uv=held?(st=ArrayPool<Vector2>.Shared.Rent(n)).AsSpan(0,n):tex.AsSpan();
                bool mirror=V.Dot(V.Cross(x,y),z)<0;
                for(int i=0;i<n;i++){
                    var p=reader.ReadSingle()*x+reader.ReadSingle()*y+reader.ReadSingle()*z;
                    vertices[i]=new(){x=p.X,y=p.Y,z=p.Z};
                    uv[i]=new(){x=reader.ReadSingle(),y=reader.ReadSingle()};
                }
                var faces=held?null:new Il2CppStructArray<int>(m);
                var triangles=held?(indices=ArrayPool<int>.Shared.Rent(m)).AsSpan(0,m):faces.AsSpan();
                for(int i=0;i<m;i+=3){
                    triangles[i]=reader.ReadUInt16();
                    triangles[i+(mirror?2:1)]=reader.ReadUInt16();
                    triangles[i+(mirror?1:2)]=reader.ReadUInt16();
                }
                bool rampNeeded=mapped && (key is >=101 and <=107 or RawPotato or GoldGranules || key is 12 or 13 or 22 or 23 or 32 or 33 or 42 or 43 or 52 or 53 or 62 or 63 or 72 or 73 or 82 or 83);
                Il2CppStructArray<Vector2> second=null;
                if(rampNeeded && !held){
                    second=new Il2CppStructArray<Vector2>(n);
                    var contacts=second.AsSpan();
                    for(int i=0;i<n;i++)contacts[i]=new(){x=reader.ReadByte()/255f,y=.5f};
                }
                if(held){
                    assets.Portions=key switch {
                        212 or 213 or 232 or 233=>FreshPortion.Build(key,vertices,uv,triangles),
                        42 or 43 or 82 or 83=>RootPortion.Build(key,vertices,uv,triangles),
                        102=>OtherPortion.Build(key,vertices,uv,triangles),
                        _=>OtherPortion.Build(key,vertices,uv,triangles)
                    };
                    assets.Mesh=assets.Portions[0];
                } else {
                    var mesh=assets.Mesh=new Mesh{name=label};
                    mesh.vertices=pos;mesh.uv=tex;
                    mesh.SetTriangles(faces,0,true);
                    mesh.RecalculateNormals();
                    if(mapped)mesh.RecalculateTangents();
                    if(second!=null)mesh.uv2=second;
                }
                if(assets.Skin==null)BuildSurface(e,shader,held,choice,label,mapped,rampNeeded,key);
                assets.Complete(n,m);
            }finally{
                if(xyz!=null)ArrayPool<Vector3>.Shared.Return(xyz);
                if(st!=null)ArrayPool<Vector2>.Shared.Return(st);
                if(indices!=null)ArrayPool<int>.Shared.Return(indices);
            }
        }
        private void BuildSurface(Entry e,Shader shader,bool held,bool choice,string label,bool mapped,bool rampNeeded,int key){
            if(held && mapped)HandSurface.Load(assets,key);
            var texture=assets.Atlas??=Decode(e.Atlas.Image(),true,false,held&&RootPortion.Applies(key)?key:0);
            texture.name=label;
            var material=assets.Skin=new Material(shader){mainTexture=texture,name=label};
            material.SetFloat("_Glossiness",.23f);
            material.SetFloat("_GlossyReflections",0);
            material.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            if(mapped){
                var normal=assets.Normal??=Decode(e.Normal.Image(),true,true);normal.name=label+" normal";
                var surface=assets.Surface??=Decode(e.Surface.Image(),true,true);surface.name=label+" occlusion and finish";
                material.SetTexture("_BumpMap",normal);
                material.SetFloat("_BumpScale",.93f);
                material.EnableKeyword("_NORMALMAP");
                material.SetTexture("_MetallicGlossMap",surface);
                material.SetFloat("_GlossMapScale",.83f);
                material.EnableKeyword("_METALLICGLOSSMAP");
                material.SetTexture("_OcclusionMap",surface);
                material.SetFloat("_OcclusionStrength",.77f);
                if(rampNeeded){
                    var contact=assets.Contact=new Texture2D(64,1,TextureFormat.RGBA32,false,false,false);
                    contact.name=label+" contact ramp";
                    contact.filterMode=FilterMode.Bilinear;contact.wrapMode=TextureWrapMode.Clamp;
                    var ramp=new Color32[64];
                    for(int i=0;i<ramp.Length;i++){
                        byte a=(byte)Mathf.RoundToInt(127f*Mathf.Sqrt(i/63f));
                        ramp[i]=new Color32(a,a,a,255);
                    }
                    contact.SetPixels32((Il2CppStructArray<Color32>)ramp,0);
                    contact.Apply(false,true);
                    material.SetTexture("_DetailAlbedoMap",contact);
                    material.SetFloat("_UVSec",1f);
                    material.EnableKeyword("_DETAIL_MULX2");
                }
            }
            if(held){
                // No emissive fill in a dark raid. Keep the surface responsive to
                // the same lights as the player's hands.
                material.SetVector("_Color",new Vector4(.82f,.82f,.82f,1));
            }else{
                // The hideout's inspection camera has a hard key. Preserve movement of
                // the key and specular lobe without bleaching the package print.
                material.SetVector("_Color",new Vector4(.135f,.135f,.135f,1));
                material.SetTexture("_EmissionMap",texture);
                float strength=choice?.261f:.235f;
                material.SetVector("_EmissionColor",new Vector4(strength,strength,strength,1));
                material.EnableKeyword("_EMISSION");
            }
        }
    }
}
