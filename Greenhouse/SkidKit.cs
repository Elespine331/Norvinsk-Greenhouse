using UnityEngine;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Sweep a radiused edge around the corners of a convex blank. The second
    // radius rolls the front and rear lips. Flats keep their own tangent plane,
    // so a spanner nut doesn't shade like a low-resolution cylinder.
    private void SkidBlank(V front,V axis,V across,Material finish,float depth,float round,float lip,
        int segments,params V[] corners){
        var batch=Batch(finish);
        V up=V.Cross(axis,across);
        int count=corners.Length*(segments+1);
        V[] points=new V[count+1],normals=new V[count+1];
        float[] u=new float[count+1];
        const float density=1.65f;
        float offset=front.X+.5f*front.Z;
        for(int i=0;i<=count;i++){
            int c=(i%count)/(segments+1);
            V vertex=corners[c];
            V n0=V.Normalize(V.Cross(vertex-corners[(c+corners.Length-1)%corners.Length],axis));
            V n1=V.Normalize(V.Cross(corners[(c+1)%corners.Length]-vertex,axis));
            V n=V.Normalize(V.Lerp(n0,n1,(i%(segments+1))/(float)segments));
            points[i]=vertex+n*round;
            normals[i]=n;
            u[i]=i==0?offset:u[i-1]+density*V.Distance(points[i],points[i-1]);
        }
        // Roll half the corner at each shoulder, keeping a crisp axial land.
        for(int k=0;k<4;k++){
            float axial=k switch {0=>0,1=>lip,2=>depth-lip,_=>depth};
            float inset=k==0||k==3?lip:0;
            for(int i=0;i<=count;i++){
                V n=normals[i];
                V face=k switch{0=>-axis,3=>axis,_=>n};
                int h=batch.positions.Count;
                batch.Put(front+points[i]-n*inset+axial*axis,face,V.Cross(axis,n),1,
                    u[i],front.Y+density*axial);
                if(i>0 && k>0)batch.Quad(h-count-2,h-count-1,h,h-1);
            }
        }
        foreach(int s in new[]{-1,1}){
            int start=batch.positions.Count;
            V origin=s<0?front:front+axis*depth;
            void Face(V p)=>batch.Put(origin+p,axis*s,across,s,offset+density*V.Dot(p,across),
                front.Y+density*V.Dot(p,up));
            Face(V.Zero);
            for(int i=0;i<count;i++){
                Face(points[i]-lip*normals[i]);
                int next=start+1+(i+1)%count;
                if(s>0)batch.Triangle(start,start+i+1,next);
                else batch.Triangle(start,next,start+i+1);
            }
        }
    }

    // Coordinates refer to the exposed surface. The mounting side is at z+depth.
    private void SkidPlate(Material mat,V front,float width,float height,float depth,float r,float bevel,
        float degrees=0,float top=0){
        float a=degrees*MathF.PI/180;
        V right=new(MathF.Cos(a),MathF.Sin(a),0),up=V.Cross(V.UnitZ,right);
        V baseEdge=right*(width*.5f-r),topEdge=top==0?baseEdge:right*(top*.5f-r);
        V side=up*(height*.5f-r);
        SkidBlank(front,V.UnitZ,right,mat,depth,r,bevel,4,
            -baseEdge-side,baseEdge-side,topEdge+side,-topEdge+side);
    }

    private void SkidHex(V a,V b,float radius,Material metalwork,float phase=0){
        V axis=V.Normalize(b-a),right=MathF.Abs(axis.X)<.98f?V.UnitX:V.UnitY;
        V up=V.Cross(axis,right);
        V[] corners=new V[6];
        for(int i=0;i<6;i++){
            float theta=i*MathF.Tau/6+phase;
            corners[i]=radius*.88f*(MathF.Cos(theta)*right+MathF.Sin(theta)*up);
        }
        SkidBlank(a,axis,right,metalwork,V.Distance(a,b),radius*.12f,radius*.077f,2,corners);
    }

    private void SkidPlatePins(Vector3 center,float width){
        // Both nameplates use a 480 by 160 stamp with witness marks 22 px in.
        float px=width/480;
        foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1})
            Fix(new(center.x+218*px*i,center.y+58*px*j,center.z),new(0,0,-1),.0032f,1);
    }
    private void SkidStarter(){
        var face=new Vector3(0,0,-1);
        // The inner seal just shows at the edge of the rolled steel lid. The
        // four screw positions are also registered in the door's painted map.
        SkidPlate(dark,new(2.4f,1.31f,16.16f),.377f,.383f,.012f,.011f,.002f);
        SkidPlate(pipe,new(2.4f,1.31f,16.138f),.373f,.379f,.024f,.008f,.002f);
        Stamp("starterDoor",new(2.4f,1.31f,16.1375f),.365f,.371f);
        foreach(float x in new[]{2.246f,2.554f})foreach(float y in new[]{1.146f,1.474f})
            Fix(new(x,y,16.1375f),face,.009f,1);
        SkidPlate(metal,new(2.4f,1.195f,16.134f),.227f,.08f,.0045f,.004f,.001f);
        Stamp("starter",new(2.4f,1.195f,16.1335f),.22f,.07333f);
        SkidPlatePins(new(2.4f,1.195f,16.1335f),.22f);

        // Escutcheon and cam lock. The nose of the moulded handle points at
        // the left-hand index, leaving both positions on the yellow field legible.
        const float py=1.359f;
        SkidPlate(dark,new(2.4f,py,16.131f),.167f,.167f,.008f,.009f,.002f);
        SkidPlate(edging,new(2.4f,py,16.117f),.162f,.162f,.015f,.007f,.002f);
        Stamp("isolator",new(2.4f,py,16.1165f),.154f,.154f);
        foreach(int s in new[]{-1,1})Fix(new(2.4f+.064f*s,py-.064f,16.1165f),face,.0044f,2);
        Tube(new(2.4f,py,16.118f),new(2.4f,py,16.107f),.056f,dark,44);
        Sleeve(new(2.4f,py,16.108f),new(2.4f,py,16.099f),.052f,4);
        Tube(new(2.4f,py,16.101f),new(2.4f,py,16.096f),.045f,metal,44);
        Tube(new(2.4f,py,16.097f),new(2.4f,py,16.088f),.041f,valve,44);
        V index=new(-.7071068f,.7071068f,0);
        var center=new V(2.4f,py,16.062f);
        SkidPlate(valve,center+index*.004f,.041f,.111f,.029f,.009f,.0041f,45,.028f);
        SkidPlate(edging,center+index*.043f-V.UnitZ*.0013f,.006f,.018f,.0018f,.002f,.00055f,45);
        Fix(new(2.417f,py-.017f,16.062f),face,.006f,2);

        // Replaceable screw-in fuse holder and an unlit amber pilot on either side.
        Tube(new(2.272f,py,16.14f),new(2.272f,py,16.131f),.018f,dark,24);
        Sleeve(new(2.272f,py,16.132f),new(2.272f,py,16.12f),.016f,4);
        Fix(new(2.272f,py,16.12f),face,.009f,1);
        Tube(new(2.528f,py,16.14f),new(2.528f,py,16.131f),.022f,dark,28);
        Sleeve(new(2.528f,py,16.132f),new(2.528f,py,16.124f),.019f,1);
        Tube(new(2.528f,py,16.126f),new(2.528f,py,16.12f),.0145f,dark,28);
        Tube(new(2.528f,py,16.123f),new(2.528f,py,16.115f),.0125f,edging,28);
        // Rubber seals sit against the enclosure. Brass threads stay visible
        // between the locknuts and the knurled ferrules.
        foreach(float x in new[]{2.32f,2.501f}){
            const float z=16.244f;
            Tube(new(x,1.107f,z),new(x,1.1f,z),.024f,dark,24);
            SkidHex(new(x,1.088f,z),new(x,1.101f,z),.024f,metal);
            Sleeve(new(x,1.08f,z),new(x,1.089f,z),.017f,0);
            Sleeve(new(x,1.066f,z),new(x,1.081f,z),.021f,1);
            Tube(new(x,1.067f,z),new(x,1.06f,z),.015f,dark,20);
        }
    }

    private void SkidValve(){
        const float x=2.765f,z=16.198f,y=1.008f;
        // Union nuts clamp the ball valve on both sides of the casting.
        foreach(int s in new[]{-1,1}){
            float yc=y+.054f*s;
            SkidHex(new(x,yc,z),new(x,yc+.035f*s,z),.047f,pipe,.21f*s);
            Sleeve(new(x,yc+.034f*s,z),new(x,yc+.049f*s,z),.0345f,0);
            Tube(new(x,yc+.047f*s,z),new(x,yc+.055f*s,z),.0355f,metal,28);
        }
        Sleeve(new(x,.961f,z),new(x,.971f,z),.043f,3);
        Tube(new(x,y,16.16f),new(x,y,16.134f),.031f,metal,28);
        SkidHex(new(x,y,16.137f),new(x,y,16.122f),.026f,pipe,.31f);
        Tube(new(x,y,16.124f),new(x,y,16.116f),.019f,dark,24);
        // A folded stop catches the fixed lug at full travel. The tang
        // continues inside a rounded vinyl dip coat rather than meeting its end.
        Box("valve lug",new(x-.025f,y+.013f,16.132f),new(.012f,.017f,.026f),metal);
        Box("lever stop",new(x-.016f,y+.024f,16.121f),new(.008f,.014f,.023f),pipe);
        SkidPlate(pipe,new(x,y+.063f,16.106f),.039f,.168f,.012f,.014f,.002f,0,.03f);
        Fix(new(x,y,16.106f),new(0,0,-1),.011f,3);
        SkidPlate(valve,new(x,1.119f,16.102f),.039f,.128f,.02f,.009f,.004f,0,.035f);
        SkidPlate(valve,new(x,1.062f,16.1f),.041f,.012f,.024f,.005f,.002f);
        for(int i=0;i<3;i++)
            SkidPlate(valve,new(x,1.15f+.008f*i,16.1005f),.024f,.004f,.0025f,.0019f,.0008f);
    }

    private void SkidGauge(){
        // A tapped boss just upstream of the filter train. Use the existing
        // service-water scale and put the needle in front of the enamel face.
        const float x=3.077f,z=16.198f,y=1.521f;
        Tube(new(x,1.396f,z),new(x,1.424f,z),.021f,metal,24);
        Sleeve(new(x,1.423f,z),new(x,1.438f,z),.014f,0);
        SkidHex(new(x,1.434f,z),new(x,1.452f,z),.02f,metal);
        Tube(new(x,1.451f,z),new(x,1.47f,z),.013f,pipe,20);
        Tube(new(x,y,16.232f),new(x,y,16.169f),.067f,dark,48);
        Tube(new(x,y,16.172f),new(x,y,16.157f),.0685f,pipe,48);
        Tube(new(x,y,16.158f),new(x,y,16.155f),.061f,dark,48);
        try{PressureFace(new(x,y,16.1545f),.0555f);}
        catch(Exception ex) when(ex is IOException or InvalidDataException){
            Info("Using spare gauge face "+ex.Message);
            Tube(new(x,y,16.155f),new(x,y,16.1545f),.0555f,tank,40);
        }
        Wheel(new(x,y,16.154f),.058f,.0034f,metal);
        // The angular scale runs from -131 to +131 degrees over six bar.
        SkidPlate(dark,new(x+.0043f,y+.014f,16.152f),.0056f,.06f,.0018f,.0011f,.00048f,-17,.0025f);
        Tube(new(x,y,16.154f),new(x,y,16.151f),.006f,dark,16);
        Fix(new(x,y,16.151f),new(0,0,-1),.0033f,1);
    }
}
