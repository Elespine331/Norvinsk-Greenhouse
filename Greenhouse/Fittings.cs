using UnityEngine;
using UnityEngine.Rendering;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

internal sealed partial class Room {
    Material metal, edging, concrete, paint, dark, soil, pipe;
    Shader lit, glow;
    Material Finish(string id, Color color,bool luminous=false) {
        var mat=Own(new Material(luminous?glow:lit){name="Greenhouse "+id});
        if(mat.HasProperty("_Color"))mat.SetColor("_Color",color);
        if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",color);
        if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",.19f);
        if(!luminous)Surface(mat,id);
        return mat;
    }
    // Pure decoration can be beveled directly in the batch. Only emit a
    // temporary Transform if the caller actually rotates it before baking.
    private void Box(string name,Vector3 center,Vector3 size,Material mat,bool collision=false,Transform parent=null){
        if(collision||ReferenceEquals(mat,warm)||name=="pilot")
            MountedBox(name,center,size,mat,collision,parent);
        else parts.Add(new(null,center,size,mat,parent!=null,false,name));
    }
    private Transform MountedBox(string name,Vector3 center,Vector3 size,Material mat,bool collision=false,Transform parent=null){
        bool emissive=ReferenceEquals(mat,warm)||name=="pilot";
        var obj=emissive?GameObject.CreatePrimitive(PrimitiveType.Cube):new GameObject("GH part");
        obj.name="GH "+name;
        obj.layer=0;
        obj.transform.SetParent(parent!=null?parent:AssemblyRoot,false);
        obj.transform.localPosition=center;
        obj.transform.localScale=size;
        if(emissive){
            var r=obj.GetComponent<MeshRenderer>();
            r.sharedMaterial=mat;
            r.shadowCastingMode=ShadowCastingMode.Off;
            var c=obj.GetComponent<BoxCollider>();
            c.enabled=false;Obj.Destroy(c);
        }else parts.Add(new(obj.transform,center,size,mat,parent!=null,collision,name));
        if(collision){
            var shape=new GameObject(obj.name+" solid"){layer=layer};
            shape.transform.SetParent(obj.transform,false);
            shape.AddComponent<BoxCollider>().size=Vector3.one;
        }
        return obj.transform;
    }
    void Point(string name,Vector3 at,float intensity,float range,Color color){
        var go=new GameObject(name);
        go.transform.SetParent(AssemblyRoot,false);
        if(Layout.Annex)go.transform.localPosition=at;
        else go.transform.position=at;
        var light=go.AddComponent<Light>();
        light.type=LightType.Point;
        light.shadows=LightShadows.None;
        light.range=range;light.color=color;light.intensity=intensity;
        lights.Add(light);
    }
    void Build(){
        lit=Shader.Find("Standard")??Shader.Find("Legacy Shaders/Diffuse")??Shader.Find("Unlit/Color")??Shader.Find("Sprites/Default");
        glow=Shader.Find("Unlit/Color")??Shader.Find("Sprites/Default")??lit;
        if(lit==null)throw new InvalidDataException("No compatible material shader");
        Info("Materials: "+lit.name+" / "+glow.name);
        concrete=Finish("lining",new(.45f,.46f,.412f));
        metal=Finish("galvanized",new(.52f,.595f,.58f));
        paint=Finish("service green",new(.31f,.51f,.414f));
        dark=Finish("gasket",new(.14f,.149f,.151f));
        pipe=Finish("pipe",new(.68f,.71f,.65f));
        edging=Finish("worn ochre",new(.968f,.679f,.224f));
        soil=Finish("growing medium",new(.78f,.69f,.55f));
        valve=Finish("valve",new(.86f,.168f,.063f));
        tank=Finish("polymer",new(.751f,.743f,.598f));
        trim=Finish("reinforcement",new(.214f,.293f,.271f));
        warm=Finish("lamp on",new(.91f,.887f,.755f),true);
        off=Finish("lamp off",new(.36f,.38f,.37f));
        rust=Finish("corrosion",new(.49f,.23f,.10f));
        BindExistingFinishes();
        if(Layout.Annex)AnnexBacking();
        else{
            // Existing gym wall is about 41 cm thick. Cover the cut faces on both sides.
            Box("sill",new(7.30f,-.055f,12.985f),new(1.26f,.12f,.56f),metal,true);
            Box("lintel",new(7.30f,2.29f,12.985f),new(1.39f,.09f,.49f),slab,true);
            foreach(int side in new[]{-1,1}){
                var x=7.30f+.617f*side;
                Box("jamb",new(x,1.14f,12.985f),new(.066f,2.28f,.49f),slab,true);
                foreach(float z in new[]{12.745f,13.215f}){
                    Box("frame",new(x,1.14f,z),new(.106f,2.28f,.045f),metal);
                    for(int i=0;i<3;i++)Box("safety band",new(x,.62f+i*.14f,z-.024f),new(.108f,.065f,.004f),edging);
                }
            }
            Box("transom",new(7.30f,2.292f,12.735f),new(1.38f,.117f,.053f),metal);
            Box("sliding rail",new(7.98f,2.35f,TrackZ),new(2.8f,.12f,.13f),metal);
            Box("rail slot",new(7.98f,2.29f,TrackZ),new(2.73f,.012f,.055f),dark);
            for(int i=0;i<5;i++){
                float x=6.673f+.644f*i;
                Box("rail mounting shoe",new(x,2.355f,13.248f),new(.118f,.17f,.138f),trim);
                Fix(new(x,2.35f,TrackZ+.065f),Vector3.forward,.015f,3);
            }
            door=new GameObject("GH sliding door").transform;
            door.SetParent(root.transform,false);door.position=new(8.64f,0,TrackZ);
            foreach(float dx in new[]{-.434f,.434f}){
                Box("trolley hanger",new(dx,2.271f,0),new(.112f,.052f,.029f),trim,false,door);
                Box("hanger strap",new(dx,2.212f,.038f),new(.106f,.122f,.014f),metal,false,door);
            }
            Box("panel",new(0,1.135f,0),new(1.27f,2.25f,.071f),paint,true,door);
            foreach(float z in new[]{-.045f,.045f}) {
                foreach(float y in new[]{.12f,1.09f,2.16f})Box("rib",new(0,y,z),new(1.22f,.05f,.03f),metal,false,door);
            }
        }
        for(int i=0;i<3;i++){
            float x=3.33f+i*3.94f;
            foreach(float dx in new[]{-.49f,.49f})
                Box("lamp standoff",new(x+dx,Layout.Annex?3.13f:3.093f,14.44f),new(.085f,Layout.Annex ? .14f : .056f,.146f),trim);
            Box("ceiling strip",new(x,3.014f,14.44f),new(1.35f,.12f,.29f),metal);
            lamps.Add(MountedBox("diffuser",new(x,2.94f,14.44f),new(1.26f,.031f,.218f),warm).GetComponent<MeshRenderer>());
            Point("GH luminaire",new(x,2.39f,14.515f),1.69f,4.80f,new(1f,.922f,.793f));
            if(i==2)eastAisle=lights[^1];
        }
        // Keep the central path to the rear service opening and terminal reserved for the next room.
        foreach(float x in new[]{5.82f,8.78f}) GrowBed(x);
        Hardware();
        Bulkheads();
        Overhaul();
        BakeHardware();
        Weathering();
        InstallSeal();
        InstallPreviews();
        StartCrops();
    }
    void GrowBed(float x){
        PressedTray(x);
        foreach(float s in new[]{-1,1}){
            var X=x+.682f*s;
            Box("arm",new(X,2.04f,15.67f),new(.058f,.044f,.696f),pipe);
        }
        Box("kickplate",new(x,.168f,15.61f),new(1.32f,.103f,.548f),dark,true);
        GrowFixture(x);
        Point("GH working light",new(x,x<7?1.733f:1.611f,15.287f),x<7?.907f:1.055f,1.735f,new(.90f,1f,.949f));
        Plumbing(x);
        BedDetail(x);
        FieldNotes(x);
    }
}
