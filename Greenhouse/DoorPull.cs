using UnityEngine;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Bent 28 mm steel pipe, spun end sockets and a replaceable ribbed sleeve.
    // All coordinates are local to the moving leaf. No separate colliders.
    private void DoorPull(){
        const float x=-.49f, lo=.98f, hi=1.30f, bend=.028f, reach=.0985f;
        void Turn(Material mat,V origin,V axis,int n,bool cap,params (float h,float r)[] profile){
            var m=Batch(mat,true);
            V u=V.UnitX,v=V.Cross(axis,u);
            float distance=.41f+origin.Y;
            for(int i=0;i<profile.Length;i++){
                var p=profile[i];
                var a=profile[Math.Max(0,i-1)];
                var b=profile[Math.Min(profile.Length-1,i+1)];
                if(i>0)distance+=MathF.Sqrt((p.h-a.h)*(p.h-a.h)+(p.r-a.r)*(p.r-a.r));
                for(int j=0;j<=n;j++){
                    float angle=(j%n)*MathF.Tau/n;
                    V radial=u*MathF.Cos(angle)+v*MathF.Sin(angle);
                    V tangent=V.Normalize((b.h-a.h)*axis+(b.r-a.r)*radial);
                    V normal=V.Normalize((b.h-a.h)*radial-(b.r-a.r)*axis);
                    int k=m.positions.Count;
                    m.Put(origin+p.h*axis+p.r*radial,normal,tangent,-1,distance,.7f+p.r*MathF.Tau*j/n);
                    if(i>0&&j>0)m.Quad(k-n-2,k-n-1,k,k-1);
                }
            }
            if(!cap)return;
            var end=profile[^1];
            V center=origin+axis*end.h;
            int baseIndex=m.positions.Count;
            m.Put(center,axis,u,1,.3f,.7f);
            for(int j=0;j<n;j++){
                float angle=j*MathF.Tau/n;
                float dx=end.r*MathF.Cos(angle),dy=end.r*MathF.Sin(angle);
                m.Put(center+dx*u+dy*v,axis,u,1,.3f+dx,.7f+dy);
                m.Triangle(baseIndex,baseIndex+1+j,baseIndex+1+(j+1)%n);
            }
        }
        foreach(int sign in new[]{-1,1}){
            V outwards=V.UnitZ*sign;
            foreach(float y in new[]{lo,hi}){
                V seat=new(x,y,0);
                Turn(dark,seat,outwards,28,true,(.0348f,.039f),(.037f,.039f),(.038f,.037f));
                Turn(metal,seat,outwards,28,true,(.0375f,.036f),(.0415f,.036f),(.044f,.033f));
                Turn(edging,seat,outwards,24,true,(.043f,.022f),(.048f,.0215f),(.054f,.0175f),(.061f,.0175f));
                Turn(pipe,seat,outwards,24,true,(.0602f,.0173f),(.0613f,.018f),(.063f,.018f),(.064f,.016f));
                foreach(int s in new[]{-1,1}){
                    Fix(new(x+s*.028f,y,sign*.044f),new(0,0,sign),.0048f,2,true);
                }
                Sleeve(new(x,y,sign*.0635f),new(x,y,sign*.0665f),.0154f,2,true);
            }
            var tube=Batch(edging,true);
            float length=0;
            V prev=new(x,lo,0);
            int count=0;
            const int sides=20;
            void Ring(V p,V axis){
                if(count>0)length+=V.Distance(prev,p);
                prev=p;
                V other=V.Cross(axis,V.UnitX);
                for(int j=0;j<=sides;j++){
                    float angle=(j%sides)*MathF.Tau/sides;
                    V radial=MathF.Cos(angle)*V.UnitX+MathF.Sin(angle)*other;
                    int k=tube.positions.Count;
                    tube.Put(p+.014f*radial,radial,axis,-1,.17f+length,.38f+.014f*MathF.Tau*j/sides);
                    if(count>0&&j>0)tube.Quad(k-sides-2,k-sides-1,k,k-1);
                }
                count++;
            }
            Ring(new(x,lo,sign*.062f),outwards);
            for(int arc=0;arc<2;arc++)for(int i=0;i<=10;i++){
                float a=(arc+i/10f)*MathF.PI*.5f;
                float cy=arc==0?lo+bend:hi-bend;
                Ring(new(x,cy-bend*MathF.Cos(a),sign*(reach-bend+bend*MathF.Sin(a))),
                     V.UnitY*MathF.Sin(a)+outwards*MathF.Cos(a));
            }
            Ring(new(x,hi,sign*.062f),-outwards);
            V grip=new(x,1.14f,sign*reach);
            Turn(trim,grip,V.UnitY,20,true,(-.097f,.0148f),(-.091f,.016f),(.091f,.016f),(.097f,.0148f));
            foreach(int s in new[]{-1,1}){
                Turn(metal,grip,s*V.UnitY,20,true,(.09f,.0162f),(.092f,.0174f),(.097f,.0174f),(.099f,.0144f));
                Sleeve(new(x,1.14f+s*.098f,sign*reach),new(x,1.14f+s*.105f,sign*reach),.015f,1,true);
            }
            for(int i=-8;i<=8;i++){
                float offset=.0101f*i;
                Turn(dark,grip+offset*V.UnitY,V.UnitY,20,false,
                    (-.0028f,.0157f),(-.0015f,.0169f),(.0015f,.0169f),(.0028f,.0157f));
            }
        }
    }
}
