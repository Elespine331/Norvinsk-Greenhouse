using UnityEngine;
using UnityEngine.Rendering;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Small hardware is batched by bay, not by screw or material instance.
    // The two meshes share the same shader and the same silhouette at distance.
    private readonly Dictionary<(int Bay,bool Moving),(HardwareBatch Close,HardwareBatch Far)> fittings=new();
    private sealed record BayLod(MeshFilter Filter,Mesh Close,Mesh Far,int Detail,int Simple){
        public bool Near=true;
    }
    private readonly List<BayLod> lods=new();
    private float sampleAt;
    private Material tooling,decals;
    private Material Master(ref Material cached,string tile){
        if(cached!=null)return cached;
        try{
            var color=Albedo(tile+"_d");
            var normal=Albedo(tile+"_n");
            var spec=Albedo(tile+"_m");
            var m=Own(new Material(lit){name="GH "+tile});
            m.mainTexture=color;
            if(m.HasProperty("_Color"))m.SetColor("_Color",Color.white);
            if(m.HasProperty("_BumpMap")){
                m.EnableKeyword("_NORMALMAP");m.SetTexture("_BumpMap",normal);
                m.SetFloat("_BumpScale",1);
            }
            if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",.33f);
            if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",tile=="turned"?.35f:.12f);
            if(m.HasProperty("_Temperature")&&m.HasProperty("_MetallicGlossMap")&&m.HasProperty("_EmissionColor")){
                m.SetColor("_EmissionColor",Color.black);m.EnableKeyword("_EMISSION");
                m.SetTexture("_MetallicGlossMap",spec);m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetFloat("_GlossMapScale",1);
            }
            if(m.HasProperty("_OcclusionMap")){
                m.SetTexture("_OcclusionMap",spec);
                m.SetFloat("_OcclusionStrength",.83f);
            }
            Info($"Tooling {tile} {color.width}x{color.height} maps={m.IsKeywordEnabled("_NORMALMAP")}/{m.IsKeywordEnabled("_METALLICGLOSSMAP")} AO={m.HasProperty("_OcclusionMap")} bunker={m.HasProperty("_Temperature")}");
            return cached=m;
        }catch(Exception ex) when(ex is IOException or InvalidDataException){
            Plugin.Journal.LogWarning("Tooling fallback "+ex.Message);
            return cached=metal;
        }
    }
    private (HardwareBatch Close,HardwareBatch Far) Bay(float x,bool moving,float z=16f){
        int section=moving?5:z<14.25f?6:x<5?0:x<6.56f?1:x<8.02f?2:x<9.64f?3:4;
        if(!fittings.TryGetValue((section,moving),out var pair))
            fittings.Add((section,moving),pair=(new(),new()));
        return pair;
    }
    private void FinishFittings(){
        if(fittings.Count==0)return;
        int near=0,far=0;
        foreach(var (id,b) in fittings){
            var c=b.Far.Mesh(this,"turned "+id.Bay+" distant");
            var a=RenderBudget.Low?c:b.Close.Mesh(this,"turned "+id.Bay+" fine");
            var go=new GameObject("GH fittings "+id.Bay);
            go.transform.SetParent(id.Moving?door:AssemblyRoot,false);
            var mf=go.AddComponent<MeshFilter>();mf.sharedMesh=a;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=Master(ref tooling,"turned");r.shadowCastingMode=ShadowCastingMode.On;
            int t=b.Close.indices.Count/3,f=b.Far.indices.Count/3;
            if(!RenderBudget.Low)lods.Add(new(mf,a,c,t,f));
            near+=t;far+=f;
        }
        Info($"Tooling bays={fittings.Count} LOD0={near} LOD1={far}");
        fittings.Clear();
    }
    private void UpdateFittings(){
        if(lods.Count==0)return;
        float now=Time.unscaledTime;
        if(now<sampleAt)return;
        sampleAt=now+.18f;
        var cam=Camera.main;
        Vector3? at=cam!=null?cam.transform.position:PlayerAt();
        if(!at.HasValue)return;
        // Distance to the surface of each cluster, with hysteresis. A higher
        // object detail setting holds the recessed heads out to greater range.
        float radius=.95f+.275f*Math.Clamp(QualitySettings.lodBias,.5f,4f);
        foreach(var bay in lods){
            var filter=bay.Filter;
            if(filter==null || !filter.gameObject.activeInHierarchy)continue;
            var pt=at.Value-filter.transform.position;
            float d=bay.Close.bounds.SqrDistance(pt);
            float limit=radius+(bay.Near?.28f:0);
            bool close=d<limit*limit;
            if(close!=bay.Near){
                filter.sharedMesh=close?bay.Close:bay.Far;
                bay.Near=close;
            }
        }
    }

    private void Fix(Vector3 seat,Vector3 outward,float radius,int style=0,bool moving=false){
        var pair=Bay(seat.x,moving,seat.z);
        V axis=V.Normalize(Vec(outward)),p=Vec(seat);
        // Vary spanner angle without changing the seating depth of the head.
        float angle=1.61f*p.X+3.16f*p.Z+2.18f*p.Y;
        if(style==0)angle=.38f*MathF.Sin(13*angle);
        if(!RenderBudget.Low)new Die(pair.Close,p,axis,angle,radius,true).Head(style);
        new Die(pair.Far,p,axis,angle,radius,false).Head(style);
    }
    private void Sleeve(Vector3 from,Vector3 to,float radius,int style=0,bool moving=false){
        var pair=Bay(from.x,moving,from.z);
        V p=Vec(from),q=Vec(to)-p;
        float len=q.Length();
        if(len<.00005f || radius<=0)throw new ArgumentOutOfRangeException(nameof(radius));
        if(!RenderBudget.Low)new Die(pair.Close,p,q/len,0,radius,true).Collar(len/radius,style);
        new Die(pair.Far,p,q/len,0,radius,false).Collar(len/radius,style);
    }

    // Unit radius in the local tangent frame. Caps sample four 224px dies;
    // strips use 480x160px of a 512x192px cell. Y is positive up in the bake.
    private readonly struct Die {
        readonly HardwareBatch b;
        readonly V p,z,x,y;
        readonly float scale;
        readonly bool near;
        public Die(HardwareBatch batch,V center,V axis,float phase,float radius,bool high){
            b=batch;p=center;z=axis;scale=radius;near=high;
            V u=V.Normalize(V.Cross(z,MathF.Abs(z.Y)>.96f?V.UnitZ:V.UnitY));
            x=u*MathF.Cos(phase)+V.Cross(z,u)*MathF.Sin(phase);y=V.Cross(z,x);
        }
        private V Rad(float angle)=>x*MathF.Cos(angle)+y*MathF.Sin(angle);
        private void Put(V offset,V normal,V tangent,float hand,float u,float v){
            b.Put(p+scale*offset,normal,tangent,hand,u/1024,v/1024);
        }
        private void Skin(int n,float h0,float r0,float h1,float r1,int strip,bool flats=false,float t0=0,float t1=1){
            float u=16+512*(strip%2),v=272+192*(strip/2);
            float dz=h1-h0,dr=r1-r0,da=MathF.Tau/n;
            int k=b.positions.Count;
            for(int i=0;i<=n;i++){
                V rad=Rad((i%n)*da);
                int count=flats?2:1;
                for(int j=0;j<count;j++){
                    if(flats && (i==0&&j==0 || i==n&&j==1))continue;
                    V cross=flats?Rad((i+j-.5f)*da):rad;
                    V norm=V.Normalize(cross*dz-z*(dr*(flats?MathF.Cos(da*.5f):1f)));
                    V t=V.Cross(z,cross);
                    Put(rad*r0+z*h0,norm,t,1,u+480f*i/n,v+t0*160f);
                    Put(rad*r1+z*h1,norm,t,1,u+480f*i/n,v+t1*160f);
                }
            }
            for(int i=0;i<n;i++,k+=flats?4:2)b.Quad(k,k+2,k+3,k+1);
        }
        private void Cap(int n,float h,float r,int type,bool rear=false,int strip=5){
            V normal=rear?-z:z;
            float hand=rear?1:-1;
            int k=b.positions.Count;
            float u=type<0?256+512*(strip%2):128+type*256;
            float v=type<0?352+192*(strip/2):128;
            float du=type<0?68:112;
            Put(h*z,normal,x,hand,u,v);
            for(int i=0;i<n;i++){
                float a=i*(MathF.Tau/n);
                Put(h*z+r*Rad(a),normal,x,hand,u+du*MathF.Cos(a),v-du*MathF.Sin(a));
                int next=k+1+(i+1)%n;
                if(rear)b.Triangle(k,next,k+1+i);else b.Triangle(k,k+1+i,next);
            }
        }
        // The near bore actually removes the centre of the face. Its inside
        // walls and a recessed floor occlude at grazing angles.
        private void Recess(int type,float h,float r){
            const int n=24;
            int a=b.positions.Count;
            float depth=type==1?.203f:.336f;
            Span<V> rim=stackalloc V[n];
            for(int i=0;i<n;i++){
                float theta=i*(MathF.Tau/n);
                V rad=Rad(theta);
                float dx=MathF.Cos(theta),dy=MathF.Sin(theta);
                float edge=type==2?.416f/MathF.Cos((i%4-2)*MathF.PI/12):
                    MathF.Min(.766f,.106f/MathF.Max(.00001f,MathF.Abs(dy)));
                // Slot ends are rounded in the normal bake. Use a chord for
                // the physical slot walls, preserving the circular outer edge.
                float sx=dx*edge,sy=dy*edge;
                if(type==1 && (i%12==1||i%12==11))sx=MathF.CopySign(.687f,dx);
                var d=x*sx+y*sy; rim[i]=d*r;
                float u=128+256*type;
                Put(z*h+rad*r,z,x,-1,u+112*dx,128-112*dy);
                Put(z*h+d*r,z,x,-1,u+112*sx,128-112*sy);
                Put(z*(h-depth)+d*r,z,x,-1,u+112*sx,128-112*sy);
            }
            int floor=b.positions.Count;
            Put(z*(h-depth),z,x,-1,128+256*type,128);
            for(int i=0;i<n;i++){
                int k=a+i*3,j=a+((i+1)%n)*3;
                b.Quad(k,j,j+1,k+1);b.Triangle(floor,k+2,j+2);
                V l=rim[i],m=rim[(i+1)%n];
                V normal=V.Normalize(V.Cross(z,m-l)),t=V.Cross(normal,z);
                int f=b.positions.Count;
                Put(z*h+l,normal,t,1,535,880);Put(z*h+m,normal,t,1,649,880);
                Put(z*(h-depth)+m,normal,t,1,649,925);Put(z*(h-depth)+l,normal,t,1,535,925);
                b.Quad(f,f+1,f+2,f+3);
            }
        }

        // A continuous turned ridge with a run-in and run-out. Across the
        // seam the height advances by one pitch. Small collars use the
        // matching baked helical die alone.
        private void Thread(int n,float h0,float h1,float r,int turns){
            float pitch=(h1-h0)/turns;
            float depth=MathF.Min(pitch*.295f,.059f*r);
            // A single continuous shell. The crest and root move by one pitch
            // per revolution, and meet the end chamfers at full radius.
            int steps=turns*6;
            for(int j=0;j<=steps;j++){
                float v=(float)j/steps;
                float fade=MathF.Min(1f,Math.Min(j,steps-j)*.5f);
                for(int i=0;i<=n;i++){
                    float u=(float)i/n,theta=(i%n)*(MathF.Tau/n);
                    V rad=Rad(theta),side=V.Cross(z,rad);
                    float phase=MathF.Tau*v*turns-theta;
                    float d=.5f*depth*fade;
                    float size=r-d*(1+MathF.Cos(phase)),slope=d*MathF.Sin(phase);
                    var norm=V.Normalize(rad+side*(slope/size)-z*(slope*MathF.Tau/pitch));
                    var tangent=V.Normalize(side*size-rad*slope);
                    int k=b.positions.Count;
                    Put(size*rad+(h0+(h1-h0)*v)*z,norm,tangent,1,528+480*u,656+160*v);
                    if(j>0&&i>0)b.Quad(k-n-2,k-n-1,k,k-1);
                }
            }
        }
        public void Head(int type){
            bool hex=type==0||type==3;
            int n=hex?6:near?24:10;
            if(!near){
                Skin(n,0,1.13f,.84f,.92f,5,hex);
                Cap(n,.84f,.92f,type==3?3:type);return;
            }
            // Zinc washer, burnished top edge and dark compression line.
            Skin(16,-.027f,1.30f,.104f,1.32f,7);
            Skin(16,.104f,1.32f,.148f,1.257f,5);
            Skin(16,.148f,1.257f,.15f,.78f,5);
            Skin(n,.142f,.91f,.233f,1f,7,hex);
            Skin(n,.233f,1f,.702f,1f,hex?5:7,hex);
            Skin(n,.702f,1f,.84f,hex?.855f:.86f,5,hex);
            if(type==3){
                Skin(6,.84f,.855f,.841f,.34f,5,true);
                if(scale>=.010f)Thread(16,.84f,1.25f,.515f,4);
                else Skin(16,.84f,.515f,1.25f,.515f,0,false,0,.46f);
                Skin(16,1.25f,.515f,1.32f,.448f,5);
                Cap(16,1.32f,.448f,3);
            }else if(type==1||type==2)Recess(type,.84f,.86f);
            else Cap(n,.84f,.855f,0);
        }
        public void Collar(float len,int style){
            int n=near?(scale>=.029f?32:scale>=.013f?24:16):(scale>=.022f?14:8);
            float fillet=MathF.Min(len*.21f,.068f);
            int surface=style is 0 or 1 or 2?5:style;
            if(near){
                if(style==2){
                    Skin(n,0,.9f,len*.28f,.991f,2,false,0,.28f);
                    Skin(n,len*.28f,.991f,len*.66f,1f,2,false,.28f,.66f);
                    Skin(n,len*.66f,1f,len,.907f,2,false,.66f,1);
                }else{
                    Skin(n,0,.94f,fillet,1,surface,false,.04f,.12f);
                    if(style==0&&scale>=.0105f&&len>.287f)
                        Thread(n,fillet,len-fillet,1,Math.Clamp((int)(len*9),3,7));
                    else Skin(n,fillet,1,len-fillet,1,style);
                    Skin(n,len-fillet,1,len,.94f,surface,false,.88f,.96f);
                }
            }else Skin(n,0,.966f,len,.966f,style);
            float r=near?(style==2?.90f:.94f):.966f;
            // Pressed ends use a small band of the base stock, without the grip teeth.
            Cap(n,0,r,-1,true,surface);
            Cap(n,len,near&&style==2?.907f:r,-1,false,surface);
        }
    }
}
