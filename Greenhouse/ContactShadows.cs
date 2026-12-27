using UnityEngine;
using UnityEngine.Rendering;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Footprints sit on the receiver. Both sets borrow Weathering's lit black
    // wash and contact materials, including their soft mask and mip chain.
    // Width and depth refer to the blocker. Feather is the falloff outside it.
    private sealed class Footprints {
        public readonly HardwareBatch shade=new(), contact=new();
        public void Wall(float x,float y,float width,float height,float feather,bool close=false){
            Rect(close?contact:shade,new(x,y,16.3535f),V.UnitX,V.UnitY,-V.UnitZ,width,height,feather);
        }
        public void Flat(float x,float y,float z,float width,float depth,float feather,float turn=0,bool close=false){
            float a=turn*(MathF.PI/180),s=MathF.Sin(a),c=MathF.Cos(a);
            Rect(close?contact:shade,new(x,y,z),new(c,0,-s),new(s,0,c),V.UnitY,width,depth,feather);
        }
        private static void Rect(HardwareBatch mesh,V center,V right,V up,V n,float w,float h,float feather){
            // The fully shaded inner zone may stretch. Keep the penumbra
            // at the same physical scale across long thin rails and plates.
            int first=mesh.positions.Count;
            float rx=.5f*w,ry=.5f*h;
            Span<float> ux=stackalloc float[]{0,.33f,.67f,1};
            float Axis(int i,float radius){
                float d=i==0||i==3?radius+feather:MathF.Max(.14f*radius,radius-.62f*feather);
                return i<2?-d:d;
            }
            for(int j=0;j<4;j++)for(int i=0;i<4;i++){
                mesh.Put(center+Axis(i,rx)*right+Axis(j,ry)*up,n,right,-1,ux[i],ux[j]);
                int v=first+j*4+i;
                if(i>0&&j>0)mesh.Quad(v-5,v-1,v,v-4);
            }
        }
        public void Round(float x,float y,float z,float radius,float feather){
            // Map a circular footprint into SoftMask's fourth-power contour.
            // Exposed corners must follow the circular foot, even for tiny vials.
            var mesh=contact;
            V origin=new(x,y,z);
            int center=mesh.positions.Count;
            const int steps=16;
            void Add(V p,float u,float v)=>mesh.Put(p,V.UnitY,V.UnitX,-1,u,v);
            Add(origin,.5f,.5f);
            for(int i=0;i<steps;i++){
                float a=i*MathF.Tau/steps,c=MathF.Cos(a),s=MathF.Sin(a);
                float m=.5f/MathF.Sqrt(MathF.Sqrt(c*c*c*c+s*s*s*s));
                V dir=new(c,0,s);
                Add(origin+dir*(radius*.7f),.5f+.34f*c*m,.5f+.34f*s*m);
                Add(origin+dir*(radius+feather),.5f+c*m,.5f+s*m);
            }
            for(int i=0;i<steps;i++){
                int a=center+1+2*i,b=center+1+2*((i+1)%steps);
                mesh.Triangle(center,b,a);
                mesh.Quad(a,b,b+1,a+1);
            }
        }
    }
    private void AttachFootprints(string key,Footprints shadows){
        int groups=0;
        void Add(string name,HardwareBatch mesh){
            if(mesh.indices.Count==0)return;
            Material shared=null;
            foreach(var mark in marks){
                if(mark==null)continue;
                var m=mark.sharedMaterial;
                if(m!=null&&m.name==name){shared=m;break;}
            }
            if(shared==null)return;
            var go=new GameObject(name+" / "+key);
            go.transform.SetParent(AssemblyRoot,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh.Mesh(this,go.name);
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=shared;
            r.shadowCastingMode=ShadowCastingMode.Off;
            marks.Add(r);
            groups++;
        }
        Add("GH wash",shadows.shade);
        Add("GH contact",shadows.contact);
        Info($"Footprints {key} groups={groups} triangles={(shadows.shade.indices.Count+shadows.contact.indices.Count)/3}");
    }
    private void SkidContacts(){
        if(marks.Count==0)return;
        var s=new Footprints();
        // The mounting channels almost touch the concrete. Shells stand
        // farther out. Leave the existing extractor and main valve shadows.
        foreach(float x in new[]{2.308f,2.771f})s.Wall(x,.963f,.057f,1.302f,.038f,true);
        foreach(float x in new[]{3.312f,3.84f})s.Wall(x,1.159f,.057f,.89f,.038f,true);
        s.Wall(2.40f,1.31f,.393f,.406f,.114f);
        s.Wall(2.51f,1.291f,.586f,.061f,.046f);
        s.Wall(2.605f,.979f,.074f,.074f,.027f,true);
        s.Wall(2.586f,.453f,.836f,.045f,.112f);
        s.Wall(2.531f,.647f,.684f,.251f,.171f);
        s.Wall(2.765f,1.006f,.061f,.485f,.118f);
        s.Wall(3.456f,.65f,1.045f,.062f,.110f);
        s.Wall(4.188f,.622f,.41f,.067f,.105f);
        s.Wall(3.490f,1.38f,1.187f,.06f,.109f);
        s.Wall(3.576f,1.38f,.912f,.15f,.055f,true);
        foreach(float x in new[]{3.312f,3.576f,3.84f})
            s.Wall(x,1.075f,.183f,.565f,.124f);
        AttachFootprints("skid",s);
    }
    private void BenchContacts(){
        if(marks.Count==0)return;
        var s=new Footprints();
        foreach(float x in new[]{10.295f,11.875f}){
            s.Flat(x,.003f,15.909f,.50f,.565f,.150f);
            foreach(float u in new[]{x-.164f,x+.164f})foreach(float z in new[]{15.778f,16.149f})
                s.Round(u,.003f,z,.038f,.047f);
            s.Wall(x,.475f,.50f,.717f,.108f);
        }
        s.Wall(11.085f,1.412f,2.113f,1.008f,.139f);
        s.Wall(11.085f,2.15f,2.09f,.468f,.157f);

        // Deck at 913 mm, tray floor at 921 mm. The 0.5 mm offset stays
        // beneath the native microscope and test rack base clearances.
        const float deck=.9135f,tray=.9215f;
        if(nativeBenchScope){
            s.Flat(11.60741f,deck,15.91019f,.217f,.281f,.043f,24);
            s.Round(11.47687f,deck,15.84027f,.008f,.010f);
            s.Round(11.64280f,deck,15.76639f,.008f,.010f);
            s.Round(11.57203f,deck,16.05400f,.008f,.010f);
            s.Round(11.73796f,deck,15.98012f,.008f,.010f);
        }else s.Flat(11.61f,deck,15.941f,.346f,.358f,.035f,close:true);
        s.Flat(10.506f,deck,nativeBenchRack?15.928f:15.987f,.588f,nativeBenchRack?.416f:.322f,.029f,close:true);
        if(nativeBenchRack){
            s.Flat(10.577f,tray,15.832f,.214f,.171f,.013f);
            foreach(float x in new[]{10.475f,10.679f})
                s.Flat(x,tray,15.832f,.009f,.143f,.008f,close:true);
            foreach(var (x,z) in new[]{(10.50339f,15.77730f),(10.50339f,15.81382f),(10.50339f,15.88675f),
                (10.52179f,15.79556f),(10.52179f,15.83207f),(10.54018f,15.77730f),(10.54018f,15.81382f),
                (10.55856f,15.90487f),(10.57694f,15.85032f),(10.65056f,15.77730f)})
                s.Round(x,tray,z,.00825f,.0036f);
        }
        if(nativeBenchBottles){
            // Different round bottoms, two square containers and a vial on
            // its side. Footprint centres use the seated 48982 arrangement.
            foreach(var (x,z,r) in new[]{
                (10.26268f,16.06327f,.0223f),(10.32420f,16.05815f,.0310f),(10.39464f,16.05748f,.0310f),
                (10.45600f,15.99310f,.0126f),(10.46030f,16.05980f,.0309f),(10.46969f,15.96288f,.0119f),
                (10.51639f,15.98849f,.0316f),(10.52241f,16.05423f,.0223f),(10.57054f,16.03417f,.0173f),
                (10.58670f,15.98546f,.0223f),(10.60667f,16.05517f,.0174f),(10.62618f,16.01413f,.0173f),
                (10.65009f,16.04631f,.0174f),(10.66220f,16.00483f,.0173f),(10.67140f,15.96013f,.0127f)})
                s.Round(x,tray,z,r,MathF.Min(.011f,.41f*r));
            s.Flat(10.31336f,tray,15.99930f,.1229f,.0267f,.010f,10.307f,true);
            s.Flat(10.71608f,tray,16.03169f,.0809f,.0431f,.008f,5.113f,true);
            s.Flat(10.73292f,tray,15.98510f,.0809f,.0431f,.008f,5.209f,true);
        }else{
            foreach(var (x,z,r) in new[]{(10.309f,16.053f,.0605f),(10.474f,16.053f,.0691f),
                (10.635f,16.053f,.0538f),(10.38f,15.921f,.0394f),(10.51f,15.919f,.0408f),(10.629f,15.923f,.0346f)})
                s.Round(x,tray,z,r,.012f);
        }
        AttachFootprints("bench",s);
    }
}
