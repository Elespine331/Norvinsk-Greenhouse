using UnityEngine;
using Obj=UnityEngine.Object;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

// Only inactive resources owned by this mod enter the cache. Never retain an
// inspector, renderer, bone, transform or a reference to the player. A model is
// removed while in use so two concurrent inspectors have independent lifetimes.
internal sealed class ModelAssets {
    internal readonly record struct Fit(int Key,bool Held,V X,V Y,V Z);
    private static readonly List<ModelAssets> Idle=new(4);
    internal static bool HasIdle=>Idle.Count!=0;
    private static long budgetUsed;
    private Fit fit;
    private long size;
    private float until;
    private bool complete;
    internal Mesh Mesh,Bite;
    internal Mesh[] Portions;

    internal Mesh Mouthful(int k){
        if(Bite==null){
            Bite=MealBite.Create(k);
            size+=Bite.vertexCount*96L;
        }
        return Bite;
    }
    internal Material Skin;
    internal Texture2D Atlas,Normal,Surface,Contact;

    private static bool ValidOptional(Texture2D texture)=>ReferenceEquals(texture,null)||texture!=null;
    private bool MountedParts(){
        if(Portions!=null)foreach(var m in Portions)if(m==null)return false;
        return true;
    }
    private bool Alive=>complete && Mesh!=null && MountedParts() && Skin!=null && Atlas!=null &&
        ValidOptional(Normal) && ValidOptional(Surface) && ValidOptional(Contact);

    internal static ModelAssets Take(Fit key){
        Prune(Time.unscaledTime);
        for(int i=Idle.Count-1;i>=0;--i){
            var item=Idle[i];
            if(item.fit.Key!=key.Key||item.fit.Held!=key.Held)continue;
            Remove(i);
            if(!item.Alive){item.Destroy();continue;}
            if(item.fit!=key){
                // The tray atlas is itself fitted to the donor geometry.
                if(key.Held || key.Key is 2 or 3){item.Destroy();continue;}
                // A camera change can alter the basis (including handedness).
                // Only reuse the maps and material, never a mismatched mesh.
                Obj.Destroy(item.Mesh);
                item.Mesh=null;item.fit=key;item.complete=false;
            }
            return item;
        }
        return new ModelAssets{fit=key};
    }
    internal void Complete(int vertices,int indices){
        // Conservative accounting: vertex attributes, 32-bit indices, RGBA with
        // mip chains and headroom. Not an estimate of the whole game's VRAM.
        static long Bytes(Texture2D t)=>t==null?0:6L*t.width*t.height;
        if(Portions==null)Mesh.UploadMeshData(true);
        size=65536L+Bytes(Atlas)+Bytes(Normal)+Bytes(Surface)+Bytes(Contact);
        if(Portions==null)size+=64L*vertices+4L*indices;
        if(Portions!=null){
            foreach(var m in Portions)if(m!=null)size+=96L*m.vertexCount;
        }
        complete=true;
    }
    private static void Remove(int i){
        budgetUsed-=Idle[i].size;
        Idle.RemoveAt(i);
    }
    private static void Drop(int i){
        var item=Idle[i];Remove(i);item.Destroy();
    }
    internal static void Return(ref ModelAssets active){
        var item=active;active=null;
        if(item==null)return;
        long max=(RenderBudget.Low?16L:36L)<<20;
        if(!item.Alive||item.size>max){item.Destroy();return;}
        for(int i=Idle.Count-1;i>=0;--i)
            if(Idle[i].fit==item.fit)Drop(i);
        while(Idle.Count>=(RenderBudget.Low?2:4)||budgetUsed+item.size>max)Drop(0);
        item.until=Time.unscaledTime+20f;
        Idle.Add(item);budgetUsed+=item.size;
    }
    internal static void Prune(float now){
        while(Idle.Count>0 && now>=Idle[0].until)Drop(0);
    }
    internal static void Clear(){
        while(Idle.Count>0)Drop(Idle.Count-1);
    }
    private void Destroy(){
        if(Portions!=null){
            foreach(var m in Portions)if(m!=null && m!=Mesh)Obj.Destroy(m);
            Portions=null;
        }
        if(Bite!=null)Obj.Destroy(Bite);
        if(Mesh!=null)Obj.Destroy(Mesh);
        if(Skin!=null)Obj.Destroy(Skin);
        if(Atlas!=null)Obj.Destroy(Atlas);
        if(Normal!=null)Obj.Destroy(Normal);
        if(Surface!=null)Obj.Destroy(Surface);
        if(Contact!=null)Obj.Destroy(Contact);
    }
}
