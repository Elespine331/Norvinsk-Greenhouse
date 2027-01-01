using System;
using System.Collections.Generic;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using N = System.Numerics.Vector3;
using static System.MathF;

namespace GreenhouseLab;

// Portions for the three native hand-to-mouth passes. Only Build creates Unity objects.
// The source is the raw unmirrored GHP. Output is centred in metres, up +Y, front +Z.
internal static class OtherPortion {
    internal static Mesh[] Build(int key, ReadOnlySpan<Vector3> p, ReadOnlySpan<Vector2> uv, ReadOnlySpan<int> faces) {
        int kind = key%10 == 3 ? key-1 : key;
        (int vertices, int triangles) = kind switch {
            12 => (4458,6822), 22 => (14624,26434), 52 => (1452,2214), 62 => (19202,18816),
            72 => (22220,41200), 102 => (12020,16314), 202 => (6255,9531), 222 => (3058,5260),
            _ => (0,0)
        };
        if (vertices==0 || key==103) return null;
        if (p.Length!=vertices || uv.Length!=vertices || faces.Length!=3*triangles)
            throw new InvalidDataException("GH portion archive layout "+key);
        var data = new Archive(p,uv,faces);
        var output = new Mesh[3];
        try {
            for (int n=0; n<output.Length; ++n) {
                var part = new Shape(kind switch {102=>3150,62=>2000,202=>140,_=>770});
                switch (kind) {
                    case 12: Beet(part,n); break;
                    case 22: Leaf(part,n,false); break;
                    case 52: Onion(part,n); break;
                    case 62: data.Dill(part,n); break;
                    case 72: Leaf(part,n,true); break;
                    case 102: data.Cracker(part,n); break;
                    case 202: data.Clove(part,n); break;
                    case 222: data.Strip(part,n); break;
                }
                output[n] = part.Upload(key,n);
            }
            return output;
        } catch {
            foreach (var mesh in output) if (mesh!=null) UnityEngine.Object.Destroy(mesh);
            throw;
        }
    }

    // Stay inside each chart's padded borders, including exposed cut edges.
    private static Vector2 Tile(int tile,float u,float v) =>
        new(((tile&3)+.056f+.888f*Math.Clamp(u,0,1))*.25f, ((tile>>2)+.056f+.888f*Math.Clamp(v,0,1))*.25f);
    private static float Ridge(float x) => Max(0,1-Abs(x));
    private readonly record struct Sample(N Front,N Back,Vector2 FrontUV,Vector2 BackUV);
    private sealed class Shape(int capacity) {
        private readonly List<Vector3> points = new(capacity);
        private readonly List<Vector2> uv = new(capacity);
        private readonly List<int> faces = new(capacity*5);
        private N low = new(float.PositiveInfinity), high = new(float.NegativeInfinity);
        internal int Count => points.Count;
        internal int Add(N p,Vector2 t) {
            low=N.Min(low,p);high=N.Max(high,p);
            points.Add(new Vector3(p.X,p.Y,p.Z));uv.Add(t);
            return Count-1;
        }
        internal void Tri(int a,int b,int c) { faces.Add(a);faces.Add(b);faces.Add(c); }
        private void Quad(int a,int b,int c,int d) { Tri(a,b,c);Tri(a,c,d); }

        // One continuous section with separate UV islands and split normals at the
        // cut edges. The four sides use the same boundary positions as both faces.
        internal void Sheet(int w,int h,Func<int,int,Sample> sample,int skin,int edge,float tint) {
            int stride=w+1;
            var grid=new Sample[stride*(h+1)];
            int first=Count;
            for (int y=0;y<=h;++y)
            for (int x=0;x<=w;++x) {
                int ix=x+y*stride;
                var s=grid[ix]=sample(x,y);
                Add(s.Front,s.FrontUV);Add(s.Back,s.BackUV);
                if (x==0 || y==0) continue;
                int c=first+2*ix,b=c-2*stride;
                Quad(b-2,b,c,c-2);
                Quad(b-1,c-1,c+1,b+1);
            }
            void Side(int offset,int step,int count,int chart,float tone) {
                for (int i=0;i<=count;++i) {
                    var s=grid[offset+step*i];
                    float u=.14f+.72f*i/count;
                    int a=Add(s.Front,Tile(chart,u,tone));
                    Add(s.Back,Tile(chart,u,tone+.11f));
                    if (i!=0) Quad(a-2,a-1,a+1,a);
                }
            }
            Side(0,1,w,edge,tint);
            Side(w,stride,h,edge,tint);
            Side(grid.Length-1,-1,w,edge,tint);
            Side(h*stride,-stride,h,skin,skin==edge?tint:.31f);
        }

        // Several vertices in the archived fillet converge to the same position.
        // Omit the resulting zero-area triangles and unreferenced UV copies.
        private void CleanFillet() {
            static N V(Vector3 p) => new(p.x,p.y,p.z);
            Span<int> used=stackalloc int[Count];
            used.Clear();
            int dst=0;
            for (int j=0;j<faces.Count;j+=3) {
                int i=faces[j],k=faces[j+1],l=faces[j+2];
                var a=V(points[i]);var b=V(points[k]);var c=V(points[l]);
                if (N.Cross(b-a,c-a).LengthSquared()<1e-24f) continue;
                used[i]=used[k]=used[l]=1;
                faces[dst++]=i; faces[dst++]=k; faces[dst++]=l;
            }
            faces.RemoveRange(dst,faces.Count-dst);
            dst=0;
            for (int j=0;j<Count;++j) {
                if (used[j]==0) continue;
                points[dst]=points[j];uv[dst]=uv[j];used[j]=dst++;
            }
            points.RemoveRange(dst,Count-dst);uv.RemoveRange(dst,uv.Count-dst);
            for (int j=0;j<faces.Count;++j) faces[j]=used[faces[j]];
        }
        internal Mesh Upload(int key,int n) {
            var center=(low+high)*.5f;
            if (Count==0 || !float.IsFinite(center.X+center.Y+center.Z) || (high-low).Length()>90)
                throw new InvalidDataException("GH invalid hand portion");
            for(int i=0;i<Count;++i) {
                var p=points[i];
                points[i]=new Vector3((p.x-center.X)*.001f,(p.y-center.Y)*.001f,(p.z-center.Z)*.001f);
            }
            if (key==102) CleanFillet();
            var mesh=new Mesh {name="GH hand portion "+key+"-"+(n+1)};
            try {
                mesh.vertices=RenderBudget.Native(points);
                mesh.uv=RenderBudget.Native(uv);
                var contact=new Il2CppStructArray<Vector2>(Count);
                contact.AsSpan().Fill(new Vector2(1,.5f));
                mesh.uv2=contact;
                mesh.SetTriangles(RenderBudget.Native(faces),0,true);
                mesh.RecalculateNormals(); mesh.RecalculateTangents();
                mesh.UploadMeshData(true);
                return mesh;
            } catch { UnityEngine.Object.Destroy(mesh);throw; }
        }
    }

    // Transverse beet wedge, with dark skin and irregular concentric rings.
    private static void Beet(Shape part,int n) {
        const int cols=17,rows=15;
        part.Sheet(cols,rows,(x,y)=>{
            float u=(float)x/cols, v=(float)y/rows;
            float angle=(2*v-1)*(.924f+.043f*n)+.036f*Sin(4*u+n);
            float outer=24+.8f*Sin(3*angle+n)+.39f*Cos(7*angle+.31f*n);
            float r=outer*(1-u)+(2.4f+.69f*n)*u;
            float half=5.84f-1.34f*u-.62f*Ridge(u*12);
            float z=.93f*Sin(angle*1.39f+.75f*n)+.83f*u;
            float tone=.829f+.069f*Cos((u*3+.042f*Sin(5*angle+n))*Tau)+.009f*Sin(5*v);
            var a=new N(-r*Cos(angle),r*Sin(angle),z);
            return new Sample(a+N.UnitZ*half,a-N.UnitZ*half,
                Tile(7,.15f+.154f*v,tone),Tile(7,.306f-.158f*v,tone-.015f));
        },6,7,.58f);
    }

    // Longitudinal onion segment. The scales taper together at the basal plate
    // and begin to separate near the severed neck. Only one edge has outer skin.
    private static void Onion(Shape part,int n) {
        const int cols=20,rows=15;
        part.Sheet(cols,rows,(x,y)=>{
            float u=(float)x/cols,v=(float)y/rows;
            float bulge=Pow(Sin(PI*(.038f+.917f*v)),.73f)*(1.23f-.46f*v);
            float outer=6.8f+(19+.73f*n)*bulge+.58f*Sin(4*v+n);
            float inner=2.8f+4.4f*bulge;
            float r=outer*(1-u)+inner*u;
            float layer=u*4;
            float seam=Ridge((layer-Round(layer))*4.95f)*(.25f+.75f*Sqrt(v));
            float half=1.52f+bulge*(5.86f-3.1f*u)-1.05f*seam;
            float py=(v-.5f)*(39-.96f*n)+v*(.33f*Sin(4*u+.36f*n)-.86f*u)+.11f*seam*bulge;
            float tone=.947f-.219f*seam+.034f*Cos(7*u+n);
            var a=new N(-r,py,.86f*Sin(3*v+u+n)+1.74f*v*v);
            return new Sample(a+N.UnitZ*half,a-N.UnitZ*half,
                Tile(3,.707f+.198f*v,tone),Tile(3,.91f-.20f*v,tone-.015f));
        },6,3,.73f);
    }

    // A torn section across a vein, folded to a grip. Blade thickness tapers away
    // from the midrib. The crisper cabbage fold and ruffled lettuce use their own UVs.
    private static void Leaf(Shape part,int n,bool lettuce) {
        const int cols=15,rows=15;
        int chart=lettuce?6+n:7+n%2;
        float phase=.54f+2.28f*n;
        part.Sheet(cols,rows,(x,y)=>{
            float u=(float)x/cols,v=(float)y/rows,t=2*u-1;
            float end=Abs(t), high=Sin(PI*v), frill=lettuce?1:.43f;
            float wave=Sin(26*v+4*t+phase)+.58f*Cos(15*v-5*t+phase);
            float fold=t*(1.16f+.19f*high+.14f*Sin(v*6+phase))+.26f*t*t;
            float w=(lettuce?19.5f:19.8f)*(1-.21f*(1-v)+.12f*high);
            float px=w*t*(1-.175f*t*t)+1.08f*Sin(4*v+phase)+.46f*wave*end*end*frill;
            float py=(v-.5f)*(lettuce?42:39)+2.11f*t+.65f*Sin(11*t+phase)*end
                    +Pow(v,3)*(frill*(1.85f*Sin(11*t+phase)+.94f*Cos(20*t))-2.4f*t*t);
            float rib=Exp(-53*t*t)*(1-.73f*v);
            float pz=(lettuce?10:13)*(1-Cos(fold)) + 2.8f*Sin(4*v+phase) + .91f*rib
                    + frill*(1.58f*wave*end*end+1.23f*Sin(16*t+phase)*v*v);
            var a=new N(px,py,pz);
            float thickness=(lettuce?.42f:.74f)+1.08f*rib;
            var dir=N.UnitZ*thickness;
            var tex=Tile(chart,.5f+.425f*t,.12f+.83f*v);
            return new Sample(a+dir*.5f,a-dir*.5f,tex,Tile(chart,.5f+.41f*t,.08f+.74f*v));
        },chart,chart,.33f);
    }

    private readonly ref struct Archive(ReadOnlySpan<Vector3> positions, ReadOnlySpan<Vector2> uv, ReadOnlySpan<int> faces) {
        private readonly ReadOnlySpan<Vector3> p=positions;
        private readonly ReadOnlySpan<Vector2> tex=uv;
        private readonly ReadOnlySpan<int> tri=faces;
        private N Pos(int i) => new(p[i].x,p[i].y,p[i].z);
        private void Section(Shape part,int start,int count,int first,int length,Func<N,int,N> transform,bool peeled=false) {
            int offset=part.Count;
            for(int i=0;i<count;++i) {
                var tile=tex[start+i];
                if (peeled) tile=Tile(7,.089f+1.30f*(tile.x-.76f),.69f+.40f*(tile.y-.26f));
                part.Add(transform(Pos(start+i),i),tile);
            }
            for(int j=first*3;j<(first+length)*3;j+=3) {
                int a=tri[j]-start,b=tri[j+1]-start,c=tri[j+2]-start;
                if ((uint)a>=count || (uint)b>=count || (uint)c>=count)
                    throw new InvalidDataException("GH portion crossed another mesh");
                part.Tri(a+offset,b+offset,c+offset);
            }
        }

        // Three complete crackers are already separate islands in the original dish.
        // Keep both fillets, their silver skin, scores, crumb and individual dill sprigs.
        internal void Cracker(Shape part,int n) {
            var (a,first,count)=n switch { 0=>(2581,4576,3915),1=>(5728,8491,3911),_=>(8875,12402,3912) };
            float angle=n switch {0=>-.19f,1=>.18f,_=>.12f};
            float cs=Cos(angle),sn=Sin(angle);
            Section(part,a,n==2?3145:3147,first,count,
                (v,_)=>new N((v.X*cs-v.Y*sn)*126,(v.Y*cs+v.X*sn)*126,v.Z*104));
        }

        // Keep the garlic's own clove geometry. The flattened face is the contact
        // surface against the core, with the narrow tip turning towards the stem.
        internal void Clove(Shape part,int n) {
            int which=1+2*n;
            int start=2085*n+189+139*which;
            int first=3177*n+306+221*which;
            var bottom=Pos(start);var top=Pos(start+138);
            var up=N.Normalize(top-bottom);var center=(bottom+top)*.5f;
            var front=N.Normalize(N.Cross(Pos(start+55)-center,up));
            var side=N.Cross(up,front);
            float length=N.Distance(top,bottom);
            Section(part,start,139,first,221,(v,_)=>{
                var d=v-center;
                float t=N.Dot(d,up)/length+.5f;
                float z=N.Dot(d,front)*90;
                return new N(N.Dot(d,side)*84+3.6f*t*t, N.Dot(d,up)*99, z*(z<0?.66f:1)+2.2f*t*t);
            },peeled:true);
        }

        // The tied bunch has 18 authored branches. Snip three sprigs
        // below a node, preserving all of their attached stalks and finer divisions.
        internal void Dill(Shape part,int n) {
            for(int a=0;a<3;++a) {
                int id=a==2?3+n:7+n*2+a;
                int start=id*959, first=id*832;
                var root=(Pos(start+56)+Pos(start+59))*.5f;
                var tip=(Pos(start+112)+Pos(start+115))*.5f;
                float height=tip.Y-root.Y, lean=a==2?0:a==0?-1:1;
                N Orient(N v,int _) {
                    var d=v-root;
                    float t=d.Y/height;
                    return new N((d.X-(tip.X-root.X)*t)*145+lean*(1.1f+6.1f*t),
                        t*(a==0?38:34), (d.Z-(tip.Z-root.Z)*t)*138+lean*(.4f+1.45f*t)+(a==2?1.6f:0));
                }
                Section(part,start+56,63,first+96,96,Orient);
                Section(part,start+119+3*84,7*84,first+192+3*64,7*64,Orient);
            }
        }

        // Cut a longitudinal strip along one lobe of an actual pepper, leaving a
        // substantial wall. The cut and inner faces use lighter, intact chart regions.
        internal void Strip(Shape part,int n) {
            int w=n==0?6:n==1?7:5, h=n==2?16:15;
            int baseIndex=n==1?1529:0,tile=n==1?7:6;
            int mid=10+n*10;
            int At(int x,int y) => baseIndex+(y+(n==1?5:4))*41-1+mid+w/2-x;
            var low=Pos(At(w/2,0));var high=Pos(At(w/2,h));
            var up=N.Normalize(high-low);
            var front=N.Normalize(N.Cross(Pos(At(w,7))-Pos(At(0,7)),up));
            var side=N.Cross(up,front);
            var turn=System.Numerics.Quaternion.CreateFromAxisAngle(N.UnitY,n==0?-.34f:n==1?.32f:.21f);
            var data=new Sample[(w+1)*(h+1)];
            for(int y=0;y<=h;++y)
            for(int x=0;x<=w;++x) {
                int index=At(x,y);
                var d=Pos(index)-low;
                float u=(float)x/w,t=(float)y/h;
                var a=new N(N.Dot(d,side)*99,N.Dot(d,up)*93,N.Dot(d,front)*100);
                float wall=4.2f+1.1f*Sin(PI*t)+1.0f*Ridge((u-.18f)*4.5f)*t;
                var b=a-new N(.116f*a.X,0,wall);
                data[x+(w+1)*y]=new Sample(N.Transform(a,turn),N.Transform(b,turn),tex[index],Tile(tile,.24f+.43f*u,.49f+.47f*t));
            }
            part.Sheet(w,h,(x,y)=>data[x+(w+1)*y],tile,tile,.75f);
        }
    }
}
