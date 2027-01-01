using UnityEngine;
using UnityEngine.Rendering;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace GreenhouseLab;

internal sealed partial class Room {
    private readonly Dictionary<string, Texture2D> textures=new();
    private readonly Dictionary<string, Material> stencils=new();
    private Material valve, tank, trim;
    private Texture2D Albedo(string id){
        if(textures.TryGetValue(id,out var tex) && tex!=null)return tex;
        using var reader=new BinaryReader(File.OpenRead(SurfacePath(id)));
        var (w,h)=SurfacePixels.Header(reader);
        bool reduce=SurfacePixels.Reduce(id,w,h,RenderBudget.Low);
        var colors=new Il2CppStructArray<Color32>(reduce?w*h/4:w*h);
        SurfacePixels.Read(reader.BaseStream,w,h,reduce,System.Runtime.InteropServices.MemoryMarshal.AsBytes(colors.AsSpan()));
        return UploadSurface(id,w,h,reduce,colors);
    }
    private static string SurfacePath(string id)=>Path.Combine(Plugin.Home,"Resources","Surfaces",id+".rgba");
    private Texture2D UploadSurface(string id,int w,int h,bool reduce,Il2CppStructArray<Color32> colors){
        bool linear=id.EndsWith("_n",StringComparison.Ordinal)||id.EndsWith("_m",StringComparison.Ordinal);
        bool tile=linear||id.EndsWith("_d",StringComparison.Ordinal);
        var tex=Own(new Texture2D(reduce?w/2:w,reduce?h/2:h,TextureFormat.RGBA32,true,linear,false));
        tex.name="GH "+id;tex.wrapMode=tile && w<2048?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
        tex.filterMode=FilterMode.Trilinear;tex.anisoLevel=reduce?2:tile?8:4;
        // Counter mip loss at grazing incidence on the two floor panels. Only
        // our own maps are affected, even if global anisotropy is disabled.
        tex.mipMapBias=id switch{
            "rubber_d"=>-1.1f,"rubber_n"=>-.68f,"earth_d"=>-.61f,"dial" or "stripe"=>-.62f,
            _=>linear?-.18f:tile?-.36f:-.39f};
        // Only the base level is stored on disk. Generate the mip chain in Apply.
        tex.SetPixels32(colors,0);
        tex.Apply(true,true);
        textures[id]=tex;return tex;
    }
    private MeshRenderer Label(string id,Vector3 pos,float w,float h,bool reverse=false,Transform holder=null){
        if(!stencils.TryGetValue(id,out var mat)){
            mat=Finish(id,id=="cleanbench"?new Color(.68f,.70f,.72f):Color.white);
            if(id=="cleanbench"&&mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",.06f);
            mat.mainTexture=Albedo(id);
            stencils.Add(id,mat);
        }
        // The four old switch and leaf decals include a fixed key legend on
        // the left. Keep only ДВЕРЬ at its original aspect on the metal plate.
        bool doorPlate=id is "key" or "key2" or "key3" or "key4";
        float left=doorPlate ? .44f : 0;
        if(doorPlate)w*=1-left;
        var mesh=Own(new Mesh{name="GH plaque"});
        mesh.vertices=new Vector3[]{new(-w/2,-h/2,0),new(-w/2,h/2,0),new(w/2,h/2,0),new(w/2,-h/2,0)};
        mesh.uv=new Vector2[]{new(left,0),new(left,1),new(1,1),new(1,0)};
        mesh.normals=new Vector3[]{Vector3.back,Vector3.back,Vector3.back,Vector3.back};
        mesh.SetTriangles((Il2CppStructArray<int>)new int[]{0,1,2,0,2,3},0,true);
        var go=new GameObject("GH plate "+id);
        go.transform.SetParent(holder==null?AssemblyRoot:holder,false);
        go.transform.localPosition=pos;
        if(reverse)go.transform.localRotation=Quaternion.Euler(0,180,0);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        return renderer;
    }
    private void AnnexBacking(){
        // An equipment partition with a 1.26 m aisle at its east end.
        // The central 1.32 m gap takes the existing tier seal or hydro reveal.
        const float back=16.406f, depth=.098f;
        Box("service backing west",new(3.77f,1.2115f,back),new(5.74f,2.423f,depth),concrete,true);
        Box("service backing east",new(10.20f,1.2115f,back),new(4.48f,2.423f,depth),concrete,true);
        Box("service header",new(7.30f,2.8115f,back),new(12.80f,.777f,depth),concrete,true);
        Box("extractor seat",new(2.84f,2.01f,16.335f),new(.97f,.60f,.05f),trim);
        Box("valve seat",new(4.592f,1.355f,16.34f),new(.48f,.63f,.04f),trim);
        Box("plenum suspension",new(12.505f,3.155f,13.372f),new(1.735f,.09f,.338f),trim);
        Box("plenum duct",new(12.505f,2.645f,13.007f),new(1.71f,.85f,.32f),trim);
        Box("cabinet return",new(1.64f,1.548f,13.007f),new(.14f,3.096f,.314f),trim,true);
    }
    private void Hardware(){
        if(Layout.Annex){
            // HE's connecting wall occupies local Z 12.65..12.85.
            // Nothing here is parented to, or collides with, the HE leaf.
            Box("annex sign mount",new(10.55f,2.56f,12.623f),new(1.10f,.355f,.056f),dark);
            Label("greenhouse",new(10.55f,2.56f,12.594f),1.065f,.32f);
            Box("annex sign back",new(10.55f,2.56f,12.877f),new(.846f,.261f,.056f),trim);
            Label("greenhouse2",new(10.55f,2.56f,12.906f),.835f,.251f,true);
            Box("entrance light",new(10.55f,2.818f,12.952f),new(.595f,.081f,.206f),metal);
            lamps.Add(MountedBox("entry tube",new(10.55f,2.765f,12.985f),new(.511f,.031f,.113f),warm).GetComponent<MeshRenderer>());
            Point("GH entry",new(10.55f,2.43f,13.32f),1.19f,2.40f,new(1f,.897f,.725f));
        }else{
            Box("sign mount",new(7.3f,2.56f,12.735f),new(1.10f,.355f,.056f),dark);
            Label("greenhouse",new(7.3f,2.56f,12.7063f),1.065f,.32f);
            Box("enamel sign flange",new(0,1.60f,-.0382f),new(.846f,.261f,.0064f),trim,false,door);
            Label("greenhouse2",new(0,1.60f,-.042f),.835f,.251f,false,door);
            foreach(int side in new[]{1,-1}){
                Box("key plate backing",new(.01f,1.24f,side*.0387f),new(.388f,.121f,.0074f),trim,false,door);
                Box("warning strip backing",new(0,.265f,side*.0392f),new(1.199f,.081f,.0084f),trim,false,door);
                Label(side<0?"key2":"key4",new(.01f,1.24f,side*.043f),.38f,.114f,side>0,door);
                Label("stripe",new(0,.265f,side*.044f),1.19f,.072f,side>0,door);
                foreach(float y in new[]{.10f,2.14f}){
                    for(int i=-1;i<=1;i++)Fix(new(i*.478f,y+.016f,side*.06f),new(0,0,side),.011f,2,true);
                }
            }
            DoorPull();
            Box("entrance light",new(7.3f,2.818f,12.629f),new(.595f,.081f,.206f),metal);
            lamps.Add(MountedBox("entry tube",new(7.3f,2.765f,12.596f),new(.511f,.031f,.113f),warm).GetComponent<MeshRenderer>());
            Point("GH entry",new(7.30f,2.23f,12.03f),1.89f,2.84f,new(1f,.897f,.725f));
        }
        // Distribution run above the work area.
        Box("end manifold",new(12.625f,2.63f,16.242f),new(.126f,.396f,.23f),trim);
        Box("manifold plate",new(12.625f,2.63f,16.124f),new(.102f,.368f,.012f),metal);
        for(int i=0;i<3;i++){
            float y=2.53f+i*.099f;
            Tube(new(1.573f,y,16.227f),new(12.64f,y,16.227f),.030f,i==0?feed:drain);
            Tube(new(12.539f,y,16.227f),new(12.574f,y,16.227f),.041f,i==0?rust:metal,8);
            Tube(new(1.563f,y,16.227f),new(1.629f,y,16.227f),.046f,trim,16);
            foreach(float x in new[]{4.55f,9.83f})Tube(new(x,y,16.227f),new(x+.078f,y,16.227f),.045f,metal);
        }
        for(int i=0;i<8;i++)Box("pipe clamp",new(2.16f+i*1.48f,2.633f,16.216f),new(.051f,.35f,.13f),metal);
        // Left-end grille and a shutoff valve at the supply manifold.
        Box("extractor case",new(2.84f,2.01f,16.243f),new(1.04f,.659f,.145f),metal,true);
        Box("grille",new(2.84f,2.01f,16.161f),new(.94f,.558f,.024f),dark);
        for(int i=0;i<7;i++)MountedBox("louver",new(2.84f,1.776f+i*.078f,16.11f),new(.95f,.023f,.099f),pipe).localRotation=Quaternion.Euler(-25,0,0);
        Tube(new(4.592f,.05f,16.23f),new(4.592f,2.53f,16.23f),.035f,feed);
        Box("water junction",new(4.592f,1.355f,16.176f),new(.57f,.693f,.298f),metal,true);
        Box("supply surround",new(4.592f,1.537f,16.0254f),new(.461f,.142f,.0038f),trim);
        Label("supply",new(4.592f,1.537f,16.023f),.456f,.137f);
        Tube(new(4.592f,1.258f,16.053f),new(4.592f,1.258f,15.982f),.063f,dark,32);
        Tube(new(4.592f,1.258f,15.952f),new(4.592f,1.258f,15.913f),.038f,dark,24);
        Tube(new(4.438f,1.258f,15.913f),new(4.745f,1.258f,15.913f),.015f,valve);
        Wheel(new(4.592f,1.258f,15.913f),.152f,.016f,valve);
    }
    private readonly List<Light> emergency=new();
    private void GuideLight(Vector3 at,float range=2.15f,float intensity=.985f){
        var go=new GameObject("GH battery marker");
        go.transform.SetParent(AssemblyRoot,false);
        if(Layout.Annex)go.transform.localPosition=at;
        else go.transform.position=at;
        var led=go.AddComponent<Light>();
        led.type=LightType.Point;led.shadows=LightShadows.None;led.color=new Color(1,.56f,.21f);
        led.range=range;led.intensity=intensity;led.enabled=false;
        emergency.Add(led);
    }
    private void Bulkheads(){
        // The two original amber exit markers remain on when the generator stops.
        var amber=Finish("pilot",new(.974f,.562f,.155f),true);
        if(Layout.Annex){
            Box("exit marker",new(10.55f,2.285f,12.885f),new(.337f,.086f,.073f),trim);
            Box("pilot",new(10.55f,2.285f,12.931f),new(.267f,.04f,.024f),amber);
            GuideLight(new(10.55f,2.21f,13.25f));
        }else{
            ReleaseStation(false,amber);
            ReleaseStation(true,amber);
            GuideLight(new(7.869f,1.311f,12.27f));
            GuideLight(new(6.622f,1.33f,13.688f));
        }
        Tube(new(4.592f,0,16.227f),new(4.592f,.065f,16.227f),.062f,metal);
        // Two low-profile anti-slip mats over the damp concrete on the inner side.
        var rubber=Finish("anti-slip",Color.white);
        foreach(float x in new[]{6.746f,7.854f}){
            Box("drain mat",new(x,.007f,14.018f),new(1.1f,.023f,1.552f),rubber);
            foreach(float s in new[]{-1,1}){
                Box("bound edge",new(x+s*.536f,.016f,14.018f),new(.029f,.008f,1.55f),dark);
                Box("bound end",new(x,.016f,14.018f+s*.7595f),new(1.044f,.008f,.036f),dark);
            }
        }
        // Cover the end-wall seam and the back of the masonry visible above the gym.
        Box("utility chase",new(1.64f,Layout.Annex?1.5585f:1.548f,13.795f),new(.144f,Layout.Annex?3.117f:3.138f,1.262f),trim,true);
        for(int i=0;i<3;i++){
            float y=.518f+i*1.024f;
            Box("fuse cabinet",new(1.721f,y,13.81f),new(.06f,.985f,1.112f),metal);
            Box("lock escutcheon",new(1.756f,y,14.24f),new(.014f,.26f,.062f),trim);
            Sleeve(new(1.758f,y-.094f,14.24f),new(1.815f,y-.094f,14.24f),.019f,5);
            Sleeve(new(1.758f,y+.094f,14.24f),new(1.815f,y+.094f,14.24f),.019f,5);
            Sleeve(new(1.807f,y-.109f,14.24f),new(1.807f,y+.109f,14.24f),.016f,4);
            foreach(int sign in new[]{-1,1}){
                Fix(new(1.815f,y+.094f*sign,14.24f),Vector3.right,.008f,1);
                Box("fuse hinge leaf",new(1.754f,y+.336f*sign,13.32f),new(.011f,.12f,.084f),trim);
                Sleeve(new(1.758f,y+.336f*sign-.073f,13.288f),new(1.758f,y+.336f*sign+.073f,13.288f),.014f,5);
                Fix(new(1.7595f,y+.336f*sign,13.342f),Vector3.right,.010f,1);
            }
            for(int j=0;j<3;j++){
                float h=y+.22f+j*.061f;
                Box("slots",new(1.752f,h,13.81f),new(.006f,.031f,.69f),dark);
                MountedBox("pressed vent",new(1.759f,h+.009f,13.81f),new(.019f,.028f,.698f),metal)
                    .localRotation=Quaternion.Euler(0,0,26);
            }
        }
        // Keep the return above head height beside HE's entrance.
        float Height(float y)=>Layout.Annex?3.138f+(y-3.138f)*.72f:y;
        float scale=Layout.Annex ? .72f : 1f;
        Box("east plenum",new(12.505f,Height(2.49f),13.372f),new(1.812f,1.296f*scale,.418f),metal,true);
        Box("east sill",new(12.505f,Height(1.901f),13.578f),new(1.81f,.046f,.141f),trim);
        Box("east screen",new(12.514f,Height(2.554f),13.594f),new(1.62f,.974f*scale,.034f),dark);
        for(int i=0;i<11;i++)
            MountedBox("return air",new(12.51f,Height(2.116f+.088f*i),13.636f),new(1.624f,.027f,.089f),trim).localRotation=Quaternion.Euler(33,0,0);
        foreach(float x in new[]{11.72f,12.503f,13.313f})Box("retainer",new(x,Height(2.55f),13.685f),new(.047f,1.136f*scale,.069f),metal);
    }
    private void Plumbing(float x){
        float left=x-.63f, right=x+.63f;
        Box("shelf",new(x,.129f,15.62f),new(1.397f,.048f,.779f),metal);
        WaterCistern(x);
        foreach(float X in new[]{left,right}){
            float s=X<x?-1:1;
            Hose(dark,.016f,new(x+.55f*s,.47f,15.85f),new(x+.66f*s,.47f,15.85f),
                new(X,.56f,15.85f),new(X,.727f,15.85f));
            Tube(new(X,.679f,15.85f),new(X,.706f,15.85f),.0245f,pipe,8);
            Box("arm bracket",new(X,2.013f,15.629f),new(.074f,.078f,.073f),metal);
        }
        Tube(new(left,2.53f,16.218f),new(left,2.147f,16.218f),.013f,dark);
        Hose(dark,.013f,new(left,2.148f,16.218f),new(left,2.048f,16.218f),
            new(left,2.075f,16.158f),new(left,2.075f,16.026f));
        Tube(new(left,2.075f,16.029f),new(left,2.075f,15.702f),.013f,dark);
        Hose(dark,.013f,new(left,2.075f,15.703f),new(left,2.075f,15.59f),
            new(left,2.087f,15.57f),new(left,1.99f,15.57f));
        for(int i=0;i<2;i++){
            float z=15.418f+i*.357f;
            Tube(new(x-.659f,.976f,z),new(x+.659f,.976f,z),.008f,dark);
            for(int j=0;j<4;j++)Tube(new(x-.48f+.312f*j,.976f,z),new(x-.448f+.312f*j,.976f,z),.012f,trim);
        }
    }
}
