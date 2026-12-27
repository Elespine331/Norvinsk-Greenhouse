using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using V=System.Numerics.Vector3;
using static System.MathF;

namespace GreenhouseLab;

internal sealed partial class Room {
    private Material produceSkin;
    // Eight independent surfaces in a single batch. Back faces have their own
    // normals and tangent sign, so this works with the stock back-face culling.
    private const int CellW=128, CellH=256, GardenW=CellW*4, GardenH=CellH*2;
    private static float Sat(float t)=>Math.Clamp(t,0f,1f);
    private static float Ridge(float d,float scale){
        float a=Sat(1f-Abs(d)*scale);return a*a*(3-2*a);
    }
    private static Color32 ProduceRGB(V c,byte alpha=255)=>new(){
        r=(byte)Math.Clamp(c.X,0,255),g=(byte)Math.Clamp(c.Y,0,255),
        b=(byte)Math.Clamp(c.Z,0,255),a=alpha};
    private static (Color32[],Color32[],Color32[]) GardenMaps(){
        var coat=new Color32[GardenW*GardenH];
        var normal=new Color32[coat.Length];var gloss=new Color32[coat.Length];
        var relief=new float[coat.Length];
        var noise=new System.Random(72183);
        for(int tile=0;tile<8;tile++){
            int ox=tile%4*CellW,oy=tile/4*CellH;
            for(int j=0;j<CellH;j++)for(int i=0;i<CellW;i++){
                int idx=(oy+j)*GardenW+ox+i;
                float u=Sat((i-4f)/(CellW-9)),v=Sat((j-4f)/(CellH-9));
                float s=u*2-1,d=Abs(s),a=Tau*u,shade=.24f,h=0;
                float grain=noise.NextSingle()-.5f;
                float cell=Sin(42*v+3*Sin(13*u))*Cos(28*u+3*Sin(15*v));
                float crease=Sin(v*122+Cos(37*u)*1.7f)*Cos(54*u+Sin(v*63));
                V c;
                if(tile==4){ // waxy, ribbed skin, paler towards the blossom
                    float rib=Cos(11*a+.85f*Sin(11*v+a));
                    float stripe=Sat((rib+.17f*cell)*2)*(v*v);
                    float wart=Ridge(Sin(a*9+4*Sin(42*v)),4)*Ridge(Cos(67*v+2*Sin(14*a)),3);
                    c=V.Lerp(new V(33,62,26),new V(87,126,49),Sat(.12f+.58f*v+.105f*rib+.157f*stripe));
                    c+=new V(1.15f,1,.56f)*(grain*17+cell*7+39*wart+crease*4);
                    h=.31f*rib+.135f*grain+.88f*wart+.12f*crease;shade=.33f+.08f*wart;
                }else if(tile==5){
                    c=new V(114,139,55)+new V(Cos(a*7)*16+grain*11+v*12);
                    h=.18f*Cos(a*7)+grain*.09f;
                }else if(tile==6){
                    c=V.Lerp(new V(206,100,8),new V(255,223,69),v)+new V(12*Cos(a*4));
                    h=.27f*Cos(a*4);
                }else{
                    bool vine=tile==3;
                    // Secondary veins diverge upwards from a tapering midrib.
                    float p=(vine ? v/(1+.65f*d) : v-.23f*d-.09f*d*d)*6.25f;
                    p+=.03f*cell+.08f*s;
                    float mid=Ridge(s,1/(.026f+.118f*(1-v)*(1-v)));
                    float sec=Ridge(p-Round(p),8f+11*d)*(1-.35f*d);
                    float vein=Max(mid,sec*.62f);
                    float lace=Ridge(Sin(a*6+1.3f*Sin(p*5)+.38f*cell),3)*Ridge(p-Round(p),1.3f);
                    float rim=Max(Ridge(d-1,9),Ridge(v-1,15));
                    float light=Sat(.32f*v+.17f*d+.11f*cell+.05f*crease+.07f*grain);
                    c=tile switch{
                        0=>V.Lerp(new(53,105,37),new(172,205,70),light),
                        1=>V.Lerp(new(95,143,37),new(207,224,91),light),
                        2=>V.Lerp(new(89,122,35),new(118,38,55),Sat((v+.27f*d+.13f*cell-.39f)*2.6f)),
                        3=>V.Lerp(new(39,84,32),new(114,157,55),light),
                        _=>V.Lerp(new(62,121,48),new(167,193,83),light)};
                    c=V.Lerp(c,new V(202,220,130),Sat(.68f*vein+.15f*lace+.22f*rim));
                    c=(c+new V(12*grain+4*crease))*(.57f+.43f*Sat(v*2.1f)+.035f*cell);
                    h=.66f*mid+.37f*sec+.14f*lace+.27f*cell+.089f*crease+.05f*grain;
                    shade=.204f+.038f*cell+.05f*mid;
                }
                coat[idx]=ProduceRGB(c);relief[idx]=h;
                gloss[idx]=new Color32(){r=0,g=255,b=0,a=(byte)(shade*255)};
            }
        }
        for(int j=0;j<coat.Length;j++){
            int i=Math.Clamp(j,GardenW,coat.Length-GardenW-1);
            V n=V.Normalize(new V(relief[i-1]-relief[i+1],relief[i-GardenW]-relief[i+GardenW],1.44f));
            normal[j]=ProduceRGB((n+V.One)*127.5f);
        }
        return (coat,normal,gloss);
    }
    private HardwareBatch GardenBatch(){
        if(produceSkin==null){
            var (rgb,bump,smooth)=GardenMaps();
            Texture2D Tile(Color32[] pix,string name,bool linear){
                var t=Own(new Texture2D(GardenW,GardenH,TextureFormat.RGBA32,true,linear,false));
                t.name="GH produce "+name;t.filterMode=FilterMode.Trilinear;
                t.anisoLevel=4;t.mipMapBias=-.26f;t.wrapMode=TextureWrapMode.Clamp;
                t.SetPixels32((Il2CppStructArray<Color32>)pix,0);t.Apply(true,true);
                return t;
            }
            var m=Finish("produce",Color.white);
            m.mainTexture=Tile(rgb,"pigment",false);
            if(m.HasProperty("_BumpMap")){
                m.SetTexture("_BumpMap",Tile(bump,"relief",true));m.EnableKeyword("_NORMALMAP");
            }
            if(m.HasProperty("_MetallicGlossMap")){
                m.SetTexture("_MetallicGlossMap",Tile(smooth,"cuticle",true));m.EnableKeyword("_METALLICGLOSSMAP");
                if(m.HasProperty("_GlossMapScale"))m.SetFloat("_GlossMapScale",1f);
                if(m.HasProperty("_Temperature")&&m.HasProperty("_EmissionColor")){
                    m.SetColor("_EmissionColor",Color.black);m.EnableKeyword("_EMISSION");
                }
            }
            produceSkin=m;
        }
        return Batch(produceSkin);
    }
    private static V GardenOut(float a)=>new(Cos(a),0,Sin(a));

    // Parametric leaf or closed sweep. For a sweep, u increases about its
    // axis using a right-handed basis, so du cross dv points outwards.
    private static void BotanicalGrid(HardwareBatch b,int tile,int w,int h,bool closed,Func<float,float,V> point){
        var grid=new V[(w+1)*(h+1)];
        int stride=w+1;
        for(int j=0;j<=h;j++)for(int i=0;i<=w;i++)
            grid[i+j*stride]=point((float)i/w,(float)j/h);
        for(int side=1;side>=(closed?1:-1);side-=2){
            for(int j=0;j<=h;j++)for(int i=0;i<=w;i++){
                int k=i+j*stride;
                var du=grid[k+(i==w?(closed?1-w:0):1)]-grid[k+(i==0?(closed?w-1:0):-1)];
                var dv=grid[k+(j==h?0:stride)]-grid[k-(j==0?0:stride)];
                V n=V.Cross(du,dv);
                n=n.LengthSquared()<1e-20f?V.UnitY:V.Normalize(n);
                V t=du.LengthSquared()<1e-16f?V.UnitX:V.Normalize(du);
                float u=(tile%4*CellW+4.5f+(CellW-9)*(float)i/w)/GardenW;
                float v=(tile/4*CellH+4.5f+(CellH-9)*(float)j/h)/GardenH;
                int id=b.positions.Count;
                b.Put(grid[k],n*side,t,side,u,v);
                if(i>0&&j>0){
                    if(side>0)b.Quad(id-stride-1,id-stride,id,id-1);
                    else b.Quad(id-stride-1,id-1,id,id-stride);
                }
            }
        }
    }

    private void HydroLettuce(float x,float y,float z,int seed,float growth){
        if(!(growth>0))return;
        V basePoint=new(x,y,z);
        var rng=new System.Random(seed);
        var b=GardenBatch();
        float g=Sat(growth),size=(.085f+.915f*g)*(.934f+.066f*rng.NextSingle());
        float phase=rng.NextSingle()*Tau;
        int count=3+(int)(13*g+.5f);
        for(int k=0;k<count;k++){
            float depth=(float)k/Max(1,count-1);
            float a=phase+k*2.399963f+(rng.NextSingle()-.5f)*.25f;
            V f=GardenOut(a),side=V.Cross(f,V.UnitY);
            float spread=(.127f-.099f*depth)*(.915f+.14f*rng.NextSingle());
            float rise=(.080f+.133f*Sin(depth*2.04f))*(.929f+.109f*rng.NextSingle());
            float width=(.065f-.029f*depth)*(.91f+.17f*rng.NextSingle());
            float roll=(rng.NextSingle()-.5f)*.42f,warp=rng.NextSingle()*Tau;
            int tile=depth>.76f?1:(seed&3)==0?2:(k+seed)%3==0?7:0;
            BotanicalGrid(b,tile,4,7,false,(u,v)=>{
                float q=u*2-1,d=q*q,fold=Sin(PI*v),top=v*v;
                float frill=Sin(q*8.2f+warp+v*15.3f)*(.0046f+.0019f*Sin(q*11+warp))*(.42f*v+.58f*top)*(1-.48f*top*top);
                float blade=.037f+(.89f+.31f*v)*Sin(PI*Pow(v,1.36f)*.921f);
                float w=blade*width*q*(1+.13f*d*Sin(18*v+warp+q));
                float radial=spread*(.11f+.95f*Pow(v,1.54f))+.016f*fold
                           -(.004f+depth*.005f)*top*top-d*blade*.012f+frill*d;
                float height=rise*v+(.025f-.005f*depth)*fold
                            +(.013f*d-.008f*Abs(q))*blade+roll*w+frill;
                float offset=w+.008f*Sin(warp+3*v)*v;
                V horizontal=f*radial+side*offset;
                if(horizontal.LengthSquared()>.141f*.141f)horizontal=.141f*V.Normalize(horizontal);
                return basePoint+size*(horizontal+V.UnitY*Max(.0001f,height));
            });
        }
    }
    private static void Sprig(HardwareBatch b,V start,V end,float radius,float tip,int sides=6){
        var length=end-start;
        V axis=V.Normalize(length);
        var t=V.Normalize(V.Cross(axis,Abs(axis.Y)>.92f?V.UnitX:V.UnitY));
        V other=V.Cross(axis,t);
        BotanicalGrid(b,5,sides,1,true,(u,v)=>
            V.Lerp(start,end,v)+(radius+(tip-radius)*v)*(t*Cos(Tau*u)+other*Sin(Tau*u)));
    }
    private static void VineFlower(HardwareBatch b,V pos,V axis,float size,float angle){
        V t=V.Normalize(V.Cross(axis,V.UnitZ)),other=V.Cross(axis,t);
        for(int i=0;i<5;i++){
            float a=angle+i*Tau/5;
            var f=t*Cos(a)+other*Sin(a);
            var s=V.Cross(f,axis);
            BotanicalGrid(b,6,2,2,false,(u,v)=>{
                float q=u*2-1;
                return pos+size*(f*v+s*q*(.058f+.39f*Sin(v*PI*.94f))
                    +axis*(.49f*v+.11f*q*q));
            });
        }
    }
    private static void VinePickle(HardwareBatch b,V node,V f,float age,float phase){
        V down=-V.UnitY,side=V.Cross(down,f);
        float radius=.0042f+.0178f*age,len=.023f+.125f*age;
        V neck=node+f*(radius+.013f)-V.UnitY*.013f;
        Sprig(b,node,neck,.0024f,.003f);
        float curve=Sin(phase)*.014f;
        BotanicalGrid(b,4,12,11,true,(u,v)=>{
            float a=Tau*u;
            V ctr=neck+(down*len+side*curve)*v+f*(.006f+.011f*age)*Sin(v*PI);
            float r=radius*(1+.031f*Sin(6*a+.39f*Sin(5*v))+.013f*Cos(a*5+phase+7*v))
                    *(.049f+.95f*Pow(Max(0,Sin(PI*v)),.113f))*(.89f+.17f*v);
            return ctr+r*(Cos(a)*f+Sin(a)*side);
        });
        var blossom=neck+down*len+side*curve;
        VineFlower(b,blossom,down,.0036f+.007f*(1-age),phase);
    }

    private void HydroVine(float x,float y,float z,int seed,float growth,float fruitSet=1f){
        if(!(growth>0))return;
        V foot=new(x,y,z);
        var b=GardenBatch();var rng=new System.Random(seed);
        float g=Sat(growth),phase=Tau*rng.NextSingle();
        float tall=(.062f+.976f*g)*(.957f+.043f*rng.NextSingle());
        int nodes=2+(int)(g*9+.5f);
        V Stalk(float t)=>foot+V.UnitY*(t*tall)
                    +GardenOut(phase+t*4.8f*PI)*(.0095f+.002f*Sin(t*18.1f));
        // A continuous helical main stem, following the suspended string.
        BotanicalGrid(b,5,7,nodes*4,true,(u,t)=>Stalk(t)
                     +GardenOut(-u*Tau)*(.0048f-.003f*t)*(.6f+.4f*g));
        for(int k=0;k<nodes;k++){
            float t=(k+.72f)/nodes;
            var node=Stalk(t);
            float a=phase+k*2.39f+(rng.NextSingle()-.5f)*.49f;
            V f=GardenOut(a),side=V.Cross(f,V.UnitY);
            float scale=(.19f+.81f*g)*(.90f+.1f*rng.NextSingle())
                        *(1-.64f*Sat((t-.72f)*3.5f));
            var stem=node+scale*(f*.061f+V.UnitY*.032f);
            Sprig(b,node,stem,.0026f,.0018f);
            float bend=(rng.NextSingle()-.5f)*.18f;
            BotanicalGrid(b,3,6,6,false,(u,v)=>{
                float q=2*u-1,d=Abs(q);
                // Broad basal lobes, projecting points at the lateral veins
                // and a folded, narrowing tip.
                float lobe=.37f+.76f*Sin(PI*(.12f+.88f*v));
                float w=q*(.073f*lobe*(1-.93f*v*v))*(1+.10f*Sin(25*v+4*q)*Sat(v*4));
                float notch=.015f*Sin(d*PI*.76f)*Sat(1-3*v);
                float along=v*.135f-notch+.005f*Sin(9.3f*d)*Sin(PI*v);
                float yLeaf=.016f*Sin(PI*v)-.066f*v*v
                          -.023f*d*d*lobe+.0028f*Cos(v*17+q*6+a)*d+bend*w;
                return stem+scale*(f*along+side*w+V.UnitY*yLeaf);
            });
            if(k%3==2&&g>.27f){
                // Curled tendrils alternate between the main vine and its petioles.
                var last=node;
                for(int j=1;j<=15;j++){
                    float u=j/15f;
                    V p=node+scale*(V.UnitY*(.046f*u)+side*(.026f*u+.008f*Sin(12*u))
                                  +f*.008f*(1-Cos(12*u)));
                    Sprig(b,last,p,.00086f,.00069f,4);
                    last=p;
                }
            }
            if(g>.46f && fruitSet>0 && t>.215f && t<.89f){
                float age=Sat((Min(g,fruitSet)-.44f-(t-.17f)*.48f)*3.8f);
                // Fruit hangs between the rays of the two lower petioles.
                V outwards=GardenOut(a-.72f+.075f*Sin(phase+4.23f*k));
                var bud=node+outwards*.039f+V.UnitY*.005f;
                Sprig(b,node,bud,.0025f,.0018f);
                if(k%2==0&&age>.04f)VinePickle(b,bud,outwards,age*(.914f+.086f*Cos(k*3.37f+phase)),a);
                else VineFlower(b,bud,V.Normalize(outwards-.5f*V.UnitY),.015f,a);
            }
        }
    }
}
