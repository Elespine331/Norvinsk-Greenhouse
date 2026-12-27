using UnityEngine;

namespace GreenhouseLab;

internal sealed partial class Room {
    private void PressedTray(float x){
        // Preserve the two original collision envelopes. Curved returns on the
        // folded steel and the reinforcing straps are visual details only.
        Solid("bench",new(x,.74f,15.62f),new(1.51f,.091f,.845f));
        Solid("tray",new(x,.867f,15.60f),new(1.42f,.192f,.771f));
        Form(x,15.62f,.755f,.4225f,.038f,metal,true,
            (.6945f,-.008f),(.6965f,-.002f),(.701f,0),(.705f,0),(.709f,-.006f),(.712f,-.009f),
            (.765f,-.009f),(.77f,-.005f),(.773f,0),(.781f,0),(.7855f,-.004f));
        // A thin, blackened weld line beneath the folded edge.
        Form(x,15.62f,.7474f,.415f,.0305f,trim,false,(.755f,-.0024f),(.757f,0),(.762f,0),(.764f,-.002f));
        Form(x,15.60f,.710f,.3855f,.049f,paint,false,
            (.784f,-.018f),(.786f,-.007f),(.793f,-.0015f),(.799f,0),(.938f,0),(.945f,-.001f),
            (.948f,-.004f),(.959f,-.005f),(.961f,-.012f),(.952f,-.015f),(.785f,-.015f));
        // Continuous rolled lip, real inner wall and a narrow line of exposed
        // zinc where tools and hose couplings have taken the enamel off.
        Form(x,15.60f,.714f,.390f,.053f,trim,false,
            (.947f,-.009f),(.947f,-.005f),(.95f,-.002f),(.955f,-.002f),(.961f,-.006f),
            (.977f,-.006f),(.981f,0),(.986f,.002f),(.995f,.001f),
            (.999f,-.003f),(1.001f,-.009f),(1.001f,-.039f),(.999f,-.043f),
            (.993f,-.046f),(.955f,-.046f),(.951f,-.044f),(.95f,-.009f),(.947f,-.009f));
        Form(x,15.60f,.7162f,.3922f,.0552f,metal,false,(.988f,-.002f),(.989f,0),(.9908f,0),(.992f,-.002f));
        for(int i=0;i<4;i++){
            float sx=x-.652f+i*.435f;
            Form(sx,15.201f,.017f,.018f,.0085f,trim,true,(.786f,-.004f),(.789f,0),
                 (.801f,0),(.862f,-.0027f),(.882f,-.0027f),(.928f,0),(.946f,0),(.95f,-.003f));
            Box("strap flange",new(sx,.869f,15.213f),new(.056f,.164f,.006f),x<7&&i==0?rust:trim);
            Tube(new(sx,.834f,15.186f),new(sx,.911f,15.186f),.0049f,paint,12);
        }
        // A riveted metal label holder. The two small bright clip ends stand
        // proud of the plate without obscuring either number.
        Form(x,15.211f,.18f,.007f,.005f,edging,true,(.807f,-.002f),(.81f,0),(.923f,0),(.927f,-.002f));
        Label(x<7?"bed1":"bed2",new(x,.867f,15.203f),.338f,.101f);
        foreach(int side in new[]{-1,1}){
            float sx=x+side*.682f;
            float lockY=x>7?1.511f:1.457f;
            foreach(float z in new[]{15.27f,15.986f}){
                float top=z<15.5f?.709f:lockY;
                Form(sx,z,.031f,.031f,.009f,metal,true,(.02f,-.002f),(.026f,0),(top-.004f,0),(top,-.002f));
                Form(sx,z,.034f,.034f,.011f,trim,false,(.028f,-.004f),(.034f,0),(.079f,0),(.084f,-.004f));
                Fix(new(sx,.062f,z-.034f),Vector3.back,.009f,3);
            }
            // Telescoping upper section. The pin passes through both tubes.
            Form(sx,15.986f,.028f,.029f,.008f,metal,true,
                (lockY-.014f,0),(2.059f,0),(2.063f,-.002f));
            RackPin(sx,lockY,side);
            Sleeve(new(sx-.026f,2.018f,15.957f),new(sx+.026f,2.018f,15.957f),.0032f,2);
            foreach(int face in new[]{-1,1})
                Sleeve(new(sx+face*.028f,2.018f,15.966f),new(sx+face*.028f,2.018f,16.005f),.003f,2);
        }
    }

    private void WaterCistern(float x){
        // Injection moulded storage cistern with two recessed reinforcing bands,
        // two-piece seam, a screw closure and replaceable salvage straps.
        Form(x,15.62f,.574f,.3295f,.087f,tank,true,
            (.153f,-.035f),(.156f,-.023f),(.166f,-.009f),(.176f,-.003f),(.19f,0),
            (.247f,0),(.252f,-.002f),(.26f,-.013f),(.265f,-.016f),(.276f,-.016f),(.281f,-.013f),(.288f,-.002f),(.294f,0),
            (.407f,0),(.413f,-.002f),(.42f,-.013f),(.424f,-.016f),(.436f,-.016f),(.441f,-.013f),(.448f,-.002f),(.453f,0),
            (.515f,0),(.529f,-.002f),(.548f,-.018f),(.56f,-.043f),(.565f,-.07f));
        Form(x,15.62f,.575f,.3305f,.088f,tank,false,(.346f,-.002f),(.348f,.002f),(.351f,.002f),(.353f,-.002f));
        foreach(int sign in new[]{-1,1}){
            float sx=x+sign*.307f;
            Hose(dark,.015f,new(sx,.495f,15.278f),new(sx,.559f,15.278f),new(sx,.576f,15.332f),new(sx,.576f,15.397f),12);
            Box("cistern strap",new(sx,.32f,15.282f),new(.038f,.38f,.017f),dark);
            Box("cistern restraint",new(sx,.576f,15.65f),new(.038f,.016f,.52f),dark);
            Box("strap shoe",new(sx,.154f,15.272f),new(.069f,.051f,.044f),trim);
            Fix(new(sx,.155f,15.25f),Vector3.back,.01f,3);
            Box("buckle",new(sx,.369f,15.273f),new(.055f,.067f,.013f),metal);
            Box("webbing",new(sx,.369f,15.266f),new(.036f,.039f,.007f),dark);
            Tube(new(sx-.026f,.369f,15.261f),new(sx+.026f,.369f,15.261f),.0055f,pipe,12);
            foreach(int side in new[]{-1,1}){
                Box("buckle lug",new(sx+side*.024f,.369f,15.265f),new(.006f,.025f,.014f),trim);
                Fix(new(sx+side*.024f,.369f,15.258f),Vector3.back,.0048f,1);
            }
            Sleeve(new(sx-.0205f,.369f,15.261f),new(sx+.0205f,.369f,15.261f),.0068f,1);
        }
        float neck=x-.089f;
        Tube(new(neck,.56f,15.476f),new(neck,.59f,15.476f),.098f,tank,48);
        Tube(new(neck,.565f,15.476f),new(neck,.576f,15.476f),.105f,tank,48);
        Tube(new(neck,.576f,15.476f),new(neck,.5845f,15.476f),.100f,dark,48);
        Tube(new(neck,.584f,15.476f),new(neck,.625f,15.476f),.108f,trim,56);
        Tube(new(neck,.621f,15.476f),new(neck,.629f,15.476f),.096f,paint,48);
        for(int j=0;j<22;j++){
            float phi=j*MathF.Tau/22,X=neck+.109f*MathF.Cos(phi),Z=15.476f+.109f*MathF.Sin(phi);
            Tube(new(X,.588f,Z),new(X,.62f,Z),.005f,trim,8);
        }
        float level=x+.436f;
        Tube(new(level,.219f,15.244f),new(level,.509f,15.244f),.012f,pipe,20);
        Tube(new(level,.238f,15.244f),new(level,.397f,15.244f),.0128f,trim,20);
        foreach(float y in new[]{.219f,.502f}){
            Tube(new(level,y,15.319f),new(level,y,15.235f),.024f,dark,8);
            Tube(new(level,y-.019f,15.244f),new(level,y+.019f,15.244f),.021f,metal,8);
            Sleeve(new(level,y,15.299f),new(level,y,15.284f),.029f,5);
            Sleeve(new(level,y,15.2845f),new(level,y,15.263f),.025f,3);
            Fix(new(level,y,15.225f),Vector3.back,.0095f,1);
        }
        Box("level scale",new(level-.032f,.359f,15.291f),new(.044f,.237f,.009f),metal);
        for(int j=0;j<=8;j++){
            float y=.255f+j*.026f;
            Tube(new(level-.047f,y,15.285f),new(level-(j%4==0?.018f:.032f),y,15.285f),.0033f,dark,8);
        }
        float tap=x-.442f;
        Tube(new(tap,.302f,15.313f),new(tap,.302f,15.274f),.051f,dark,32);
        Sleeve(new(tap,.302f,15.276f),new(tap,.302f,15.268f),.047f,5);
        Tube(new(tap,.302f,15.269f),new(tap,.302f,15.252f),.041f,metal,6);
        Sleeve(new(tap,.302f,15.254f),new(tap,.302f,15.242f),.029f,0);
        Tube(new(tap,.302f,15.243f),new(tap,.302f,15.204f),.027f,pipe,24);
        Tube(new(tap,.302f,15.227f),new(tap,.351f,15.227f),.015f,metal,12);
        Tube(new(tap,.333f,15.227f),new(tap,.353f,15.227f),.022f,metal,6);
        Sleeve(new(tap,.302f,15.244f),new(tap,.302f,15.239f),.0305f,3);
        Box("valve stem plate",new(tap+.045f,.358f,15.227f),new(.126f,.013f,.026f),pipe);
        Sleeve(new(tap+.024f,.358f,15.227f),new(tap+.115f,.358f,15.227f),.015f,6);
        Fix(new(tap,.3645f,15.227f),Vector3.up,.009f,3);
        Hose(pipe,.0195f,new(tap,.302f,15.217f),new(tap,.302f,15.1927f),new(tap,.2756f,15.173f),new(tap,.243f,15.173f));
        Sleeve(new(tap,.267f,15.173f),new(tap,.253f,15.173f),.0225f,3);
        Sleeve(new(tap,.254f,15.173f),new(tap,.236f,15.173f),.0208f,0);
        Tube(new(tap,.2356f,15.173f),new(tap,.24f,15.173f),.0145f,dark,20);
    }
}
