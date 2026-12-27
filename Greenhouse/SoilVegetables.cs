using UnityEngine;
using V=System.Numerics.Vector3;
using static System.MathF;

namespace GreenhouseLab;
internal sealed partial class Room {
    // Reuse the vein, normal and specular atlas. Vary bulb skins and waxy
    // foliage per species, not per plant. All instances share a single draw.
    readonly Dictionary<int,Material> tuberSkins=new();
    private HardwareBatch Bulb(int crop){
        if(!tuberSkins.TryGetValue(crop,out var skin)){
            skin=Own(new Material(produceSkin));
            skin.name="GH soil crop "+crop;
            Color tint=crop switch{
                1=>new Color(.72f,.124f,.275f),
                4=>new Color(1.74f,.6f,.066f),
                5=>new Color(1.04f,.87f,.48f),
                _=>new Color(.73f,.88f,1.19f)
            };
            if(skin.HasProperty("_Color"))skin.SetColor("_Color",tint);
            if(skin.HasProperty("_BaseColor"))skin.SetColor("_BaseColor",tint);
            tuberSkins.Add(crop,skin);
        }
        return Batch(skin);
    }
    private void SoilVegetables(float center,int slot,int crop,float g){
        var leaf=GardenBatch();
        var rng=new System.Random(1201+47*slot+523*crop);
        float R()=>rng.NextSingle()-.5f;
        V up=V.UnitY;
        int cols=crop switch{2=>1,3=>2,1=>2,4=>4,_=>3};
        int rows=crop switch{2=>1,3=>2,1=>2,_=>3};
        for(int j=0;j<rows;j++)for(int i=0;i<cols;i++){
            float x=center+(i-(cols-1)*.5f)*(.568f/cols)+R()*.032f;
            float z=(rows==3?15.318f+j*.249f:rows==2?15.352f+j*.329f:15.592f)+R()*.038f;
            float t=g*(.934f+R()*.19f);
            float phase=(j*cols+i)*2.4f+R()*.71f;
            V foot=new(x,.962f,z);
            void Blade(V start,float yaw,float r,float height,float width,float bend,int tile,int steps=6){
                V f=GardenOut(yaw),side=V.Cross(up,f);
                float roll=R()*.69f,turn=R()*.53f,offset=phase*.73f;
                BotanicalGrid(leaf,tile,steps==3?2:4,steps,false,(u,v)=>{
                    float q=u*2-1;
                    float s=Pow(Max(.0001f,Sin(PI*v)),.635f)*(.69f+.52f*v);
                    float w=width*s*(1+.075f*Sin(v*35+q+offset));
                    return start+f*(r*v-.24f*w*q*q)+side*(q*w+turn*width*v*v)
                        +up*(height*v+bend*Sin(PI*v)+w*(roll*q+.19f*q*q+.044f*Cos(24*v+offset)*q*q));
                });
            }
            if(crop==2){
                // Cupped leaves wrap progressively tighter around the heart.
                int n=5+(int)(23*t);
                for(int k=0;k<n;k++){
                    float d=k/(float)n,angle=phase+k*2.39996f;
                    V f=GardenOut(angle),side=V.Cross(up,f);
                    float h=(.095f+.23f*d)*t,span=(.25f-.162f*d)*t;
                    float w=(.132f-.049f*d)*t,fold=.078f*t*d;
                    float curl=Sat((d-.12f)*2.7f);
                    BotanicalGrid(leaf,d>.75f?1:k%4==0?3:0,8,12,false,(u,v)=>{
                        float q=2*u-1;
                        float a=Pow(Max(.0001f,Sin(PI*v)),.585f)*(.78f+.57f*v);
                        float wave=.005f*t*Sin(v*32+q*6+angle)*q*q;
                        float wide=w*a*(1+.039f*Cos(v*37+angle));
                        return foot+up*(h*v+.045f*t*Sin(v*PI)+q*q*a*.03f*t+wave)
                            +f*(span*v*(1-curl*v*v)+fold*Sin(PI*v)-q*q*wide*.44f)
                            +side*(q*wide+.011f*t*Sin(v*4+angle));
                    });
                }
                continue;
            }
            if(crop is 1 or 4 or 5){
                float size=Sat((t-.32f)*1.58f);
                float radius=(crop==1?.056f:crop==5?.044f:.022f)*size;
                if(radius>.0001f){
                    float top=radius*(crop==5?1.55f:crop==4?1.8f:1.04f);
                    var skin=Bulb(crop);
                    BotanicalGrid(skin,crop==4?6:1,16,10,true,(u,v)=>{
                        float a=-u*Tau;
                        float broad=Pow(Max(.0001f,Sin(PI*v)),crop==1?.59f:.78f);
                        if(crop==5)broad=broad*(1-.27f*v)+.14f*v;
                        if(crop==4)broad=Sat((1-v)*3)*(.43f+.58f*v);
                        return foot+up*(-.025f+(.025f+top)*v)+GardenOut(a)*(radius*broad*(1+.031f*Sin(8*a+v)));
                    });
                    foot+=up*(top-.009f);
                }
            }
            if(crop==1){
                for(int k=0;k<4+(int)(6*t);k++){
                    float a=phase+k*2.4f;
                    V stalk=foot+t*(up*(.06f+R()*.034f)+GardenOut(a)*.045f);
                    Sprig(t>.43f?Bulb(1):leaf,foot,stalk,.005f*t,.003f*t,5);
                    Blade(stalk,a,(.081f+.093f*R())*t,(.127f+R()*.175f)*t,.059f*t,.042f*t,k%3==0?2:3,9);
                }
            }else if(crop==5){
                for(int k=0;k<3+(int)(5*t);k++){
                    V f=GardenOut(phase+k*2.3999f);
                    float bend=(.035f+.107f*(.5f+R()))*t;
                    float h=(.273f+.13f*R())*t;
                    float slump=g>=.99f&&k%2==0?.18f:0;
                    BotanicalGrid(leaf,5,6,7,true,(u,v)=>foot+f*(bend*v*v+.006f*t)
                        +up*(h*v-slump*v*v*v)+GardenOut(-Tau*u)*(.009f*t*(1-.98f*v*v)));
                }
            }else if(crop==3){
                for(int k=0;k<3;k++){
                    float angle=phase+k*2.1f;
                    V top=foot+(GardenOut(angle)*.079f+up*(.335f+R()*.17f))*t;
                    Sprig(leaf,foot,top,t*.0045f,t*.0017f);
                    for(int m=0;m<3+(int)(5*t);m++){
                        float a=angle+m*2.4f;
                        V basePt=V.Lerp(foot,top,.25f+m*.095f);
                        V d=GardenOut(a)*.091f*t+up*.038f*t;
                        Sprig(leaf,basePt,basePt+d,.0016f*t,.0007f*t,4);
                        foreach(int side in new[]{-1,1})Blade(basePt+d*.61f,a+side*1.03f,.060f*t,.015f*t,.021f*t,.013f*t,m==0?1:3);
                        Blade(basePt+d,a,.066f*t,.014f*t,.025f*t,.017f*t,0);
                    }
                    if(g>=.75f&&g<1f)for(int petal=0;petal<5;petal++)
                        Blade(top,angle+petal*1.2566f,.015f,.006f,.007f,.001f,6,3);
                }
            }else{
                // More open, divided fronds for carrots, fine feathery
                // sprays and longer green stalks for dill.
                bool dill=crop==6;
                int n=2+(int)((dill?2:3)*t+.45f);
                for(int k=0;k<n;k++){
                    float a=phase+k*2.4f;
                    V tip=foot+(up*((dill?.335f:.225f)+R()*.137f)+GardenOut(a)*(.094f+R()*.086f))*t;
                    Sprig(leaf,foot,tip,.0024f*t,.0006f*t,4);
                    int nodes=2+(int)(5*t);
                    for(int m=0;m<nodes;m++){
                        float reach=1-.085f*m;
                        V joint=V.Lerp(foot,tip,.37f+.57f*m/(nodes-1));
                        foreach(int side in new[]{-1,1}){
                            float yaw=a+side*(1.17f+R()*.32f);
                            V limb=(GardenOut(yaw)*.047f+up*.043f)*reach*t;
                            Sprig(leaf,joint,joint+limb,.001f*t,.00042f*t,3);
                            int sub=t<.36f?2:t<.7f?3:4;
                            for(int l=0;l<sub;l++){
                                float shift=(l%2==0?1:-1)*.95f;
                                V basePt=joint+limb*(.23f+l*.75f/(sub-1));
                                if(dill){
                                    V end=basePt+(GardenOut(yaw+shift)*.023f+up*.033f)*t;
                                    Sprig(leaf,basePt,end,.00088f*t,.00014f*t,3);
                                }else Blade(basePt,yaw+shift,.022f*t,.018f*t,.006f*t,.003f*t,l%3==0?7:0,3);
                            }
                        }
                    }
                }
            }
        }
    }
}