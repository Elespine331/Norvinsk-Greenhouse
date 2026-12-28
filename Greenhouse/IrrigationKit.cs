using UnityEngine;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    private static Vector3 Irr(V v)=>new(v.X,v.Y,v.Z);

    // Two turned chamfers and six *flat* spanner faces. A smooth round
    // cylinder with six samples lights like a roller, especially from the side.
    private void HexUnion(V a,V b,float r,Material mat){
        var m=Batch(mat);
        V axis=V.Normalize(b-a),u=MathF.Abs(axis.X)<.9f?V.UnitX:V.UnitY,v=V.Cross(axis,u);
        float edge=MathF.Min(r*.13f,V.Distance(a,b)*.24f);
        V Rad(int i)=>u*MathF.Cos(i%6*MathF.Tau/6)+v*MathF.Sin(i%6*MathF.Tau/6);
        float du=.32f*a.X+.78f*a.Y,dv=.48f*a.Y;
        for(int i=0;i<6;i++){
            V p=Rad(i),q=Rad(i+1);
            void Strip(V lo,V hi,float l,float h){
                int k=m.positions.Count;
                V t=V.Normalize(q-p),n=V.Normalize(V.Cross(t,hi-lo+(h-l)*p)),s=V.Cross(n,t);
                void Put(V at)=>m.Put(at,n,t,1,du+V.Dot(at-a,t)*3,dv+V.Dot(at-a,s)*3);
                Put(lo+l*p);Put(lo+l*q);Put(hi+h*q);Put(hi+h*p);
                m.Quad(k,k+1,k+2,k+3);
            }
            Strip(a,a+axis*edge,r*.84f,r);
            Strip(a+axis*edge,b-axis*edge,r,r);
            Strip(b-axis*edge,b,r,r*.84f);
        }
        foreach(int side in new[]{-1,1}){
            int k=m.positions.Count;
            for(int i=0;i<6;i++){
                var d=r*.84f*Rad(i);
                m.Put((side<0?a:b)+d,axis*side,u,side,du+3*V.Dot(d,u),dv+3*V.Dot(d,v));
                if(i>1)m.Triangle(k,side>0?k+i-1:k+i,side>0?k+i:k+i-1);
            }
        }
    }

    // Annular section around the face. Both return lips terminate in the
    // underlying gasket. The dial remains recessed behind the polished nose.
    private void RelayBezel(float x,float y){
        const int sides=56;
        (float r,float z)[] profile=[(.072f,15.786f),(.0725f,15.779f),(.0715f,15.773f),
            (.0695f,15.770f),(.066f,15.768f),(.063f,15.7685f),(.061f,15.770f),
            (.0605f,15.773f),(.0605f,15.777f)];
        var m=Batch(pipe);
        float flow=.31f;
        for(int j=0;j<profile.Length;j++){
            var p=profile[j];
            var s=profile[Math.Max(0,j-1)];
            var e=profile[Math.Min(j+1,profile.Length-1)];
            flow+=3*V.Distance(new(s.r,s.z,0),new(p.r,p.z,0));
            for(int i=0;i<=sides;i++){
                float a=i%sides*MathF.Tau/sides,c=MathF.Cos(a),d=MathF.Sin(a);
                int k=m.positions.Count;
                V n=V.Normalize(new((s.z-e.z)*c,(s.z-e.z)*d,e.r-s.r));
                m.Put(new(x+c*p.r,y+d*p.r,p.z),n,new(-d,c,0),-1,x+.066f*MathF.Tau*i*3/sides,flow);
                if(i>0&&j>0)m.Quad(k-sides-2,k-1,k,k-sides-1);
            }
        }
    }

    private void RelayClock(float x){
        float t=x-.489f;
        const float cy=1.367f,dy=1.332f;
        // Mineral-filled Bakelite case. The rear sits on two rail shoes.
        foreach(int sign in new[]{-1,1}){
            Box("relay mounting block",new(t+sign*.076f,cy,15.963f),new(.036f,.106f,.023f),metal);
            Box("relay hinge leaf",new(t-.106f,cy+.082f*sign,15.812f),new(.018f,.048f,.031f),metal);
            Tube(new(t-.110f,cy+.082f*sign-.026f,15.798f),
                 new(t-.110f,cy+.082f*sign+.026f,15.798f),.0058f,pipe);
        }
        Form(t,15.88f,.110f,.075f,.016f,tank,true,
            (1.214f,-.008f),(1.216f,-.003f),(1.221f,0),(1.513f,0),(1.518f,-.003f),(1.520f,-.008f));
        Box("relay gasket",new(t,cy,15.804f),new(.209f,.290f,.007f),dark);
        Box("timer door",new(t,cy,15.796f),new(.214f,.296f,.012f),metal);
        Stamp("relayDoor",new(t,cy,15.78955f),.202f,.284f);
        foreach(int sx in new[]{-1,1})foreach(int sy in new[]{-1,1})
            Fix(new(t+sx*.087f,cy+sy*.128f,15.78955f),Vector3.back,.006f,1);
        Box("timer rating plate",new(t,cy+.082f,15.788f),new(.161f,.054f,.004f),trim);
        Label(x<7?"timer":"timer2",new(t,cy+.082f,15.7855f),.155f,.0484f);

        Tube(new(t,dy,15.790f),new(t,dy,15.785f),.075f,dark,56);
        Tube(new(t,dy,15.786f),new(t,dy,15.775f),.068f,trim,48);
        RelayBezel(t,dy);
        Gauge(new(t,dy,15.7746f),.061f);
        Tube(new(t,dy,15.775f),new(t,dy,15.768f),.0325f,metal,36);
        Tube(new(t,dy,15.769f),new(t,dy,15.738f),.027f,dark,36);
        Sleeve(new(t,dy,15.766f),new(t,dy,15.741f),.0295f,4);
        Tube(new(t,dy,15.739f),new(t,dy,15.735f),.024f,trim,32);
        // A cast pointer on the skirt is readable against the black knob.
        // Keep it clear of the printed minute numerals.
        float phi=(x<7?36:-22.5f),a=phi*MathF.PI/180;
        MountedBox("timer pointer",new(t-.022f*MathF.Sin(a),dy+.022f*MathF.Cos(a),15.736f),
            new(.005f,.023f,.005f),edging).localRotation=Quaternion.Euler(0,0,phi);
        Fix(new(t,dy,15.735f),Vector3.back,.0068f,1);

        // Top feed protected by a compression gland, clipped below the lamp.
        HexUnion(new(t,1.519f,15.883f),new(t,1.535f,15.883f),.021f,metal);
        Sleeve(new(t,1.534f,15.883f),new(t,1.553f,15.883f),.0155f,1);
        Tube(new(t,1.552f,15.883f),new(t,1.562f,15.883f),.0115f,dark);
        Hose(dark,.0085f,new(t,1.549f,15.883f),new(t,1.754f,15.883f),
            new(x-.682f,1.725f,15.929f),new(x-.682f,1.911f,15.929f),20);
        Tube(new(x-.682f,1.907f,15.929f),new(x-.682f,2.025f,15.929f),.0085f,dark,12);
        Box("relay cable shoe",new(x-.682f,1.913f,15.947f),new(.032f,.037f,.027f),trim);
        Tube(new(x-.682f,1.902f,15.929f),new(x-.682f,1.921f,15.929f),.011f,metal,16);
        Sleeve(new(x-.682f,1.986f,15.929f),new(x-.682f,2.021f,15.929f),.014f,4);
    }

    // Clamp-on emitters on the two existing 16 mm laterals. Captive flow
    // screw and ribbed adjuster sit above the bed. Outlet points into soil.
    private void Emitter(float x,float z,bool replacement){
        foreach(int s in new[]{-1,1})
            Tube(new(x+.011f*s,.976f,z),new(x+.0145f*s,.976f,z),.0136f,dark,14);
        Tube(new(x,.978f,z-.004f),new(x,.978f,z-.024f),.007f,dark,12);
        Tube(new(x,.963f,z-.024f),new(x,.986f,z-.024f),.0092f,trim,14);
        Tube(new(x,.981f,z-.024f),new(x,.984f,z-.024f),.0108f,dark,14);
        Sleeve(new(x,.984f,z-.024f),new(x,.993f,z-.024f),.0098f,replacement?6:3);
        Fix(new(x,.993f,z-.024f),Vector3.up,.0045f,1);
    }

    private void WaterDistributor(float x){
        const float y=1.366f,z=15.896f;
        // Main inlet from the under-bed supply. The old open-ended horizontal
        // tube now has a real riser, normally closed valve and capped purge end.
        float l=x-.332f;
        V R(float h)=>new(l,h,z);
        Tube(Irr(R(.957f)),Irr(R(1.308f)),.017f,pipe,20);
        Tube(Irr(R(.961f)),Irr(R(1.002f)),.024f,dark);
        HexUnion(R(.997f),R(1.014f),.0265f,metal);
        Sleeve(Irr(R(1.013f)),Irr(R(1.026f)),.019f,0);
        Tube(Irr(R(1.065f)),Irr(R(1.151f)),.026f,metal,20);
        HexUnion(R(1.051f),R(1.069f),.031f,edging);
        HexUnion(R(1.147f),R(1.165f),.031f,edging);
        Tube(new(l,1.108f,z),new(l,1.108f,z-.039f),.027f,edging,24);
        Box("solenoid coil",new(l,1.108f,z-.058f),new(.07f,.073f,.053f),dark);
        Tube(new(l,1.108f,z-.084f),new(l,1.108f,z-.09f),.021f,metal,20);
        Fix(new(l,1.108f,z-.09f),Vector3.back,.009f,3);
        // Cable turns into the side of the coil, with room to undo the nut.
        float g=x-.453f;
        HexUnion(new(g,1.197f,z-.055f),new(g,1.216f,z-.055f),.018f,metal);
        Sleeve(new(g,1.186f,z-.055f),new(g,1.198f,z-.055f),.013f,1);
        Hose(dark,.006f,new(g,1.194f,z-.055f),new(g,1.134f,z-.055f),
            new(g-.013f,1.108f,z-.055f),new(l-.047f,1.108f,z-.055f),12,10);
        HexUnion(new(l-.053f,1.108f,z-.055f),new(l-.034f,1.108f,z-.055f),.014f,pipe);

        Hose(pipe,.0205f,R(1.304f),R(1.341f),new(l+.025f,y,z),new(l+.062f,y,z),10,20);
        Tube(Irr(R(1.286f)),Irr(R(1.313f)),.0235f,metal,24);
        Sleeve(Irr(R(1.282f)),Irr(R(1.289f)),.024f,2);
        Tube(new(l+.057f,y,z),new(x+.575f,y,z),.0205f,pipe,24);
        foreach(float t in new[]{x-.104f,x+.31f}){
            // Rubber saddle in a folded two-bolt cleat.
            Tube(new(t-.017f,y,z),new(t+.017f,y,z),.024f,dark,20);
            Tube(new(t-.011f,y,z),new(t+.011f,y,z),.027f,metal,20);
            Box("clamp spacer",new(t,y,15.943f),new(.029f,.046f,.058f),trim);
            Box("cleat",new(t,y,15.961f),new(.039f,.084f,.020f),metal);
            foreach(int sign in new[]{-1,1})
                Fix(new(t,y+sign*.033f,15.951f),Vector3.back,.0065f,0);
        }
        Tube(new(x+.526f,y,z),new(x+.554f,y,z),.029f,metal,24);
        Sleeve(new(x+.553f,y,z),new(x+.571f,y,z),.022f,0);
        HexUnion(new(x+.568f,y,z),new(x+.594f,y,z),.0325f,pipe);
        Fix(new(x+.594f,y,z),Vector3.right,.010f,2);
        for(int i=0;i<4;i++)MeteringBranch(x,i);
    }

    private void MeteringBranch(float x,int i){
        const float y=1.366f,z=15.896f,angle=24;
        float t=x-.207f+i*.206f;
        V c=new(t,y,z);
        // Screw-down taps angled towards the operator. The inlet and outlet
        // unions are individually replaceable with two open-ended spanners.
        Tube(new(t-.036f,y,z),new(t+.036f,y,z),.0305f,metal,24);
        foreach(int sign in new[]{-1,1}){
            V Along(float length)=>c+V.UnitX*(length*sign);
            HexUnion(Along(.031f),Along(.052f),.037f,pipe);
            Sleeve(Irr(Along(.051f)),Irr(Along(.063f)),.0226f,0);
        }
        float a=angle*MathF.PI/180;
        V n=new(0,MathF.Sin(a),-MathF.Cos(a));
        Vector3 Stem(float d)=>Irr(c+n*d);
        Tube(Stem(.014f),Stem(.04f),.021f,metal,18);
        HexUnion(c+n*.039f,c+n*.054f,.023f,edging);
        Sleeve(Stem(.053f),Stem(.065f),.011f,0);
        Tube(Stem(.064f),Stem(.073f),.019f,dark,20);
        Sleeve(Stem(.071f),Stem(.096f),.0275f,i==2?6:4);
        Tube(Stem(.095f),Stem(.098f),.024f,i==2?valve:trim,24);
        Tube(Stem(.097f),Stem(.099f),.013f,dark,20);
        Fix(Stem(.099f),Irr(n),.0075f,1);
        float roll=i switch{0=>-48f,1=>21f,2=>68f,_=>-10f};
        if(x>7)roll-=16;
        float r=roll*MathF.PI/180;
        var mark=-MathF.Sin(r)*V.UnitX+MathF.Cos(r)*new V(0,MathF.Cos(a),MathF.Sin(a));
        MountedBox("tap witness",Irr(c+n*.098f+mark*.019f),new(.0035f,.008f,.002f),tank)
            .localRotation=Quaternion.Euler(angle,0,roll);

        // Compression collar and ferrule on a reinforced drop. Each hose
        // terminates at a spike in the rear furrow, clear of both plant tags.
        Tube(new(t,y-.014f,z),new(t,y-.064f,z),.015f,metal,16);
        HexUnion(new(t,y-.066f,z),new(t,y-.045f,z),.020f,pipe);
        Sleeve(new(t,y-.079f,z),new(t,y-.065f,z),.014f,3);
        Tube(new(t,y-.078f,z),new(t,y-.093f,z),.0105f,dark,12);
        float dx=i switch{0=>-.04f,1=>-.067f,2=>.044f,_=>.12f};
        float tip=t+dx,depth=15.835f+i*.007f;
        Hose(dark,.007f,new(t,y-.088f,z),new(t,1.176f,z),new(tip,1.09f,depth),new(tip,1.002f,depth),14,10);
        Tube(new(tip,.952f,depth),new(tip,1.009f,depth),.010f,trim,12);
        Tube(new(tip,.985f,depth),new(tip,.993f,depth),.015f,dark,14);
        Sleeve(new(tip,1.005f,depth),new(tip,1.012f,depth),.0106f,5);
    }
}
