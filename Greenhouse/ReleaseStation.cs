using UnityEngine;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Use one mounting point for the visible switch and its interaction zone.
    private static Vector3 SwitchMount(bool inside)=>inside
        ?new(6.503f,1.337f,13.247f):new(8.094f,1.337f,12.709f);
    private void ReleaseStation(bool inside,Material amber){
        int side=inside?1:-1;
        var mount=SwitchMount(inside);
        float x=mount.x,y=mount.y,z=mount.z;
        V axis=side*V.UnitZ,u=side*V.UnitX;
        // Folded back box, compressible gasket and replaceable cover. A local
        // right-handed frame keeps the corner fillets identical on both sides.
        void Pan(Material finish,float cy,float width,float height,float radius,params (float h,float dr)[] profile){
            V center=new(x,cy,z);
            var mesh=Batch(finish);
            const int arcs=5,n=4*(arcs+1);
            float seed=.38f*x+.06f*y;
            V Rad(int i){
                float a=((i%n)/(arcs+1)-1+(i%(arcs+1))/(float)arcs)*MathF.PI*.5f;
                return MathF.Cos(a)*u+MathF.Sin(a)*V.UnitY;
            }
            V Corner(int i,int k){
                int corner=i%n/(arcs+1);
                var ring=profile[k];
                return center+(corner<2?1:-1)*(.5f*width-radius)*u+
                    (corner is 1 or 2?1:-1)*(.5f*height-radius)*V.UnitY+
                    (radius+ring.dr)*Rad(i)+axis*ring.h;
            }
            for(int k=1;k<profile.Length;k++){
                float s=seed;
                for(int i=0;i<=n;i++){
                    V a=Corner(i,k-1),b=Corner(i,k);
                    if(i>0)s+=1.84f*V.Distance(a,Corner(i-1,k-1));
                    V tangent=V.Cross(axis,Rad(i));
                    V normal=V.Normalize(V.Cross(tangent,b-a));
                    int j=mesh.positions.Count;
                    mesh.Put(a,normal,tangent,1,s,seed);
                    mesh.Put(b,normal,tangent,1,s,seed+1.84f*V.Distance(a,b));
                    if(i>0)mesh.Quad(j-2,j,j+1,j-1);
                }
            }
            foreach(int sign in new[]{-1,1}){
                int k=sign>0?profile.Length-1:0, start=mesh.positions.Count;
                void Cap(V p)=>mesh.Put(p,axis*sign,u,sign,seed+1.84f*V.Dot(p-center,u),cy+1.84f*(p.Y-cy));
                Cap(center+axis*profile[k].h);
                for(int i=0;i<n;i++){
                    Cap(Corner(i,k));
                    int a=start+1+i,b=start+1+(i+1)%n;
                    if(sign>0)mesh.Triangle(start,a,b);else mesh.Triangle(start,b,a);
                }
            }
        }
        Pan(trim,y-.004f,.223f,.311f,.014f,(-.044f,-.002f),(-.041f,0),(-.011f,0),(-.009f,-.002f));
        Pan(dark,y,.211f,.298f,.013f,(-.010f,0),(-.006f,0));
        Pan(metal,y,.206f,.294f,.012f,(-.0065f,-.001f),(-.0055f,0),(.0003f,0),(.002f,-.0018f));
        foreach(int s in new[]{-1,1})foreach(int h in new[]{-1,1}){
            float X=x+.089f*s,Y=y+.128f*h;
            Fix(new(X,Y,z+.002f*side),new(0,0,side),.0077f,1);
        }
        if(!TryMountRelease(x,y,z+.002f*side,inside)){
            // Independent emergency override, only for builds missing the native switch.
            Form(x,z+.025f*side,.077f,.034f,.014f,trim,true,
                (y-.114f,-.009f),(y-.107f,0),(y+.107f,0),(y+.114f,-.009f));
            void Collar(float a,float b,float r,Material m,int n)=>
                Tube(new(x,y,z+a*side),new(x,y,z+b*side),r,m,n);
            Collar(.055f,.075f,.065f,dark,36);
            Collar(.072f,.083f,.061f,metal,36);
            Collar(.082f,.086f,.052f,edging,36);
            Collar(.085f,.11f,.041f,valve,36);
            Wheel(new(x,y,z+.108f*side),.037f,.0042f,valve);
        }
        float wire=z-.0205f*side, bend=inside?2.313f:2.617f;
        Tube(new(x,y+.128f,wire),new(x,bend-.059f,wire),.012f,dark);
        Tube(new(x,y+.149f,wire),new(x,y+.1545f,wire),.022f,dark,24);
        Tube(new(x,y+.154f,wire),new(x,y+.164f,wire),.022f,metal,6);
        Sleeve(new(x,y+.163f,wire),new(x,y+.172f,wire),.0175f,0);
        Sleeve(new(x,y+.171f,wire),new(x,y+.189f,wire),.021f,1);
        Sleeve(new(x,y+.188f,wire),new(x,y+.204f,wire),.0152f,4);
        foreach(float offset in new[]{.206f,.213f,.220f})
            Tube(new(x,y+offset,wire),new(x,y+offset+.004f,wire),.0143f,dark,16);
        foreach(float h in new[]{1.673f,2.122f}){
            Box("conduit shoe",new(x,h,wire-.022f*side),new(.078f,.029f,.019f),trim);
            Box("conduit saddle",new(x,h,wire-.011f*side),new(.074f,.021f,.004f),metal);
            Tube(new(x,h-.011f,wire),new(x,h+.011f,wire),.0152f,metal,24);
            foreach(int s in new[]{-1,1})
                Fix(new(x+.026f*s,h,wire-.009f*side),new(0,0,side),.0059f,1);
        }
        Hose(dark,.012f,new(x,bend-.059f,wire),new(x,bend-.026f,wire),
            new(x+.026f*side,bend,wire),new(x+.059f*side,bend,wire),12);
        Tube(new(x+.059f*side,bend,wire),new(inside?6.625f:7.82f,bend,wire),.012f,dark);
        Pan(trim,1.092f,.245f,.108f,.011f,(-.041f,-.002f),(-.039f,0),(.0005f,0),(.003f,-.0025f));
        Box("legend rim",new(x,1.088f,z+.0035f*side),new(.238f,.071f,.002f),metal);
        foreach(int s in new[]{-1,1})Fix(new(x+.1137f*s,1.088f,z+.0045f*side),new(0,0,side),.0032f,1);
        Label(inside?"key3":"key",new(x,1.088f,z+.005f*side),.218f,.0654f,inside);
        Box("pilot bezel",new(x,1.133f,z+.004f*side),new(.085f,.011f,.005f),dark);
        Box("pilot",new(x,1.133f,z+.0065f*side),new(.078f,.006f,.007f),amber);
    }
}
