using UnityEngine;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // The ring runs through a drilled and chamfered eye, flattened across X.
    // The shank and wire each have their own silhouette from the end of a tray.
    private void RackPin(float x,float y,int side){
        const float z=15.918f;
        Form(x,15.986f,.036f,.036f,.012f,trim,true,
            (y-.087f,-.004f),(y-.081f,0),(y-.073f,0),(y-.072f,-.001f),
            (y+.071f,-.001f),(y+.073f,0),(y+.082f,0),(y+.087f,-.004f));
        Form(x,15.986f,.032f,.032f,.008f,dark,true,
            (y+.086f,0),(y+.090f,0),(y+.092f,-.002f));
        Tube(new(x,y,15.953f),new(x,y,15.948f),.0198f,dark,24);
        Sleeve(new(x,y,15.9485f),new(x,y,15.9435f),.0176f,5);
        Sleeve(new(x,y,15.944f),new(x,y,15.934f),.0143f,1);
        Tube(new(x,y,15.935f),new(x,y,15.929f),.0105f,metal,24);
        Sleeve(new(x,y,15.933f),new(x,y,15.930f),.0114f,2);

        const int steps=24;
        V bore=new(x,y,z);
        var tab=Batch(pipe);
        // Positive angles go from the top to the stem of the pin. The back
        // half of the forging is longer so that it keys into the shank.
        (float x,float h,float d)[] cuts=[
            (-.0052f,.00655f,.00655f),(-.0052f,.011f,.0165f),
            (-.004f,.0122f,.0177f),(.004f,.0122f,.0177f),(.0052f,.011f,.0165f),
            (.0052f,.00655f,.00655f),(.0042f,.00555f,.00555f),
            (-.0042f,.00555f,.00555f),(-.0052f,.00655f,.00655f)];
        for(int k=1;k<cuts.Length;k++){
            for(int j=0;j<=steps;j++){
                float a=(j%steps)*MathF.Tau/steps, c=MathF.Cos(a),s=MathF.Sin(a);
                V Profile(int i)=>new(cuts[i].x,c*cuts[i].h,s*(s<0?cuts[i].h:cuts[i].d));
                V p=Profile(k-1),q=Profile(k),dir=V.Normalize(q-p);
                V tangent=V.Normalize(new V(0,-s*cuts[k].h,c*(s<0?cuts[k].h:cuts[k].d)));
                V n=V.Normalize(V.Cross(tangent,dir));
                int b=tab.positions.Count;
                float u=x+.31f*j/steps,v=.36f*k;
                tab.Put(bore+p,n,tangent,1,u,v);
                tab.Put(bore+q,n,tangent,1,u,v+4*(q-p).Length());
                if(j>0)tab.Quad(b-2,b,b+1,b-1);
            }
        }

        // 4.8 mm welded wire. Its top bears against the 11.1 mm bore,
        // leaving the rest of the loop free of the post and the valve rail.
        const int spans=48,sides=10;
        const float r=.026f;
        V up=V.Normalize(new V(0,1,side<0?.066f:.092f));
        V center=bore+.00313f*V.UnitY-r*up;
        V back=V.Cross(V.UnitX,up);
        for(int i=0;i<=spans;i++){
            float a=(i%spans)*MathF.Tau/spans;
            V radial=MathF.Cos(a)*V.UnitX+MathF.Sin(a)*up;
            V tangent=V.Cross(back,radial);
            float wire=i is 31 or 32?.00275f:.0024f;
            for(int j=0;j<=sides;j++){
                float angle=(j%sides)*MathF.Tau/sides;
                V n=radial*MathF.Cos(angle)+back*MathF.Sin(angle);
                int k=tab.positions.Count;
                tab.Put(center+r*radial+wire*n,n,tangent,1,x+.91f*i/spans,y+.09f*j/sides);
                if(i>0&&j>0)tab.Quad(k-sides-2,k-1,k,k-sides-1);
            }
        }
        RackHoles(x,y);
    }

    // 55 mm indexing pitch. Real countersinks and inward facing bore walls
    // terminate on the dark surface of the telescoping inner tube.
    private void RackHoles(float x,float y){
        const int n=16;
        const float front=15.9515f;
        Box("rack inset",new(x,y+.2125f,15.9568f),new(.039f,.219f,.002f),dark);
        foreach(int sign in new[]{-1,1}){
            Box("rack return",new(x+sign*.0197f,y+.2125f,15.9547f),new(.0034f,.221f,.007f),trim);
            Box("rack lip",new(x,y+.2125f+sign*.110f,15.9547f),new(.037f,.003f,.007f),trim);
        }
        var face=Batch(metal);
        for(int hole=0;hole<4;hole++){
            V p=new(x,y+.13f+hole*.055f,front);
            for(int i=0;i<=n;i++){
                float a=(i%n)*MathF.Tau/n;
                float u=MathF.Cos(a),v=MathF.Sin(a);
                V edge=new V(.0188f*u,.0275f*v,0)/MathF.Max(MathF.Abs(u),MathF.Abs(v));
                V rad=V.Normalize(edge),t=V.Cross(V.UnitZ,rad);
                V mouth=p+.0086f*rad, throat=p+.0074f*rad+.0012f*V.UnitZ;
                V diag=V.Normalize(-rad-V.UnitZ);
                int j=face.positions.Count;
                void Plane(V a)=>face.Put(a,-V.UnitZ,V.UnitX,-1,a.X*2,a.Y*2);
                Plane(mouth);Plane(p+edge);
                float s=.18f*i/n;
                face.Put(mouth,diag,t,1,s,y);
                face.Put(throat,diag,t,1,s,y-.006f);
                face.Put(throat,-rad,t,1,s,y-.006f);
                face.Put(p+.0074f*rad+.005f*V.UnitZ,-rad,t,1,s,y-.019f);
                if(i>0){
                    face.Quad(j-6,j,j+1,j-5);
                    face.Quad(j-4,j-3,j+3,j+2);
                    face.Quad(j-2,j-1,j+5,j+4);
                }
            }
        }
    }
}
