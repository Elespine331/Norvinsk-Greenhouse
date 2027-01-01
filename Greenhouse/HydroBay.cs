using UnityEngine;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

// The old reserve panel remains the physical boundary until tier 3.
// Both states are built at load so a change of tier cannot expose a void.
internal sealed partial class Room {
    private GameObject closure;
    private Material hydroWhite,hydroBlue,hydroSteel;
    private void InstallSeal(){
        closure=new GameObject("GH reserve bulkhead");
        closure.transform.SetParent(root.transform,false);
        equipmentParent=closure.transform;
        try{
            if(Layout.Annex){
                // The east aisle reaches the back of the wet bay. Keep that
                // footprint occupied until ShowEquipment swaps in the racks.
                Box("reserve service bay",new(7.30f,1.2115f,18.5025f),new(4.176f,2.423f,4.095f),concrete,true);
                Box("seal lintel",new(7.30f,2.3315f,16.406f),new(1.32f,.183f,.098f),concrete);
            }
            Box("future extension inset",new(7.30f,1.12f,16.325f),new(1.28f,2.24f,.045f),paint,true);
            foreach(float x in new[]{6.64f,7.96f})Box("sealed edge",new(x,1.15f,16.28f),new(.082f,2.30f,.131f),metal);
            foreach(float y in new[]{1.06f,2.27f})Box("bracing",new(7.30f,y,16.264f),new(1.41f,.082f,.145f),metal,true);
            Box("reserve backing",new(7.3f,1.49f,16.29935f),new(.565f,.177f,.0074f),trim);
            Box("stage tab",new(7.3f,1.79f,16.29935f),new(.44f,.104f,.0074f),trim);
            Label("reserve",new(7.30f,1.49f,16.295f),.555f,.167f);
            foreach(float y in new[]{.24f,1.94f}){
                Box("seal strap",new(7.3f,y,16.256f),new(1.40f,.062f,.108f),metal);
                foreach(float x in new[]{6.70f,7.90f})
                    Fix(new(x,y,16.202f),Vector3.back,.022f,3);
            }
            Label("stripe",new(7.30f,1.059f,16.19075f),1.207f,.058f);
            foreach(int side in new[]{-1,1})foreach(float y in new[]{1.06f,2.27f})
                Fix(new(7.3f+.631f*side,y,16.1915f),Vector3.back,.015f,0);
            BakeHardware();
        }finally{equipmentParent=null;}
    }

    // Close the reveal between the inner ceiling and the higher overview
    // mask at oblique viewing angles. HE supplies its own outer shell.
    private void WetBayReturns(){
        const float y=2.36f,height=.755f;
        var batch=Batch(dark);
        V a=new(WallOpenings.WetLeft,y,WallOpenings.WetFront), b=new(WallOpenings.WetRight,y,WallOpenings.WetFront),
          c=new(WallOpenings.WetRight,y,WallOpenings.WetBack), d=new(WallOpenings.WetLeft,y,WallOpenings.WetBack);
        Edge(a,b);Edge(b,c);Edge(c,d);Edge(d,a);
        void Edge(V from,V to){
            int k=batch.positions.Count;
            V t=V.Normalize(to-from), n=V.Cross(t,V.UnitY), up=V.UnitY*height;
            float width=(to-from).Length();
            batch.Put(from,n,t,1,0,0);
            batch.Put(to,n,t,1,width,0);
            batch.Put(to+up,n,t,1,width,height);
            batch.Put(from+up,n,t,1,0,height);
            batch.Quad(k,k+1,k+2,k+3);
        }
    }

    private void HydroBay(){
        Material Tint(string source,string name,Color tint){
            Material m=Finish(source,Color.white);
            m.name="GH hydro "+name;
            if(m.HasProperty("_Color"))m.SetColor("_Color",tint);
            if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",tint);
            return m;
        }
        hydroWhite=Tint("polymer","ivory",new(.804f,.853f,.868f));
        hydroBlue=Tint("polymer","service blue",new(.322f,.529f,.665f));
        hydroSteel=Tint("brushed inox","fittings",new(.94f,.988f,1f));
        Material floor=Tint("lining","floor",new(.70f,.71f,.72f)),
            lining=Tint("lining","lime",new(.92f,.975f,.99f)),
            rubber=Finish("anti-slip",Color.white);
        var ao=new Footprints();
        // Original basement wall at Z=16.357. The existing ground plane
        // behind it is a layer-0 quad. Provide independent layer-18 support.
        // HE already supplies a solid floor. Our partition backs both cheeks.
        Box("wet deck",new(7.30f,-.045f,18.435f),new(4.125f,.100f,4.16f),floor,!Layout.Annex);
        Box("transition plate",new(7.30f,-.017f,16.37f),new(1.257f,.06f,.372f),hydroSteel,!Layout.Annex);
        if(Layout.Annex)Box("door head",new(7.30f,2.332f,16.347f),new(1.32f,.174f,.216f),hydroBlue,true);
        else Box("door head",new(7.30f,2.332f,16.361f),new(1.437f,.174f,.224f),hydroBlue,true);
        Box("door return",new(7.30f,2.273f,16.433f),new(1.397f,.096f,.106f),hydroWhite);
        if(Layout.Annex)Box("hydro cap",new(7.30f,2.383f,18.4925f),new(4.15f,.080f,4.075f),lining,true);
        else Box("hydro cap",new(7.30f,2.383f,18.45f),new(4.15f,.080f,4.16f),lining,true);
        if(!Layout.Annex)WetBayReturns();
        float wallY=Layout.Annex?1.1715f:1.17f, wallHeight=Layout.Annex?2.343f:2.362f;
        Box("wet wall",new(7.3f,wallY,20.505f),new(4.16f,wallHeight,.09f),lining,true);
        foreach(int d in new[]{-1,1}){
            float X(float x)=>7.3f+x*d;
            Box("reveal",new(X(.623f),1.122f,16.352f),new(.072f,2.244f,.212f),hydroSteel,true);
            Box("reveal lip",new(X(.658f),1.122f,16.236f),new(.135f,2.244f,.023f),hydroBlue);
            if(!Layout.Annex)Box("wet return",new(X(1.326f),1.17f,16.41f),new(1.40f,2.362f,.10f),lining,true);
            Box("wet side",new(X(2.044f),wallY,Layout.Annex?18.4575f:18.46f),new(.088f,wallHeight,Layout.Annex?4.005f:4.01f),lining,true);
            for(int j=0;j<6;j++) Fix(new(X(.653f),.085f+j*.407f,16.223f),Vector3.back,.009f,2);
            foreach(float y in new[]{.136f,.367f,1.844f,2.075f}){
                Box("reveal splice",new(X(.653f),y,16.219f),new(.12f,.053f,.012f),hydroWhite);
            }
            // Recovered food-preparation wall panels. Retain the damaged concrete above.
            for(int i=0;i<5;i++){
                Box("lower wet liner",new(X(1.989f),.564f,16.86f+.80f*i),new(.024f,1.118f,.796f),i==(d<0?1:3)?paint:hydroBlue);
                Box("return channel",new(X(1.973f),.564f,16.46f+.80f*i),new(.014f,1.118f,.022f),hydroSteel);
            }
            Box("cap trim",new(X(1.979f),1.126f,18.46f),new(.058f,.032f,4),hydroSteel);
            Box("skirting",new(X(1.978f),.067f,18.46f),new(.054f,.126f,4),dark);
            Box("door cheek liner",new(X(1.31f),.564f,16.473f),new(1.322f,1.118f,.026f),hydroBlue);
            Box("door cheek",new(X(1.31f),1.126f,16.484f),new(1.348f,.032f,.033f),hydroSteel);
            Box("drain mat",new(X(.422f),.010f,18.082f),new(.722f,.012f,2.99f),rubber);
            Box("slot edge",new(X(.052f),.009f,18.08f),new(.010f,.013f,3f),hydroSteel);
            Box("lighting conduit",new(X(.51f),2.316f,18.415f),new(.046f,.054f,3.86f),hydroSteel);
            Tube(new(X(.588f),2.314f,16.52f),new(X(.588f),2.314f,20.458f),.012f,dark,10);
            for(int k=0;k<6;k++)Box("cable bracket",new(X(.55f),2.299f,16.65f+k*.72f),new(.157f,.032f,.023f),hydroBlue);
        }
        Box("trench",new(7.3f,.007f,18.08f),new(.096f,.007f,3),dark);
        for(int i=0;i<100;i++)Box("floor drain",new(7.3f,.011f,16.595f+.03f*i),new(.096f,.008f,.014f),hydroSteel);
        for(int i=0;i<5;i++){
            float x=5.70f+.80f*i;
            Box("service liner",new(x,.564f,20.452f),new(.797f,1.118f,.019f),i==3?paint:hydroBlue);
            Box("service joint",new(x-.4f,.564f,20.437f),new(.018f,1.118f,.023f),hydroSteel);
            foreach(float y in new[]{.147f,1.04f})Fix(new(x+.356f,y,20.442f),Vector3.back,.009f,2);
        }
        Box("service cap",new(7.30f,1.126f,20.436f),new(4,.032f,.051f),hydroSteel);
        Box("service skirting",new(7.30f,.063f,20.435f),new(4,.116f,.056f),dark);
        // Battery-backed egress markers. These use the same independent light
        // circuit as the front exit, never the growth / mains state.
        var pilot=Finish("pilot",new(.85f,.399f,.113f),true);
        Box("escape marker",new(7.30f,2.191f,16.47f),new(.337f,.086f,.073f),hydroBlue);
        Box("pilot",new(7.30f,2.191f,16.516f),new(.267f,.04f,.024f),pilot);
        foreach(float x in new[]{7.17f,7.43f})
            Box("lamp guard",new(x,2.19f,16.522f),new(.011f,.079f,.016f),hydroSteel);
        GuideLight(new(7.30f,1.91f,16.799f),3.55f,.842f);
        Box("reserve panel",new(7.31f,.611f,20.411f),new(.177f,.119f,.071f),hydroSteel);
        Box("pilot",new(7.31f,.611f,20.368f),new(.12f,.04f,.018f),pilot);
        GuideLight(new(7.31f,.643f,19.556f),2.926f,.412f);
        // Independent luminaires follow the hideout's existing power and lighting.
        foreach(float z in new[]{17.00f,19.87f}){
            Box("batten",new(7.30f,2.284f,z),new(1.254f,.073f,.127f),hydroSteel);
            lamps.Add(MountedBox("batten panel",new(7.30f,2.235f,z),new(1.125f,.031f,.097f),warm).GetComponent<MeshRenderer>());
            foreach(int s in new[]{-1,1})Box("batten cap",new(7.30f+.592f*s,2.246f,z),new(.062f,.054f,.125f),hydroBlue);
        }
        Point("GH overhead",new(7.29f,1.865f,17.19f),.72f,3.59f,new(.893f,.971f,1f));
        Point("GH rear worklight",new(7.33f,1.855f,19.43f),1.06f,3.80f,new(.907f,.948f,1f));
        HandwrittenSigns();
        FieldRepairs(ao);
        HydroNative();
        HydroRacks(ao);
        AttachFootprints("hydro",ao);
        Info("Hydro bay 4x4 m, two soil beds retained, dual channels and trellis ready");
    }
}
