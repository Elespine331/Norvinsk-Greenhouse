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
    private const string Prefix="676800000000000000000";
    private const string Seed="676700000000000000000071", Soil="676700000000000000000075";
    private static int Key(string tpl) {
        if(tpl==null || tpl.Length!=24)return -1;
        if(tpl=="676900000000000000000501")return RawPotato;
        if(tpl=="676900000000000000000502")return GoldGranules;
        if(tpl==Seed)return 1;
        if(tpl==Soil)return 75;
        if(tpl=="676700000000000000000072")return 2;
        if(tpl=="676700000000000000000073")return 3;
        if(tpl.StartsWith("67690000000000000000010",StringComparison.Ordinal) && tpl[23]>='1' && tpl[23]<='7')return 100+tpl[23]-'0';
        if(!tpl.StartsWith(Prefix,StringComparison.Ordinal)||tpl[21]!='0')return -1;
        if(tpl[22]=='9'&&tpl[23]=='1')return 91;
        if(tpl[22]<'1'||tpl[22]>'8'||tpl[23]<'1'||tpl[23]>'3')return -1;
        return 10*(tpl[22]-'0')+tpl[23]-'0';
    }
    internal static int EdibleKey(string tpl) {
        int k=Key(tpl);
        if(k is >=101 and <=107)return k;
        return k is >=2 and <=83 && k%10 is 2 or 3 ? k : -1;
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
            entries=loaded;
            var target=AccessTools.Method(typeof(ItemViewFactory),nameof(ItemViewFactory.LoadItemIcon),
                new[]{typeof(Item),typeof(int),typeof(bool)});
            if(target==null||target.ReturnType!=typeof(ItemIcon))throw new MissingMethodException("ItemViewFactory.LoadItemIcon");
            plugin=new Harmony(Plugin.Id+".market");
            plugin.Patch(target,prefix:new HarmonyMethod(typeof(PackArt),nameof(Icon)));
            Plugin.Journal.LogInfo($"Greenhouse item icons loaded: {loaded.Count}");
        }catch(Exception ex){
            Plugin.Journal.LogWarning("Greenhouse icon fallback: "+ex.GetBaseException().Message);
        }
    }
    private static Texture2D Decode(Il2CppStructArray<byte> data,bool mipmaps,bool linear=false) {
        var texture=new Texture2D(2,2,TextureFormat.RGBA32,mipmaps,linear,false);
        try {
            if(!ImageConversion.LoadImage(texture,data,true))
                throw new InvalidDataException("Greenhouse texture");
            texture.wrapMode=TextureWrapMode.Clamp;
            texture.filterMode=mipmaps?FilterMode.Trilinear:FilterMode.Bilinear;
            return texture;
        }catch{Obj.Destroy(texture);throw;}
    }
    private static bool Icon(Item __0,ref ItemIcon __result){
        Entry e=null;
        try{
            if(entries==null||__0==null||Environment.CurrentManagedThreadId!=uiThread)return true;
            int key=Key(__0.StringTemplateId);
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
                    int w=key is 22 or 23 or 101 or 105 or 106 or 107 ? 2*cell : cell;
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
        internal void Release(){
            if(child!=null){child.SetActive(false);Obj.Destroy(child);}
            foreach(var r in hidden)if(r!=null)r.forceRenderingOff=false;
            hidden.Clear();
            child=null;
            ModelAssets.Return(ref assets);
        }
        internal bool Build(GameObject source,Camera cam,string code){
            int key=Key(code);
            bool choice=key<90 && key%10==3;
            if(!entries.TryGetValue(choice?key-1:key,out var e)||e.Mesh.Length==0)return false;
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
            float span=diagonal*(key is 31 or 91 or 32 or 33 or 42 or 43 or 82 or 83 or 101 or 105 or 106 or 107 or RawPotato?.70f:.565f);
            var facing=cam.transform.rotation*(key is >=101 and <=107?Quaternion.Euler(23f,-5f,-5f):Quaternion.Euler(-7f,11f,3f));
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
            bool choice=key<90 && key%10==3;
            if(entries==null || !entries.TryGetValue(choice?key-1:key,out var e) || e.Mesh.Length==0)return null;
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
            if(assets.Mesh==null)BuildMesh(e,shader,fit,choice,label);
            child=new GameObject(label);child.SetActive(false);child.layer=layer;
            child.transform.SetParent(t,false);
            child.transform.localPosition=center;
            child.AddComponent<MeshFilter>().sharedMesh=assets.Mesh;
            var display=child.AddComponent<MeshRenderer>();
            display.sharedMaterial=assets.Skin;
            display.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return assets.Mesh.vertexCount;
        }
        private void BuildMesh(Entry e,Shader shader,ModelAssets.Fit fit,bool choice,string label){
            var (key,held,x,y,z)=fit;
            using var reader=new BinaryReader(e.Mesh.Open());
            int n=reader.ReadInt32(),m=reader.ReadInt32();
            bool mapped=e.Normal.Length>0 && e.Surface.Length>0;
            if(n<=0||n>65535||m<3||m%3!=0||8L+(mapped?21L:20L)*n+2L*m!=e.Mesh.Length)
                throw new InvalidDataException("Produce mesh layout");
            var pos=new Il2CppStructArray<Vector3>(n);
            var tex=new Il2CppStructArray<Vector2>(n);
            var vertices=pos.AsSpan();var uv=tex.AsSpan();
            bool mirror=V.Dot(V.Cross(x,y),z)<0;
            for(int i=0;i<n;i++){
                var p=reader.ReadSingle()*x+reader.ReadSingle()*y+reader.ReadSingle()*z;
                vertices[i]=new(){x=p.X,y=p.Y,z=p.Z};
                uv[i]=new(){x=reader.ReadSingle(),y=reader.ReadSingle()};
            }
            var faces=new Il2CppStructArray<int>(m);
            var triangles=faces.AsSpan();
            for(int i=0;i<m;i+=3){
                triangles[i]=reader.ReadUInt16();
                triangles[i+(mirror?2:1)]=reader.ReadUInt16();
                triangles[i+(mirror?1:2)]=reader.ReadUInt16();
            }
            var mesh=assets.Mesh=new Mesh{name=label};
            mesh.vertices=pos;mesh.uv=tex;
            mesh.SetTriangles(faces,0,true);
            mesh.RecalculateNormals();
            bool rampNeeded=mapped && (key>=101 || key is 12 or 13 or 22 or 23 or 32 or 33 or 42 or 43 or 52 or 53 or 62 or 63 or 72 or 73 or 82 or 83);
            if(mapped)mesh.RecalculateTangents();
            if(rampNeeded){
                var second=new Il2CppStructArray<Vector2>(n);
                var contacts=second.AsSpan();
                for(int i=0;i<n;i++)contacts[i]=new(){x=reader.ReadByte()/255f,y=.5f};
                mesh.uv2=second;
            }
            if(assets.Skin==null)BuildSurface(e,shader,held,choice,label,mapped,rampNeeded);
            assets.Complete(n,m);
        }
        private void BuildSurface(Entry e,Shader shader,bool held,bool choice,string label,bool mapped,bool rampNeeded){
            var texture=assets.Atlas=Decode(e.Atlas.Image(),true);texture.name=label;
            var material=assets.Skin=new Material(shader){mainTexture=texture,name=label};
            material.SetFloat("_Glossiness",.23f);
            material.SetFloat("_GlossyReflections",0);
            material.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            if(mapped){
                var normal=assets.Normal=Decode(e.Normal.Image(),true,true);normal.name=label+" normal";
                var surface=assets.Surface=Decode(e.Surface.Image(),true,true);surface.name=label+" occlusion and finish";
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
