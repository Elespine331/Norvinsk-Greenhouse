using UnityEngine;
using UnityEngine.Rendering;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // The two reclaimed fittings are supported by the existing rack arms.
    // Cross-sections below are in metres from the centre of the middle tube.
    private void GrowFixture(float x){
        const float Y=1.935f, Z=15.62f;
        V origin=new(x,Y,Z);
        V P(float depth,float height)=>new(0,height,depth);
        var glass=new HardwareBatch();

        // Pressed sheet, end cheeks and the spring clips are extruded along X.
        // Winding in the YZ plane starts at the front lip and goes up the hood.
        void Section(Material mat,float left,float right,List<V> profile,bool caps=false,bool folded=false){
            var batch=Batch(mat);
            float u=x*.73f, v=.47f+x*.24f;
            for(int i=0;i<profile.Count-(caps?0:1);i++){
                V a=profile[i], b=profile[(i+1)%profile.Count];
                V normal=V.Normalize(V.Cross(b-a,V.UnitX));
                int k=batch.positions.Count;
                float next=v+(b-a).Length();
                void Corner(V p,float dx,float t)=>batch.Put(origin+p+dx*V.UnitX,normal,V.UnitX,-1,u+dx,t);
                Corner(a,left,v);Corner(b,left,next);Corner(b,right,next);Corner(a,right,v);
                batch.Quad(k,k+1,k+2,k+3);
                v=next;
            }
            if(!caps)return;
            // Convex cheek plates use a fan. A bent strip is closed fold by fold.
            foreach(int side in new[]{-1,1}){
                int k=batch.positions.Count;
                V offset=origin+(side<0?left:right)*V.UnitX;
                foreach(V p in profile)batch.Put(offset+p,side*V.UnitX,V.UnitY,side,u+p.Y,v+p.Z);
                if(folded){
                    for(int i=0;i<profile.Count/2-1;i++){
                        int a=k+i,b=k+profile.Count-i-1;
                        if(side>0)batch.Quad(a,a+1,b-1,b);
                        else batch.Quad(a,b,b-1,a+1);
                    }
                }else for(int i=2;i<profile.Count;i++){
                    if(side>0)batch.Triangle(k,k+i-1,k+i);
                    else batch.Triangle(k,k+i,k+i-1);
                }
            }
        }

        // Return hems, canted shoulders and a raised spine over the ballast.
        List<V> skin=[
            P(-.186f,.023f),P(-.191f,.019f),P(-.201f,.019f),P(-.206f,.023f),
            P(-.206f,.049f),P(-.202f,.054f),P(-.169f,.074f),P(-.159f,.077f),
            P(-.131f,.077f),P(-.126f,.081f),P(-.118f,.081f),P(-.113f,.077f),
            P(-.061f,.077f),P(-.051f,.087f)];
        for(int i=skin.Count-1;i>=0;i--)skin.Add(P(-skin[i].Z,skin[i].Y));
        Section(metal,-.6f,.6f,skin);

        // Three separate concave reflectors, with continuous UV length along each bend.
        List<V> reflectors=[P(.186f,.023f)];
        for(int j=1;j>=-1;j--){
            for(int i=0;i<=12;i++){
                float a=(i-6)*MathF.PI/18;
                reflectors.Add(P(j*.13f-.062f*MathF.Sin(a),.001f+.058f*MathF.Cos(a)));
            }
            if(j>-1)reflectors.Add(P(j*.13f-.065f,.024f));
        }
        reflectors.Add(P(-.186f,.023f));
        Section(pipe,-.6f,.6f,reflectors);

        // The stamped end caps enclose both the lamp holders and the cable entry.
        List<V> cheek=[
            P(-.211f,.022f),P(-.211f,.051f),P(-.205f,.059f),P(-.169f,.081f),
            P(-.156f,.085f),P(-.049f,.090f),P(.049f,.090f),P(.156f,.085f),
            P(.169f,.081f),P(.205f,.059f),P(.211f,.051f),P(.211f,.022f),
            P(.184f,-.022f),P(.171f,-.030f),P(-.171f,-.030f),P(-.184f,-.022f)];
        foreach(int side in new[]{-1,1}){
            float edge=x+side*.642f;
            Section(trim,side*.621f-.021f,side*.621f+.021f,cheek,true);
            // Thin gasket overlaps the cap, stopping short of the steel bracket.
            Section(dark,side*.606f-.003f,side*.606f+.003f,
                cheek.Select(p=>(p-P(0,.031f))*1.016f+P(0,.031f)).ToList(),true);
            // Small embossed electrical hazard plate below the mounting arm.
            float plate=side*.643f;
            Section(dark,plate-.0015f,plate+.0015f,[
                P(-.123f,-.023f),P(-.091f,.032f),P(-.059f,-.023f)],true);
            Section(edging,plate+side*.0019f-.0008f,plate+side*.0019f+.0008f,[
                P(-.117f,-.019f),P(-.091f,.025f),P(-.065f,-.019f)],true);
            Section(dark,plate+side*.0029f-.0007f,plate+side*.0029f+.0007f,[
                P(-.088f,.010f),P(-.090f,.0005f),P(-.082f,.0005f),
                P(-.095f,-.015f),P(-.092f,-.003f),P(-.100f,-.003f)],true,true);
            foreach(float z in new[]{Z-.154f,Z+.154f}){
                Fix(new(edge,1.982f,z),new(side,0,0),.008f,1);
            }
            // A folded tab clamps the transverse hanging arm to the reflector.
            float hanger=x+side*.63f;
            Box("hanger wrap",new(hanger,1.993f,15.59f),new(.059f,.031f,.008f),trim);
            Box("hanger return",new(hanger+side*.032f,1.993f,15.613f),new(.008f,.031f,.052f),trim);
            Fix(new(hanger,1.994f,15.586f),Vector3.back,.007f,3);
            Fix(new(x+side*.711f,2.04f,15.631f),new(side,0,0),.0085f,3);
            Sleeve(new(hanger+side*.035f,2.018f,15.596f),
                new(hanger+side*.035f,2.018f,15.657f),.0033f,2);
        }
        float cord=x-.63f;
        Tube(new(cord,2.015f,15.57f),new(cord,2.026f,15.57f),.022f,dark,24);
        Tube(new(cord,2.025f,15.57f),new(cord,2.032f,15.57f),.021f,pipe,6);
        Sleeve(new(cord,2.031f,15.57f),new(cord,2.036f,15.57f),.016f,0);
        Sleeve(new(cord,2.035f,15.57f),new(cord,2.046f,15.57f),.019f,1);
        Sleeve(new(cord,2.045f,15.57f),new(cord,2.053f,15.57f),.0152f,4);

        // A turned profile around X. Adjacent profiles meet at shared rings.
        // Each bevel gets its own tangent frame for specular highlights.
        void Turn(HardwareBatch batch,float z,int side,params (float L,float R)[] rings){
            const int steps=24;
            V axis=V.UnitX*side, center=origin+V.UnitZ*z;
            float u=.72f+z+x*.28f, v=.29f+rings[0].L;
            for(int j=1;j<rings.Length;j++){
                var (l0,r0)=rings[j-1];var (l1,r1)=rings[j];
                float dl=l1-l0, dr=r1-r0;
                float dist=MathF.Sqrt(dl*dl+dr*dr);
                for(int i=0;i<=steps;i++){
                    float a=MathF.Tau*(i%steps)/steps;
                    V radial=new(0,MathF.Cos(a),side*MathF.Sin(a));
                    V n=(dl*radial-dr*axis)/dist;
                    V t=V.Cross(axis,radial);
                    float s=u+MathF.Tau*.021f*i/steps;
                    int k=batch.positions.Count;
                    batch.Put(center+axis*l0+radial*r0,n,t,1,s,v);
                    batch.Put(center+axis*l1+radial*r1,n,t,1,s,v+dist);
                    if(i>0)batch.Quad(k-2,k,k+1,k-1);
                }
                v+=dist;
            }
        }
        foreach(float z in new[]{-.13f,0,.13f}){
            Turn(glass,z,1,(-.542f,.019f),(.542f,.019f));
            foreach(int side in new[]{-1,1}){
                Turn(Batch(pipe),z,side,(.542f,.019f),(.544f,.020f),(.554f,.020f));
                Turn(Batch(dark),z,side,(.554f,.020f),(.555f,.022f),(.561f,.022f));
                Turn(Batch(tank),z,side,(.561f,.022f),(.563f,.026f),(.569f,.026f),
                    (.572f,.024f),(.578f,.024f),(.581f,.026f),(.602f,.026f));
            }
        }

        // One continuous wire per bow, bent around a 20 mm former.
        void Bow(float dx){
            var batch=Batch(metal);
            List<V> path=[P(-.196f,.023f)];
            for(int i=0;i<=6;i++){
                float a=i*MathF.PI/12;
                path.Add(P(-.176f-.02f*MathF.Cos(a),-.016f-.02f*MathF.Sin(a)));
            }
            for(int i=path.Count-1;i>=0;i--)path.Add(P(-path[i].Z,path[i].Y));
            float u=x+dx+.37f;
            const int sides=8;
            for(int i=0;i<path.Count;i++){
                if(i>0)u+=(path[i]-path[i-1]).Length();
                V prev=i==0?V.Zero:V.Normalize(path[i]-path[i-1]);
                V next=i+1==path.Count?V.Zero:V.Normalize(path[i+1]-path[i]);
                V t=V.Normalize(prev+next), bit=V.Cross(t,V.UnitX);
                V center=origin+dx*V.UnitX+path[i];
                for(int j=0;j<=sides;j++){
                    float a=MathF.Tau*(j%sides)/sides;
                    V n=MathF.Cos(a)*V.UnitX+MathF.Sin(a)*bit;
                    int k=batch.positions.Count;
                    batch.Put(center+n*.0032f,n,t,-1,u,.017f*j/sides);
                    if(i>0 && j>0)batch.Quad(k-sides-2,k-sides-1,k,k-1);
                }
            }
        }
        for(int i=-2;i<=2;i++)Bow(i*.256f);
        foreach(float z in new[]{-.171f,-.065f,.065f,.171f})
            Tube(new(x-.515f,1.894f,Z+z),new(x+.515f,1.894f,Z+z),.0028f,pipe,10);
        foreach(float dx in new[]{-.512f,0,.512f}){
            Section(trim,dx-.02f,dx+.02f,[
                P(-.196f,.015f),P(-.212f,.018f),P(-.212f,.051f),
                P(-.193f,.063f),P(-.191f,.060f),P(-.208f,.048f),
                P(-.208f,.021f),P(-.194f,.019f)],true,true);
            Fix(new(x+dx,1.972f,Z-.212f),Vector3.back,.007f,1);
            Sleeve(new(x+dx-.014f,1.953f,Z-.21f),new(x+dx+.014f,1.953f,Z-.21f),.0021f,2);
        }

        var go=new GameObject("GH grow tubes");
        go.transform.SetParent(root.transform,false);
        go.AddComponent<MeshFilter>().sharedMesh=glass.Mesh(this,"grow tubes");
        var tubes=go.AddComponent<MeshRenderer>();
        tubes.shadowCastingMode=ShadowCastingMode.Off;
        tubes.sharedMaterial=warm;
        lamps.Add(tubes);
    }
}
