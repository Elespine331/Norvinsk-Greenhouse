using UnityEngine;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    private Material masking;

    // The paper sits proud of the post. Bend a short strip over the actual
    // shoulder, including the wrinkle and the two uneven hand-torn ends.
    private void Tack(Material finish,V edge,V right,float rise,float width,float slope,int side){
        var batch=Batch(finish);
        V up=V.UnitY, n=V.Cross(up,right);
        float phase=edge.X+edge.Y*2+edge.Z;
        float[] offsets=[-.039f,-.027f,-.014f,-.003f,0,.004f,.012f,.025f,.042f];
        float[] drop=[0,0,0,0,0,.73f,1,1,1];
        V At(int i,int j){
            float u=j*.25f-.5f;
            float wobble=MathF.Sin(phase+i*7.2f+j*3.7f);
            float along=offsets[i]+(i is 0 or 8?wobble*.0024f:0);
            float across=u*width+along*slope+wobble*.00052f;
            return edge+right*(along*side)+up*across+n*(.00082f+.00021f*wobble-rise*drop[i]);
        }
        for(int i=0;i<offsets.Length;i++)for(int j=0;j<5;j++){
            var a=At(i,j);
            V t=V.Normalize(At(Math.Min(8,i+1),j)-At(Math.Max(0,i-1),j))*side;
            int k=batch.positions.Count;
            batch.Put(a,V.Normalize(V.Cross(up,t)),t,-1,phase+offsets[i]*3,.12f+j*.016f);
            if(i>0&&j>0){
                if(side>0)batch.Quad(k-6,k-5,k,k-1);
                else batch.Quad(k-6,k-1,k,k-5);
            }
        }
    }

    private void HandwrittenSigns(){
        masking=Finish("polymer",Color.white);
        var kraft=new Color(.789f,.672f,.473f);
        if(masking.HasProperty("_Color"))masking.SetColor("_Color",kraft);
        if(masking.HasProperty("_BaseColor"))masking.SetColor("_BaseColor",kraft);

        // RoomUpgrades places the stage3 image over this scrap of packing
        // board. The other two signs stay on the unmodified steel closure.
        Box("packing board",new(7.30f,2.337f,16.246f),new(.433f,.098f,.0066f),masking);
        Tack(metal,new(7.0835f,2.355f,16.242f),V.UnitX,.007f,.031f,.335f,-1);
        Tack(metal,new(7.5165f,2.329f,16.242f),V.UnitX,.007f,.039f,.303f,1);

        // Two old screws hold an abandoned storeroom sign by its top edge.
        // The new paper reminder points at the real switch to its left.
        Box("store room remnant",new(7.515f,1.60f,20.455f),new(.668f,.157f,.011f),trim);
        Label("wetlab",new(7.515f,1.60f,20.4485f),.66f,.15f);
        foreach(float x in new[]{7.199f,7.831f}){
            Fix(new(x,1.662f,20.448f),Vector3.back,.005f,1);
            Tube(new(x,1.538f,20.449f),new(x,1.538f,20.4478f),.0034f,dark,12);
        }
        Tack(masking,new(7.181f,1.572f,20.4485f),V.UnitX,.0115f,.029f,-.28f,-1);
        Tack(dark,new(7.849f,1.627f,20.4485f),V.UnitX,.0115f,.026f,-.23f,1);
    }

    private void TapeTray(float face,int sign,float y,bool greens){
        // The front is a 103 mm straight land between moulded lips. The
        // paper sticks to that surface, rather than a bolted register.
        float z=greens?17.46f:17.67f;
        var holder=new GameObject("GH taped note").transform;
        holder.SetParent(AssemblyRoot,false);
        holder.localPosition=new(face+sign*.0012f,y,z);
        holder.localRotation=Quaternion.Euler(0,-sign*90f,greens?1.3f:-1.65f);
        // H1 takes either low-growing crop. Use the same replaceable stock
        // card as the soil plots, while H2 keeps its permanent trellis note.
        if(greens)tags[4]=Label("ghfield"+BlankCard,Vector3.zero,.255f,.083f,false,holder);
        else Label("wetvine",Vector3.zero,.255f,.083f,false,holder);
        foreach(int d in new[]{-1,1}){
            var anchor=new V(face+.0012f*sign,y+(greens?.009f:-.008f)*d,z+d*sign*.1275f);
            Tack(d==1&&!greens?hydroBlue:masking,anchor,sign*V.UnitZ,.0012f,.024f,.37f*d,d);
        }
    }


    // Spare return hose hanging from a short piece of angle, above the
    // closed drum. Three loops share a single line and two free ends.
    private void SpareHose(){
        const float x=8.103f,y=1.559f;
        Box("hook plate",new(x,1.729f,20.452f),new(.094f,.102f,.017f),metal);
        Fix(new(x,1.756f,20.443f),Vector3.back,.008f,3);
        Fix(new(x,1.695f,20.443f),Vector3.back,.006f,1);
        Box("hook",new(x,1.7187f,20.382f),new(.042f,.007f,.129f),trim);
        Box("hook lip",new(x,1.7295f,20.319f),new(.042f,.041f,.008f),trim);
        const int loops=3;
        V P(float t){
            float a=t*MathF.Tau;
            return new(x+(.144f-.006f*MathF.Cos(a*2+t))*MathF.Cos(a),
                       y+.176f*MathF.Sin(a),20.428f-.027f*t+.002f*MathF.Sin(3*a));
        }
        const int slices=loops*40,sides=8;
        var batch=Batch(dark);
        float travelled=0;
        for(int i=0;i<=slices;i++){
            float t=i/40f;
            V p=P(t),tangent=V.Normalize(P(t+.001f)-P(t-.001f));
            V radial=V.Normalize(V.Cross(tangent,V.UnitZ)),binormal=V.Cross(tangent,radial);
            if(i>0)travelled+=V.Distance(p,P(t-.025f));
            for(int j=0;j<=sides;j++){
                float a=MathF.Tau*(j%sides)/sides;
                V n=radial*MathF.Cos(a)+binormal*MathF.Sin(a);
                int k=batch.positions.Count;
                batch.Put(p+n*.0108f,n,tangent,-1,travelled,.07f*j/sides);
                if(j>0&&i>0)batch.Quad(k-sides-2,k-sides-1,k,k-1);
            }
        }
        V first=P(0),last=P(loops);
        Hose(dark,.0108f,first,first-V.UnitY*.21f,new(8.301f,1.28f,20.42f),new(8.286f,1.182f,20.392f),20,8);
        Tube(new(8.286f,1.191f,20.394f),new(8.286f,1.163f,20.387f),.015f,hydroBlue);
        // A little extra slack crosses the bundled turns, clear of the old plate.
        Hose(dark,.0108f,last,last+V.UnitY*.335f,new(7.918f,1.886f,20.315f),new(7.989f,1.38f,20.298f),28,8);
        Tube(new(7.988f,1.389f,20.298f),new(7.996f,1.334f,20.298f),.016f,metal);
        Tube(new(7.990f,1.373f,20.298f),new(7.993f,1.350f,20.298f),.017f,masking);
        HexUnion(new(7.996f,1.335f,20.298f),new(7.998f,1.316f,20.298f),.021f,edging);
        Tube(new(7.998f,1.316f,20.298f),new(7.9984f,1.314f,20.298f),.011f,dark);
    }

    private void FieldRepairs(Footprints shadow){
        SpareHose();
        // A short shelf extension lead runs down the dry left side and
        // loops below a pair of ties on the old grocery-store upright.
        const float x=5.504f,z=19.392f;
        Hose(dark,.006f,new(6.712f,2.314f,19.39f),new(6.43f,2.28f,19.4f),
             new(5.63f,2.115f,19.41f),new(x,2.098f,z),18,8);
        Tube(new(x,1.316f,z),new(x,2.11f,z),.007f,dark,10);
        foreach(float y in new[]{1.392f,1.856f}){
            Box("cable saddle",new(x,y,z-.006f),new(.016f,.034f,.015f),dark);
            Box("tie head",new(x,y,z+.008f),new(.014f,.011f,.006f),masking);
            MountedBox("tie tail",new(x+.019f,y-.002f,z+.009f),new(.031f,.006f,.002f),masking)
                .localRotation=Quaternion.Euler(0,-6,-11);
            Tube(new(x,y-.003f,z),new(x,y+.003f,z),.009f,masking,10);
        }
        // The patched top return is in front of the low rack. Cover
        // the old hose join with insulation and two worm-drive bands.
        const float rx=6.111f,rz=16.676f;
        Tube(new(rx,1.014f,rz),new(rx,1.124f,rz),.0196f,hydroBlue,20);
        for(int i=0;i<4;i++)
            Tube(new(rx,1.041f+.016f*i,rz),new(rx,1.042f+.016f*i,rz),.0201f,trim,20);
        foreach(float y in new[]{1.027f,1.111f}){
            Tube(new(rx,y-.005f,rz),new(rx,y+.005f,rz),.0213f,hydroSteel,20);
            Box("clamp saddle",new(rx+.019f,y,rz),new(.008f,.012f,.017f),metal);
            Tube(new(rx+.023f,y,rz-.015f),new(rx+.023f,y,rz+.01f),.0045f,hydroSteel,12);
            Fix(new(rx+.023f,y,rz-.015f),Vector3.back,.005f,1);
        }

        // The same masking tape and capped marker are still on the dry
        // worktop, in the gap between the salvaged scale and the crate.
        const float deck=.89897f,cx=6.911f,cz=20.077f;
        void Ring(float inner,float outer,float height,Material m){
            var batch=Batch(m);
            V center=new(cx,deck,cz);
            const int sides=40;
            for(int i=0;i<=sides;i++){
                float a=MathF.Tau*(i%sides)/sides;
                V n=new(MathF.Cos(a),0,MathF.Sin(a)),t=V.Cross(n,V.UnitY);
                int k=batch.positions.Count;
                V high=center+height*V.UnitY;
                void Pair(V p,V q,V normal){
                    batch.Put(p,normal,t,1,.3f+.011f*i,.38f);
                    batch.Put(q,normal,t,1,.3f+.011f*i,.42f);
                }
                Pair(center+outer*n,high+outer*n,n);
                Pair(high+outer*n,high+inner*n,V.UnitY);
                Pair(high+inner*n,center+inner*n,-n);
                if(i>0)for(int j=k;j<k+6;j+=2)batch.Quad(j-6,j-5,j+1,j);
            }
        }
        Ring(.028f,.031f,.031f,trim);
        Ring(.031f,.048f,.030f,masking);
        MountedBox("tape tail",new(cx+.0476f,deck+.015f,cz-.022f),new(.0016f,.029f,.053f),masking)
            .localRotation=Quaternion.Euler(0,-5,0);
        shadow.Round(cx,deck+.0007f,cz,.045f,.008f);
        V pen=new(6.919f,deck+.0095f,19.884f);
        V forward=V.Normalize(new V(.94f,0,-.33f));
        Vector3 End(float u)=>Irr(pen+u*forward);
        Tube(End(-.074f),End(.044f),.0092f,hydroWhite,16);
        Tube(End(-.078f),End(-.070f),.0097f,dark,16);
        Tube(End(.042f),End(.082f),.0099f,dark,16);
        Tube(End(.049f),End(.054f),.0101f,valve,16);
        MountedBox("pen clip",End(.055f)+new Vector3(0,.0109f,0),new(.044f,.003f,.004f),dark)
            .localRotation=Quaternion.Euler(0,19.34f,0);
        shadow.Flat(pen.X,deck+.00065f,pen.Z,.157f,.016f,.006f,19.34f,true);
    }
}
