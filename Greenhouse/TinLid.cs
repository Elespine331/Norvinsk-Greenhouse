using UnityEngine;
using static System.MathF;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace GreenhouseLab;

// Fold-back mess-tin lid. Model space runs from the hinge along +Y. A closed
// salad_cover_root rotates 180 degrees about X. Each rim follows the measured
// footprint of its own tin and reuses the material chart of the rolled edge.
internal static class TinLid {
    private const int Sides=64;
    internal static Mesh Build(int key, Bounds rim,Bounds fill){
        bool soup=key==107,oval=key is 103 or 104 or 109 or 111;
        float rx=soup?.078f:rim.extents.x;
        float ry=rim.extents.y;
        float power=oval?.93f:soup?.63f:.41f;
        float crown=ClampHeight(fill.max.z-rim.max.z+.003f);
        var vs=new List<Vector3>(1344);var uv=new List<Vector2>(1344);
        var tris=new List<int>(8064);
        int chart=soup?7:1;
        var origin=new Vector2(((chart%4)+.5f)*.25f,((chart/4)+.5f)*.25f);
        float Curve(float v)=>CopySign(Pow(Abs(v),power),v);
        void Ring(float sx,float sy,float z){
            int first=vs.Count;
            for(int i=0;i<Sides;i++){
                float a=i*Tau/Sides,c=Cos(a),s=Sin(a);
                if(i%16==0){if((i&16)!=0)c=0;else s=0;}
                float u=Curve(c),v=Curve(s);
                vs.Add(new Vector3(sx*u,ry+sy*v,z));
                uv.Add(origin+new Vector2(.103f*sx/rx*u,.102f*sy/ry*v));
                if(first==0)continue;
                int j=first+i,k=first+(i+1)%Sides;
                tris.Add(j-Sides);tris.Add(k-Sides);tris.Add(k);
                tris.Add(j-Sides);tris.Add(k);tris.Add(j);
            }
        }
        // Stamped centre, perimeter stiffening rib, domed shoulder, rolled hem,
        // thin return and interior. No separate material or duplicate draw.
        void Shell(){
            Ring(rx*.50f,ry*.49f,-crown+.0016f);
            Ring(rx*.68f,ry*.66f,-crown+.0016f);
            Ring(rx*.71f,ry*.69f,-crown+.0011f);
            Ring(rx*.74f,ry*.72f,-crown);
            Ring(rx-.008f,ry-.008f,-crown);
            Ring(rx-.005f,ry-.005f,-crown+.0017f);
            Ring(rx-.003f,ry-.003f,-.004f);
        }
        Shell();
        Ring(rx-.0017f,ry-.0017f,-.0023f);
        Ring(rx+.00025f,ry+.00025f,-.0019f);
        Ring(rx+.0011f,ry+.0011f,-.0008f);
        Ring(rx+.0009f,ry+.0009f,.00045f);
        Ring(rx,ry,.00075f);
        Ring(rx-.001f,ry-.001f,-.0006f);
        Ring(rx-.0027f,ry-.0027f,-.0014f);
        // Mirror the profile with a small wall thickness. Reverse the sweep
        // to point the inner faces into the tray.
        for(int n=6;n>=0;n--){
            var pos=vs[n*Sides];float h=vs[n*Sides+16].y-ry;
            Ring(pos.x-.00065f,h-.00065f,pos.z+.00078f);
        }
        int last=vs.Count-Sides;
        for(int i=1;i<Sides-1;i++){
            tris.Add(0);tris.Add(i+1);tris.Add(i);
            tris.Add(last);tris.Add(last+i);tris.Add(last+i+1);
        }
        var m=new Mesh{name="GH pressed lid "+key};
        try{
            m.vertices=RenderBudget.Native(vs);m.uv=RenderBudget.Native(uv);
            var contact=new Il2CppStructArray<Vector2>(vs.Count);
            contact.AsSpan().Fill(new Vector2(.94f,.5f));m.uv2=contact;
            m.SetTriangles(RenderBudget.Native(tris),0,true);
            m.RecalculateNormals();m.RecalculateTangents();m.UploadMeshData(true);
            return m;
        }catch{UnityEngine.Object.Destroy(m);throw;}
    }
    private static float ClampHeight(float metres)=>Math.Clamp(metres,.011f,.025f);
}
