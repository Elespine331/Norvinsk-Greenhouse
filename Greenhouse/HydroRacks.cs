using UnityEngine;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Fixtures and foliage have no interaction scripts or independent colliders.
    // Reachable edges of each rack share one obstruction on the bunker layer.
    private void HydroRacks(Footprints shadow){
        var cord=Finish("polymer",Color.white);
        if(cord.HasProperty("_Color"))cord.SetColor("_Color",new Color(.82f,.691f,.50f));
        const float z0=16.91f,z1=19.35f,mid=(z0+z1)*.5f;
        // The perforated supermarket rails keep their steel lips, clip-in
        // crossbars, capped feet and different repairs even in the near view.
        for(int rack=0;rack<2;rack++){
            bool greens=rack==0; int sign=greens?1:-1;
            float x=greens?5.877f:8.729f;
            float inboard=x+sign*.373f,outboard=x-sign*.373f;
            var barrier=new GameObject("GH rack envelope "+rack){layer=layer};
            barrier.transform.SetParent(AssemblyRoot,false);
            barrier.transform.localPosition=new(x,1.03f,mid);
            barrier.AddComponent<BoxCollider>().size=new(.81f,2.05f,2.59f);
            shadow.Flat(x,.0064f,mid,.80f,2.46f,.13f);
            foreach(float fx in new[]{outboard,inboard})foreach(float z in new[]{z0,z1}){
                Box("rack upright",new(fx,1.082f,z),new(.038f,2.11f,.061f),greens&&fx==inboard&&z==z0?paint:hydroSteel);
                Box("upright web",new(fx+sign*.019f,1.082f,z),new(.006f,2.11f,.038f),metal);
                Box("folded lip",new(fx+sign*.023f,1.082f,z+.027f),new(.012f,2.11f,.007f),hydroWhite);
                Box("folded lip",new(fx+sign*.023f,1.082f,z-.027f),new(.012f,2.11f,.007f),hydroWhite);
                if(fx==inboard)for(int k=0;k<27;k++){
                    float y=.117f+.0745f*k;
                    Box("shelf eye",new(fx+sign*.0226f,y,z),new(.0027f,.029f,.011f),dark);
                    if(k%3==0)Box("tab",new(fx+sign*.0239f,y-.011f,z),new(.003f,.003f,.013f),hydroSteel);
                }
                Box("rack cap",new(fx,2.139f,z),new(.045f,.011f,.069f),hydroBlue);
                Box("rack base",new(fx,.021f,z),new(.105f,.029f,.124f),dark);
                Box("angle foot",new(fx,.045f,z),new(.094f,.021f,.112f),hydroSteel);
                shadow.Flat(fx,.0078f,z,.103f,.12f,.021f,close:true);
                Fix(new(fx,.139f,z-.031f),Vector3.back,.010f,0);
            }
            float[] shelves=greens?new[]{.694f,1.319f,2.082f}:new[]{.626f,2.082f};
            foreach(float y in shelves){
                foreach(float xx in new[]{x+.272f,x-.272f}){
                    Box("shelving rail",new(xx,y,mid),new(.041f,.051f,2.468f),hydroSteel);
                    Box("extrusion",new(xx+sign*.022f,y-.02f,mid),new(.007f,.009f,2.465f),hydroBlue);
                }
                foreach(float z in new[]{z0,z1}){
                    Box("rack crossbar",new(x,y,z),new(.713f,.065f,.043f),hydroSteel);
                    foreach(float xx in new[]{inboard,outboard}){
                        Box("shelf clip",new(xx,y,z),new(.056f,.085f,.074f),z==z0&&greens&&y<1.4f?metal:hydroBlue);
                        Fix(new(xx,y,z-.0375f),Vector3.back,.011f,2);
                        Fix(new(xx+.028f*sign,y,z),new(sign,0,0),.0095f,1);
                    }
                }
                // Caged grow bars shine down, with a separate dark housing.
                if(y>=1){
                    Box("wet bar",new(x,y-.062f,mid),new(.295f,.056f,2.35f),hydroWhite);
                    foreach(float a in new[]{-.091f,.091f}){
                        lamps.Add(MountedBox("wet strip",new(x+a,y-.099f,mid),new(.049f,.022f,2.291f),warm).GetComponent<MeshRenderer>());
                    }
                    foreach(float z in new[]{16.975f,19.285f})
                        Box("wet guard",new(x,y-.075f,z),new(.32f,.073f,.046f),hydroBlue);
                    Hose(dark,.0091f,new(x,y-.058f,19.302f),new(x,y-.06f,19.45f),
                         new(outboard,y-.222f,19.435f),new(outboard,y+.016f,19.381f),10,8);
                }
            }
            foreach(float z in new[]{z0+.283f,mid,z1-.283f}){
                Box("feed crossmember",new(x,shelves[0],z),new(.676f,.041f,.042f),hydroSteel);
                if(greens)Box("feed crossmember",new(x,shelves[1],z),new(.676f,.041f,.042f),hydroSteel);
            }
            // Recovered storage tote below each rack. Tapered sides, a separate
            // gasket, lock clips, lid, sight glass, recirculation pump and hose.
            const float tz=17.721f;
            Form(x,tz,.298f,.625f,.053f,hydroBlue,true,(.012f,-.043f),(.022f,-.029f),(.446f,0),(.475f,0));
            Form(x,tz,.304f,.632f,.055f,dark,true,(.464f,0),(.484f,0));
            Form(x,tz,.32f,.646f,.069f,hydroWhite,true,(.477f,-.01f),(.486f,0),(.519f,0),(.527f,-.012f));
            Form(x,tz,.275f,.596f,.056f,hydroBlue,true,(.524f,0),(.532f,-.003f));
            shadow.Flat(x,.0075f,tz,.568f,1.181f,.079f,close:true);
            foreach(float z in new[]{17.224f,17.92f,18.235f}){
                Box("tote snap",new(x+sign*.313f,.459f,z),new(.037f,.103f,.071f),hydroSteel);
                Box("tote seam",new(x+sign*.331f,.49f,z),new(.013f,.041f,.057f),dark);
                Fix(new(x+sign*.332f,.438f,z),new(sign,0,0),.008f,2);
            }
            float g=x+sign*.329f;
            Tube(new(g,.076f,17.50f),new(g,.427f,17.50f),.014f,hydroWhite,14);
            Tube(new(g,.084f,17.50f),new(g,.291f,17.50f),.0146f,hydroBlue,14);
            foreach(float h in new[]{.076f,.427f}){
                Tube(new(x+sign*.249f,h,17.5f),new(g+sign*.021f,h,17.5f),.026f,dark);
                Tube(new(g,.05f+h-.07f,17.50f),new(g,.096f+h-.07f,17.50f),.021f,hydroSteel);
            }
            for(int j=0;j<9;j++)Box("float graduation",new(g+sign*.012f,.128f+j*.03f,17.50f),new(.01f,.004f,j%2==0?.034f:.016f),hydroWhite);
            float motor=x+.123f*sign;
            Box("return pump",new(motor,.129f,18.684f),new(.246f,.197f,.375f),hydroBlue);
            Box("pump plinth",new(motor,.024f,18.684f),new(.257f,.035f,.45f),dark);
            for(int k=0;k<9;k++)
                Box("pump ribs",new(motor,.146f,18.52f+.032f*k),new(.253f,.184f,.012f),hydroSteel);
            Tube(new(motor,.134f,18.65f),new(motor,.134f,18.965f),.113f,dark,28);
            Tube(new(motor,.134f,18.69f),new(motor,.134f,18.952f),.107f,hydroSteel,28);
            Tube(new(motor,.135f,18.3f),new(motor,.135f,18.5f),.032f,dark,18);
            foreach(float z in new[]{18.369f,18.452f})
                Tube(new(motor,.135f,z),new(motor,.135f,z+.023f),.041f,hydroSteel,18);
            float riser=outboard+sign*.082f;
            Hose(dark,.025f,new(motor,.136f,18.959f),new(motor,.136f,19.32f),
                 new(riser,.052f,19.423f),new(riser,.42f,19.423f),16,12);
            Tube(new(riser,.419f,19.423f),new(riser,greens?1.42f:.719f,19.423f),.028f,hydroWhite,16);
            foreach(float y in new[]{.431f,.598f}){
                Tube(new(riser,y,19.423f),new(riser,y+.028f,19.423f),.033f,hydroBlue,16);
            }
            for(int tierIndex=0;tierIndex<(greens?2:1);tierIndex++){
                float h=shelves[tierIndex]+.162f;
                float[] offsets=greens?new[]{-.176f,.176f}:new[]{0f};
                Tube(new(riser,h-.055f,19.423f),new(x+(greens?.226f:.045f)*sign,h-.055f,19.423f),.02f,hydroWhite);
                foreach(float delta in offsets){
                    float xx=x+delta,width=greens?.226f:.357f;
                    Form(xx,mid,width*.5f,1.168f,.020f,hydroWhite,true,
                      (h-.137f,-.015f),(h-.128f,-.003f),(h-.121f,0),(h-.018f,0),(h-.012f,-.005f));
                    Box("trough seam",new(xx,h-.012f,mid),new(width-.004f,.006f,2.327f),hydroBlue);
                    Form(xx,mid,width*.5f+.004f,1.174f,.018f,hydroWhite,true,
                      (h-.009f,-.001f),(h-.002f,0),(h,-.005f));
                    foreach(float z in new[]{16.973f,19.287f}){
                        Box("end boot",new(xx,h-.072f,z),new(width+.006f,.133f,.021f),hydroWhite);
                        Box("trough ID",new(xx,h-.087f,z-.011f),new(width*.712f,.021f,.0025f),hydroBlue);
                    }
                    Tube(new(xx,h-.055f,19.296f),new(xx,h-.055f,19.429f),.024f,hydroBlue);
                    Tube(new(xx,h-.055f,19.305f),new(xx,h-.055f,19.342f),.029f,hydroSteel);
                    for(int j=0;j<(greens?6:4);j++){
                        float z=greens?17.174f+.38f*j:17.248f+.586f*j;
                        float radius=greens?.066f:.088f;
                        Tube(new(xx,h-.004f,z),new(xx,h+.008f,z),radius,dark,24);
                        Tube(new(xx,h+.008f,z),new(xx,h+.010f,z),radius*.83f,soil,24);
                        shadow.Round(xx,h+.0008f,z,radius,.034f);
                        if(!greens){
                            Tube(new(xx,h+.004f,z),new(xx,2.088f,z),.0026f,cord,8);
                            Tube(new(xx,2.042f,z),new(xx,2.08f,z),.009f,cord,10);
                        }
                    }
                    // Outlet at the viewing end. Return hose bends down to the
                    // reservoir through a clamped bulkhead beneath the channels.
                    float xx2=xx+sign*(tierIndex==1?.058f:0);
                    Tube(new(xx2,h-.092f,16.98f),new(xx2,h-.092f,16.908f),.024f,hydroSteel);
                    float zz=16.758f-.082f*tierIndex;
                    Hose(dark,.018f,new(xx2,h-.092f,16.909f),new(xx2,h-.092f,zz),
                         new(xx2,h-.104f,zz),new(xx2,h-.193f,zz),12,10);
                    Tube(new(xx2,h-.192f,zz),new(xx2,.562f,zz),.018f,dark,12);
                    Tube(new(xx2,h-.225f,zz),new(xx2,h-.199f,zz),.022f,hydroSteel,12);
                    Hose(dark,.018f,new(xx2,.562f,zz),new(xx2,.383f,zz),
                         new(xx2,.379f,17.077f),new(xx2,.379f,17.133f),14,10);
                    Tube(new(xx2,.379f,17.05f),new(xx2,.379f,17.118f),.027f,hydroSteel);
                }
            }
            if(!greens)Tube(new(x,2.067f,z0),new(x,2.067f,z1),.015f,hydroSteel,12);
            TapeTray(x+sign*(greens?.289f:.1785f),sign,greens?1.413f:.723f,greens);
            Point(greens?"GH leafy":"GH climbing",new(x+sign*.564f,1.872f,18.159f),
                greens?.809f:1.073f,2.43f,new(.919f,.985f,1f));
            if(greens)Point("GH nursery",new(x+.302f,1.107f,18.137f),.507f,1.877f,new(.96f,1f,.987f));
        }
    }
}
