using UnityEngine;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Tier 2. Retired waterworks booster rebuilt on slotted rails. Only the feed
    // crosses the right edge of the skid. The filtered line exits through a sleeve.
    private void Municipal(){
        var blue=Own(new Material(tank){name="GH municipal blue"});
        var enamel=Own(new Material(metal){name="GH pump enamel"});
        if(blue.HasProperty("_Color"))blue.SetColor("_Color",new(.235f,.53f,.965f));
        if(enamel.HasProperty("_Color"))enamel.SetColor("_Color",new(.41f,.78f,1.17f));
        if(blue.HasProperty("_GlossMapScale"))blue.SetFloat("_GlossMapScale",1.26f);
        const float z=16.198f;
        // Cast and blow-moulded parts share this small lathe. Radius varies
        // along the axis. Arclength UVs keep the dirt scale on rounded shoulders.
        void Turn(V origin,V axis,Material finish,params (float a,float r)[] section){
            const int n=36;
            var chart=MotorCase(origin,axis,section[0].a);
            var m=Batch(chart.Valid?chart.Mat:finish);
            V u=V.UnitZ,v=V.Cross(axis,u);
            float distance=.31f*origin.X;
            for(int i=0;i<section.Length;i++){
                var s=section[i];
                var lo=section[Math.Max(0,i-1)];
                var hi=section[Math.Min(section.Length-1,i+1)];
                if(i>0)distance+=MathF.Sqrt((s.a-lo.a)*(s.a-lo.a)+(s.r-lo.r)*(s.r-lo.r));
                for(int j=0;j<=n;j++){
                    float theta=MathF.Tau*(j%n)/n;
                    V rad=MathF.Cos(theta)*u+MathF.Sin(theta)*v;
                    V normal=V.Normalize(rad*(hi.a-lo.a)-axis*(hi.r-lo.r));
                    int k=m.positions.Count;
                    m.Put(origin+axis*s.a+rad*s.r,normal,V.Cross(axis,rad),1,
                        chart.Valid?chart.U((float)j/n):section[section.Length/2].r*MathF.Tau*j/n,
                        chart.Valid?chart.Vt((s.a-section[0].a)/(section[^1].a-section[0].a)):distance);
                    if(i>0 && j>0)m.Quad(k-n-2,k-n-1,k,k-1);
                }
            }
            if(chart.Valid)m=Batch(finish);
            foreach(int sign in new[]{-1,1}){
                var s=sign<0?section[0]:section[^1];
                V at=origin+axis*s.a;
                int p=m.positions.Count;
                m.Put(at,axis*sign,u,sign,.5f,.5f);
                for(int j=0;j<n;j++){
                    float theta=MathF.Tau*j/n, a=s.r*MathF.Cos(theta),b=s.r*MathF.Sin(theta);
                    m.Put(at+u*a+v*b,axis*sign,u,sign,.5f+a,.5f+b);
                    int next=p+1+(j+1)%n;
                    if(sign>0)m.Triangle(p,p+j+1,next);
                    else m.Triangle(p,next,p+j+1);
                }
            }
        }
        var face=new Vector3(0,0,-1);
        var up=new Vector3(0,1,0);
        void Rail(float x,float y,float len){
            Box("channel",new(x,y,16.333f),new(.057f,len,.046f),metal);
            Box("slot",new(x,y,16.309f),new(.024f,len-.028f,.004f),dark);
            foreach(int sign in new[]{-1,1}){
                Box("channel return",new(x+sign*.016f,y,16.307f),new(.012f,len-.003f,.008f),pipe);
                Fix(new(x,y+sign*(len*.5f-.045f),16.303f),face,.014f,3);
            }
        }
        foreach(float x in new[]{2.308f,2.771f})Rail(x,.963f,1.302f);
        foreach(float x in new[]{3.312f,3.84f})Rail(x,1.159f,.89f);
        Box("skid",new(2.586f,.453f,16.19f),new(.836f,.045f,.276f),metal);
        foreach(float x in new[]{2.308f,2.771f}){
            SkidBlank(new(x-.005f,.398f,16.235f),V.UnitX,V.UnitY,trim,.01f,.004f,.0015f,3,
                new(0,-.066f,.076f),new(0,.03f,-.139f),new(0,.03f,.076f));
            Box("support flange",new(x,.423f,16.205f),new(.054f,.017f,.233f),trim);
            Box("saddle",new(x,.506f,16.17f),new(.086f,.064f,.22f),trim);
            Box("motor shoe",new(x,.538f,16.17f),new(.076f,.039f,.219f),enamel);
            Fix(new(x,.5575f,16.079f),up,.011f,3);
            Fix(new(x,.453f,16.052f),face,.011f);
        }
        // TEFC motor, axial fan shroud, radial cooling fins and terminal box.
        const float shaft=.65f;
        V motor=new(0,shaft,z);
        Turn(motor,V.UnitX,enamel,(2.188f,.097f),(2.193f,.11f),(2.207f,.12f),(2.225f,.124f),
            (2.287f,.124f),(2.294f,.105f),(2.629f,.105f),(2.639f,.116f),(2.665f,.116f),
            (2.678f,.114f),(2.701f,.077f),(2.717f,.064f));
        Tube(new(2.192f,shaft,z),new(2.183f,shaft,z),.087f,dark,36);
        for(int i=-4;i<=4;i++){
            float y=i*.0175f,h=MathF.Sqrt(.09f*.09f-y*y);
            Tube(new(2.181f,shaft+y,z-h),new(2.181f,shaft+y,z+h),.004f,metal,8);
        }
        Tube(new(2.18f,shaft,z),new(2.185f,shaft,z),.027f,enamel,24);
        Sleeve(new(2.28f,shaft,z),new(2.288f,shaft,z),.125f,2);
        for(int i=2;i<23;i++){
            if(i>=11 && i<=13 || i>=17 && i<=19)continue;
            float a=MathF.Tau*i/24;
            MountedBox("fin",new(2.461f,shaft+.116f*MathF.Cos(a),z+.116f*MathF.Sin(a)),new(.32f,.028f,.006f),enamel)
                .localRotation=Quaternion.Euler(15*i,0,0);
        }
        // Recess the plate in the break between cooling fins. It sits on a
        // cast land instead of bridging empty space above the motor body.
        SkidPlate(enamel,new(2.461f,shaft,16.084f),.258f,.097f,.027f,.011f,.0035f);
        SkidPlate(pipe,new(2.461f,shaft,16.081f),.234f,.079f,.0034f,.004f,.001f);
        Stamp("motor",new(2.461f,shaft,16.0805f),.225f,.075f);
        SkidPlatePins(new(2.461f,shaft,16.0805f),.225f);
        Form(2.445f,z,.078f,.058f,.011f,enamel,true,
            (.744f,-.005f),(.75f,0),(.825f,0),(.828f,-.003f));
        Box("terminal seal",new(2.445f,.829f,z),new(.152f,.005f,.113f),dark);
        Box("terminal lid",new(2.445f,.838f,z),new(.165f,.015f,.123f),metal);
        foreach(int s in new[]{-1,1})foreach(int t in new[]{-1,1})
            Fix(new(2.445f+.067f*s,.8455f,z+.046f*t),up,.005f,1);
        SkidHex(new(2.392f,.844f,z),new(2.392f,.856f,z),.023f,pipe);
        Sleeve(new(2.392f,.855f,z),new(2.392f,.87f,z),.019f,1);
        Tube(new(2.392f,.868f,z),new(2.392f,.876f,z),.013f,dark,16);
        // Split pump casing. The flange bolts follow the pitch circle.
        Turn(motor,V.UnitX,metal,(2.705f,.067f),(2.711f,.096f),(2.728f,.125f),(2.74f,.136f),
            (2.82f,.136f),(2.825f,.142f),(2.836f,.142f),(2.84f,.123f));
        Tube(new(2.833f,shaft,z),new(2.844f,shaft,z),.14f,dark,36);
        Turn(motor,V.UnitX,pipe,(2.841f,.141f),(2.843f,.143f),(2.851f,.143f),(2.854f,.139f));
        Turn(motor,V.UnitX,metal,(2.852f,.101f),(2.857f,.099f),(2.879f,.083f),(2.899f,.051f),(2.93f,.048f));
        for(int i=0;i<10;i++){
            float a=MathF.Tau*(i+.5f)/10;
            float Y=shaft+.117f*MathF.Cos(a),Z=z+.117f*MathF.Sin(a);
            Fix(new(2.854f,Y,Z),new(1,0,0),.011f,3);
        }
        // Suction from the original riser. A hose accommodates the mismatch
        // in pipe depth without an unsupported right angle.
        Tube(new(2.922f,shaft,z),new(4.003f,shaft,z),.031f,pipe,24);
        foreach(float x in new[]{2.951f,3.979f}){
            SkidHex(new(x-.025f,shaft,z),new(x+.026f,shaft,z),.046f,metal);
            Sleeve(new(x-.041f,shaft,z),new(x-.024f,shaft,z),.035f,0);
            Sleeve(new(x+.025f,shaft,z),new(x+.039f,shaft,z),.034f,5);
        }
        Hose(dark,.031f,new(4.003f,shaft,z),new(4.22f,shaft,z),new(4.286f,.545f,16.23f),new(4.504f,shaft,16.23f),16,20);
        SkidHex(new(4.489f,shaft,16.23f),new(4.562f,shaft,16.23f),.044f,metal,.09f);
        Sleeve(new(4.469f,shaft,16.23f),new(4.491f,shaft,16.23f),.035f,5);
        Tube(new(4.592f,.595f,16.23f),new(4.592f,.702f,16.23f),.045f,trim,16);
        foreach(float x in new[]{3.312f,3.84f}){
            Tube(new(x-.014f,shaft,z),new(x+.014f,shaft,z),.037f,trim,16);
            Box("intake saddle",new(x,shaft,16.292f),new(.027f,.048f,.127f),metal);
        }
        Tube(new(2.765f,.764f,z),new(2.765f,1.219f,z),.028f,pipe,24);
        SkidHex(new(2.765f,.765f,z),new(2.765f,.818f,z),.044f,enamel);
        Sleeve(new(2.765f,.816f,z),new(2.765f,.825f,z),.032f,2);
        Turn(new(2.765f,0,z),V.UnitY,metal,(.942f,.036f),(.965f,.039f),(.978f,.05f),
            (.988f,.054f),(1.032f,.054f),(1.047f,.047f),(1.057f,.038f),(1.075f,.036f));
        SkidValve();
        Hose(pipe,.028f,new(2.765f,1.22f,z),new(2.765f,1.316f,z),new(2.847f,1.38f,z),new(2.94f,1.38f,z),14,24);
        Sleeve(new(2.765f,1.212f,z),new(2.765f,1.235f,z),.0305f,2);
        Tube(new(2.941f,1.38f,z),new(3.988f,1.38f,z),.028f,pipe,24);
        SkidHex(new(2.917f,1.38f,z),new(2.967f,1.38f,z),.041f,metal);
        Sleeve(new(2.966f,1.38f,z),new(2.979f,1.38f,z),.032f,0);
        SkidGauge();
        Hose(pipe,.028f,new(3.989f,1.38f,z),new(4.061f,1.38f,z),new(4.096f,1.38f,16.235f),new(4.096f,1.38f,16.328f),12,24);
        Sleeve(new(3.982f,1.38f,z),new(4.003f,1.38f,z),.0305f,2);
        Tube(new(4.096f,1.38f,16.323f),new(4.096f,1.38f,16.356f),.055f,rust,32);
        Tube(new(4.096f,1.38f,16.311f),new(4.096f,1.38f,16.325f),.036f,dark,28);
        foreach(int s in new[]{-1,1})Fix(new(4.096f,1.38f+.045f*s,16.323f),face,.006f);

        // Captive pressure relief pins, moulded bowl wrench flats, stage bands.
        Box("filter rack",new(3.576f,1.38f,16.317f),new(.912f,.15f,.024f),metal);
        for(int i=0;i<3;i++){
            float x=3.312f+i*.264f;
            Material bowl=i==0?tank:i==1?blue:enamel;
            V at=new(x,0,z);
            Turn(at,V.UnitY,bowl,(.762f,.044f),(.768f,.065f),(.78f,.079f),(.8f,.086f),
                 (.839f,.087f),(.847f,.084f),(.853f,.085f),(.863f,.093f),(1.17f,.093f),
                 (1.181f,.096f),(1.205f,.096f),(1.217f,.092f),(1.248f,.092f),(1.26f,.098f),(1.32f,.098f));
            Stamp("filter"+(i+1),new(x,1.026f,z),.18f,.1f,.0945f);
            for(int j=0;j<12;j++){
                float a=MathF.Tau*j/12;
                MountedBox("wrench flat",new(x+.097f*MathF.Sin(a),1.284f,z+.097f*MathF.Cos(a)),new(.018f,.065f,.016f),bowl)
                    .localRotation=Quaternion.Euler(0,30*j,0);
            }
            Tube(new(x,1.313f,z),new(x,1.348f,z),.107f,dark,36);
            Tube(new(x,1.31f,z),new(x,1.321f,z),.108f,bowl,36);
            Turn(at,V.UnitY,blue,(1.326f,.105f),(1.332f,.11f),(1.349f,.11f),
                (1.36f,.102f),(1.401f,.102f),(1.413f,.099f),(1.428f,.089f),(1.432f,.069f));
            SkidHex(new(x,1.428f,z),new(x,1.444f,z),.024f,metal,.23f*i);
            Tube(new(x,1.441f,z),new(x,1.449f,z),.017f,dark,20);
            Sleeve(new(x,1.448f,z),new(x,1.458f,z),.011f,5);
            Turn(at,V.UnitY,valve,(1.455f,.015f),(1.457f,.016f),(1.465f,.016f),(1.468f,.0135f));
            Tube(new(x,1.192f,z),new(x,1.21f,z),.097f,i==0?edging:i==1?pipe:dark,36);
            Tube(new(x,1.38f,z-.095f),new(x,1.38f,z-.108f),.023f,blue,24);
            Tube(new(x,1.38f,z-.106f),new(x,1.38f,z-.111f),.018f,dark,20);
            Fix(new(x,1.38f,z-.111f),face,.011f,2);
            foreach(int s in new[]{-1,1}){
                SkidHex(new(x+s*.09f,1.38f,z),new(x+s*.12f,1.38f,z),.041f,metal,.1f*(i+s));
                Sleeve(new(x+s*.118f,1.38f,z),new(x+s*.129f,1.38f,z),.032f,0);
                Box("filter bracket",new(x+s*.054f,1.434f,16.256f),new(.032f,.009f,.116f),metal);
                Fix(new(x+s*.054f,1.4385f,16.216f),up,.007f,2);
            }
        }
        // Reused motor starter in a gasketed steel box. The conduit bends back
        // into the bunker wall. The cable enters through a compression gland.
        Box("starter cross bar",new(2.509f,1.291f,16.305f),new(.586f,.061f,.029f),trim);
        Form(2.4f,16.246f,.196f,.076f,.015f,metal,true,
            (1.105f,-.006f),(1.111f,0),(1.503f,0),(1.511f,-.008f));
        SkidStarter();
        Hose(dark,.01f,new(2.32f,1.071f,16.244f),new(2.32f,.93f,16.244f),
            new(2.392f,.963f,z),new(2.392f,.86f,z));
        Hose(dark,.012f,new(2.501f,1.074f,16.244f),new(2.501f,.975f,16.244f),
            new(2.605f,.979f,16.244f),new(2.605f,.979f,16.302f),14);
        Tube(new(2.605f,.979f,16.329f),new(2.605f,.979f,16.356f),.037f,metal,28);
        foreach(int s in new[]{-1,1})Fix(new(2.605f+.028f*s,.979f,16.329f),face,.004f,1);
        SkidHex(new(2.605f,.979f,16.318f),new(2.605f,.979f,16.33f),.022f,pipe);
        Sleeve(new(2.605f,.979f,16.302f),new(2.605f,.979f,16.319f),.019f,1);
        Tube(new(2.605f,.979f,16.294f),new(2.605f,.979f,16.305f),.015f,dark,20);
    }
}
