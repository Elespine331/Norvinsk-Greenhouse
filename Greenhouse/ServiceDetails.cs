using UnityEngine;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // The dial and valve are mechanical props. Neither touches the water system.
    private void Overhaul(){
        void Bolt(float x,float y,float z,Material head,float r=.011f){
            Fix(new(x,y,z),Vector3.back,r,ReferenceEquals(head,dark)?1:
                ReferenceEquals(head,rust)||r>=.02f?3:ReferenceEquals(head,metal)?2:0);
        }
        foreach(int s in new[]{-1,1}){
            float jamb=7.30f+.617f*s;
            if(!Layout.Annex)foreach(float y in new[]{.225f,.48f,1.37f,1.93f,2.19f}){
                Bolt(jamb,y,12.7225f,y<.5f?rust:pipe);
                Fix(new(jamb,y,13.2375f),Vector3.forward,.0105f,2);
            }
            foreach(float y in new[]{1.052f,1.658f})Bolt(4.592f+.252f*s,y,16.027f,s<0?rust:pipe);
            foreach(float y in new[]{1.711f,2.31f})Bolt(2.84f+.49f*s,y,16.171f,pipe);
            if(!Layout.Annex)foreach(float y in new[]{.08f,2.035f}){
                Box("weld plate",new(jamb,y,12.716f),new(.114f,.12f,.014f),y<1?rust:trim);
                Bolt(jamb,y,12.709f,pipe,.015f);
            }
            foreach(float y in new[]{1.08f,1.30f})Bolt(4.592f+.204f*s,y,16.027f,metal,.006f);
            Bolt(4.592f+.215f*s,1.515f,16.023f,metal,.006f);
        }
        // Wall ties bridge the gap between the three mains and the concrete.
        for(int i=0;i<8;i++){
            float x=2.16f+i*1.48f;
            Box("hanger",new(x,2.63f,16.316f),new(.077f,.432f,.081f),i%3==1?rust:trim);
            foreach(float y in new[]{2.482f,2.783f})Bolt(x,y,16.151f,i%3==0?rust:pipe);
        }
        foreach(float x in new[]{4.515f,9.8f}){
            for(int j=0;j<3;j++){
                float y=2.53f+j*.099f;
                Tube(new(x,y,16.227f),new(x+.032f,y,16.227f),.04f,j==0?rust:trim,8);
                Tube(new(x+.032f,y,16.227f),new(x+.042f,y,16.227f),.043f,dark);
            }
        }
        foreach(float y in new[]{.31f,.985f,1.75f,2.454f}){
            Tube(new(4.592f,y,16.23f),new(4.592f,y+.036f,16.23f),.051f,y>1.6f?metal:rust,8);
            Tube(new(4.592f,y+.038f,16.23f),new(4.592f,y+.049f,16.23f),.043f,dark);
        }
        Box("valve access",new(4.592f,1.245f,16.024f),new(.383f,.373f,.012f),trim);
        foreach(int s in new[]{-1,1}){
            foreach(float h in new[]{1.078f,1.408f})Fix(new(4.592f+s*.171f,h,16.018f),Vector3.back,.009f,1);
            float x=4.592f+s*.236f;
            foreach(float h in new[]{1.116f,1.40f}){
                Box("water box hinge",new(x,h,16.022f),new(.037f,.08f,.013f),metal);
                Sleeve(new(x+.018f*s,h-.044f,16.011f),new(x+.018f*s,h+.044f,16.011f),.009f,5);
                Fix(new(x-.006f*s,h,16.0155f),Vector3.back,.0056f,2);
            }
        }
        Stamp("flow",new(4.592f,1.648f,16.0263f),.198f,.0594f);
        Sleeve(new(4.592f,1.258f,15.987f),new(4.592f,1.258f,15.973f),.073f,1);
        Sleeve(new(4.592f,1.258f,15.974f),new(4.592f,1.258f,15.941f),.046f,0);
        Tube(new(4.592f,1.258f,16.021f),new(4.592f,1.258f,15.999f),.107f,rust,32);
        Tube(new(4.592f,1.258f,15.999f),new(4.592f,1.258f,15.988f),.081f,pipe,24);
        for(int i=0;i<6;i++){
            float angle=i*MathF.Tau/6;
            Bolt(4.592f+.094f*MathF.Sin(angle),1.258f+.094f*MathF.Cos(angle),15.999f,metal,.008f);
        }
        Tube(new(4.592f,1.258f,15.938f),new(4.592f,1.258f,15.885f),.045f,valve,24);
        Bolt(4.592f,1.258f,15.885f,pipe,.024f);
        Tube(new(4.592f,1.111f,15.913f),new(4.592f,1.405f,15.913f),.013f,valve);
        // Recessed pressure gauge. Its scale is a circular face below the needle.
        const float gx=4.436f,gy=1.884f;
        Tube(new(gx,1.69f,16.108f),new(gx,1.821f,16.108f),.017f,pipe);
        HexUnion(new(gx,1.711f,16.108f),new(gx,1.749f,16.108f),.028f,metal);
        Sleeve(new(gx,1.748f,16.108f),new(gx,1.768f,16.108f),.019f,0);
        Sleeve(new(gx,1.765f,16.108f),new(gx,1.781f,16.108f),.025f,3);
        Tube(new(gx,gy,16.163f),new(gx,gy,16.046f),.118f,dark,40);
        Sleeve(new(gx,gy,16.047f),new(gx,gy,16.034f),.113f,5);
        Tube(new(gx,gy,16.034f),new(gx,gy,16.03f),.097f,tank,40);
        Wheel(new(gx,gy,16.029f),.099f,.005f,trim);
        try{
            PressureFace(new(gx,gy,16.029f),.097f);
        }catch(Exception ex) when(ex is IOException or InvalidDataException){
            Plugin.Journal.LogWarning("Using plain dial: "+ex.Message);
            for(int i=-16;i<=16;i++){
                float a=i*MathF.PI/22;
                MountedBox("graduation",new(gx+.081f*MathF.Sin(a),gy+.081f*MathF.Cos(a),16.028f),
                    new(.0038f,i%4==0?.023f:.011f,.003f),i>=12?valve:dark).localRotation=Quaternion.Euler(0,0,-a*180/MathF.PI);
            }
        }
        MountedBox("needle",new(gx-.014f,gy+.018f,16.023f),new(.006f,.091f,.004f),valve).localRotation=Quaternion.Euler(0,0,38);
        Tube(new(gx,gy,16.031f),new(gx,gy,16.019f),.006f,pipe);
        Bolt(gx,gy,16.02f,dark,.008f);
    }
}
