using UnityEngine;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Obj=UnityEngine.Object;
using V=System.Numerics.Vector3;
using static System.MathF;

namespace GreenhouseLab;

// Pooled inspection model. Tomatoes keep their native tray with a fitted fruit insert.
// Other market lots temporarily mask their donor's renderers via PackArt.Preview.
internal static class TomatoPack {
    private const string Regular="676700000000000000000072", Choice="676700000000000000000073";
    internal sealed class Display {
        public GameObject Model, Child;
        public ModelAssets Assets;
        public Material Skin=>Assets?.Skin;
        public PackArt.Preview Pack;
        public string Code;
        public void Release(){
            if(Pack!=null)Pack.Release();
            else if(Child!=null){Child.SetActive(false);Obj.Destroy(Child);}
            Child=null;
            ModelAssets.Return(ref Assets);
        }
    }
    // Only an EFT inspection panel can own an insert. Backpack and container
    // windows share ItemUiContext but never own one of these panels.
    // Leave EFT's camera, lazy loading, rotation and spinner alone. Only withhold the
    // output of this panel while its pooled model still contains the donor.
    private sealed class Inspection(ItemSpecificationPanel panel,string code) {
        internal readonly ItemSpecificationPanel Panel=panel;
        internal readonly string Code=code;
        private UnityEngine.UI.RawImage hidden;
        private float alpha;
        internal float FollowUntil;
        private float failureDeadline;
        internal bool Waiting=>FollowUntil!=0;
        internal bool Failed(float now){
            // Only time out an actual attachment failure. Disk load time is unbounded.
            if(failureDeadline==0)failureDeadline=now+5f;
            return now>=failureDeadline;
        }
        internal void Loading(float now){
            failureDeadline=0;
            Cover(now);
        }
        internal int Attached;
        internal void Cover(float now){
            if(!Waiting)FollowUntil=now+.5f;
            Attached=-1;
            var output=Panel._cameraImage;
            var image=output?._rawImage;
            if(image==null&&output!=null)image=output.GetComponent<UnityEngine.UI.RawImage>();
            if(hidden!=image)Unmask();
            if(image==null)return;
            // EFT may enable the RawImage when loading finishes. Preserve that state,
            // raycasts and the source texture, masking only its vertex alpha.
            var color=image.color;
            if(color.a==0)return;
            hidden=image;
            alpha=color.a;
            color.a=0;
            image.color=color;
        }
        private void Unmask(){
            var prior=hidden;
            hidden=null;
            if(prior==null)return;
            var color=prior.color;
            if(color.a!=0)return;
            color.a=alpha;
            prior.color=color;
        }
        internal void Reveal(){
            FollowUntil=failureDeadline=0;
            Unmask();
        }
    }
    private static readonly Dictionary<nint,Inspection> panels=new();
    private static readonly Dictionary<nint,Display> live=new();
    private static float next;
    private static bool installed,warned;
    private static string pending;
    private static void Pending(string note){
        if(pending==note)return;
        pending=note;Plugin.Trace("Tomato inspect waiting: "+note);
    }
    private static void Install(){
        installed=true;
        PackArt.Install();
        try{
            var type=typeof(ItemSpecificationPanel);
            var show=AccessTools.DeclaredMethod(type,nameof(ItemSpecificationPanel.Show));
            var close=AccessTools.DeclaredMethod(type,nameof(ItemSpecificationPanel.Close),Type.EmptyTypes);
            if(show==null||close==null)throw new MissingMethodException("ItemSpecificationPanel.Show/Close");
            var harmony=new Harmony(Plugin.Id+".inspect");
            harmony.Patch(close,prefix:new HarmonyMethod(typeof(TomatoPack),nameof(Closed)));
            harmony.Patch(show,postfix:new HarmonyMethod(typeof(TomatoPack),nameof(Shown)));
        }catch(Exception ex){
            Plugin.Journal.LogWarning("Greenhouse inspection hooks unavailable: "+ex.GetBaseException().Message);
        }
    }
    private static void Release(nint id){
        if(live.Remove(id,out var prior))prior.Release();
    }
    private static void Forget(nint id){
        try{Release(id);}
        finally{if(panels.Remove(id,out var entry))entry.Reveal();}
    }
    private static void Warn(Exception ex){
        if(warned)return;
        warned=true;
        Plugin.Journal.LogWarning("Greenhouse inspection skipped: "+ex);
    }
    private static bool Ours(string code)=>code==Regular||code==Choice||PackArt.CanPreview(code);
    private static void Shown(ItemSpecificationPanel __instance){
        try{
            if(__instance==null)return;
            var id=__instance.Pointer;
            // A pooled panel can switch items without being destroyed.
            var code=__instance._item?.StringTemplateId;
            if(!Ours(code)){Forget(id);return;}
            if(!panels.TryGetValue(id,out var entry)||entry.Code!=code){
                Forget(id);
                panels[id]=entry=new Inspection(__instance,code);
            }
            // Show's postfix runs in the same UI call, before the first frame can draw.
            entry.Loading(Time.unscaledTime);
            next=0;
        }catch(Exception ex){
            if(__instance!=null)Forget(__instance.Pointer);
            Warn(ex);
        }
    }
    private static void Closed(ItemSpecificationPanel __instance){
        try{
            if(panels.Count!=0 && __instance!=null)Forget(__instance.Pointer);
        }catch(Exception ex){Warn(ex);}
    }
    internal static void Clear(){
        foreach(var entry in panels.Values)entry.Reveal();
        panels.Clear();
        foreach(var instance in live.Values)instance.Release();
        live.Clear();
        ModelAssets.Clear();
    }
    internal static void Poll(){
        if(!installed)Install();
        if(panels.Count==0 && !ModelAssets.HasIdle)return;
        float now=Time.unscaledTime;
        if(now<next)return;
        ModelAssets.Prune(now);
        next=now+(panels.Count==0?1f:.095f);
        // Preview assets arrive asynchronously. Follow only the actual panels
        // until EFT closes or recycles them. A failed panel cannot poison another.
        foreach(var (id,entry) in panels){
            try{
                var panel=entry.Panel;
                if(panel==null||panel._item?.StringTemplateId!=entry.Code){Forget(id);continue;}
                if(!panel.isActiveAndEnabled){
                    // A newly shown window may be activated at the end of this frame.
                    if(now<entry.FollowUntil){next=0;continue;}
                    Forget(id);continue;
                }
                var view=panel._weaponPreview;
                var model=view?._originalObject;
                if(model==null&&view?._positionedObject!=null)model=view._positionedObject.gameObject;
                if(view==null||model==null||!model.activeInHierarchy||
                   view._currentItem!=null&&view._currentItem.StringTemplateId!=entry.Code){
                    entry.Loading(now);
                    Release(id);
                    // Briefly follow this panel at frame cadence, then back off on slow loads.
                    if(now<entry.FollowUntil)next=0;
                    continue;
                }
                if(live.TryGetValue(id,out var prior)){
                    if(prior.Model==model&&prior.Child!=null&&prior.Code==entry.Code){
                        if(!entry.Waiting)continue;
                        // A render texture can still hold the last frame of the previous item.
                        if(entry.Attached>=0&&entry.Attached!=Time.frameCount)entry.Reveal();
                        else{entry.Attached=Time.frameCount;next=0;}
                        continue;
                    }
                    Release(id);
                }
                entry.Cover(now);
                var cam=view.WeaponPreviewCamera;
                if(cam==null){
                    Pending("camera");
                    if(entry.Failed(now))Forget(id);
                    continue;
                }
                var d=new Display{Model=model,Code=entry.Code};
                try{
                    if(!Build(d,cam)){
                        d.Release();
                        if(entry.Failed(now))Forget(id);
                        continue;
                    }
                    live.Add(id,d);
                    entry.Attached=Time.frameCount;
                    next=0;
                }catch{d.Release();throw;}
            }catch(Exception ex){
                Forget(id);
                Warn(ex);
            }
        }
    }

    private readonly record struct Berry(V Center,float Radius);
    // A rounded rectangle fitted to the tray opening, in units of tray width.
    // The lip sits a little off centre relative to the outer tabs.
    private const float CoreX=.135f,CoreY=.025f,OffsetY=.011f,Corner=.306f;
    private static List<Berry> Pack(bool grade,float h){
        var random=new System.Random(grade?48982:4372);
        float R()=>random.NextSingle();
        var f=new List<Berry>();
        // Project each centre into the opening inset by the radius, leaving
        // room for the lobes and the slightly longer axis of a ripe fruit.
        V Bound(V p,float r){
            float x=Math.Clamp(p.X,-CoreX,CoreX),y=Math.Clamp(p.Y,-CoreY,CoreY);
            float dx=p.X-x,dy=p.Y-y,limit=Corner-.011f-r;
            float dist2=dx*dx+dy*dy;
            if(dist2<=limit*limit)return p;
            float k=limit/Sqrt(dist2);
            return new V(x+k*dx,y+k*dy,p.Z);
        }
        int lowerCount=grade?21:23;
        for(int i=0;i<lowerCount;i++){
            float r=grade?.063f+.018f*R():.055f+.027f*R();
            f.Add(new Berry(Bound(new V(R()-.5f,(R()-.5f)*h,.043f*R()-.010f),r),r));
        }
        for(int pass=0;pass<160;pass++)for(int i=0;i<f.Count;i++){
            for(int j=i+1;j<f.Count;j++){
                var a=f[i];var b=f[j];var delta=a.Center-b.Center;
                float touching=1.003f*(a.Radius+b.Radius);
                float dist=delta.Length();
                if(dist>=touching)continue;
                delta.Z=0;
                var relief=delta*((touching-dist)*.504f/Max(delta.Length(),.0001f));
                f[i]=a with{Center=Bound(a.Center+relief,a.Radius)};
                f[j]=b with{Center=Bound(b.Center-relief,b.Radius)};
            }
        }
        // Preserve the two existing portions. Settle the extra fruit into
        // the lowest hollows, with a height cap for the top layer.
        int targetCount=grade?33:38;
        for(int i=0;i<24&&f.Count<targetCount;i++){
            float radius=grade?.065f+.014f*R():.055f+.022f*R();
            V best=default;float score=float.MaxValue;
            for(int j=0;j<215;j++){
                var p=Bound(new V(.90f*(R()-.5f),h*.90f*(R()-.5f),0),radius);
                float level=.035f;
                foreach(var b in f){
                    float reach=.980f*(radius+b.Radius);
                    float z2=reach*reach-(p.X-b.Center.X)*(p.X-b.Center.X)-(p.Y-b.Center.Y)*(p.Y-b.Center.Y);
                    if(z2>0)level=Max(level,b.Center.Z+Sqrt(z2));
                }
                float rank=level+.023f*p.LengthSquared()+R()*.006f;
                if(rank<score){score=rank;best=new V(p.X,p.Y,level);}
            }
            if(best.Z<.150f)f.Add(new(best,radius));
        }
        for(int i=0;i<f.Count;i++)
            f[i]=f[i] with{Center=f[i].Center+V.UnitY*OffsetY};
        return f;
    }

    private static bool Build(Display d,Camera cam){
        if(d.Code!=Regular&&d.Code!=Choice){
            d.Pack=new PackArt.Preview();
            if(!d.Pack.Build(d.Model,cam,d.Code))return false;
            d.Child=d.Pack.Root;
            return true;
        }
        var model=d.Model;
        MeshRenderer host=null;
        float largest=0;
        foreach(var r in model.GetComponentsInChildren<MeshRenderer>(false)){
            if(r==null||!r.enabled||r.gameObject.name=="GH box fruit"||
               r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)continue;
            float area=r.localBounds.size.sqrMagnitude;
            if(area>largest){largest=area;host=r;}
        }
        if(host==null){Pending("no active mesh renderer on "+model.name);return false;}
        Transform t=host.transform;
        var bounds=host.localBounds;
        var widths=bounds.size;
        // Work entirely in tray-local coordinates. The open face is +Y,
        // regardless of how far the inspection camera has already rotated.
        if(widths.x<1e-7f||widths.y<1e-7f||widths.z<1e-7f)return false;
        float w=widths.x,h=widths.z/w,rim=widths.y*.5f/w;
        Plugin.Trace($"Tomato inspect {d.Code[^2..]} root={model.name} src={host.name} center={bounds.center.ToString("F5")} size={widths.ToString("F5")} width={w:F4} depth={h:F4} rim={rim:F4}");
        var shader=Shader.Find("Standard");
        if(shader==null)return false;
        Generate(d,t,bounds.center,host.gameObject.layer,w,h,rim,shader,false);
        d.Child.SetActive(true);
        return true;
    }

    // Only the single fruit is needed at the player's pinch grip. Reuse the
    // inspection chart and curvature, without settling or building a whole tray.
    internal static ModelAssets InHand(int key) {
        var shader=Shader.Find("Standard");
        if(shader==null)return null;
        var d=ModelAssets.Take(new(key,true,default,default,default));
        try{
            if(d.Mesh==null)BuildTray(d,key==3,.164f,.785f,.024f,shader,true);
            return d;
        }catch{ModelAssets.Return(ref d);throw;}
    }

    private static void Generate(Display d,Transform t,Vector3 centerPoint,int layer,
                                 float w,float h,float rim,Shader shader,bool held) {
        d.Child=new GameObject(held?"GH meal tomatoes":"GH box fruit");
        d.Child.SetActive(false);
        d.Child.layer=layer;
        d.Child.transform.SetParent(t,false);
        d.Child.transform.localPosition=centerPoint;

        bool grade=d.Code==Choice;
        d.Assets=ModelAssets.Take(new(grade?3:2,held,new V(w,h,rim),default,default));
        if(d.Assets.Mesh==null)BuildTray(d.Assets,grade,w,h,rim,shader,held);
        d.Child.AddComponent<MeshFilter>().sharedMesh=d.Assets.Mesh;
        var renderer=d.Child.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=d.Skin;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    private static void BuildTray(ModelAssets d,bool grade,float w,float h,float rim,Shader shader,bool held){
        // The inspection rig has a much harder key than the room. Let a small live
        // diffuse term respond to rotation, with soft cavity light baked into each
        // fruit chart. The same material covers the inset, stems and fruit.
        var fruit=held ? new List<Berry>{new(V.Zero,grade?.090f:.084f)} : Pack(grade,h);
        var random=new System.Random(grade?787:179);
        float J()=>random.NextSingle()-.5f;
        var pixels=new Color32[256*256];
        static byte Byte(float v)=>(byte)Math.Clamp((int)Round(v),0,255);
        static Color32 Pixel(V v)=>new(){r=Byte(v.X),g=Byte(v.Y),b=Byte(v.Z),a=255};
        // Last row of the atlas contains a matte, wrinkled liner in the interstices
        // and a small ramp for the green sepals. No additional texture files.
        for(int py=224;py<256;py++)for(int px=0;px<256;px++){
            var grain=J()*4;
            var color=px<192?new V(32,12,9)*(1+.10f*Sin(.35f*px+.81f*py)):
                V.Lerp(new V(28,37,8),new V(124,143,50),(px-192)/63f);
            pixels[px+py*256]=Pixel(color+new V(grain));
        }
        d.Mesh=new Mesh(){name=held?"GH cherry tomato":"GH cherry tray"};
        int capacity=fruit.Count*800;
        var verts=new List<Vector3>(capacity);var uv=new List<Vector2>(capacity);
        var faces=new List<int>(capacity*6);var normals=new List<Vector3>(capacity);
        int Add(V p,V n,float u,float v){
            verts.Add(new(){x=p.X*w,y=p.Z*w,z=-p.Y*w});
            normals.Add(new(){x=n.X,y=n.Z,z=-n.Y});
            uv.Add(new(){x=u,y=v});return verts.Count-1;
        }
        int Green(V p,V n,float tint)=>Add(p,n,.76f+.22f*tint,.944f);
        void Tri(int a,int b,int c){faces.Add(a);faces.Add(b);faces.Add(c);}
        void Quad(int a,int b,int c,int e){Tri(a,b,c);Tri(a,c,e);}
        // The dark liner meets the inside bevel just below the lip.
        float top=rim-.024f;
        if(!held){
            int center=Add(new V(0,OffsetY,top),V.UnitZ,.34f,.935f);
            for(int i=0;i<72;i++){
                int arc=i/18;
                float a=(arc+i%18/17f)*(PI*.5f);
                var q=new V((arc is 0 or 3?CoreX:-CoreX)+Corner*Cos(a),
                    OffsetY+(arc<2?CoreY:-CoreY)+Corner*Sin(a),top);
                Add(q,V.UnitZ,.34f+q.X*.69f,.935f+q.Y*.135f);
                Tri(center,i+1,1+(i+1)%72);
            }
        }
        // Each fruit gets a padded atlas chart. Occlusion is evaluated in the tray's
        // metric space, so the darkening follows actual neighbours and the lip.
        float Occlusion(int index,V pt,V norm){
            float shadow=0;
            for(int k=0;k<fruit.Count;k++){
                if(k==index)continue;
                var other=fruit[k];
                var delta=other.Center-pt;
                float rr=other.Radius,dist2=delta.LengthSquared();
                if(dist2>rr*rr*9)continue;
                float dist=Max(Sqrt(dist2),.001f);
                float face=V.Dot(norm,delta)/dist;
                if(face<-.38f)continue;
                float frac=rr/dist;
                shadow+=Max(0,face+.29f)*frac*frac*Min(1,3*frac-1);
            }
            float low=Max(0,1-pt.Z/.065f);
            return Max(.28f,1/(1+.87f*shadow+.55f*low));
        }
        V key=V.Normalize(new V(-.45f,.27f,.9f)),spec=V.Normalize(new V(-.33f,.55f,.82f));
        V bounce=V.Normalize(new V(.81f,.35f,.46f));
        var floor=new V(0,0,top);
        for(int i=0;i<fruit.Count;i++){
            var berry=fruit[i];V c=berry.Center;
            float r=berry.Radius;
            float tilt=Tau*J(),rot=Tau*J();
            float axisZ=J()*1.20f+.46f;
            if(i%8==2)axisZ=.91f;
            float radial=Sqrt(1-Min(1,axisZ*axisZ));
            var n=V.Normalize(new V(radial*Cos(tilt),radial*Sin(tilt),Max(-.34f,Min(1,axisZ))));
            var a=V.Normalize(V.Cross(n,V.UnitX));var b=V.Cross(n,a);
            bool stalk=n.Z>-.13f && (i%5!=1||grade);
            if(stalk)foreach(var other in fruit){
                if(other==berry)continue;
                // Reserve clearance for all five sepals, including curled tips.
                float guard=other.Radius*1.05f+.53f*r;
                if(V.DistanceSquared(c+n*r*.98f,other.Center)<guard*guard){stalk=false;break;}
            }
            float ellipse=(grade?1.00f:1.015f)+.095f*J();
            var hue=grade?V.Lerp(new V(138,30,19),new V(196,55,33),random.NextSingle())
                         :V.Lerp(new V(132,32,18),new V(196,62,30),random.NextSingle());
            if(!grade&&i%8==2)hue=new V(195,112,43);
            if(grade&&i%11==3)hue=new V(181,26,11);
            const int sectors=28,segments=24;
            int tileX=(i%8)*32+1,tileY=(i/8)*32+3;
            for(int k=0;k<=segments;k++)for(int q=0;q<=sectors;q++){
                // Shared analytical normal and identical seam texels at q = 0/28.
                float s=PI*k/segments,v=Tau*(q%sectors)/sectors;
                float sine=k is 0 or segments ? 0 : Sin(s),cosine=Cos(s);
                float fraction=k/(float)segments,polar=Pow(fraction,21);
                var heading=a*Cos(v)+b*Sin(v);
                float lobe=Cos(5*v+rot);
                float width=sine*(1+.024f*lobe*sine);
                var off=heading*width+n*ellipse*(-cosine-.092f*polar);
                V point=c+r*off;
                var normal=V.Normalize(heading*(sine-.59f*polar*sine/(sine+.025f))
                    +n*(-cosine/ellipse)+(.048f*Sin(5*v+rot)*sine*sine)*(b*Cos(v)-a*Sin(v)));
                float ao=held?1:Occlusion(i,point,normal);
                float lit=held?.97f:.58f+.34f*Max(0,V.Dot(normal,key))+.075f*normal.Z+.082f*Max(0,V.Dot(normal,bounce));
                float star=stalk?Math.Clamp((fraction-.79f)*5+(.14f*lobe),0,1):0;
                V baseColor=V.Lerp(hue,new V(119,78,21),star*.57f);
                float freckle=(q==0||q==sectors||sine==0)?0:J()*8;
                baseColor+=new V(freckle+5*lobe*sine,freckle*.52f+3*lobe*sine,freckle*.35f);
                float highlight=held?0:Pow(Max(0,V.Dot(normal,spec)),63);
                float side=held?0:Pow(Max(0,V.Dot(normal,bounce)),92);
                var bloom=.89f+.072f*Sin(6*v+rot+s)*Sin(s*8)+.067f*Cos(11*v+3*s+rot)*sine;
                var color=(baseColor*lit*bloom+new V(65,70,61)*highlight+new V(31,32,30)*side)*ao;
                if(sine>.15f && Sin(17*v+rot)*Cos(19*s+rot)>.975f)color=V.Lerp(color,new V(123,87,52)*ao,.46f);
                if(k==0)color=new V(80,48,23)*ao;
                pixels[tileX+q+(tileY+k)*256]=Pixel(color);
                int p=Add(point+floor,normal,(tileX+q+.5f)/256,(tileY+k+.5f)/256);
                if(k>0&&q>0){
                    if(k>1)Tri(p-sectors-2,p-sectors-1,p);
                    if(k<segments)Tri(p-sectors-2,p,p-1);
                }
            }
            if(!stalk)continue;
            var hub=c+n*(r*ellipse*.89f);
            float light=Occlusion(i,hub,n);
            hub+=floor;
            // Taper the calyx over the shoulders with a raised vein and curled tips.
            for(int k=0;k<5;k++){
                float v=rot+Tau*k/5+.27f*J();
                var dir=a*Cos(v)+b*Sin(v);var right=V.Cross(n,dir);
                var length=.57f+.22f*J();float bend=.20f*J();
                int start=verts.Count;
                for(int q=0;q<=4;q++){
                    float s=q*.25f,reach=length*s;
                    var p=hub+r*(reach*dir+right*(s*s*bend)+n*(.023f*s+.145f*Sin(s*PI)-.112f*s*s));
                    float wd=r*(.012f+.089f*Sin(PI*Pow(s,.65f)));
                    var normal=V.Normalize(n+dir*reach);
                    // Fold a thin underside into each sepal and seal its tip.
                    Green(p-right*wd,normal,light*.31f);
                    Green(p+n*(wd*.365f),normal,light*.89f);
                    Green(p+right*wd,normal,light*.53f);
                    Green(p+right*wd,-normal,light*.53f);
                    Green(p-n*(r*.012f),-normal,light*.23f);
                    Green(p-right*wd,-normal,light*.31f);
                    if(q==0)continue;
                    int j=start+q*6;
                    Quad(j-6,j,j+1,j-5);Quad(j-5,j+1,j+2,j-4);
                    Quad(j-3,j+3,j+4,j-2);Quad(j-2,j+4,j+5,j-1);
                    if(q==4){
                        int edge=Green(p-right*wd,dir,light*.31f);
                        Green(p-n*(r*.012f),dir,light*.23f);
                        Green(p+right*wd,dir,light*.53f);
                        Green(p+n*(wd*.365f),dir,light*.89f);
                        Quad(edge,edge+1,edge+2,edge+3);
                    }
                }
            }
            var tip=hub+n*(r*(.28f+.18f*J()))+b*r*.122f;
            // Shorten low stems so a sideways cut end stays inside the lip.
            if(tip.Z<rim+.05f*r)tip=V.Lerp(hub,tip,.66f);
            for(int k=0;k<=8;k++){
                var dir=a*Cos(Tau*(k%8)/8)+b*Sin(Tau*(k%8)/8);
                int p=Green(hub+dir*r*.075f,dir,.31f*light);
                Green(tip+dir*r*.042f,dir,.69f*light);
                if(k>0)Quad(p-2,p,p+1,p-1);
            }
            // The cut end has its own cap vertices. Side normals point across the stem.
            int cap=Green(tip,n,.58f*light);
            for(int k=0;k<=8;k++){
                var dir=a*Cos(Tau*(k%8)/8)+b*Sin(Tau*(k%8)/8);
                int edge=Green(tip+dir*r*.042f,n,.72f*light);
                if(k>0)Tri(cap,edge-1,edge);
            }
        }
        // One texel per surface sample; keep neighbouring charts independent even
        // when the player zooms out. Per-chart borders are never sampled.
        d.Atlas=new Texture2D(256,256,TextureFormat.RGBA32,false,false,false);
        d.Atlas.filterMode=FilterMode.Bilinear;
        d.Atlas.wrapMode=TextureWrapMode.Clamp;
        d.Atlas.SetPixels32((Il2CppStructArray<Color32>)pixels,0);d.Atlas.Apply(false,true);
        d.Skin=new Material(shader){mainTexture=d.Atlas};
        d.Skin.SetFloat("_Glossiness",.10f);
        d.Skin.SetFloat("_SpecularHighlights",0);
        d.Skin.SetFloat("_GlossyReflections",0);
        d.Skin.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        d.Skin.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
        if(held)d.Skin.SetVector("_Color",new Vector4(.87f,.87f,.87f,1));
        else{
            d.Skin.SetVector("_Color",new Vector4(.101f,.101f,.101f,1));
            d.Skin.SetTexture("_EmissionMap",d.Atlas);
            d.Skin.SetVector("_EmissionColor",new Vector4(.376f,.376f,.376f,1));
            d.Skin.EnableKeyword("_EMISSION");
        }
        d.Mesh.vertices=RenderBudget.Native(verts);d.Mesh.uv=RenderBudget.Native(uv);d.Mesh.normals=RenderBudget.Native(normals);
        d.Mesh.SetTriangles(RenderBudget.Native(faces),0,true);
        d.Complete(verts.Count,faces.Count);
    }
}
