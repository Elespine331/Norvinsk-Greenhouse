using V=System.Numerics.Vector3;
using static System.MathF;

namespace GreenhouseBaker;

internal sealed partial class Plot {
    private void SweetPepper(float x,float z,int seed,float g,float set){
        var leaf=Batch(0);
        var rng=new Random(seed);
        float R()=>rng.NextSingle()-.5f;
        V up=V.UnitY,foot=new(x,.964f,z);
        float size=.954f+.09f*R(),t=size*g;
        float phase=-PI*.5f+.57f*R();
        V fork=foot+up*(.019f+.19f*t)+GardenOut(phase)*(.008f*t);
        Sprig(leaf,foot,fork,.0078f*t,.0053f*t,8);
        void Leaf(V node,float a,float scale,float slope,bool young){
            V f=GardenOut(a),side=V.Cross(f,up);
            V blade=node+scale*(f*.022f+up*.014f);
            Sprig(leaf,node,blade,.0022f*scale,.0013f*scale,5);
            float roll=R()*.42f,turn=R()*.024f,width=.034f+R()*.009f;
            BotanicalGrid(leaf,young?0:3,Low?2:4,8,false,(u,v)=>{
                float q=u*2-1,s=Sin(v*PI);
                float w=width*(.019f+Pow(Max(0,s),.81f)*(1.26f-.55f*v));
                float tip=(.024f*s+slope*v-.014f*v*v);
                return blade+scale*(f*(.098f*v-.12f*q*q*w)+side*(w*q+turn*s)
                    +up*(tip+w*(.26f*q*q+roll*q+.045f*q*q*Cos(19*v+a))));
            });
        }
        int leaves=2+(int)(4*g);
        for(int k=0;k<leaves;k++){
            V node=V.Lerp(foot,fork,.35f+.59f*k/(leaves-1));
            Leaf(node,phase+.9f+2.4f*k,(.12f+.88f*t)*(.82f+.22f*R()),.012f,false);
        }
        if(g<.30f){
            for(int k=0;k<2;k++)Leaf(fork,phase+k*PI,t,.064f,true);
            return;
        }

        // Leave each fork open on the outside. Its fruit hangs clear of
        // the leaves, which alternate to the left and right of the shoot.
        for(int j=0;j<3;j++){
            float a=phase+j*Tau/3+.16f*R();
            V f=GardenOut(a),side=V.Cross(f,up);
            V node=fork+t*(f*.046f+up*(.149f+.059f*R()));
            V tip=node+t*(f*.023f+side*(.039f*R())+up*(.147f+.041f*R()));
            Sprig(leaf,fork,node,.0048f*t,.0035f*t,7);
            Sprig(leaf,node,tip,.0036f*t,.0016f*t,6);
            int count=2+(int)(4*g);
            for(int k=0;k<count;k++){
                float h=(k+.72f)/count;
                V at=h<.5f?V.Lerp(fork,node,2*h):V.Lerp(node,tip,2*h-1);
                float yaw=a+(k%2==0?1:-1)*(1.19f+.48f*R());
                float scale=t*(.92f-.29f*h+.18f*R());
                Leaf(at,yaw,scale,.021f+.037f*h,h>.73f);
            }
            Leaf(tip,a,t*.46f,.086f,true);
            // Keep the branch variation identical through all repeat phases.
            float volume=size*(.953f+.122f*R());
            if(set<.46f)continue;
            V elbow=node+t*(.052f*f+.018f*up);
            V neck=elbow+t*(.013f*f-.029f*up);
            Sprig(leaf,node,elbow,.0032f*t,.0028f*t);
            Sprig(leaf,elbow,neck,.0028f*t,.0053f*t);
            if(set<.68f){
                HarvestFlower(leaf,neck,V.Normalize(f-up*.63f),.016f,a);
                continue;
            }
            bool red=set>.94f;
            float r=.042f*volume*(red?1:.68f);
            V axis=V.Normalize(up-.093f*f),outward=V.Cross(side,axis);
            // A bell has four rounded lobes, a cupped blossom end and a
            // sunken shoulder under the calyx. The stem leans with the pod.
            BotanicalGrid(red?Batch(12):leaf,red?6:4,Low?16:24,14,true,(u,v)=>{
                float angle=u*Tau,p=PI*(.0002f+.9996f*v),s=Sin(p),c=Cos(p);
                float lobe=Cos(4*angle+a+.41f*v);
                float w=Pow(s,.61f)*(.834f+.286f*v)*(1+.11f*lobe-.052f*lobe*lobe);
                float h=.1f-.5f*(1+c)+.1f*c*(1-s)-.042f*c*lobe*s;
                return neck+r*(w*(outward*Cos(angle)+side*Sin(angle))+axis*(h*2.59f));
            });
            Calyx(leaf,neck,axis,outward,r,a,false);
        }
    }

    private void Calyx(Geometry leaf,V neck,V axis,V forward,float r,float phase,bool berry){
        V across=V.Cross(axis,forward);
        for(int k=0;k<5;k++){
            float a=phase+Tau*k/5;
            V f=forward*Cos(a)+across*Sin(a),side=V.Cross(f,axis);
            BotanicalGrid(leaf,5,1,Low?2:3,false,(u,v)=>{
                float w=(2*u-1)*(.206f-.19f*v+.081f*Sin(PI*v));
                float h=berry?-.26f*v*v+.105f*v*v*v*v:.13f*Sin(PI*v)+.041f*v;
                return neck+r*(f*(v*(berry?.94f:.71f))+side*w+axis*h);
            });
        }
    }

    private void HarvestFlower(Geometry leaf,V center,V axis,float size,float phase){
        V t=V.Normalize(V.Cross(axis,V.UnitY)),side=V.Cross(axis,t);
        // Sample the pale midrib at the tip of the young-leaf tile for
        // petals. The centre uses the gold blossom tile.
        int first=leaf.positions.Count;
        for(int i=0;i<5;i++){
            float a=phase+i*Tau/5;
            V f=t*Cos(a)+side*Sin(a),cross=V.Cross(f,axis);
            BotanicalGrid(leaf,1,2,Low?2:3,false,(u,v)=>{
                float q=u*2-1,w=.084f+.37f*Sin(.93f*PI*v);
                return center+size*(f*v+q*w*cross+axis*(.19f*v+.12f*q*q));
            });
        }
        for(int i=first;i<leaf.uv.Count;i++){
            var tex=leaf.uv[i];
            leaf.uv[i]=new(.375f+.15f*(tex.X-.375f),.31f+.346f*tex.Y);
        }
        BotanicalGrid(leaf,6,8,3,true,(u,v)=>center+size*(axis*(.24f*v)
            +(t*Cos(u*Tau)+side*Sin(u*Tau))*(.34f*Cos(1.56f*v))));
    }
}
