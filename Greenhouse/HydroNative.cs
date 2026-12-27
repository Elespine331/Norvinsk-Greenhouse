using UnityEngine;
using UnityEngine.Rendering;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Objects on the service side of the wet room. Use resident render assets
    // only. Neither transforms nor scripts from the donor stations are cloned.
    private void HydroNative(){
        const float floor=.005f, cold=5.925f, bench=6.97f, drum=8.008f, basin=8.714f;
        const float stand=.378f, breaker=6.8f;
        const string med="07_med_station/level3/highlight_transform/";
        const string range="12_shooting_range/level2/highlight_transform/";
        const string refrigerator=med+"Refregirator_lab/";
        var equip=AssemblyRoot;
        var stock=new Dictionary<string,Transform>();
        var shadows=new Footprints();
        var names=new List<string>();
        try{
            foreach(var go in scene.GetRootGameObjects())
                if(go!=null && go.name is "07_med_station" or "12_shooting_range" or "02_water_closet" or "26_equipment_presets_stand")
                    stock.TryAdd(go.name,go.transform);
        }catch(Exception ex){Info("Hydro donor lookup: "+ex.Message);}

        BenchSurface Borrow(string path,string name,int count,Vector3 size,params string[] finishes){
            int p=path.IndexOf('/');
            if(!stock.TryGetValue(path[..p],out var station)||station==null)return null;
            var source=station.Find(path[(p+1)..]);
            if(source==null)return null;
            var filter=source.GetComponent<MeshFilter>();
            var view=source.GetComponent<MeshRenderer>();
            if(filter==null||view==null||view.isPartOfStaticBatch)return null;
            var mesh=filter.sharedMesh;
            if(mesh==null||mesh.name!=name||mesh.vertexCount!=count||mesh.subMeshCount!=finishes.Length
                ||(mesh.bounds.size-size).sqrMagnitude>.000001f)return null;
            var slots=view.sharedMaterials;
            if(slots==null||slots.Length!=finishes.Length)return null;
            var mats=new Material[slots.Length];
            for(int i=0;i<slots.Length;i++){
                Material m=slots[i];
                if(m==null||(m.name!=finishes[i]&&m.name!=finishes[i]+" (Instance)")||m.shader==null
                    ||!m.shader.isSupported||m.mainTexture==null)return null;
                mats[i]=m;
            }
            return new(mesh,mats,path);
        }

        void Render(Transform t,BenchSurface source,bool glass=false){
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=source.Mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterials=source.Materials;
            r.shadowCastingMode=glass?ShadowCastingMode.Off:ShadowCastingMode.On;
            r.receiveShadows=true;
        }

        // On these six ground-supported models, local +Z points up, -Y
        // faces the aisle. The electrical enclosure instead faces -X.
        var upright=Quaternion.LookRotation(Vector3.up,Vector3.forward);
        var control=Quaternion.LookRotation(Vector3.up,Vector3.right);
        bool Place(string key,Func<BenchSurface> lookup,Vector3 foot,float scale=1f,float yaw=0){
            GameObject go=null;
            try{
                var source=lookup();
                if(source==null){Info("Hydro fallback "+key);return false;}
                var bounds=source.Mesh.bounds;
                var axis=key=="breaker"?control:Quaternion.AngleAxis(yaw,Vector3.up)*upright;
                var seat=new Vector3(bounds.center.x,bounds.center.y,bounds.min.z);
                go=new GameObject("GH hydro "+key);
                var t=go.transform;t.SetParent(equip,false);
                t.localRotation=axis;t.localScale=Vector3.one*scale;
                t.localPosition=foot-axis*(seat*scale);
                Render(t,source);
                if(key=="cooler"){
                    // Door and window have their own hinge-relative pivots.
                    // Fixed closed poses from the authored 48982 assembly.
                    void Child(BenchSurface part,Vector3 at,bool glass){
                        if(part==null)throw new InvalidDataException("missing refrigerator door or glazing");
                        var c=new GameObject("GH cooler "+part.Mesh.name).transform;
                        c.SetParent(t,false);c.localPosition=at;
                        c.localRotation=Quaternion.AngleAxis(90,Vector3.forward);
                        Render(c,part,glass);
                    }
                    Child(Borrow(refrigerator+"Door/Door_LOD0","Door_LOD0",168,
                        new(.07336f,.49639f,.61298f),"Refregirator_lab"),new(-.238615f,-.284617f,.32530f),false);
                    Child(Borrow(refrigerator+"Door/Glass/Glass 1","Glass",8,
                        new(.00204f,.43232f,.53607f),"Refregirator_lab_Glass"),new(-.239003f,-.285f,.325f),true);
                }
                names.Add(key);
                return true;
            }catch(Exception ex){
                if(go!=null){go.SetActive(false);Obj.Destroy(go);}
                Info($"Hydro fallback {key}: {ex.Message}");return false;
            }
        }
        // Unlike Room.Solid, these volumes must retire with the preview.
        void Block(string key,float x,float z,float w,float d,float top){
            var go=new GameObject("GH hydro "+key+" solid"){layer=layer};
            go.transform.SetParent(equip,false);
            go.transform.localPosition=new(x,(floor+top)*.5f,z);
            go.AddComponent<BoxCollider>().size=new(w,top-floor,d);
        }

        // Refrigerated sample storage on a raised splash-resistant plinth.
        const float cz=20.077f;
        Form(cold,cz,.281f,.295f,.013f,hydroBlue,true,(floor,-.004f),(.013f,0),(.093f,0));
        Form(cold,cz,.3f,.318f,.022f,hydroWhite,true,(.093f,-.008f),(.1f,0),(.341f,0),(.35f,-.008f));
        Form(cold,cz,.307f,.325f,.021f,hydroSteel,true,(.35f,-.003f),(.354f,0),(.374f,0),(stand,-.004f));
        Box("service panel",new(cold,.215f,19.755f),new(.528f,.176f,.009f),hydroBlue);
        for(int i=0;i<5;i++)Box("return vent",new(cold,.17f+.022f*i,19.748f),new(.372f,.009f,.008f),dark);
        foreach(float x in new[]{cold-.231f,cold+.231f})
            foreach(float y in new[]{.15f,.28f})Fix(new(x,y,19.7505f),Vector3.back,.0057f,2);
        bool fridge=Place("cooler",()=>Borrow(refrigerator+"Refregirator_lab_LOD0","Refregirator_lab_LOD0",
            3102,new(.50670f,.57782f,.67571f),"Refregirator_lab"),new(cold,stand,cz));
        if(!fridge){
            Form(cold,cz,.255f,.268f,.024f,hydroWhite,true,(stand,-.01f),(.388f,0),(1.044f,0),(1.054f,-.01f));
            Box("cold seal",new(cold,.716f,19.805f),new(.491f,.641f,.012f),dark);
            Box("cold panel",new(cold,.716f,19.782f),new(.495f,.64f,.036f),hydroWhite);
            Box("cold pull",new(cold-.187f,.812f,19.749f),new(.03f,.258f,.035f),hydroBlue);
        }
        Block("cooler",cold,20.07f,.613f,.667f,1.054f);
        shadows.Flat(cold,.0064f,cz,.565f,.592f,.035f,close:true);
        shadows.Flat(cold,stand+.0006f,cz,.49f,.54f,.016f);
        const float bz=20.086f;
        float deck=floor+.89397f;
        if(!Place("table",()=>Borrow(range+"Metal_Table2/metal_table2_LOD0","metal_table2_LOD0",
            1393,new(1.22269f,.62376f,.89397f),"Metal_Table"),new(bench,floor,bz))){
            foreach(float x in new[]{bench-.562f,bench+.562f})foreach(float z in new[]{bz-.26f,bz+.26f}){
                Tube(new(x,floor,z),new(x,.047f,z),.031f,dark);
                Box("cold frame",new(x,.448f,z),new(.038f,.826f,.038f),hydroSteel);
            }
            Box("lower shelf",new(bench,.24f,bz),new(1.162f,.026f,.558f),hydroBlue);
            Form(bench,bz,.611f,.312f,.013f,hydroSteel,true,(deck-.041f,-.003f),(deck-.038f,0),(deck-.004f,0),(deck,-.004f));
        }
        Block("prep",bench,bz,1.222f,.623f,deck);
        shadows.Flat(bench,.006f,bz,1.11f,.498f,.076f);
        foreach(float x in new[]{bench-.565f,bench+.563f})foreach(float z in new[]{bz-.269f,bz+.262f})
            shadows.Round(x,.0065f,z,.022f,.016f);
        const float sx=6.693f,sz=19.989f;
        if(!Place("balance",()=>Borrow(med+"LabLibra/Lab_libra_LOD0","Lab_libra_LOD0",
            628,new(.2017f,.26317f,.08254f),"Lab_libra_diff"),new(sx,deck,sz),1,-8)){
            Form(sx,sz,.101f,.127f,.016f,hydroWhite,true,(deck,-.005f),(deck+.01f,0),(deck+.047f,0),(deck+.053f,-.004f));
            Tube(new(sx,deck+.053f,sz+.02f),new(sx,deck+.068f,sz+.02f),.09f,hydroSteel,32);
            Box("weigh window",new(sx,deck+.054f,sz-.096f),new(.097f,.003f,.027f),dark);
        }
        shadows.Flat(sx,deck+.0007f,sz,.192f,.222f,.018f,-8,true);
        const float tx=7.246f,tz=20.119f;
        if(!Place("tote",()=>Borrow("26_equipment_presets_stand/level3/highlight_transform/PROPS/lab_stuff_PlasticBox_01/lab_stuff_PlasticBox_01_LOD0",
            "lab_stuff_PlasticBox_01_LOD0",1098,new(.5983f,.3257f,.2794f),"LabStuff"),new(tx,deck,tz),.74f,4)){
            Form(tx,tz,.204f,.117f,.024f,hydroWhite,true,(deck,-.018f),(deck+.015f,-.013f),(deck+.15f,0));
            Form(tx,tz,.211f,.122f,.025f,hydroBlue,true,(deck+.15f,0),(deck+.164f,0),(deck+.169f,-.006f));
        }
        shadows.Flat(tx,deck+.0006f,tz,.409f,.217f,.019f,4,true);

        const float dz=20.069f;
        if(!Place("drum",()=>Borrow("12_shooting_range/level0/highlight_transform/Food_barrel_closed/Food_barrel_closed_LOD0",
            "Food_barrel_closed_LOD0",2303,new(.49969f,.45f,.64955f),"Food_barrel_Materials"),new(drum,floor,dz))){
            Tube(new(drum,floor,dz),new(drum,.625f,dz),.224f,hydroWhite,40);
            foreach(float y in new[]{.024f,.182f,.442f,.607f})
                Tube(new(drum,y,dz),new(drum,y+.014f,dz),.23f,hydroSteel,40);
            Tube(new(drum,.625f,dz),new(drum,.653f,dz),.22f,hydroBlue,40);
        }
        Block("drum",drum,dz,.441f,.441f,.65f);
        shadows.Round(drum,.0064f,dz,.202f,.04f);
        // The rear skirting reaches z=20.407 m. Leave room for the
        // 140-mm rear feet of the sink and for the folded service return.
        const float wz=20.153f;
        if(!Place("sink",()=>Borrow("02_water_closet/level3/highlight_transform/Bathroom_Sink_01_closed/Bathroom_Sink_01_LOD0",
            "Bathroom_Sink_01_LOD0",2560,new(.60754f,.483f,1.07904f),"Bathroom_Sink_01_DIF"),new(basin,floor,wz))){
            Form(basin,wz+.066f,.29f,.16f,.017f,hydroBlue,true,(floor,-.008f),(.018f,0),(.867f,0));
            Form(basin,wz,.304f,.24f,.029f,hydroWhite,true,(.862f,-.019f),(.929f,0),(.947f,0),(.949f,-.023f));
            Form(basin,wz,.235f,.166f,.02f,hydroSteel,true,(.949f,-.005f),(.961f,0),(.97f,-.006f));
            Tube(new(basin,.946f,wz+.20f),new(basin,1.075f,wz+.20f),.017f,hydroSteel);
            Tube(new(basin,1.06f,wz+.20f),new(basin,1.06f,wz+.050f),.012f,hydroSteel);
        }
        Block("wash",basin,wz,.609f,.485f,.949f);
        shadows.Flat(basin,.0064f,wz+.075f,.567f,.31f,.053f);
        // Small coved splashback behind the tap, clear of the native basin.
        Box("wash splashback",new(basin,1.299f,20.454f),new(.688f,.31f,.012f),hydroWhite);
        Box("wash cap",new(basin,1.451f,20.449f),new(.701f,.012f,.022f),hydroSteel);
        foreach(float x in new[]{basin-.306f,basin+.306f})Fix(new(x,1.412f,20.448f),Vector3.back,.006f,2);

        // Dry service board, separate from the basin. Breaker glands point down.
        Box("isolator plate",new(breaker,1.594f,20.444f),new(.343f,.389f,.032f),hydroBlue);
        foreach(float x in new[]{breaker-.147f,breaker+.147f})
            foreach(float y in new[]{1.429f,1.755f})Fix(new(x,y,20.428f),Vector3.back,.006f,2);
        if(!Place("breaker",()=>Borrow(range+"electric_switchbox_D_Closed/electric_switchbox_D_Closed_LOD0",
            "electric_switchbox_D_Closed_LOD0",1321,new(.15607f,.22773f,.3424f),"electric_switchbox_2","electric_switchbox_2_Glass"),
            new(breaker,1.385f,20.35f))){
            Box("weatherproof box",new(breaker,1.584f,20.376f),new(.23f,.267f,.104f),hydroWhite);
            Box("breaker shroud",new(breaker,1.612f,20.312f),new(.192f,.118f,.032f),dark);
            for(int i=0;i<3;i++)
                Box("rocker",new(breaker-.049f+.049f*i,1.588f,20.291f),new(.036f,.042f,.016f),hydroBlue);
            foreach(float x in new[]{6.759f,6.789f})Tube(new(x,1.385f,20.395f),new(x,1.453f,20.395f),.012f,dark);
        }
        Box("sealed socket",new(cold,1.308f,20.425f),new(.139f,.148f,.07f),hydroWhite);
        Tube(new(cold,1.308f,20.392f),new(cold,1.308f,20.365f),.051f,hydroBlue);
        Tube(new(cold,1.308f,20.365f),new(cold,1.308f,20.331f),.029f,dark);
        Hose(dark,.006f,new(cold,1.308f,20.331f),new(cold,1.308f,20.246f),
            new(cold+.136f,1.16f,20.386f),new(cold+.136f,1.043f,20.336f));
        Tube(new(6.759f,1.396f,20.395f),new(6.759f,1.331f,20.395f),.009f,dark);
        Hose(dark,.009f,new(6.759f,1.331f,20.395f),new(6.759f,1.299f,20.395f),
            new(6.744f,1.286f,20.429f),new(6.692f,1.286f,20.429f));
        Tube(new(6.693f,1.286f,20.429f),new(cold+.064f,1.286f,20.429f),.012f,hydroSteel);
        foreach(float x in new[]{6.09f,6.55f}){
            Tube(new(x-.011f,1.286f,20.429f),new(x+.011f,1.286f,20.429f),.016f,hydroBlue);
            Box("wall clip",new(x,1.286f,20.451f),new(.025f,.062f,.018f),hydroBlue);
        }
        Hose(dark,.007f,new(6.789f,1.395f,20.395f),new(6.789f,1.19f,20.395f),
            new(6.875f,1.182f,20.304f),new(6.875f,1.182f,20.453f));
        Tube(new(6.875f,1.182f,20.4605f),new(6.875f,1.182f,20.426f),.023f,hydroSteel);
        AttachFootprints("water prep",shadows);
        Info($"Hydro shared {names.Count}/7 [{string.Join(",",names)}] coolerAssembly={fridge} barriers=4");
    }
}
