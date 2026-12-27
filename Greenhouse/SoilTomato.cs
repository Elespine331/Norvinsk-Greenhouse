using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using V=System.Numerics.Vector3;
using static System.MathF;

namespace GreenhouseLab;

internal sealed partial class Room {
    // One 256² colour atlas for all six plants. Reuse the existing produce
    // atlas, leaf normal map and cuticle smoothness for all green surfaces.
    private static Color32[] CherryMap(){
        var result=new Color32[256*256];
        var rng=new System.Random(19007);
        V[] hues={new(174,46,27),new(207,81,30),new(218,141,43),new(141,159,56)};
        for(int j=0;j<256;j++)for(int i=0;i<256;i++){
            int tile=i/64;
            float a=Tau*Sat((i%64-2)/59f),v=Sat((j%128-2)/123f),n=rng.NextSingle()-.5f;
            float flick=Sin(a*7+Sin(v*18))*Sin(v*27+a*2);
            V c;
            if(j<128){
                float stripe=Cos(5*a+.29f*Sin(v*5));
                float polar=Sat((v-.72f+.059f*stripe+.018f*flick)*3.6f);
                float blush=Sat((v-.24f)*.65f+.05f*flick);
                c=V.Lerp(hues[tile],new V(110,125,36),polar*polar*(tile==0?.38f:.85f));
                c+=new V(8,21,2)*blush+new V(4*stripe+n*8+flick*2);
                // Blossom scar, warm bottom and darker green shoulders.
                c*=.83f+.17f*Sin(v*PI);
                c=V.Lerp(c,new V(78,51,26),Sat((.043f-v)*40));
            }else{
                float fiber=Sin(a*19+Sin(v*9)*.57f);
                c=tile==0?new V(150,117,74)+new V(fiber*14+n*17+5*flick)
                         :new V(67,80,72)+new V(fiber*5+n*7);
            }
            result[i+j*256]=ProduceRGB(c);
        }
        return result;
    }
    private Material cherrySkin;
    private HardwareBatch CherryBatch(){
        if(cherrySkin==null){
            var map=Own(new Texture2D(256,256,TextureFormat.RGBA32,true,false,false));
            map.name="GH cherry skins";map.filterMode=FilterMode.Trilinear;
            map.wrapMode=TextureWrapMode.Clamp;map.anisoLevel=4;
            map.SetPixels32((Il2CppStructArray<Color32>)CherryMap(),0);map.Apply(true,true);
            cherrySkin=Finish("tomato",Color.white);
            cherrySkin.mainTexture=map;
            if(cherrySkin.HasProperty("_Glossiness"))cherrySkin.SetFloat("_Glossiness",.345f);
        }
        return Batch(cherrySkin);
    }

    private void SoilTomato(float x,float y,float z,int seed,float t,float fruitSet=1f){
        if(!(t>0))return;
        var leaf=GardenBatch();
        // A seedling has no stakes or fruit. An empty material batch cannot
        // be uploaded to the Unity mesh builder.
        var cherry=t>.32f?CherryBatch():null;
        var rng=new System.Random(seed);
        V foot=new(x,y,z),up=V.UnitY;
        float g=Sat(t),scale=.954f+.045f*rng.NextSingle();
        float height=(.026f+.452f*g)*scale;
        float phase=(rng.NextSingle()-.5f)*.56f;
        var stick=GardenOut(2.38f+phase);
        V Axis(float h)=>foot+up*(h*height)+GardenOut(h*10f+phase)*(.0036f*g*h);
        BotanicalGrid(leaf,5,7,15,true,(u,v)=>Axis(v)
            +GardenOut(-u*Tau)*((.0016f+.0031f*g)*(1-.731f*v)));
        if(g>.32f){
            // Split cane, cinched webbing loop, and short free end.
            V post=foot+stick*.018f;
            BotanicalGrid(cherry,4,7,1,true,(u,v)=>post+up*(v*.463f*scale)+GardenOut(-u*Tau)*.0044f);
            BotanicalGrid(cherry,4,7,1,true,(u,v)=>post+up*((.463f+.001f*v)*scale)+GardenOut(-u*Tau)*(.0044f-.00425f*v));
            for(int i=0;i<2;i++){
                float h=i==0?.128f:.298f;
                if(height<h+.02f)continue;
                V a=Axis(h/height),d=(post+up*h)-a;
                var f=V.Normalize(d);var side=V.Cross(up,f);
                BotanicalGrid(cherry,5,12,1,true,(u,v)=>a+d*.49f+
                    f*(Cos(u*Tau)*(.5f*d.Length()+.0054f))+side*(Sin(u*Tau)*.0064f)+up*((v-.5f)*.006f));
                BotanicalGrid(cherry,5,1,1,false,(u,v)=>a+side*(.0057f+.014f*u)
                    +f*(.003f-.006f*u)+up*((v-.5f)*.006f-.004f*u));
            }
        }
        // A rachis has two opposite pairs of lateral leaflets and one
        // terminal leaflet. Different nodal angles leave room for each truss.
        ReadOnlySpan<float> levels=[.107f,.172f,.236f,.306f,.37f,.478f,.555f,.630f,.74f,.810f,.902f,.979f];
        ReadOnlySpan<float> angles=[.68f,3.31f,-1.29f,1.72f,2.82f,3.79f,.46f,1.62f,-.28f,3.41f,.97f,-1.75f];
        int branches=2+(int)(10*g+.5f);
        for(int k=0;k<branches;k++){
            float h=levels[k]+(1-g)*.78f*((k+.65f)/branches-levels[k]);
            float a=phase+angles[k]+(rng.NextSingle()-.5f)*.39f;
            var f=GardenOut(a);var side=V.Cross(f,up);
            V basePt=Axis(h);
            float size=(.13f+.87f*g)*(.855f+.161f*rng.NextSingle())*(1-.56f*Sat((h-.73f)*3.5f));
            float roll=(rng.NextSingle()-.5f)*.57f;
            V Point(float v)=>basePt+size*(f*(.098f*v)+up*(.036f*v+.013f*Sin(PI*v))+side*(.009f*roll*v*v));
            Sprig(leaf,basePt,Point(.59f),.00213f*size,.00136f*size,5);
            Sprig(leaf,Point(.59f),Point(1),.00136f*size,.00072f*size,5);
            for(int l=0;l<5;l++){
                bool end=l==4;float s=l%2==0?1:-1;
                float q=end?1f:(l<2?.37f:.695f)+.023f*s;
                V origin=Point(q);
                var forward=end?f:GardenOut(a+s*(l<2?1.28f:.93f));
                V width=V.Cross(forward,up);
                float len=(end?.068f:l<2?.052f:.061f)*size;
                float warp=roll+.24f*Sin(a+q*5+s);
                BotanicalGrid(leaf,h>.83f?0:3,2,6,false,(u,v)=>{
                    float p=2*u-1;
                    float blade=.014f+.395f*Pow(Max(0,Sin(PI*v)),.71f)*(1+.19f*Cos(6*PI*v+p*1.3f));
                    float drop=(.12f+.13f*q+.09f*Cos(a+s+q))*(end?1.14f:.83f);
                    float lift=.102f*Sin(v*PI)-drop*v*v-.29f*p*p*blade+warp*p*blade;
                    return origin+len*(forward*(v-.089f*blade*p*p)+width*(blade*p+.053f*Sin(v*PI)*s)+up*lift);
                });
            }
        }
        if(g<.43f || fruitSet<=0)return;
        for(int i=0;i<2;i++){
            float progress=Sat((MathF.Min(g,fruitSet)-.43f-.135f*i)*2.31f);
            if(progress<=0)continue;
            float arc=Cos(seed*2.82f+3.14f*i);
            float a=phase+(i==0?-.085f:-1.71f)+arc*.09f;
            V f=GardenOut(a),side=V.Cross(f,up),baseNode=Axis(i==0?.445f:.755f);
            float reach=(.37f+.63f*progress)*scale*(1+.049f*arc);
            V prev=baseNode;
            for(int j=0;j<(arc>.72f?3:4);j++){
                int sign=j%2==0?1:-1;
                V bud=baseNode+reach*(f*(.058f+.024f*j)+up*(.017f-.007f*j-(.0033f+.0014f*arc)*j*j)
                         +side*(.006f*Sin(1.1f*j+a)));
                Sprig(leaf,prev,bud,.00185f,.00152f,5);prev=bud;
                V neck=bud+reach*(side*(.023f*sign)-up*(.013f+.002f*j));
                Sprig(leaf,bud,neck,.00148f,.00179f,5);
                float age=Sat((progress-.29f-.048f*j)*1.92f);
                if(age<.07f){
                    VineFlower(leaf,neck,V.Normalize(side*sign+f-up*.68f),.009f,a);
                    continue;
                }
                float r=(.0042f+.0156f*age)*(.99f-.073f*j+.035f*Cos(j+a));
                int shade=Math.Clamp((int)((1-progress)*5.82f+j*.627f+i*1.055f+arc*.49f),0,3);
                V center=neck-up*(r*.946f);
                BotanicalGrid(cherry,shade,12,8,true,(u,v)=>{
                    float p=PI*(.004f+.992f*v),s=Sin(p);
                    float lobe=1+.026f*Cos(u*5*Tau)*v+.012f*Sin(u*Tau*2);
                    return center+r*(GardenOut(a-Tau*u)*(s*lobe)-up*(Cos(p)*.968f));
                });
                // Five recurved sepals lie across the shoulder.
                for(int j2=0;j2<5;j2++){
                    V tip=GardenOut(a+j2*Tau/5);
                    var across=V.Cross(tip,up);
                    BotanicalGrid(leaf,5,1,2,false,(u,v)=>
                        neck+r*(tip*(v*.835f)+across*((2*u-1)*(.156f-.143f*v))
                            +up*(-.006f-.275f*v+.17f*v*v)));
                }
            }
        }
    }
}

