using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
using V = System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // One mesh per finish. Positions are metres relative to the centre of the tray at floor level.
    private sealed class BedBatch {
        private readonly List<Vector3> positions=new(), normals=new();
        private readonly List<Vector4> tangents=new();
        private readonly List<Vector2> uv=new();
        private readonly List<int> indices=new();

        private void Vertex(V p,V n,V t,float sign,float u,float v){
            positions.Add(new(){x=p.X,y=p.Y,z=p.Z});
            normals.Add(new(){x=n.X,y=n.Y,z=n.Z});
            tangents.Add(new(){x=t.X,y=t.Y,z=t.Z,w=sign});
            uv.Add(new(){x=u,y=v});
        }
        private void Triangle(int a,int b,int c){
            indices.Add(a);indices.Add(b);indices.Add(c);
        }
        // Hard edges for folded plate, fittings and clods. Project in face space at metre scale.
        private void Face(V a,V b,V c,V? d=null){
            int i=positions.Count;
            var n=V.Normalize(V.Cross(b-a,c-a));
            var axis=MathF.Abs(n.Y)>.95f?V.UnitZ:V.UnitY;
            var t=V.Normalize(V.Cross(n,axis));
            var bitangent=V.Cross(n,t);
            void Corner(V p)=>Vertex(p,n,t,1,.5f+V.Dot(p,t),.5f+V.Dot(p,bitangent));
            Corner(a);Corner(b);Corner(c);Triangle(i,i+1,i+2);
            if(d.HasValue){Corner(d.Value);Triangle(i,i+2,i+3);}
        }
        internal void Attach(Room room,float x,string name,Material material){
            var mesh=room.Own(new Mesh{name="GH "+name});
            mesh.vertices=RenderBudget.Native(positions);
            mesh.uv=RenderBudget.Native(uv);
            mesh.normals=RenderBudget.Native(normals);
            mesh.tangents=RenderBudget.Native(tangents);
            mesh.SetTriangles(RenderBudget.Native(indices),0,true);
            mesh.UploadMeshData(true);
            var go=new GameObject(mesh.name);
            go.transform.SetParent(room.root.transform,false);
            go.transform.localPosition=new(x,0,15.6f);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        }

        internal void Fill(int seed,BedBatch damp,BedBatch scale){
            const int nx=128,nz=66,row=nx+1;
            const float dx=1.344f/nx,dz=.694f/nz;
            var rng=new System.Random(seed);
            float Noise()=>rng.NextSingle()*2-1;
            var p=new V[row*(nz+1)];
            float phase=Noise()*MathF.PI;
            float u0=seed==582?.11f:.64f,v0=seed==582?.09f:.47f;
            // The grid follows both wet edges. Spread at an emitter varies with each side of
            // the line. Remap the adjacent dry rows too, keeping the surface continuous.
            float BedZ(float x,int j,out float saturation){
                int centre=j<33?16:50;
                float hose=j<33?-.182f:.175f;
                int sign=j<centre?-1:1;
                float t=phase+centre*.63f+sign*1.6f;
                float shifted=x+.464f+.011f*MathF.Sin(x*15+t);
                float offset=shifted-.312f*Math.Clamp(MathF.Round(shifted/.312f),0,3);
                float pool=MathF.Max(0,1-offset*offset/.0046f);
                saturation=pool*pool;
                float wet=.038f+.006f*MathF.Sin(x*35+t)+.004f*MathF.Sin(x*101-t)
                    +.002f*MathF.Sin(x*193+t)+(.034f+.009f*MathF.Sin(x*17-t))*saturation;
                int span=Math.Abs(j-centre);
                if(span<=4)return hose+sign*wet*(span*.25f);
                int boundary=j<16?0:j>50?66:33;
                float edge=hose+sign*wet;
                float end=boundary*dz-.347f;
                return edge+(end-edge)*(span-4)/(Math.Abs(boundary-centre)-4);
            }
            static bool Wet(int j)=>j>=12 && j<20 || j>=46 && j<54;
            // Leave the 16 mm drip hoses seated in moist furrows at y=.976.
            static float Distance(float z)=>MathF.Min(MathF.Abs(z+.182f),MathF.Abs(z-.175f));
            for(int j=0;j<=nz;j++){
                for(int i=0;i<=nx;i++){
                    float x=i*dx-.672f;
                    float z=BedZ(x,j,out float saturation);
                    float distance=Distance(z);
                    float blend=Math.Clamp((distance-.012f)/.042f,0,1);
                    float wobble=.012f*MathF.Sin(19*x+phase+12*z)+.005f*MathF.Cos(45*x-22*z);
                    float ridge=MathF.Sin(MathF.PI*(distance+wobble)/.18f);
                    float ripple=.0026f*MathF.Sin(31*x+28*z+phase)+.0015f*MathF.Sin(90*z-50*x);
                    // Slight depressions catch the water directly around each dripper.
                    float settle=.0045f*saturation*MathF.Max(0,1-distance/.093f);
                    float h=.970f+blend*(.003f+.0155f*ridge+ripple-settle)+(.0007f+.0019f*blend)*Noise();
                    p[j*row+i]=new(x,MathF.Max(.965f,h),z);
                }
            }
            for(int j=0;j<=nz;j++)for(int i=0;i<=nx;i++){
                int k=j*row+i;
                var tx=p[k+(i<nx?1:0)]-p[k-(i>0?1:0)];
                var tz=p[k+(j<nz?row:0)]-p[k-(j>0?row:0)];
                var n=V.Normalize(V.Cross(tz,tx));
                Vertex(p[k],n,V.Normalize(V.Cross(n,V.UnitZ)),-1,
                       u0+2.7f*i/nx,v0+1.44f*(p[k].Z+.347f)/.694f);
            }
            // Re-use the boundary positions, tangent frame and UVs so the damp soil sits
            // in the same surface, without a coplanar overlay or a step at the waterline.
            var remap=new int[p.Length];
            int WetCorner(int k){
                if(remap[k]==0){
                    damp.positions.Add(positions[k]);damp.normals.Add(normals[k]);
                    damp.tangents.Add(tangents[k]);damp.uv.Add(uv[k]);
                    remap[k]=damp.positions.Count;
                }
                return remap[k]-1;
            }
            for(int j=0;j<nz;j++)for(int i=0;i<nx;i++){
                int k=j*row+i;
                // Warped rows follow the damp edge continuously, avoiding pixel-shaped corners.
                if(!Wet(j)){
                    Triangle(k,k+row,k+1);
                    Triangle(k+1,k+row,k+row+1);
                    continue;
                }
                int a=WetCorner(k),b=WetCorner(k+row),c=WetCorner(k+1),d=WetCorner(k+row+1);
                damp.Triangle(a,b,c);damp.Triangle(c,b,d);
            }
            // An irregular shoulder and rounded crown meet the soil below its surface.
            for(int i=0;i<295;i++){
                int line=rng.Next(2,nz-1);
                V at=p[line*row+rng.Next(2,nx-1)];
                if(Distance(at.Z)<.024f)continue;
                var surface=Wet(line)?damp:this;
                float size=rng.NextSingle();
                float r=.0035f+.008f*size*size;
                float angle=MathF.PI*Noise(),height=.39f+.10f*Noise();
                float stretch=1+.29f*Noise();
                int start=surface.positions.Count;
                void Grain(V delta,V normal){
                    V n=V.Normalize(normal);
                    surface.Vertex(at+r*delta,n,V.Normalize(V.Cross(n,V.UnitZ)),-1,
                                   u0+2*(at.X+r*delta.X),v0+2*(at.Z+r*delta.Z));
                }
                Grain(height*V.UnitY,V.UnitY);
                for(int k=0;k<6;k++){
                    float theta=angle+MathF.Tau*k/6+.11f*Noise();
                    var radial=new V(MathF.Cos(theta)*stretch,0,MathF.Sin(theta)/stretch);
                    radial*=1+.13f*Noise();
                    Grain(.68f*radial+height*(.63f+.13f*Noise())*V.UnitY,.55f*radial+V.UnitY);
                    Grain(radial-.81f*V.UnitY,radial+.17f*V.UnitY);
                    int a=start+1+k*2,b=start+1+(k+1)%6*2;
                    surface.Triangle(start,b,a);
                    surface.Triangle(a,b,b+1);
                    surface.Triangle(a,b+1,a+1);
                }
            }
            // Pale mineral crust gathers around a few emitters rather than across all the soil.
            var crust=new HashSet<int>();
            for(int i=0;i<48;i++){
                float x=-.464f+.312f*rng.Next(4)+.023f*Noise();
                float z=(rng.Next(2)==0?-.182f:.175f)+(rng.Next(2)==0?-1:1)*(.023f+.007f*Noise());
                int col=(int)MathF.Round((x+.672f)/dx),line=(int)MathF.Round((z+.347f)/dz);
                var at=p[line*row+col];
                if(Distance(at.Z)>.015f && crust.Add(line*row+col))
                    scale.Stud(at-.003f*V.UnitY,V.UnitY,.0027f+.0012f*Noise(),.0045f+.0009f*Noise(),5,.57f);
            }
        }

        // Short extrusion with buried rear cap. Axis is a unit vector facing away from its support.
        internal void Stud(V start,V axis,float radius,float depth,int sides,float endScale=1){
            var u=MathF.Abs(axis.X)<.5f?V.UnitX:V.UnitY;
            var v=V.Cross(axis,u);
            var end=start+axis*depth;
            V Radial(int k){
                float angle=MathF.Tau*k/sides;
                return radius*(MathF.Cos(angle)*u+MathF.Sin(angle)*v);
            }
            V a=Radial(0);
            for(int k=1;k<=sides;k++){
                V b=Radial(k);
                Face(start+a,start+b,end+b*endScale,end+a*endScale);
                Face(end,end+a*endScale,end+b*endScale);
                a=b;
            }
        }
        internal void Gusset(int side){
            // 9 mm steel, lapped onto the leg below the bench, with a clipped tip.
            V a=new(.706f*side,.696f,-.369f), b=new(.522f*side,.696f,-.369f);
            V c=new(.522f*side,.674f,-.369f), d=new(.662f*side,.566f,-.369f);
            V e=new(.706f*side,.566f,-.369f);
            V depth=.009f*V.UnitZ;
            Plate(side>0?[a,b,c,d,e]:[a,e,d,c,b],depth);
        }
        internal void Patch(float x){
            const float z=-.391f;
            Plate([new(x+.082f,.913f,z),new(x-.076f,.913f,z),new(x-.076f,.833f,z),
                   new(x-.060f,.817f,z),new(x+.082f,.817f,z)],.006f*V.UnitZ);
        }
        private void Plate(V[] contour,V depth){
            for(int i=0;i<contour.Length;i++){
                V p=contour[i],q=contour[(i+1)%contour.Length];
                Face(p,q,q+depth,p+depth);
                if(i>0 && i<contour.Length-1){
                    Face(contour[0],q,p);
                    Face(contour[0]+depth,p+depth,q+depth);
                }
            }
        }
    }

    private Material wetMedium;
    private void BedDetail(float x){
        var earth=new BedBatch();
        var steel=new BedBatch();
        var rubber=new BedBatch();
        var zinc=new BedBatch();
        var oxide=new BedBatch();
        var damp=new BedBatch();
        var scale=new BedBatch();
        if(wetMedium==null){
            wetMedium=Own(new Material(soil){name="GH damp growing medium"});
            if(soil.HasProperty("_Color")){
                var c=soil.GetColor("_Color");
                wetMedium.SetColor("_Color",new Color(.70f*c.r,.72f*c.g,.73f*c.b,c.a));
            }
            if(soil.HasProperty("_Glossiness"))wetMedium.SetFloat("_Glossiness",.32f);
            if(soil.HasProperty("_GlossMapScale"))wetMedium.SetFloat("_GlossMapScale",1.24f);
        }
        earth.Fill(x<7?582:878,damp,scale);
        Vector3 At(V a)=>new(x+a.X,a.Y,15.6f+a.Z);
        void Bolt(V anchor,V axis,int style=0){
            Fix(At(anchor),new(axis.X,axis.Y,axis.Z),.0068f,style);
        }
        for(int i=0;i<4;i++){
            float strap=-.652f+.435f*i;
            // The pressed strap slopes back 2.7 mm along its lower 61 mm run.
            // Follow that slope so both the washer and the simplified head seat.
            const float taper=.0027f/.061f;
            Bolt(new(strap,.810f,-.417f+.009f*taper),V.Normalize(new V(0,taper,-1)));
            Bolt(new(strap,.937f,-.417f),-V.UnitZ);
            Bolt(new(strap,1.001f,-.364f),V.UnitY,2);
            Bolt(new(Math.Clamp(strap,-.637f,.637f),1.001f,.366f),V.UnitY,2);
        }
        float patch=x<7?-.426f:.468f;
        oxide.Patch(patch);
        foreach(int s in new[]{-1,1}){
            Bolt(new(patch+s*.055f,.894f,-.391f),-V.UnitZ,1);
            Bolt(new(patch+s*.055f,.841f,-.391f),-V.UnitZ,1);
            Sleeve(At(new(patch+.025f*s,.913f,-.389f)),At(new(patch+.070f*s,.913f,-.389f)),.0025f,2);
            (s<0?oxide:steel).Gusset(s);
            Bolt(new(.682f*s,.59f,-.369f),-V.UnitZ,3);
            Bolt(new(.682f*s,.664f,-.369f),-V.UnitZ,3);
            Sleeve(At(new(.547f*s,.695f,-.368f)),At(new(.652f*s,.695f,-.368f)),.0035f,2);
            foreach(float z in new[]{-.182f,.175f}){
                // Connect the ends of the existing hoses to the inside faces of the rim.
                V wall=new(.669f*s,.976f,z);
                V axis=-s*V.UnitX;
                rubber.Stud(wall,axis,.020f,.005f,16);
                steel.Stud(wall+axis*.004f,axis,.017f,.010f,6);
                Sleeve(At(wall+axis*.013f),At(wall+axis*.021f),.0126f,0);
                Sleeve(At(wall+axis*.020f),At(wall+axis*.033f),.015f,3);
                rubber.Stud(wall+axis*.032f,axis,.0125f,.015f,16,.74f);
                zinc.Stud(wall+axis*.036f,axis,.013f,.005f,16,.98f);
            }
            foreach(float z in new[]{-.33f,.386f}){
                V foot=new(.682f*s,0,z);
                rubber.Stud(foot,V.UnitY,.058f,.012f,12);
                steel.Stud(foot+.011f*V.UnitY,V.UnitY,.056f,.012f,12,.90f);
            }
        }
        earth.Attach(this,x,"substrate",soil);
        damp.Attach(this,x,"wet channels",wetMedium);
        scale.Attach(this,x,"emitter deposits",tank);
        oxide.Attach(this,x,"tray repair",rust);
        steel.Attach(this,x,"bed supports",metal);
        rubber.Attach(this,x,"bed seals",dark);
        zinc.Attach(this,x,"bed fasteners",pipe);
    }
}
