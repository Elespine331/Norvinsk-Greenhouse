using UnityEngine;
using Obj=UnityEngine.Object;
namespace GreenhouseLab;

// Single local first-person controller. Reuse a bounded set of renderer slots
// between bites and meals. Parked slots hold no references to bones or dishes.
internal static class Tableware {
    internal sealed class Slot {
        internal readonly GameObject Node;
        internal readonly MeshRenderer Renderer;
        internal readonly MeshFilter Filter;
        internal readonly Transform Mount;
        internal Slot(int id){
            Node=new GameObject("GH meal "+id);
            Node.SetActive(false);
            Mount=Node.transform;
            Filter=Node.AddComponent<MeshFilter>();
            Renderer=Node.AddComponent<MeshRenderer>();
            Renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        internal void Visible(bool visible){
            if(Node!=null && visible!=Node.activeSelf)Node.SetActive(visible);
        }
        internal void Reset(){
            if(Node==null)return;
            Visible(false);
            Mount.SetParent(null,false);Filter.sharedMesh=null;Renderer.sharedMaterial=null;
        }
    }
    private static readonly Slot[] slots=new Slot[4];
    private static (Mesh mesh,Material skin,Texture2D atlas) paper;
    private static int inUse;
    private static float sleepUntil;
    internal static Slot Place(Transform t,int layer,Mesh mesh,Material material,Vector3 offset){
        var s=slots[inUse];
        if(s==null||s.Node==null)s=slots[inUse]=new Slot(inUse);
        ++inUse;
        s.Node.layer=layer;
        s.Mount.SetParent(t,false);
        s.Mount.localPosition=offset;
        s.Mount.localRotation=Quaternion.identity;
        s.Mount.localScale=Vector3.one;
        s.Filter.sharedMesh=mesh;
        s.Renderer.sharedMaterial=material;
        return s;
    }
    internal static Slot Sleeve(Transform t,int layer,Vector3 offset){
        if(paper.mesh==null||paper.skin==null||paper.atlas==null){
            ReleaseSleeve();
            paper=ProduceSleeve.Build();
        }
        return Place(t,layer,paper.mesh,paper.skin,offset);
    }
    internal static void Park(){
        while(inUse>0){
            int i=--inUse;
            try{slots[i].Reset();}
            catch(Exception ex){
                var old=slots[i];slots[i]=null;
                if(old?.Node!=null)Obj.Destroy(old.Node);
                Plugin.Journal.LogWarning("Greenhouse meal mount released: "+ex.Message);
            }
        }
        sleepUntil=Time.unscaledTime+20f;
    }
    internal static void Prune(){
        if(inUse==0 && sleepUntil>0 && Time.unscaledTime>=sleepUntil)Clear();
    }
    internal static void Clear(){
        for(int i=0;i<slots.Length;i++){
            if(slots[i]?.Node!=null)Obj.Destroy(slots[i].Node);
            slots[i]=null;
        }
        ReleaseSleeve();inUse=0;sleepUntil=0;
    }
    private static void ReleaseSleeve(){
        if(paper.mesh!=null)Obj.Destroy(paper.mesh);
        if(paper.skin!=null)Obj.Destroy(paper.skin);
        if(paper.atlas!=null)Obj.Destroy(paper.atlas);
        paper=default;
    }
}
