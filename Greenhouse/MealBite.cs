using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using static System.MathF;

namespace GreenhouseLab;

// A spoonful made of the dish's own atlas charts, or a split potato for
// the native pinch grip. All measurements below are in millimetres.
internal static class MealBite {
    internal static Mesh Create(int item) {
        int k=item<100 && item%10==3 ? item-1 : item;
        var v=new List<Vector3>();
        var uv=new List<Vector2>();
        var f=new List<int>();
        void Piece(int tile,float x,float y,float z,float a,float b,float c,float spin=0,float round=1) {
            const int slices=14,bands=8;
            int start=v.Count;
            float cs=Cos(spin),sn=Sin(spin);
            float Curve(float t)=>CopySign(Pow(Abs(t),round),t);
            for(int j=0;j<=bands;j++) {
                float lat=PI*j/bands;
                float r=(j==0||j==bands)?0:Curve(Sin(lat));
                for(int i=0;i<=slices;i++) {
                    float angle=Tau*(i%slices)/slices;
                    float w=r*(1+.044f*Sin(angle*3+x)*r);
                    float dx=a*w*Curve(Cos(angle)),dy=b*w*Curve(Sin(angle));
                    v.Add(new Vector3(x+dx*cs-dy*sn,y+dx*sn+dy*cs,z-c*Curve(Cos(lat)))*.001f);
                    float u=(float)i/slices,t=(float)j/bands;
                    uv.Add(k==2?new Vector2((2+u*27)/256,(3+t*24)/256):
                        new Vector2((tile%4+.13f+.74f*u)/4,(tile/4+.17f+.66f*t)/4));
                    if(i==0||j==0)continue;
                    int d=start+j*(slices+1)+i,l=d-1,p=d-slices-1,q=p-1;
                    if(j>1){f.Add(q);f.Add(p);f.Add(l);}
                    if(j<bands){f.Add(p);f.Add(d);f.Add(l);}
                }
            }
        }
        void Shreds(int a,int b) {
            for(int i=0;i<8;i++)
                Piece(i%3==0?b:a,(i%3-1)*5,(i-3.5f)*3.2f,6+i%3,8,3,2.8f,.62f*Sin(i),.57f);
        }
        switch(k) {
            case 2:Piece(0,0,0,10,11,12,10);break;
            case 32:
                Piece(6,0,0,-3,17,15,4,.17f,.75f);
                Piece(8,1,0,-1,14,12,3,.16f,.71f);break;
            case 22:case 72:Shreds(6,8);break;
            case 62:Shreds(0,1);break;
            case 101:
                Piece(4,-4,-6,6,9,9,6);
                Piece(7,3,7,8,10,9,4,.44f);
                Piece(8,3,7,11,7,6,2);break;
            case 102:
                Piece(3,0,0,5,12,14,4,.28f,.36f);
                Piece(5,1,0,11,8,12,3,-.25f,.5f);break;
            case 103:Shreds(3,4);Piece(6,-1,-2,12,7,6,4);break;
            case 104:
                Piece(4,7,7,7,5,5,5);
                Piece(4,6,-4,6,5,5,5);
                Piece(3,-4,0,8,7,12,7,.25f,.43f);break;
            case 105:Shreds(6,8);Piece(5,0,-4,10,9,9,4);break;
            case 106:
                Piece(4,-4,-5,6,8,8,6,.2f,.57f);
                Piece(6,4,5,7,7,9,6,-.36f,.5f);break;
            case 107:
                Piece(4,0,0,4,13,16,3);
                Piece(9,-4,3,8,7,8,5,.64f,.52f);
                Piece(11,4,-5,8,4,10,4,-.41f,.54f);
                Piece(14,2,1,10,6,7,2);break;
            default:
                Piece(6,-3,-6,5,11,9,5,-.19f);
                Piece(7,3,6,8,10,10,5,.22f);break;
        }
        var mesh=new Mesh{name="GH mouthful "+k};
        try{
            mesh.vertices=RenderBudget.Native(v);
            mesh.uv=RenderBudget.Native(uv);
            var contacts=new Il2CppStructArray<Vector2>(v.Count);
            contacts.AsSpan().Fill(new(.99f,.5f));
            mesh.uv2=contacts;
            mesh.SetTriangles(RenderBudget.Native(f),0,true);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            return mesh;
        }catch{UnityEngine.Object.Destroy(mesh);throw;}
    }
}
