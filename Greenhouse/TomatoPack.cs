using UnityEngine;
using EFT.UI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Obj=UnityEngine.Object;
using V=System.Numerics.Vector3;
using static System.MathF;

namespace GreenhouseLab;

// Pooled inspection model. Tomatoes keep their native tray and the original 0.7 fruit overlay.
// Other market lots temporarily mask their donor's renderers via PackArt.Preview.
internal static class TomatoPack {
    private const string Regular="676700000000000000000072", Choice="676700000000000000000073";
    private sealed class Display {
        public GameObject Model, Child;
        public Mesh Mesh;
        public Material Skin;
        public Texture2D Atlas;
        public PackArt.Preview Pack;
        public string Code;
        public int Frame;
        public void Release(){
            if(Pack!=null)Pack.Release();
            else if(Child!=null){Child.SetActive(false);Obj.Destroy(Child);}
            if(Mesh!=null)Obj.Destroy(Mesh);
            if(Skin!=null)Obj.Destroy(Skin);
            if(Atlas!=null)Obj.Destroy(Atlas);
        }
    }
    private static readonly Dictionary<int,Display> live=new();
    private static float next;
    private static int frame;
    private static bool warned;
    private static string pending;
    private static void Pending(string note){
        if(pending==note)return;
        pending=note;Plugin.Trace("Tomato inspect waiting: "+note);
    }
    internal static void Poll(){
        PackArt.Install();
        if(Time.unscaledTime<next)return;
        next=Time.unscaledTime+(live.Count==0?.31f:.095f);
        // In first person outside all inventory views there is nothing to decorate.
        if(live.Count==0 && Cursor.lockState==CursorLockMode.Locked)return;
        ++frame;
        try{
            var ui=ItemUiContext.Instance;
            if(ui==null)return;
            var container=ui._infoWindowsContainer;
            var panels=container==null ? null : container.GetComponentsInChildren<ItemSpecificationPanel>(false);
            if(panels==null || (panels.Length==0 && ui._windows?.Count>0))
                panels=Obj.FindObjectsOfType<ItemSpecificationPanel>();
            foreach(var panel in panels){
                if(panel==null||!panel.isActiveAndEnabled||panel._item==null)continue;
                string code=panel._item.StringTemplateId;
                if(code!=Regular&&code!=Choice&&!PackArt.CanPreview(code))continue;
                var view=panel._weaponPreview;
                if(view==null){Pending("preview");continue;}
                if(view._currentItem!=null && view._currentItem.StringTemplateId!=code){Pending("model switching");continue;}
                var model=view._originalObject;
                if(model==null&&view._positionedObject!=null)model=view._positionedObject.gameObject;
                if(model==null||!model.activeInHierarchy){Pending("original object");continue;}
                int id=model.GetInstanceID();
                if(live.TryGetValue(id,out var prior)){
                    if(prior.Model==model&&prior.Child!=null&&prior.Code==code){prior.Frame=frame;continue;}
                    prior.Release();live.Remove(id);
                }
                var cam=view.WeaponPreviewCamera;
                if(cam==null){Pending("camera");continue;}
                var d=new Display{Model=model,Code=code,Frame=frame};
                try{if(Build(d,cam))live.Add(id,d);else d.Release();}
                catch{d.Release();throw;}
            }
        }catch(Exception ex){
            if(!warned){Plugin.Journal.LogWarning("Tomato inspect deferred: "+ex);warned=true;}
            next=Time.unscaledTime+2;
        }finally{
            if(live.Count>0)foreach(var pair in live.ToArray())if(pair.Value.Frame!=frame){
                pair.Value.Release();live.Remove(pair.Key);
            }
        }
    }

    private readonly record struct Berry(V Center,float Radius);
    // Settle the bottom layer in the rounded tray, then drop the remaining fruit
    // into hollows formed by their neighbours. All dimensions are in tray widths.
    private static List<Berry> Pack(bool grade,float h){
        var random=new System.Random(grade?48982:4372);
        float R()=>random.NextSingle();
        var f=new List<Berry>();
        float limitY=.453f*h;
        V Bound(V p,float r){
            float dx=.466f-r,dy=limitY-r;
            float x=Math.Clamp(p.X,-dx,dx),y=Math.Clamp(p.Y,-dy,dy);
            float corner=Max(0,Abs(x)-dx+.033f)+Max(0,Abs(y)-dy+.033f);
            if(corner>.047f){x-=CopySign((corner-.047f)*.5f,x);y-=CopySign((corner-.047f)*.5f,y);}
            return new V(x,y,p.Z);
        }
        for(int i=0;i<25;i++){
            float r=grade?.067f+.021f*R():.061f+.030f*R();
            f.Add(new Berry(Bound(new V(R()-.5f,(R()-.5f)*h,.043f*R()-.020f),r),r));
        }
        for(int pass=0;pass<160;pass++)for(int i=0;i<f.Count;i++){
            for(int j=i+1;j<f.Count;j++){
                var a=f[i];var b=f[j];var delta=a.Center-b.Center;
                float touching=.991f*(a.Radius+b.Radius);
                float dist=delta.Length();
                if(dist>=touching)continue;
                delta.Z=0;
                var relief=delta*((touching-dist)*.504f/Max(delta.Length(),.0001f));
                f[i]=a with{Center=Bound(a.Center+relief,a.Radius)};
                f[j]=b with{Center=Bound(b.Center-relief,b.Radius)};
            }
        }
        for(int i=0;i<14;i++){
            float radius=grade?.069f+.017f*R():.061f+.023f*R();
            V best=default;float score=float.MaxValue;
            for(int j=0;j<215;j++){
                var p=Bound(new V(.90f*(R()-.5f),h*.90f*(R()-.5f),0),radius);
                float level=.022f;
                foreach(var b in f){
                    float reach=.982f*(radius+b.Radius);
                    float z2=reach*reach-(p.X-b.Center.X)*(p.X-b.Center.X)-(p.Y-b.Center.Y)*(p.Y-b.Center.Y);
                    if(z2>0)level=Max(level,b.Center.Z+Sqrt(z2));
                }
                float rank=level+.023f*p.LengthSquared()+R()*.006f;
                if(rank<score){score=rank;best=new V(p.X,p.Y,level);}
            }
            if(best.Z<.123f)f.Add(new(best,radius));
        }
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
            if(r==null||!r.enabled||r.gameObject.name=="GH box fruit")continue;
            float area=r.bounds.size.sqrMagnitude;
            if(area>largest){largest=area;host=r;}
        }
        if(host==null){Pending("no active mesh renderer on "+model.name);return false;}
        Transform t=host.transform;
        var bounds=host.localBounds;
        var widths=bounds.size;
        var axes=new[]{Vector3.right,Vector3.up,Vector3.forward};
        var lengths=new[]{widths.x,widths.y,widths.z};
        var scale=axes.Select(a=>t.TransformVector(a).magnitude).ToArray();
        var order=Enumerable.Range(0,3).OrderBy(i=>lengths[i]*scale[i]).ToArray();
        int thick=order[0],depth=order[1],wide=order[2];
        if(scale.Min()<1e-7f || lengths.Min()<1e-7f)return false;
        Vector3 localTop=axes[thick];
        var worldCenter=t.TransformPoint(bounds.center);
        var look=cam.orthographic?-cam.transform.forward:cam.transform.position-worldCenter;
        if(Vector3.Dot(t.TransformVector(localTop),look)<0)localTop=-localTop;
        Vector3 localX=axes[wide],localY=Vector3.Cross(localTop,localX);
        float w=lengths[wide]*scale[wide],h=lengths[depth]*scale[depth]/w;
        float rim=lengths[thick]*scale[thick]*.5f/w;
        Plugin.Trace($"Tomato inspect {d.Code[^2..]} root={model.name} src={host.name} layer={host.gameObject.layer} center={bounds.center.ToString("F5")} size={widths.ToString("F5")} scale={t.lossyScale.ToString("F5")} world={worldCenter} rot={t.eulerAngles} localRot={t.localEulerAngles} top={localTop} cam={cam.transform.position} look={cam.transform.eulerAngles} width={w:F4} depth={h:F4} rim={rim:F4}");
        var x=localX*(w/scale[wide]);var y=localY*(w/scale[depth]);var z=localTop*(w/scale[thick]);
        var shader=Shader.Find("Standard");
        if(shader==null)return false;
        d.Child=new GameObject("GH box fruit");
        d.Child.SetActive(false);
        d.Child.layer=host.gameObject.layer;
        d.Child.transform.SetParent(t,false);
        d.Child.transform.localPosition=bounds.center;

        // The inspection rig has a much harder key than the room. Let a small live
        // diffuse term respond to rotation, with soft cavity light baked into each
        // fruit chart. The same material covers the inset, stems and fruit.
        bool grade=d.Code==Choice;
        var fruit=Pack(grade,h);
        var random=new System.Random(grade?787:179);
        float J()=>random.NextSingle()-.5f;
        var pixels=new Color32[256*256];
        static byte Byte(float v)=>(byte)Math.Clamp((int)Round(v),0,255);
        static Color32 Pixel(V v)=>new(Byte(v.X),Byte(v.Y),Byte(v.Z),255);
        // Last row of the atlas contains a matte, wrinkled liner in the interstices
        // and a small ramp for the green sepals. No additional texture files.
        for(int py=224;py<256;py++)for(int px=0;px<256;px++){
            var grain=J()*4;
            var color=px<192?new V(32,12,9)*(1+.10f*Sin(.35f*px+.81f*py)):
                V.Lerp(new V(28,37,8),new V(124,143,50),(px-192)/63f);
            pixels[px+py*256]=Pixel(color+new V(grain));
        }
        d.Mesh=new Mesh(){name="GH cherry tray"};
        var verts=new List<Vector3>();var uv=new List<Vector2>();var faces=new List<int>();
        var normals=new List<Vector3>();
        int Add(V p,V n,float u,float v){
            verts.Add(x*p.X+y*p.Y+z*p.Z);
            normals.Add((localX*(n.X*scale[wide])+localY*(n.Y*scale[depth])+localTop*(n.Z*scale[thick])).normalized);
            uv.Add(new Vector2(u,v));return verts.Count-1;
        }
        int Green(V p,V n,float tint)=>Add(p,n,.76f+.22f*tint,.944f);
        void Tri(int a,int b,int c){faces.Add(a);faces.Add(b);faces.Add(c);}
        void Quad(int a,int b,int c,int e){Tri(a,b,c);Tri(a,c,e);}
        const float lift=.001f;
        float top=rim+lift;
        int center=Add(new V(0,0,top),V.UnitZ,.34f,.935f);
        static float Curve(float a)=>CopySign(Pow(Abs(a),.27f),a);
        for(int i=0;i<72;i++){
            float a=Tau*i/72;
            var q=new V(.458f*Curve(Cos(a)),.453f*h*Curve(Sin(a)),top);
            Add(q,V.UnitZ,.34f+q.X*.69f,.935f+q.Y*.135f);
            Tri(center,i+1,1+(i+1)%72);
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
            float axisZ=J()*1.38f+.34f;
            if(i%8==2)axisZ=.91f;
            float radial=Sqrt(1-Min(1,axisZ*axisZ));
            var n=V.Normalize(new V(radial*Cos(tilt),radial*Sin(tilt),Max(-.34f,Min(1,axisZ))));
            var a=V.Normalize(V.Cross(n,V.UnitX));var b=V.Cross(n,a);
            bool stalk=n.Z>-.13f && (i%5!=1||grade);
            if(stalk)foreach(var other in fruit){
                if(other==berry)continue;
                if(V.DistanceSquared(c+n*r*1.18f,other.Center)<other.Radius*other.Radius*1.19f){stalk=false;break;}
            }
            float ellipse=(grade?1.00f:1.03f)+.15f*J();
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
                float ao=Occlusion(i,point,normal);
                float lit=.58f+.34f*Max(0,V.Dot(normal,key))+.075f*normal.Z+.082f*Max(0,V.Dot(normal,bounce));
                float star=stalk?Math.Clamp((fraction-.79f)*5+(.14f*lobe),0,1):0;
                V baseColor=V.Lerp(hue,new V(119,78,21),star*.57f);
                float freckle=(q==0||q==sectors||sine==0)?0:J()*8;
                baseColor+=new V(freckle+5*lobe*sine,freckle*.52f+3*lobe*sine,freckle*.35f);
                float highlight=Pow(Max(0,V.Dot(normal,spec)),63);
                float side=Pow(Max(0,V.Dot(normal,bounce)),92);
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
            var hub=c+n*(r*ellipse*.93f);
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
                    var p=hub+r*(reach*dir+right*(s*s*bend)+n*(.023f+.103f*Sin(s*PI)-.12f*s*s));
                    float wd=r*(.012f+.089f*Sin(PI*Pow(s,.65f)));
                    var normal=V.Normalize(n+dir*reach);
                    Green(p-right*wd,normal,light*.31f);
                    Green(p+n*(wd*.365f),normal,light*.89f);
                    Green(p+right*wd,normal,light*.53f);
                    if(q==0)continue;
                    int j=start+q*3;
                    Quad(j-3,j,j+1,j-2);Quad(j-2,j+1,j+2,j-1);
                }
                for(int q=0;q<15;q++){verts.Add(verts[start+q]);uv.Add(uv[start+q]);normals.Add(-normals[start+q]);}
                for(int q=1;q<=4;q++){
                    int j=start+15+q*3;
                    Quad(j-3,j-2,j+1,j);Quad(j-2,j-1,j+2,j+1);
                }
            }
            var tip=hub+n*(r*(.28f+.18f*J()))+b*r*.122f;
            for(int k=0;k<=8;k++){
                var dir=a*Cos(Tau*k/8)+b*Sin(Tau*k/8);
                int p=Green(hub+dir*r*.075f,dir,.31f*light);
                Green(tip+dir*r*.042f,dir,.69f*light);
                if(k>0)Quad(p-2,p,p+1,p-1);
            }
            // The cut end has its own cap vertices. Side normals point across the stem.
            int cap=Green(tip,n,.58f*light);
            for(int k=0;k<=8;k++){
                var dir=a*Cos(Tau*k/8)+b*Sin(Tau*k/8);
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
        d.Skin.SetVector("_Color",new Vector4(.101f,.101f,.101f,1));
        d.Skin.SetTexture("_EmissionMap",d.Atlas);
        d.Skin.SetVector("_EmissionColor",new Vector4(.376f,.376f,.376f,1));
        d.Skin.EnableKeyword("_EMISSION");
        d.Mesh.vertices=verts.ToArray();d.Mesh.uv=uv.ToArray();d.Mesh.normals=normals.ToArray();
        d.Mesh.SetTriangles((Il2CppStructArray<int>)faces.ToArray(),0,true);
        d.Child.AddComponent<MeshFilter>().sharedMesh=d.Mesh;
        var renderer=d.Child.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=d.Skin;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        d.Child.SetActive(true);
        return true;
    }
}
