using UnityEngine;
using Obj=UnityEngine.Object;
using static System.MathF;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace GreenhouseLab;

// A single unbound carrot/cucumber from the corresponding market bundle.
// The 48982 direct eating rig holds the thick end and bites along +Z.
// Retain the authored surface, transverse ridges, UVs and the curved spine.
// Four baked states use the original rings, with a shallow scalloped cut.
internal static class RootPortion {
    internal static bool Applies(int key)=>key is 42 or 43 or 82 or 83;
    internal static Mesh[] Build(int key,ReadOnlySpan<Vector3> source,ReadOnlySpan<Vector2> uv,ReadOnlySpan<int> triangles){
        bool carrot=key<80,grade=key%10==3;
        int stride=carrot?27:33,count=carrot?701:923;
        if(count>source.Length || uv[stride-2].x<=uv[stride-1].x)
            throw new InvalidDataException("Root chart "+key);
        var pos=new Vector3[count];
        float wide=(carrot?.271f:.193f)*(grade?1.026f:1);
        for(int k=0;k<count;k++){
            var p=source[k];
            float u=(p.y-source[0].y)/(carrot?.729f:.845f);
            // Trim the thin tail; keep the broad shoulder between the fingers.
            float z=.106f-(carrot?.193f:.204f)*u;
            float spine=carrot?-.123f-.026f*u-.076f*u*u:-.187f+.041f*u-.086f*u*u;
            float x=-.003f+(p.x-spine)*wide+(carrot?.005f:.003f)*Cos(PI*u);
            pos[k]=new(x,-.0008f+(p.z-source[0].z)*wide,z);
        }
        Mesh[] mesh=new Mesh[4];
        try{
            for(int bite=0;bite<4;bite++){
                int ring=bite==0?0:bite*2+1;
                int start=bite==0?0:ring*stride-1;
                var v=new List<Vector3>(count+60);
                var tex=new List<Vector2>(count+60);
                var faces=new List<int>(6*count);
                for(int i=start;i<count;i++){
                    var p=pos[i];
                    if(bite>0 && i<start+stride){
                        float a=(i-start)*Tau/(stride-1);
                        p.z+=.0024f*Cos(a+.83f*bite)+.0017f*Cos(3*a+.42f*bite)+.00058f*Sin(8*a);
                    }
                    v.Add(p);tex.Add(uv[i]);
                }
                for(int j=0;j<triangles.Length;j+=3){
                    int a=triangles[j],b=triangles[j+1],c=triangles[j+2];
                    if(a>=count || a<start || b<start || c<start)continue;
                    if(b>=count || c>=count)throw new InvalidDataException("Root island");
                    faces.Add(a-start);faces.Add(b-start);faces.Add(c-start);
                }
                if(bite>0){
                    // Split normals at the torn peel. The pith is slightly recessed.
                    Vector3 mid=Vector3.zero;
                    for(int j=0;j<stride-1;j++)mid+=v[j];
                    mid/=stride-1;
                    int first=v.Count;
                    for(int r=0;r<2;r++)for(int j=0;j<stride;j++){
                        float a=j*Tau/(stride-1),f=r==0?1f:.63f;
                        var point=mid+(v[j]-mid)*f;
                        if(r>0)point.z-=.0012f-.00035f*Sin(a*6);
                        v.Add(point);
                        tex.Add(new Vector2(.625f,.625f)+new Vector2(Cos(a),Sin(a))*(.025f*f));
                        if(r==0||j==0)continue;
                        int b=first+j;
                        faces.Add(b-1);faces.Add(b);faces.Add(b+stride);
                        faces.Add(b-1);faces.Add(b+stride);faces.Add(b+stride-1);
                    }
                    int c=v.Count;
                    v.Add(mid-Vector3.forward*.0021f);tex.Add(new(.625f,.625f));
                    for(int j=1;j<stride;j++){
                        faces.Add(c);faces.Add(first+stride+j-1);faces.Add(first+stride+j);
                    }
                }
                var m=mesh[bite]=new Mesh{name=$"GH hand {key} {bite}"};
                m.vertices=RenderBudget.Native(v);m.uv=RenderBudget.Native(tex);
                var contact=new Il2CppStructArray<Vector2>(v.Count);
                contact.AsSpan().Fill(new(1,.5f));m.uv2=contact;
                m.SetTriangles(RenderBudget.Native(faces),0,true);
                m.RecalculateNormals();m.RecalculateTangents();m.UploadMeshData(true);
            }
            return mesh;
        }catch{foreach(var m in mesh)if(m!=null)Obj.Destroy(m);throw;}
    }

    // Tiny inset in the unused chart 10 on the held copy only. No extra
    // renderer, separate texture or readable copy survives the first upload.
    internal static void Interior(Texture2D image,int key){
        if(image.width!=1024 || image.height!=1024)throw new InvalidDataException("Root surface");
        const int width=64;
        var pixels=new Il2CppStructArray<Color>(width*width);
        var colors=pixels.AsSpan();
        for(int j=0;j<width;j++)for(int i=0;i<width;i++){
            float x=(i-31.5f)/25.6f,y=(j-31.5f)/25.6f,r=Sqrt(x*x+y*y);
            float a=Atan2(y,x);
            float grain=.018f*Sin(2*i+j*7.3f)+.013f*Cos(j*2-.65f*i);
            bool core=r<.43f+.08f*Cos(3*a);
            bool pip=r>.18f && r<.50f && Cos(3*a)>.33f && Cos(38*r+2*a)>.36f;
            float f=grain+.018f*Cos(44*r+a);
            colors[j*width+i]=key<80
                ?new Color(.93f+f,(core?.64f:.52f)+f,.19f+f)
                :new Color((pip?.90f:core?.64f:.79f)+f,.86f+f,(core?.52f:.63f)+f);
        }
        image.SetPixels(608,608,width,width,pixels,0);
        image.Apply(true,true);
    }
}
