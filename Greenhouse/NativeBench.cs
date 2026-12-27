using UnityEngine;
using UnityEngine.Rendering;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

internal sealed partial class Room {
    private bool nativeBenchScope, nativeBenchBottles, nativeBenchRack;

    // The medstation, including inactive upgrades, is in the same bunker scene.
    // Only borrow the paired mesh and ordered materials. Never instantiate its
    // collider, script, lightmap, culling component or interactable hierarchy.
    private sealed record BenchSurface(Mesh Mesh, Material[] Materials, string Source);

    private void MountBenchReferences(float deck){
        nativeBenchScope=nativeBenchBottles=nativeBenchRack=false;
        Transform station=null;
        try{
            foreach(var obj in scene.GetRootGameObjects())
                if(obj!=null&&obj.name=="07_med_station"){
                    station=obj.transform.Find("level3/highlight_transform");
                    break;
                }
        }catch(Exception ex){Info("Bench station lookup: "+ex.Message);}

        // If a game configuration prunes level 3, try already resident assets
        // exactly once for this bench. No other location or bundle is loaded.
        Dictionary<string,Mesh> residentMeshes=null;
        Dictionary<string,Material> residentFinishes=null;
        BenchSurface Resolve(string path,string name,int vertices,Vector3 size,string[] finishes){
            bool Geometry(Mesh mesh)=>mesh!=null&&mesh.name==name&&mesh.vertexCount==vertices
                &&mesh.subMeshCount==finishes.Length&&(mesh.bounds.size-size).sqrMagnitude<.000009f;
            bool FinishOK(Material mat,string key)=>mat!=null&&(mat.name==key||mat.name==key+" (Instance)")
                &&mat.shader!=null&&mat.shader.isSupported&&mat.mainTexture!=null;
            var source=station==null?null:station.Find(path+"/"+name);
            var filter=source==null?null:source.GetComponent<MeshFilter>();
            var view=source==null?null:source.GetComponent<MeshRenderer>();
            if(filter!=null&&view!=null&&!view.isPartOfStaticBatch&&Geometry(filter.sharedMesh)){
                var surfaces=view.sharedMaterials;
                if(surfaces!=null&&surfaces.Length==finishes.Length){
                    var mats=new Material[finishes.Length];
                    bool valid=true;
                    for(int i=0;i<mats.Length;i++){
                        mats[i]=surfaces[i];
                        valid&=FinishOK(mats[i],finishes[i]);
                    }
                    if(valid)return new(filter.sharedMesh,mats,"07_med_station/level3");
                }
            }
            if(residentMeshes==null){
                residentMeshes=new();
                residentFinishes=new();
                foreach(var mesh in Resources.FindObjectsOfTypeAll<Mesh>()){
                    if(mesh==null)continue;
                    var id=mesh.name;
                    if(id.StartsWith("Lab_microscope_LOD",StringComparison.Ordinal)
                        ||id.StartsWith("lab_stuff_set_05_LOD",StringComparison.Ordinal)
                        ||id.StartsWith("lab_stuff_RackTubes_Big_02_LOD",StringComparison.Ordinal))
                        residentMeshes.TryAdd(id,mesh);
                }
                foreach(var mat in Resources.FindObjectsOfTypeAll<Material>()){
                    if(mat==null)continue;
                    var id=mat.name;
                    if(id is "lab_microscope" or "LabStuff" or "lab_stuff_LabDecal_D")
                        residentFinishes.TryAdd(id,mat);
                }
            }
            if(!residentMeshes.TryGetValue(name,out var cached)||!Geometry(cached))return null;
            var palette=new Material[finishes.Length];
            for(int i=0;i<palette.Length;i++)
                if(!residentFinishes.TryGetValue(finishes[i],out palette[i])||!FinishOK(palette[i],finishes[i]))return null;
            return new(cached,palette,"resident");
        }

        bool Place(string path,string id,int n0,int n1,Vector3 size0,Vector3 size1,
                string[] mats0,string[] mats1,Vector3 seat,Quaternion rotation,float scale){
            GameObject display=null;
            try{
                var fine=Resolve(path,id+"_LOD0",n0,size0,mats0);
                if(fine==null){Info("Bench reference unavailable: "+id);return false;}
                // Native laboratory assets have local +Z up. Rest each model
                // on its *lowest* vertex, not on an arbitrary prefab pivot.
                display=new GameObject("GH shared "+id);
                var t=display.transform;
                t.SetParent(AssemblyRoot,false);
                t.localPosition=seat-Vector3.up*(fine.Mesh.bounds.min.z*scale);
                t.localScale=Vector3.one*scale;
                t.localRotation=rotation;
                MeshRenderer Surface(BenchSurface source){
                    var child=new GameObject("GH "+source.Mesh.name);
                    try{
                        child.transform.SetParent(t,false);
                        child.AddComponent<MeshFilter>().sharedMesh=source.Mesh;
                        var renderer=child.AddComponent<MeshRenderer>();
                        renderer.sharedMaterials=source.Materials;
                        renderer.shadowCastingMode=ShadowCastingMode.On;
                        renderer.receiveShadows=true;
                        return renderer;
                    }catch{
                        child.SetActive(false);Obj.Destroy(child);
                        throw;
                    }
                }
                var close=Surface(fine);
                // Some clients prune distant LODs. Retain the original near
                // model even if the optional low mesh or LOD binding fails.
                MeshRenderer far=null;
                LODGroup group=null;
                try{
                    var coarse=Resolve(path,id+"_LOD1",n1,size1,mats1);
                    if(coarse!=null){
                        far=Surface(coarse);
                        group=display.AddComponent<LODGroup>();
                        group.SetLODs(new LOD[]{
                            new LOD(.14f,new Renderer[]{close}),new LOD(0,new Renderer[]{far})});
                        group.localReferencePoint=fine.Mesh.bounds.center;
                        group.size=Mathf.Max(size0.x,Mathf.Max(size0.y,size0.z));
                    }
                }catch(Exception ex){
                    if(group!=null){group.enabled=false;Obj.Destroy(group);}
                    if(far!=null){far.gameObject.SetActive(false);Obj.Destroy(far.gameObject);far=null;}
                    close.enabled=true;
                    Info($"Bench {id} using LOD0 only: {ex.Message}");
                }
                Info($"Bench shared {id} via {fine.Source} lod={n0}/{(far==null?0:n1)} materials={string.Join(",",mats0)} seat={seat} scale={scale:F3}");
                return true;
            }catch(Exception ex){
                if(display!=null){display.SetActive(false);Obj.Destroy(display);}
                Info("Bench reference skipped "+id+": "+ex.Message);
                return false;
            }
        }

        // Oculars point along local -X. Turn them 24 degrees toward the aisle.
        string[] optics={"lab_microscope"}, glass={"LabStuff","lab_stuff_LabDecal_D"};
        var eye=Quaternion.AngleAxis(24f,Vector3.up)*Quaternion.LookRotation(Vector3.up,Vector3.right);
        var labels=Quaternion.LookRotation(Vector3.up,Vector3.forward);
        nativeBenchScope=Place("lab_microscope","Lab_microscope",3478,1834,
            new(.28197f,.19709f,.39647f),new(.28197f,.19627f,.39647f),
            optics,optics,new(11.61f,deck,15.916f),eye,1.11f);
        const float inside=.921f;
        nativeBenchBottles=Place("lab_stuff_set_05","lab_stuff_set_05",2645,931,
            new(.85469f,.22801f,.29633f),new(.85861f,.21892f,.29633f),
            glass,["LabStuff"],new(10.506f,inside,16.019f),labels,.627f);
        if(nativeBenchBottles)
            nativeBenchRack=Place("lab_stuff_RackTubes_Big_02","lab_stuff_RackTubes_Big_02",3335,1905,
                new(.35011f,.29117f,.17691f),new(.35011f,.29117f,.17541f),
                glass,glass,new(10.577f,inside,15.832f),labels,.625f);
        Info($"Bench native scope={nativeBenchScope} bottles={nativeBenchBottles} rack={nativeBenchRack}");
    }
}

