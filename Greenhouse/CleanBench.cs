using UnityEngine;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // A recovered laminar-flow bench. All hardware belongs to the preview
    // assembly. The sole collision volume is the folded stainless worktop.
    private void CleanBench(){
        const float x=11.085f,deck=.913f;
        Material Coat(Material source,string name,Color color,float gloss){
            var m=Own(new Material(source){name="GH bench "+name});
            if(m.HasProperty("_Color"))m.SetColor("_Color",color);
            if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",color);
            if(m.HasProperty("_GlossMapScale"))m.SetFloat("_GlossMapScale",gloss);
            if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",.36f*gloss);
            return m;
        }
        var inox=Finish("brushed inox",Color.white);
        var white=Coat(tank,"warm enamel",new(1.25f,1.32f,1.44f),1.24f);
        var blue=Coat(tank,"lab blue",new(.14f,.50f,1.07f),1.32f);
        var satin=Coat(inox,"brushed stainless",new(.623f,.692f,.76f),.92f);

        // Extruded returns with clipped and swept edges. Each side wall is
        // filled strip by strip, even on the concave reveal under the canopy.
        void Cheek(Material mat,float sx,float width,float rear,params (float y,float front)[] cuts){
            var b=Batch(mat);
            void Flat(V a,V d,V e,V f,V outside){
                V n=V.Normalize(V.Cross(d-a,e-a));
                if(V.Dot(n,outside)<0)n=-n;
                var t=V.Normalize(V.Cross(n,MathF.Abs(n.Y)>.9f?V.UnitZ:V.UnitY));
                int k=b.positions.Count;
                void Add(V p)=>b.Put(p,n,t,1,V.Dot(t,p),V.Dot(V.Cross(n,t),p));
                Add(a);Add(d);Add(e);Add(f);
                if(V.Dot(V.Cross(d-a,e-a),n)>0)b.Quad(k,k+1,k+2,k+3);
                else b.Quad(k,k+3,k+2,k+1);
            }
            float l=sx-width*.5f,r=sx+width*.5f;
            for(int j=0;j<cuts.Length;j++){
                var (y,z)=cuts[j];
                if(j==0||j==cuts.Length-1)
                    Flat(new(l,y,z),new(r,y,z),new(r,y,rear),new(l,y,rear),j==0?-V.UnitY:V.UnitY);
                if(j==0)continue;
                var (py,pz)=cuts[j-1];
                Flat(new(l,py,pz),new(l,y,z),new(r,y,z),new(r,py,pz),-V.UnitZ);
                Flat(new(l,py,rear),new(l,y,rear),new(r,y,rear),new(r,py,rear),V.UnitZ);
                foreach(float u in new[]{l,r})
                    Flat(new(u,py,pz),new(u,y,z),new(u,y,rear),new(u,py,rear),u==l?-V.UnitX:V.UnitX);
            }
        }
        void Fastener(float cx,float y,float z){
            Fix(new(cx,y,z),Vector3.back,.0068f,2);
        }
        // Tapered feet, side storage pedestals and free knee clearance.
        foreach(int sign in new[]{-1,1}){
            float cx=x+sign*.79f;
            foreach(float xx in new[]{cx-.164f,cx+.164f})
                foreach(float zz in new[]{15.778f,16.149f}){
                    Tube(new(xx,0,zz),new(xx,.024f,zz),.038f,dark,14);
                    Sleeve(new(xx,.022f,zz),new(xx,.117f,zz),.017f,0);
                    HexUnion(new(xx,.067f,zz),new(xx,.086f,zz),.024f,metal);
                }
            Form(cx,15.975f,.25f,.302f,.028f,satin,true,(.098f,-.012f),(.108f,0),(.83f,0),(.848f,-.008f));
            float[] seams=sign<0?[.134f,.462f,.648f,.821f]:[.134f,.648f,.821f];
            for(int j=1;j<seams.Length;j++){
                float a=seams[j-1],b=seams[j],h=b-.058f;
                Form(cx,15.663f,.237f,.022f,.013f,white,true,
                     (a,-.006f),(a+.006f,0),(b-.016f,0),(b-.011f,-.006f));
                Box("pull recess",new(cx,h,15.639f),new(.285f,.049f,.008f),satin);
                foreach(float u in new[]{cx-.112f,cx+.112f}){
                    Sleeve(new(u,h,15.636f),new(u,h,15.629f),.014f,5);
                    Tube(new(u,h,15.63f),new(u,h,15.607f),.009f,metal,16);
                }
                Sleeve(new(cx-.126f,h,15.607f),new(cx+.126f,h,15.607f),.011f,5);
            }
            if(sign>0)for(int j=0;j<5;j++)
                Box("compressor slot",new(cx,.196f+.024f*j,15.639f),new(.291f,.011f,.007f),satin);
        }
        Tube(new(x-.579f,.186f,16.177f),new(x+.579f,.186f,16.177f),.033f,satin,16);
        Box("clean bench apron",new(x,.789f,15.749f),new(1.112f,.123f,.079f),satin);
        Box("clean bench deck",new(x,.880f,15.951f),new(2.174f,.066f,.754f),inox,true);
        Tube(new(x-1.066f,.887f,15.576f),new(x+1.066f,.887f,15.576f),.0085f,satin,12);
        Box("stainless liner",new(x,1.405f,16.261f),new(2.108f,.993f,.138f),satin);
        // Two folded return air slots across the back of the work surface.
        foreach(float y in new[]{1.032f,1.786f}){
            Box("air return",new(x,y,16.187f),new(1.83f,.145f,.022f),dark);
            for(int i=-3;i<=3;i++)
                Cheek(metal,x,1.811f,16.18f,(y+i*.019f-.004f,16.159f),(y+i*.019f+.004f,16.17f));
            foreach(float u in new[]{x-.54f,x,x+.54f})
                Box("return grille divider",new(u,y,16.17f),new(.021f,.142f,.029f),satin);
        }
        foreach(int side in new[]{-1,1}){
            float u=x+side*1.021f;
            Cheek(white,u,.106f,16.304f,(deck-.001f,15.617f),(.966f,15.617f),(1.009f,15.639f),
                (1.357f,15.982f),(1.398f,16.011f),(1.452f,16.019f),(1.624f,16.019f),
                (1.689f,16.004f),(1.738f,15.968f),(1.884f,15.716f),(1.930f,15.685f));
            Tube(new(u,1.005f,15.633f),new(u,1.361f,15.985f),.011f,blue,12);
            Fastener(u,1.55f,16.019f);
            Fastener(u,.946f,15.617f);
            Tube(new(u,1.723f,15.991f),new(u,1.883f,15.719f),.008f,satin,12);
        }
        // Front service fascia. The uninterrupted centre accepts the retrofit
        // number plate at (11.085, 2.125, 15.600) from the room's signage pass.
        var fascia=Coat(tank,"powder coated service cover",new(.81f,.91f,1.01f),.71f);
        Form(x,15.965f,1.083f,.362f,.043f,fascia,true,
            (1.897f,-.034f),(1.904f,-.021f),(1.941f,-.002f),(1.954f,0),(2.213f,0),(2.229f,-.003f),(2.248f,-.026f));
        Form(x,15.965f,1.084f,.363f,.044f,blue,false,
            (1.958f,-.003f),(1.961f,.001f),(1.991f,.001f),(1.994f,-.003f));
        foreach(int side in new[]{-1,1}){
            foreach(float y in new[]{2.027f,2.194f})Fastener(x+side*.992f,y,15.603f);
            float u=x+side*.72f;
            if(side<0){
                Box("rocker recess",new(u,2.106f,15.599f),new(.356f,.126f,.021f),satin);
                for(int j=0;j<4;j++){
                    float a=u-.1185f+.079f*j;
                    Box("rocker surround",new(a,2.097f,15.586f),new(.052f,.078f,.012f),dark);
                    MountedBox("sealed rocker",new(a,2.097f,15.578f),new(.039f,.062f,.016f),j==0?valve:blue)
                        .localRotation=Quaternion.Euler(j<2?8:-8,0,0);
                    Tube(new(a,2.15f,15.591f),new(a,2.15f,15.581f),.008f,j==0?edging:metal,12);
                }
            }else{
                // Spring clasps retaining the removable prefilter cartridge.
                foreach(float xx in new[]{u-.129f,u+.129f}){
                    Box("filter latch",new(xx,2.12f,15.599f),new(.058f,.128f,.028f),satin);
                    Tube(new(xx-.036f,2.144f,15.579f),new(xx+.036f,2.144f,15.579f),.01f,pipe,12);
                    Box("filter toggle",new(xx,2.109f,15.58f),new(.039f,.079f,.013f),pipe);
                }
            }
        }
        Form(x,15.991f,1.023f,.281f,.028f,satin,true,
            (2.246f,-.019f),(2.258f,0),(2.394f,0),(2.419f,-.018f));
        Box("prefilter cavity",new(x,2.331f,15.705f),new(1.912f,.139f,.018f),dark);
        for(int i=0;i<9;i++)
            Cheek(inox,x,1.889f,15.698f,(2.267f+.015f*i,15.668f),(2.275f+.015f*i,15.681f));
        for(int i=-3;i<=3;i++)
            Box("grille support",new(x+i*.274f,2.331f,15.678f),new(.014f,.139f,.035f),satin);
        // Recessed work light. The room's relay controls both the visible
        // diffuser and one small white point shared by the entire bench.
        Box("light gasket",new(x,1.898f,15.799f),new(1.823f,.022f,.19f),satin);
        lamps.Add(MountedBox("clean bench light",new(x,1.886f,15.799f),new(1.749f,.014f,.137f),warm).GetComponent<MeshRenderer>());
        Point("GH clean bench",new(x,1.645f,15.673f),.39f,1.64f,new(.91f,.963f,1f));

        MountBenchReferences(deck);
        if(!nativeBenchScope){
            // Preserve a complete procedural fallback for other client builds.
            // Two oculars, movable stage and three objectives on a recovered
            // stereo inspection microscope. A slotted stand leaves an actual
            // opening around the stage instead of an opaque silhouette.
            const float scope=11.61f;
            Form(scope,15.941f,.186f,.192f,.039f,white,true,
                (deck,-.013f),(.923f,0),(.949f,0),(.972f,-.013f),(.979f,-.028f));
            Cheek(white,scope,.136f,16.103f,(.974f,15.993f),(1.081f,16.008f),
                (1.212f,16.036f),(1.253f,16.028f),(1.290f,15.976f),(1.329f,15.921f),
                (1.385f,15.907f),(1.413f,15.954f),(1.432f,16.081f));
            // Split casting under the ocular bridge. The clamp and its screws
            // retain the rotating optical head, independent of the rack behind it.
            Form(scope,15.927f,.076f,.078f,.063f,white,true,
                 (1.326f,-.013f),(1.329f,-.005f),(1.335f,-.001f),(1.341f,0),
                 (1.377f,0),(1.386f,-.003f),(1.396f,-.012f),(1.402f,-.02f));
            Form(scope,15.927f,.0764f,.0784f,.063f,satin,false,
                 (1.347f,-.001f),(1.348f,.0009f),(1.352f,.0009f),(1.353f,-.001f));
            foreach(int side in new[]{-1,1}){
                Fix(new(scope+side*.012f,1.365f,15.849f),Vector3.back,.0057f,1);
                Fix(new(scope+side*.076f,1.364f,15.932f),new(side,0,0),.007f,2);
            }
            Tube(new(scope,1.012f,15.923f),new(scope,1.067f,15.923f),.049f,dark,20);
            Tube(new(scope,.975f,15.923f),new(scope,1.021f,15.923f),.066f,inox,20);
            Box("microscope stage",new(scope,1.074f,15.933f),new(.239f,.023f,.207f),dark);
            Tube(new(scope,1.085f,15.919f),new(scope,1.089f,15.919f),.064f,white,24);
            foreach(int side in new[]{-1,1}){
                float xx=scope+.072f*side;
                Sleeve(new(scope+.066f*side,1.137f,16.036f),new(scope+.101f*side,1.137f,16.036f),.041f,4);
                Sleeve(new(scope+.099f*side,1.137f,16.036f),new(scope+.117f*side,1.137f,16.036f),.027f,1);
                Fix(new(scope+.117f*side,1.137f,16.036f),new(side,0,0),.0085f,1);
                Fastener(xx,1.074f,15.83f);
                Tube(new(xx,1.089f,15.994f),new(scope+.04f*side,1.089f,15.912f),.0035f,inox,10);
            }
            Tube(new(scope,1.243f,15.916f),new(scope,1.337f,15.916f),.054f,dark,24);
            Sleeve(new(scope,1.231f,15.916f),new(scope,1.254f,15.916f),.077f,1);
            Stamp("scope",new(scope,1.296f,15.916f),.115f,.0406f,.05445f);
            for(int i=0;i<3;i++){
                float a=i*MathF.Tau/3;
                Vector3 Objective(float y,float r)=>new(scope+r*MathF.Sin(a),y,15.916f-r*MathF.Cos(a));
                float stop=i==0?1.134f:1.157f;
                Tube(Objective(1.234f,.041f),Objective(stop,.064f),.019f,inox,16);
                Tube(Objective(stop,.064f),Objective(stop-.013f,.068f),.014f,dark,16);
                Tube(Objective(stop+.009f,.062f),Objective(stop+.018f,.060f),.020f,i==0?blue:i==1?edging:valve,16);
            }
            Tube(new(scope,1.380f,15.925f),new(scope,1.458f,15.903f),.061f,white,32);
            Sleeve(new(scope,1.401f,15.919f),new(scope,1.412f,15.916f),.063f,5);
            Tube(new(scope-.081f,1.46f,15.891f),new(scope+.081f,1.46f,15.891f),.048f,satin,32);
            var optic=Coat(inox,"objective glass",new(.132f,.203f,.24f),1.88f);
            foreach(int side in new[]{-1,1}){
                float xx=scope+side*.042f;
                Sleeve(new(scope+side*.075f,1.46f,15.891f),new(scope+side*.083f,1.46f,15.891f),.0484f,5);
                Fix(new(scope+side*.083f,1.46f,15.891f),new(side,0,0),.012f,1);
                Vector3 Lens(float t)=>new(xx,1.46f+t*.093f,15.891f-t*.095f);
                Tube(Lens(0),Lens(.66f),.029f,dark,32);
                Tube(Lens(.29f),Lens(.41f),.035f,satin,28);
                Tube(Lens(.51f),Lens(.558f),.0301f,white,32);
                Sleeve(Lens(.63f),Lens(.75f),.031f,1);
                Tube(Lens(.74f),Lens(1.08f),.025f,dark,20);
                Sleeve(Lens(.94f),Lens(1.06f),.030f,4);
                Tube(Lens(1.051f),Lens(1.0815f),.028f,dark,32);
                Tube(Lens(1.078f),Lens(1.087f),.020f,satin,32);
                Tube(Lens(1.086f),Lens(1.09f),.0165f,optic,32);
                Tube(Lens(1.089f),Lens(1.091f),.008f,dark,24);
            }
        }
        Box("lab outlet",new(11.883f,1.251f,16.168f),new(.13f,.112f,.071f),white);
        foreach(int s in new[]{-1,1})Fix(new(11.883f+.051f*s,1.251f,16.1325f),Vector3.back,.0055f,1);
        Stamp("hazard",new(11.883f,1.374f,16.1914f),.081f,.081f);
        Sleeve(new(11.883f,1.251f,16.08f),new(11.883f,1.251f,16.06f),.013f,4);
        Tube(new(11.883f,1.251f,16.142f),new(11.883f,1.251f,16.079f),.033f,dark,16);
        if(nativeBenchScope){
            // A short strain relief at the back of the microscope's base.
            Tube(new(11.704f,.954f,16.013f),new(11.716f,.954f,16.040f),.011f,dark,16);
            Hose(dark,.007f,new(11.715f,.954f,16.038f),new(11.787f,.927f,16.148f),
                new(11.883f,1.251f,15.903f),new(11.883f,1.251f,16.084f),22,10);
        }else{
            Hose(dark,.007f,new(11.745f,.944f,16.032f),new(11.956f,.932f,16.032f),
                new(11.883f,1.251f,15.909f),new(11.883f,1.251f,16.084f),22,10);
        }

        // Reusable sterilisation tray, screw-cap wash bottles, an open seed
        // cell tray and two small stacks of lidded dishes. Dimensions in metres.
        void Tray(float xx,float zz,float hx,float hz,Material mat){
            Form(xx,zz,hx,hz,.021f,mat,true,(deck,0),(.944f,.003f),(.949f,.001f),
                (.949f,-.003f),(.943f,-.004f),(.921f,-.008f));
        }
        if(nativeBenchRack){
            Tray(10.506f,15.928f,.294f,.208f,inox);
            // Tube bottoms project 2.4 mm below the rack's lower plate.
            foreach(float u in new[]{10.475f,10.679f})
                Box("rack foot",new(u,.92221f,15.832f),new(.009f,.00249f,.143f),dark);
        }else Tray(10.506f,15.987f,.294f,.161f,inox);
        if(!nativeBenchBottles){
            var amber=Coat(tank,"amber resin",new(.72f,.324f,.094f),1.78f);
            void Bottle(float xx,float zz,float size,Material lid){
                const int count=20;
                var b=Batch(amber);
                (float y,float r,float ny)[] rings=[
                    (0,.048f,-.4f),(.006f,.054f,-.1f),(.135f,.054f,0),(.152f,.051f,.32f),
                    (.166f,.040f,.89f),(.174f,.027f,.86f),(.181f,.023f,.15f),(.202f,.023f,0)];
                Vector3 At(float height)=>new(xx,.921f+height*size,zz);
                for(int i=0;i<rings.Length;i++){
                    var (y,r,ny)=rings[i];
                    for(int j=0;j<=count;j++){
                        float a=(j%count)*MathF.Tau/count;
                        V unit=new(MathF.Cos(a),0,MathF.Sin(a));
                        int k=b.positions.Count;
                        b.Put(Vec(At(y))+unit*r*size,V.Normalize(unit+ny*V.UnitY),V.Cross(unit,V.UnitY),
                            -1,xx+j*.335f/count,y);
                        if(i>0&&j>0)b.Quad(k-count-2,k-1,k,k-count-1);
                    }
                }
                Tube(At(.042f),At(.119f),.055f*size,white,count);
                Tube(At(.113f),At(.126f),.0556f*size,lid,count);
                Tube(At(.191f),At(.218f),.029f*size,lid,count);
                Sleeve(At(.194f),At(.215f),.0303f*size,lid==valve?6:4);
                // ReagentMarks applies one matching, individually weathered sleeve per bottle.
                Tube(At(.183f),At(.1918f),.026f*size,white,count);
            }
            Bottle(10.309f,16.053f,1.26f,blue);
            Bottle(10.474f,16.053f,1.44f,blue);
            Bottle(10.635f,16.053f,1.12f,valve);
            Bottle(10.38f,15.921f,.82f,white);
            Bottle(10.51f,15.919f,.85f,blue);
            Bottle(10.629f,15.923f,.72f,edging);
        }
        Tray(11.028f,16.013f,.183f,.135f,dark);
        for(int i=-2;i<=2;i++)for(int j=-1;j<=1;j++){
            float xx=11.028f+.064f*i,zz=16.013f+.073f*j;
            Tube(new(xx,.92f,zz),new(xx,.968f,zz),.029f,trim,12);
            Tube(new(xx,.962f,zz),new(xx,.97f,zz),.024f,soil,12);
        }
        for(int i=0;i<2;i++)for(int j=0;j<3+i;j++){
            float xx=10.907f+.176f*i,zz=15.738f+i*.011f,y=deck+.029f*j;
            Tube(new(xx,y,zz),new(xx,y+.024f,zz),.065f,white,28);
            Tube(new(xx,y+.022f,zz),new(xx,y+.029f,zz),.068f,blue,28);
        }
    }
}
