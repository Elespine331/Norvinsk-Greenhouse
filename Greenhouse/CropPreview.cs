using UnityEngine;
using Obj=UnityEngine.Object;
namespace GreenhouseLab;

// Stable indices are shared with BedRouter and the physical card pockets.
// No client clock drives growth or mints produce.
internal sealed partial class Room {
    enum Stage { Sown=0, Sprout=1, Leaves=2, Flower=3, GreenFruit=4, Ready=5, AwaitSupplies=6, Finished=7 }
    private sealed class Stand(int slot,Transform parent){
        internal readonly int Slot=slot;
        internal readonly Transform Site=parent;
        internal int Crop=-1;
        internal Stage Display=Stage.Finished;
        internal bool Repeat;
        internal GameObject Shown;
        internal PlantModel Model;
        internal bool Pending;
    }
    private readonly Stand[] crops=new Stand[FarmSpecies.Slots];
    // Preserve the original staggered soil defaults. A rack defaults to its
    // first compatible crop until the authoritative snapshot supplies a lot.
    private readonly int[] selection=PlantOptions.Crops.Select((options,slot)=>
        !FarmSpecies.Hydro(slot) && slot<options.Length?options[slot]:options[0]).ToArray();
    private static readonly string[] CropNames=["樱桃番茄","甜菜","卷心菜","土豆","胡萝卜","洋葱","莳萝","生菜","迷你黄瓜","大蒜","樱桃萝卜","甜椒","草莓"];
    private static readonly string[] BedNames=["01A","01B","02A","02B","H1","H2"];
    private void StartCrops(){
        for(int slot=0;slot<PlantOptions.SoilSlots;slot++) crops[slot]=new Stand(slot,root.transform);
        if(equipment[2]!=null)for(int slot=PlantOptions.SoilSlots;slot<crops.Length;slot++) crops[slot]=new Stand(slot,equipment[2].transform);
    }
    private void PollCrops()=>TickBeds();
    private int TargetCrop(){
        if(PlayerAt() is not Vector3 p || walker==null || walker.HideoutPlayer==null ||
              !walker.HideoutPlayer.gameObject.activeInHierarchy || Math.Abs(p.y)>1.3f)return -1;
        p=Layout.Local(p);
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
                BedHint(Ui.Aim);
            return;
        }
        UseBed(slot,change?"change":seeds?"checkSeed":"check");
    }
    private void DrawBed(View v){
        if(v.crop>=0)selection[v.slot]=v.crop;
        var s=crops[v.slot];
        if(s==null)return;
        float fraction=v.elapsed/(float)Math.Max(v.total,1);
        Stage state=v.batch==0?(v.next==1?Stage.Finished:Stage.AwaitSupplies):
            v.ready?Stage.Ready:v.batch>1?(fraction<.5f?Stage.Flower:Stage.GreenFruit):
            fraction<.09f?Stage.Sown:fraction<.29f?Stage.Sprout:fraction<.50f?Stage.Leaves:
            fraction<.75f?Stage.Flower:Stage.GreenFruit;
        bool repeat=v.batch>1;
        if(s.Crop==v.crop && s.Display==state && s.Repeat==repeat)return;
        if(tags[s.Slot]!=null)tags[s.Slot].sharedMaterial=handwriting[v.crop<0?BlankCard:v.crop];
        ReleasePlot(s);
        s.Display=state;s.Crop=v.crop;s.Repeat=repeat;
        Info($"Plot {BedNames[v.slot]} crop={v.crop} stage={state} batch={v.batch} progress={v.elapsed}/{v.total}");
        // Store only the latest request for each plot. A harvest can cancel a
        // partially loaded model without ever showing the superseded crop.
        if(drawing==s)EndCrop();
        s.Pending=state is not (Stage.Finished or Stage.Sown) && s.Crop>=0;
    }

    private Stand drawing;
    private int nextPlot;
    private PlantModel building;
    private Task<PlantLoad> loading;
    private void EndCrop(){
        if(building!=null && building.Users==0)building.Release();
        building=null;drawing=null;
        if(loading is {IsCompleted:true})loading=null;
    }
    private void ReleasePlot(Stand s){
        if(s.Shown!=null){
            s.Shown.SetActive(false);
            Obj.Destroy(s.Shown);
            s.Shown=null;
        }
        var model=s.Model;s.Model=null;
        if(model!=null && --model.Users==0){
            plantModels.Remove(model.Key);
            model.Release();
        }
    }
    private void ReleaseCrops(){
        EndCrop();
        loading=null;
        foreach(var model in plantModels.Values)model.Release();
        plantModels.Clear();
    }
    private void PumpCrops(){
        if(drawing==null){
            // A canceled read can finish off-thread. Ignore its data and
            // keep rapid slot changes from queuing more disk jobs behind it.
            if(loading is {IsCompleted:false})return;
            loading=null;
            for(int i=0;i<crops.Length;i++){
                var slot=crops[(nextPlot+i)%crops.Length];
                if(slot is not {Pending:true})continue;
                drawing=slot;slot.Pending=false;
                nextPlot=(slot.Slot+1)%crops.Length;
                break;
            }
            if(drawing==null)return;
        }
        var s=drawing;
        GameObject fresh=null;
        try{
            if(building==null){
                var key=CropFile.Select(s.Crop,s.Slot,(int)s.Display,s.Repeat,RenderBudget.Low);
                if(!plantModels.TryGetValue(key,out building)){
                    building=new PlantModel(key);
                    loading=ReadPlant(key,produceSkin==null,cherrySkin==null);
                    return;
                }
            }
            // One outstanding read per room. Share only fully uploaded models.
            if(loading!=null){
                if(!loading.IsCompleted)return;
                var load=loading.GetAwaiter().GetResult();
                if(load.Error!=null)throw new InvalidDataException(building.Key.Relative,load.Error);
                if(load.Leaves!=null){LeafMaterial(load.Leaves);load.Leaves=null;return;}
                if(load.Cherries!=null){CherryMaterial(load.Cherries);load.Cherries=null;return;}
                var data=load.Data;
                var part=data.Parts[building.Parts.Count];
                UploadPlantPart(building,data.Bytes,part);
                if(building.Parts.Count<data.Parts.Length)return;
            }
            fresh=new GameObject("GH "+BedNames[s.Slot]+" "+CropNames[s.Crop]+" "+s.Display);
            fresh.SetActive(false);
            fresh.transform.SetParent(s.Site,false);
            var origin=CropFile.Origin(s.Slot);
            fresh.transform.localPosition=new Vector3(origin.X,origin.Y,origin.Z);
            foreach(var (mesh,skin) in building.Parts){
                var node=new GameObject(mesh.name);
                node.transform.SetParent(fresh.transform,false);
                node.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=skin;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            }
            fresh.SetActive(true);
            if(building.Users==0)plantModels.Add(building.Key,building);
            ++building.Users;s.Model=building;s.Shown=fresh;
            EndCrop();
        }catch(Exception ex){
            EndCrop();
            if(fresh!=null)Obj.Destroy(fresh);
            Plugin.Journal.LogWarning("Crop mesh skipped: "+ex);
        }
    }
}
