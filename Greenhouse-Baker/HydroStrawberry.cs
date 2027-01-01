using V=System.Numerics.Vector3;
using static System.MathF;

namespace GreenhouseBaker;

internal sealed partial class Plot {
    private void HydroStrawberry(V foot,int seed,float g,float set){
        var leaf=Batch(0);
        var rng=new Random(seed);
        float R()=>rng.NextSingle()-.5f;
        float size=.947f+.105f*R(),t=(.095f+.905f*g)*size;
        // Leave a gap under the lower leaflets for the fruit truss. Most
        // trusses lean over the aisle side of the trough, away from the lamp.
        float phase=((seed-100)%6==0?-.95f:-.22f)+1.44f*R();
        V up=V.UnitY,crown=foot+up*(.013f*t);
        Sprig(leaf,foot,crown,.007f*t,.0043f*t);
        int count=2+(int)(g*(seed%5==0?3:4)+.48f);
        for(int k=0;k<count;k++){
            float d=(float)k/(count-1),a=phase+1.93f+2.39996f*k+.28f*R();
            float h=.083f+.069f*d+.017f*R(),reach=.069f-.048f*d;
            V joint=crown+t*(GardenOut(a)*reach+up*h);
            Sprig(leaf,crown,joint,.0026f*t,.0016f*t,5);
            // Three toothed leaflets share a long petiole, with the terminal
            // one extending slightly ahead of its two smaller neighbours.
            for(int j=-1;j<=1;j++){
                V f=GardenOut(a+1.15f*j+.16f*R()),side=V.Cross(f,up);
                float scale=t*(j==0?1f:.811f)*(.965f+.07f*R());
                float roll=.38f*R(),lift=.027f*d+.016f*R();
                int tile=k==count-1?0:(k+seed)%3==1?7:3;
                BotanicalGrid(leaf,tile,2,Low?3:8,false,(u,v)=>{
                    float q=2*u-1,s=Sin(PI*v);
                    float tooth=Low?1:1+.112f*Cos(8*PI*v);
                    float w=.031f*(.041f+tooth*(.69f+.59f*v)*Pow(Max(0,s),.63f));
                    float y=.018f*s+lift*v-.016f*v*v+w*(.24f*q*q+roll*q);
                    return joint+scale*(f*(.077f*v-.21f*w*q*q)+side*(q*w+.005f*j*s)+up*y);
                });
            }
        }
        if(set<.46f)return;
        V branch=crown+t*(GardenOut(phase)*.067f+up*.088f);
        Sprig(leaf,crown,branch,.0023f*t,.0017f*t,5);
        for(int j=0;j<2;j++){
            float a=phase+(j==0?-.29f:.29f)+.106f*R();
            V f=GardenOut(a);
            V neck=foot+t*(f*(.13f-.014f*j)+up*(.081f+.012f*R()-.009f*j));
            Sprig(leaf,branch,neck,.00165f*t,.00132f*t,5);
            if(set<.68f){
                HarvestFlower(leaf,neck,V.Normalize(f+.82f*up),.015f,a);
                continue;
            }
            bool red=set>.94f;
            float r=size*(.0213f-.0026f*j+.0026f*R())*(red?1:.62f);
            StrawberryFruit(leaf,red?Batch(13):leaf,neck,f,r,a,red);
        }
    }

    private void StrawberryFruit(Geometry leaf,Geometry skin,V neck,V f,float r,float phase,bool red){
        V side=V.Cross(V.UnitY,f),axis=V.Normalize(V.UnitY-.16f*f),forward=V.Cross(side,axis);
        int first=skin.positions.Count;
        var (w,h)=BotanicalGrid(skin,red?6:5,Low?12:16,Low?6:8,true,(u,v)=>{
            float t=.001f+.998f*v,a=Tau*u;
            float width=2.3f*Pow(t,.72f)*Sqrt(1-t)*(1+.027f*Sin(3*a+phase));
            return neck+r*(axis*(2.29f*(v-1))+width*(forward*Cos(a)+side*Sin(a)));
        });
        Calyx(leaf,neck,axis,forward,r,phase,true);

        // Golden achenes use the existing flower tile. Each small raised
        // diamond is seated on the edges of the actual tessellated berry.
        // Alternate rows and thin the seeds with the Low grid.
        int stride=w+1;
        for(int j=1;j<h;j++){
            int step=Low?4:j==1?4:2;
            for(int i=j%step;i<w;i+=step){
                int id=first+j*stride+i;
                V p=skin.positions[id],n=skin.normals[id];
                var tangent=skin.tangents[id];
                V t=new(tangent.X,tangent.Y,tangent.Z);
                int start=leaf.positions.Count;
                leaf.Put(p+n*(.038f*r),n,t,1,.625f,.935f);
                void Rim(int index,float length,float u,float v){
                    V edge=V.Normalize(skin.positions[index]-p);
                    leaf.Put(p+r*(edge*length-n*.004f),n,t,1,u,v);
                }
                Rim(id+1,.062f,.637f,.912f);
                Rim(id+stride,.10f,.625f,.966f);
                Rim(i==0?id+w-1:id-1,.062f,.613f,.912f);
                Rim(id-stride,.083f,.625f,.86f);
                leaf.Quad(start,start+1,start+2,start+3);
                leaf.Quad(start,start+3,start+4,start+1);
            }
        }
    }
}
