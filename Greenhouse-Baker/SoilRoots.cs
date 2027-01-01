using V=System.Numerics.Vector3;
using static System.MathF;

namespace GreenhouseBaker;

internal sealed partial class Plot {
    private void SoilRoots(float center,int slot,int crop,float g){
        var rng=new Random(1553+slot*97+crop*211);
        float R()=>rng.NextSingle()-.5f;
        bool garlic=crop==9;
        int cols=garlic?3:4;
        // Roots sit on the ridges between the drippers. Keep the rear row
        // clear of the valve handles, including the mirrored Low layouts.
        for(int j=0;j<3;j++)for(int i=0;i<cols;i++){
            float x=center+(i-(cols-1)*.5f)*(.60f/cols)+.013f*R();
            float z=15.333f+j*.169f+.016f*R();
            var foot=new V(x,.964f,z);
            float size=.933f+.132f*R(),angle=Tau*rng.NextSingle();
            float root=Sat((g-.38f)/.62f)*size;
            if(garlic)Garlic(foot,g*size,root,angle,j==2);
            else Radish(foot,g*size,root,angle);
        }
    }

    private void Garlic(V foot,float t,float root,float phase,bool rear){
        var leaf=Batch(0);
        V up=V.UnitY,basePt=foot+up*.019f;
        if(root>0){
            // Six ridged cloves converge into a narrow, papery neck.
            BotanicalGrid(Batch(10),5,24,12,true,(u,v)=>{
                float a=phase-Tau*u;
                float rib=Cos(6*(a-phase)+.47f*v);
                float clove=1+.114f*rib-.037f*Cos(12*(a-phase)+.94f*v);
                float bulb=Pow(Max(.001f,Sin(PI*v)),.59f)*(1-.94f*Sat((v-.45f)*2.18f));
                float r=.038f*root*(clove*bulb+.17f*v*v);
                return basePt+GardenOut(a)*r+up*(root*(.095f*v-.032f+.0015f*Sin(3*a)*bulb));
            });
        }
        V crown=basePt+up*(.082f*t);
        Sprig(leaf,foot,crown,.009f*t,.0046f*t,8);
        // Opposite, folded straps rise out of overlapping sheaths. The
        // oldest blades arch away from the upright central spear.
        int count=2+(int)(7*t+.5f);
        float fan=rear?.24f*Sin(phase):phase;
        for(int k=0;k<count;k++){
            float age=(float)k/(count-1);
            float a=fan+k*PI+.25f*Sin(phase+2.3f*k);
            V f=GardenOut(a),side=V.Cross(up,f),start=crown-up*(.022f*t*(1-age));
            float span=(.096f-.076f*age)*t;
            float lift=t*(.112f+.209f*age+.023f*Sin(phase+3*k));
            float bend=(.117f-.095f*age)*t;
            float width=t*(.0114f-.0063f*age),twist=.61f*Cos(phase+k);
            BotanicalGrid(leaf,k%3==1?7:0,Low?2:4,10,false,(u,v)=>{
                float q=2*u-1;
                float w=width*(.4f+.62f*Sin(.81f*PI*v))*(1-.969f*v*v*v);
                V curve=f*(span*v*(.27f+.73f*v))+up*(lift*v+bend*Sin(PI*v));
                V normal=V.Normalize(up*(span*(.27f+1.46f*v))-f*(lift+bend*PI*Cos(PI*v)));
                return start+curve+side*(w*q+.009f*twist*t*v*v)
                    +normal*(w*(.41f*Abs(q)+twist*q*v));
            });
        }
    }

    private void Radish(V foot,float t,float root,float phase){
        var leaf=Batch(0);
        V up=V.UnitY,center=foot+up*.019f;
        float radius=.036f*root;
        if(root>0){
            BotanicalGrid(Batch(11),6,16,10,true,(u,v)=>{
                float p=PI*(.009f+.982f*v),a=phase-Tau*u;
                float r=Sin(p)*(1+.025f*Cos(3*a+.48f*v)-.042f*Cos(p));
                return center+radius*(GardenOut(a)*r-up*(.965f*Cos(p)));
            });
        }
        V heart=center+up*(.89f*radius);
        Sprig(leaf,foot,heart,.0044f*t,.005f*t,5);
        int n=2+(int)(6*t+.5f);
        for(int k=0;k<n;k++){
            float d=(float)k/(n-1),a=phase+k*2.39996f;
            V f=GardenOut(a),side=V.Cross(up,f);
            V petiole=heart+t*(up*(.031f+.021f*d)+f*(.025f-.019f*d));
            Sprig(leaf,heart,petiole,.0029f*t,.0016f*t,5);
            float spread=(.052f-.037f*d)*t,lift=(.036f+.078f*d+.009f*Sin(3*a))*t;
            float width=(.025f+.004f*Cos(a))*(1-.24f*d)*t;
            // A large terminal lobe and two smaller basal pairs.
            BotanicalGrid(leaf,d>.83f?1:k%2==0?7:0,Low?2:4,12,false,(u,v)=>{
                float q=2*u-1,s=Sin(v*PI);
                float lobes=1-.64f*Ridge(v-.25f,10)-.49f*Ridge(v-.50f,9);
                float w=width*(.033f+Pow(Max(0,s),.63f)*(.36f+.98f*v)*lobes);
                float curl=w*(q*.27f*Cos(a)+q*q*(.25f+.075f*Sin(27*v+a)));
                return petiole+f*(spread*v-.22f*w*q*q)+side*(w*q+.0041f*t*s*Cos(a))
                    +up*(lift*v+.024f*t*s+curl);
            });
        }
    }
}
