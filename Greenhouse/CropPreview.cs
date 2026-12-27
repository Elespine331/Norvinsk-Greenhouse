using UnityEngine;
using Obj=UnityEngine.Object;
namespace GreenhouseLab;

// Stable indices are shared with BedRouter and the physical card pockets.
// No client clock drives growth or mints produce.
internal sealed partial class Room {
    enum Stage { Sown, Sprout, Leaves, Flower, GreenFruit, Ready, AwaitSupplies, Finished }
    private sealed class Stand(int slot,Transform parent){
        internal readonly int Slot=slot;
        internal readonly Transform Site=parent;
        internal int Crop=-1;
        internal Stage Display=Stage.Finished;
        internal bool Repeat;
        internal GameObject Shown;
    }
    private readonly Stand[] crops=new Stand[6];
    private readonly int[] selection=[0,1,2,3,7,8];
    private static readonly string[] CropNames=["樱桃番茄","甜菜","卷心菜","土豆","胡萝卜","洋葱","莳萝","生菜","迷你黄瓜"];
    private static readonly string[] BedNames=["01A","01B","02A","02B","H1","H2"];
    private void StartCrops(){
        for(int slot=0;slot<4;slot++) crops[slot]=new Stand(slot,root.transform);
        if(equipment[2]!=null)for(int slot=4;slot<6;slot++) crops[slot]=new Stand(slot,equipment[2].transform);
    }
    private void PollCrops()=>TickBeds();
    private int TargetCrop(){
        if(PlayerAt() is not Vector3 p || walker==null || walker.HideoutPlayer==null ||
              !walker.HideoutPlayer.gameObject.activeInHierarchy || Math.Abs(p.y)>1.3f)return -1;
        float yaw=walker.HideoutPlayer.Rotation.x*MathF.PI/180;
        float dx=MathF.Sin(yaw),dz=MathF.Cos(yaw);
        for(int i=0;i<=44;i++){
            float f=i*.045f, x=p.x+dx*f,z=p.z+dz*f;
            if(p.z<16.23f && z>=15.18f&&z<=15.99f){
                if(x>=5.10f&&x<=6.54f)return x<5.82f?0:1;
                if(x>=8.06f&&x<=9.50f)return x<8.78f?2:3;
            }
            if(tier!=3||p.z<16.43f||z<16.86f||z>19.40f)continue;
            if(x>=5.45f&&x<=6.29f)return 4;
            if(x>=8.31f&&x<=9.15f)return 5;
        }
        return -1;
    }
    private void TryCropStep(bool seeds,bool change=false){
        int slot=TargetCrop();
        if(slot<0){
            if(walker!=null && walker.HideoutPlayer!=null && walker.HideoutPlayer.gameObject.activeInHierarchy && OccupiedExtension)
                BedHint("面向任一半格土床或水培架按 F7 · 空土床 F6 换种");
            return;
        }
        UseBed(slot,change?"change":seeds?"checkSeed":"check");
    }
    private void DrawBed(View v){
        var s=crops[v.slot];
        if(s==null)return;
        if(v.crop>=0)selection[v.slot]=v.crop;
        float fraction=v.elapsed/(float)Math.Max(v.total,1);
        Stage state=v.batch==0?(v.next==1?Stage.Finished:Stage.AwaitSupplies):
            v.ready?Stage.Ready:v.batch>1?(fraction<.5f?Stage.Flower:Stage.GreenFruit):
            fraction<.09f?Stage.Sown:fraction<.29f?Stage.Sprout:fraction<.50f?Stage.Leaves:
            fraction<.75f?Stage.Flower:Stage.GreenFruit;
        bool repeat=v.batch>1;
        if(s.Crop==v.crop && s.Display==state && s.Repeat==repeat)return;
        if(s.Slot<4 && tags[s.Slot]!=null)tags[s.Slot].sharedMaterial=handwriting[v.crop<0?9:v.crop];
        if(s.Shown!=null){
            s.Shown.SetActive(false);
            foreach(var filter in s.Shown.GetComponentsInChildren<MeshFilter>(true)){
                var m=filter.sharedMesh;
                if(m!=null && owned.Remove(m))Obj.Destroy(m);
            }
            Obj.Destroy(s.Shown);s.Shown=null;
        }
        s.Display=state;s.Crop=v.crop;s.Repeat=repeat;
        Info($"Plot {BedNames[v.slot]} crop={v.crop} stage={state} batch={v.batch} progress={v.elapsed}/{v.total}");
        if(state is Stage.Finished or Stage.Sown || s.Crop<0)return;
        GameObject fresh=new("GH "+BedNames[s.Slot]+" "+CropNames[s.Crop]+" "+state);
        fresh.SetActive(false);
        fresh.transform.SetParent(s.Site,false);
        var previous=equipmentParent;
        try{
            equipmentParent=fresh.transform;
            float g=state switch{Stage.Sprout=>.18f,Stage.Leaves=>.38f,Stage.Flower=>.535f,Stage.GreenFruit=>.8f,_=>1f};
            float set=state==Stage.AwaitSupplies?0:g;
            if(repeat)g=1;
            if(s.Slot<4){
                float x=(s.Slot<2?5.82f:8.78f)+(s.Slot%2==0?-.329f:.329f);
                if(s.Crop==0){
                    SoilTomato(x-.135f,.964f,15.36f,1+s.Slot*3,g,set);
                    SoilTomato(x+.126f,.964f,15.664f,2+s.Slot*3,g,set);
                }else SoilVegetables(x,s.Slot,s.Crop,g);
            }else if(s.Slot==4){
                for(int i=0;i<24;i++){
                    int seed=100+i;
                    float size=state==Stage.Ready?(seed%9==3?.72f:seed%5==0?.83f:1f):g;
                    HydroLettuce(5.877f+(i%12<6?-.176f:.176f),i<12?.866f:1.491f,17.174f+.38f*(i%6),seed,size);
                }
            }else{
                for(int j=0;j<4;j++)HydroVine(8.729f,.798f,17.248f+.586f*j,47+j,
                    j==3?MathF.Min(.77f,g):g,set);
            }
            BakeHardware();
            s.Shown=fresh;fresh.SetActive(true);
        }catch(Exception ex){
            batches.Clear();parts.Clear();fittings.Clear();
            Obj.Destroy(fresh);
            Plugin.Journal.LogWarning("Crop mesh skipped: "+ex);
        }finally{equipmentParent=previous;}
    }
}