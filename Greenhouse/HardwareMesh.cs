using UnityEngine;
using UnityEngine.Rendering;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

internal sealed partial class Room {
    private readonly record struct Part(Transform Node,Vector3 Center,Vector3 Size,Material Surface,bool Moving,bool Solid,string Name);
    private readonly List<Part> parts=new();
    private readonly Dictionary<(Material Mat,bool Moving),HardwareBatch> batches=new();
    private HardwareBatch Batch(Material mat,bool moving=false){
        if(!batches.TryGetValue((mat,moving),out var b))batches.Add((mat,moving),b=new());
        return b;
    }
    private static V Vec(Vector3 p)=>new(p.x,p.y,p.z);

    // Geometry is built once, in metres, in the local space of the room or its
    // sliding leaf. The collision shapes and the switchable lamps stay separate.
    private sealed class HardwareBatch {
        public readonly List<Vector3> positions=new(), normals=new();
        public readonly List<Vector4> tangents=new();
        public readonly List<Vector2> coords=new();
        public readonly List<int> indices=new();
        public void Put(V p,V n,V t,float hand,float u,float v){
            positions.Add(new(){x=p.X,y=p.Y,z=p.Z});
            normals.Add(new(){x=n.X,y=n.Y,z=n.Z});
            tangents.Add(new(){x=t.X,y=t.Y,z=t.Z,w=hand});
            coords.Add(new(){x=u,y=v});
        }
        public void Triangle(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
        public void Quad(int a,int b,int c,int d){
            Triangle(a,b,c);Triangle(a,c,d);
        }
        // Central faces, 12 bevels and 8 corner facets share exactly the same
        // boundary positions. Keep the projected grain vertical on upright parts.
        public void Bevel(Part part,float density,Room room){
            Q q=Q.Identity;
            if(part.Node is not null){
                var rot=part.Node.localRotation;
                q=new Q(rot.x,rot.y,rot.z,rot.w);
            }
            V center=Vec(part.Center), half=Vec(part.Size)*.5f;
            float limit=MathF.Min(half.X,MathF.Min(half.Y,half.Z));
            float r=MathF.Min(limit*.28f,part.Name switch{
                "tank"=>.023f,"water junction" or "lid"=>.011f,
                "panel" or "future extension inset" or "reflector"=>.006f,
                "drain mat"=>.002f,_=>.0036f});
            V inner=half-new V(r);
            V[] axis={V.Transform(V.UnitX,q),V.Transform(V.UnitY,q),V.Transform(V.UnitZ,q)};
            // Per-piece offsets stop identical shelf slats showing identical chips.
            float du=.37f*center.Z+.29f*center.Y+.53f*center.X;
            float dv=.21f*center.X+.53f*center.Z+.69f*center.Y;
            du-=MathF.Floor(du);dv-=MathF.Floor(dv);
            if(part.Name=="drain mat"){du=.5f;dv=.5f;}
            // A ceiling seen from the room, open to the overhead camera.
            // The independent box collider and all downward faces stay intact.
            bool ceiling=part.Name=="hydro cap";
            void Face(V norm,V a,V b,V c,V? d=null){
                if(ceiling && norm.Y>0)return;
                var n=V.Normalize(norm);
                var chart=d.HasValue && norm.LengthSquared()<1.01f ? room.CaseFace(part,n) : default;
                var output=chart.Valid?room.Batch(chart.Mat,part.Moving):this;
                int k=output.positions.Count;
                var up=MathF.Abs(n.Y)>.96f?V.UnitZ:V.UnitY;
                V t=V.Normalize(V.Cross(n,up)),bit=V.Cross(t,n);
                void Vertex(V p){
                    float x=V.Dot(p,t),y=V.Dot(p,bit);
                    if(chart.Valid){
                        float w=V.Dot(half,V.Abs(t))*2,h=V.Dot(half,V.Abs(bit))*2;
                        output.Put(center+p,n,t,-1,chart.U(.5f+x/w),chart.Vt(.5f+y/h));
                    }else Put(center+p,n,t,-1,du+x*density,dv+y*density);
                }
                Vertex(a);Vertex(b);Vertex(c);if(d.HasValue)Vertex(d.Value);
                bool forward=V.Dot(V.Cross(b-a,c-a),n)>0;
                if(forward)output.Triangle(k,k+1,k+2);else output.Triangle(k,k+2,k+1);
                if(d.HasValue){
                    if(forward)output.Triangle(k,k+2,k+3);else output.Triangle(k,k+3,k+2);
                }
            }
            for(int i=0;i<3;i++){
                int j=(i+1)%3,k=(i+2)%3;
                V t=axis[j]*inner[j],b=axis[k]*inner[k];
                for(int side=-1;side<=1;side+=2){
                    V n=side*axis[i],p=n*half[i];
                    Face(n,p-t-b,p+t-b,p+t+b,p-t+b);
                    for(int sign=-1;sign<=1;sign+=2){
                        V m=sign*axis[j],l=p+sign*t,h=n*inner[i]+m*half[j];
                        Face(n+m,l-b,l+b,h+b,h-b);
                    }
                }
            }
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2){
                V a=x*axis[0],b=y*axis[1],c=z*axis[2],p=inner.X*a+inner.Y*b+inner.Z*c;
                Face(a+b+c,p+r*a,p+r*b,p+r*c);
            }
        }
        public Mesh Mesh(Room room,string name){
            if(positions.Count<3)throw new InvalidDataException("Bad GH batch size "+name);
            var mesh=room.Own(new Mesh{name="GH "+name});
            if(positions.Count>=65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.vertices=RenderBudget.Native(positions);
            mesh.normals=RenderBudget.Native(normals);
            mesh.tangents=RenderBudget.Native(tangents);
            mesh.uv=RenderBudget.Native(coords);
            mesh.SetTriangles(RenderBudget.Native(indices),0,true);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }

    private void Tube(Vector3 from,Vector3 to,float radius,Material mat,int steps=16){
        V start=Vec(from),end=Vec(to),delta=end-start;
        float len=delta.Length();
        if(len<.0001f)return;
        V axis=delta/len;
        var a=V.Normalize(V.Cross(axis,MathF.Abs(axis.Y)>.96f?V.UnitZ:V.UnitY));
        var b=V.Cross(axis,a);
        bool atlas=ReferenceEquals(mat,feed)&&!ReferenceEquals(feed,paint) ||
                   ReferenceEquals(mat,drain)&&!ReferenceEquals(drain,pipe);
        var batch=Batch(mat);
        float u=.17f*start.X+.52f*start.Y+.2f*start.Z;
        float v=atlas?.33337f:u;
        float across=atlas?.65607f:MathF.Tau*radius;
        float along=atlas?(ReferenceEquals(mat,feed)?.545f:.91f):1f;
        V Radial(int i){
            float angle=(i%steps)*MathF.Tau/steps;
            return MathF.Cos(angle)*a+MathF.Sin(angle)*b;
        }
        for(int i=0;i<=steps;i++){
            int k=batch.positions.Count;
            V n=Radial(i);
            float y=v+across*i/steps;
            batch.Put(start+radius*n,n,axis,-1,u,y);
            batch.Put(end+radius*n,n,axis,-1,u+len*along,y);
            if(i>0)batch.Quad(k-2,k,k+1,k-1);
        }
        // The native pipe atlas is a strip, not an end cap.
        var cap=atlas?Batch(metal):batch;
        for(int side=-1;side<=1;side+=2){
            V p=side<0?start:end;
            int k=cap.positions.Count;
            cap.Put(p,axis*side,a,side,u,u);
            for(int i=0;i<steps;i++){
                V offset=radius*Radial(i);
                cap.Put(p+offset,axis*side,a,side,u+V.Dot(offset,a),u+V.Dot(offset,b));
                int j=k+1+(i+1)%steps;
                if(side>0)cap.Triangle(k,k+1+i,j);
                else cap.Triangle(k,j,k+1+i);
            }
        }
    }
    private void Wheel(Vector3 origin,float radius,float grip,Material mat){
        var mesh=Batch(mat);
        const int count=48,sides=12;
        for(int i=0;i<=count;i++){
            float phi=MathF.Tau*(i%count)/count;
            V radial=new(MathF.Cos(phi),MathF.Sin(phi),0),t=new(-radial.Y,radial.X,0);
            for(int j=0;j<=sides;j++){
                int k=mesh.positions.Count;
                float theta=MathF.Tau*(j%sides)/sides;
                V n=MathF.Cos(theta)*radial+MathF.Sin(theta)*V.UnitZ;
                mesh.Put(Vec(origin)+radius*radial+grip*n,n,t,1,(float)i/count,.1f*j/sides);
                if(i>0 && j>0)mesh.Quad(k-sides-2,k-1,k,k-sides-1);
            }
        }
    }
    private void BakeHardware(){
        FinishFittings();
        foreach(var part in parts){
            float density=part.Name switch{
                "drain mat"=>1.27f,"lintel" or "jamb"=>ReferenceEquals(concrete,slab)?.5f:.302f,
                "panel" or "future extension inset"=>.889f,
                _=>ReferenceEquals(part.Surface,metal)?.76f:1f};
            Batch(part.Surface,part.Moving).Bevel(part,density,this);
            if(!part.Solid && part.Node is not null)Obj.Destroy(part.Node.gameObject);
        }
        int triangles=0;
        foreach(var (key,batch) in batches){
            var mesh=batch.Mesh(this,key.Mat.name+(key.Moving?" door":" fixed"));
            var o=new GameObject(mesh.name);
            o.transform.SetParent(key.Moving?door:AssemblyRoot,false);
            o.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=o.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=key.Mat;
            renderer.shadowCastingMode=ShadowCastingMode.On;
            triangles+=batch.indices.Count/3;
        }
        Info($"Hardware {parts.Count} panels in {batches.Count} batches with pipes, {triangles} triangles");
        parts.Clear();batches.Clear();
    }
}
