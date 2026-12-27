using UnityEngine;
using V=System.Numerics.Vector3;
using UV=System.Numerics.Vector2;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Follow a tooling profile around four rounded corners. The last dimension
    // of each cross-section sample is the outward displacement in metres.
    // Keeping the corner centres fixed gives a true parallel offset at folds.
    private void Form(float x,float z,float hx,float hz,float r,Material mat,bool cap,params (float y,float d)[] section){
        var chart=FoldedCase(x,z,hx,hz,section[0].y);
        var batch=Batch(chart.Valid?chart.Mat:mat);
        int arcs=r>.044f?10:r>.016f?7:4;
        int width=4*(arcs+1);
        float dx=hx-r,dz=hz-r;
        if(dx<=0 || dz<=0 || section.Length<2)throw new InvalidDataException("Invalid die");
        V[] c=new V[width+1], radial=new V[width+1];
        float[] u=new float[width+1];
        float uStart=.27f*x+.66f*z;
        float density=ReferenceEquals(mat,paint)||ReferenceEquals(mat,trim)?1.46f:1.23f;
        for(int i=0;i<=width;i++){
            // A unique wrap starts at the hidden back left. The last 2% spans the back.
            int j=(i+(chart.Valid?width/2:0))%width, corner=j/(arcs+1);
            float a=(corner-1+(j%(arcs+1))/(float)arcs)*MathF.PI*.5f;
            c[i]=new(x+(corner is 0 or 1?dx:-dx),0,z+(corner is 0 or 3?-dz:dz));
            radial[i]=new(MathF.Cos(a),0,MathF.Sin(a));
            u[i]=i==0?uStart:u[i-1]+density*V.Distance(c[i]+r*radial[i],c[i-1]+r*radial[i-1]);
        }
        V At(int i,(float y,float d) s)=>c[i]+(r+s.d)*radial[i]+V.UnitY*s.y;
        UV Flow(int a,int b)=>UV.Normalize(new(section[b].y-section[a].y,section[b].d-section[a].d));
        float v=x*.68f+section[0].y;
        float v0=v,total=0;
        bool vertical=chart.Valid && section[^1].y>section[0].y;
        if(chart.Valid)for(int i=1;i<section.Length;i++){
            float dy=section[i].y-section[i-1].y,dr=section[i].d-section[i-1].d;
            total+=density*MathF.Sqrt(dy*dy+dr*dr);
            vertical&=dy>0;
        }
        for(int k=0;k<section.Length;k++){
            var p=section[k];
            if(r+p.d<.0001f)throw new InvalidDataException("Collapsed fold");
            UV dir=k==0?Flow(k,k+1):k==section.Length-1?Flow(k-1,k):UV.Normalize(Flow(k-1,k)+Flow(k,k+1));
            if(k>0)v+=density*new UV(p.y-section[k-1].y,p.d-section[k-1].d).Length();
            for(int i=0;i<=width;i++){
                int h=batch.positions.Count;
                V n=radial[i]*dir.X-V.UnitY*dir.Y, t=V.Cross(radial[i],V.UnitY);
                if(chart.Valid){
                    float uu=i==width?1f:.98f*(u[i]-u[0])/(u[width-1]-u[0]);
                    float vv=vertical?(p.y-section[0].y)/(section[^1].y-section[0].y):(v-v0)/total;
                    // The cistern shoulder retreats 70 mm in just 50 mm of height.
                    // Preserve texel density there without moving the strap and gauge contacts.
                    if(hx==.574f && hz==.3295f)
                        vv=((p.y-.153f)+.019f*Math.Clamp((p.y-.153f)/.013f,0,1)
                            +.014f*Math.Clamp((p.y-.529f)/.031f,0,1)
                            +.024f*Math.Clamp((p.y-.56f)/.005f,0,1))/.469f;
                    batch.Put(At(i,p),n,t,-1,chart.U(uu),chart.Vt(Math.Clamp(vv,0,1)));
                }else batch.Put(At(i,p),n,t,-1,u[i],v);
                if(i>0&&k>0)batch.Quad(h-width-2,h-1,h,h-width-1);
            }
        }
        if(!cap)return;
        if(chart.Valid)batch=Batch(mat);
        foreach(int sign in new[]{-1,1}){
            var s=sign==1?section[^1]:section[0];
            int b=batch.positions.Count;
            void Put(V p)=>batch.Put(p,sign*V.UnitY,V.UnitX,-sign,p.X*density,p.Z*density);
            Put(new(x,s.y,z));
            for(int i=0;i<width;i++){
                Put(At(i,s));
                int next=b+1+(i+1)%width;
                if(sign>0)batch.Triangle(b,next,b+1+i);
                else batch.Triangle(b,b+1+i,next);
            }
        }
    }

    // Parallel transported rings avoid a visible kink at a vertical tangent.
    // Ends terminate in couplings. Radius is independent of bend radius.
    private void Hose(Material mat,float radius,V a,V b,V c,V d,int spans=16,int sides=12){
        var batch=Batch(mat);
        V prev=a, right=default;
        float u=a.X+.3f*a.Z;
        for(int i=0;i<=spans;i++){
            float t=i/(float)spans,q=1-t;
            V p=q*q*q*a+3*q*q*t*b+3*q*t*t*c+t*t*t*d;
            V axis=V.Normalize(q*q*(b-a)+2*q*t*(c-b)+t*t*(d-c));
            if(i==0)right=MathF.Abs(axis.Y)<.9f?V.UnitY:V.UnitX;
            right=V.Normalize(right-axis*V.Dot(axis,right));
            V up=V.Cross(axis,right);
            u+=V.Distance(p,prev)*1.35f;prev=p;
            for(int j=0;j<=sides;j++){
                float angle=(j%sides)*MathF.Tau/sides;
                V n=right*MathF.Cos(angle)+up*MathF.Sin(angle);
                int k=batch.positions.Count;
                batch.Put(p+n*radius,n,axis,-1,u,MathF.Tau*j/sides*radius*1.35f);
                if(j>0&&i>0)batch.Quad(k-sides-2,k-sides-1,k,k-1);
            }
        }
    }
    private void Solid(string name,Vector3 center,Vector3 size){
        var go=new GameObject("GH "+name+" solid"){layer=layer};
        go.transform.SetParent(root.transform,false);
        go.transform.localPosition=center;
        go.AddComponent<BoxCollider>().size=size;
    }
}
