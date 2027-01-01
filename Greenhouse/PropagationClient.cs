using EFT.Hideout;
using UnityEngine;

namespace GreenhouseLab;

internal sealed partial class Room {
    private sealed record BenchLot(int crop,string recipe,int count,int minutes,int have,long started,int elapsed,int total,bool ready,bool interrupted);
    private static readonly string[] benchIds=Enumerable.Range(0,FarmSpecies.Count).Select(FarmSpecies.BenchId).ToArray();
    private static bool ValidBench(BenchLot[] rows){
        if(rows?.Length!=benchIds.Length)return false;
        for(int i=0;i<rows.Length;i++){
            var row=rows[i];
            if(row==null||row.crop!=i||row.recipe!=benchIds[i]||row.count!=FarmSpecies.SeedCount(i)||
               row.minutes<=0||row.have< -1||
               row.started<0||row.total<0||row.elapsed<0||row.ready&&(row.started==0||row.interrupted))return false;
        }
        return true;
    }
    private BenchLot benchOrder,benchTake;
    private int benchTarget;
    private bool benchPage;

    private void BenchHint(string message){
        if(BoardOpen)BoardNotice(message);
        Info("Seed bench | "+message);
    }
    private void SwitchDesk(bool bench){
        if(!BoardOpen||BoardBusy)return;
        if(bench && tier!=3){BoardNotice(Ui.BenchLevel);return;}
        InvalidateRows(menu);
        buildPage=false;revealRecipe=null;
        nextUiUpdate=0;
        tipUntil=0;askSeed=null;confirm=null;
        goldPreview=null;benchPage=bench;nextBedUpdate=0;
        Info("Overview tab "+(bench?"bench":"plots"));
    }
    private void BenchAction(int index,bool collect){
        if(!BoardOpen||!benchPage||tier!=3||BoardBusy||state==null||(uint)index>=FarmSpecies.Count)return;
        var row=state.bench[index];
        if(row.crop!=index||collect!=row.ready)return;
        if(!collect && (row.have<1||!state.power||state.bench.Any(x=>x.started>0)))return;
        benchOrder=row;
        UseBed(target,"bench");
    }
    private void ApplyBenchOrder(){
        var seen=benchOrder;benchOrder=null;
        if(!BoardOpen||!benchPage||tier!=3||seen==null)return;
        var current=state.bench[seen.crop];
        if(state.result!="ok"||current.crop!=seen.crop||current.recipe!=seen.recipe||
           seen.started!=current.started||seen.ready!=current.ready){
            BoardNotice(Ui.BenchChanged);return;
        }
        if(!FindGarden()){BenchHint(Ui.BenchLoad);return;}
        if(home.IsClientBusy){BenchHint(Ui.BenchBusy);return;}
        benchTarget=seen.crop;
        if(current.ready){
            if(garden.CompleteItemsStorage.GetItemsCount(current.recipe)<1){
                BoardNotice(Ui.Packing);return;
            }
            ++operationSerial;
            benchTake=current;waiting="collect";
            finishTimeout=Time.unscaledTime+14;nextBedUpdate=Time.unscaledTime+1;
            Info($"Seed bench take once {current.recipe} storage={garden.CompleteItemsStorage.GetItemsCount(current.recipe)} all={garden.CompleteItemsCount}");
            native=home.GetProducedItems(garden,current.recipe,false);
            return;
        }
        if(!state.power||current.have<1||state.bench.Any(x=>x.started>0)){
            BoardNotice(Ui.BenchCheck);return;
        }
        var plan=garden.Schemes[current.recipe].Cast<ProductionScheme>();
        home.RecalculatePlayerItems();
        foreach(var requirement in plan.requirements){
            var item=requirement.TryCast<ItemRequirement>();
            if(item!=null)item.Test(home.AllStashItems);
            else requirement.TryCast<AreaRequirement>()?.Test(home._areaDataIndex);
            if(!requirement.Fulfilled){BoardNotice(Ui.Regular);return;}
        }
        if(!garden.CanStartByProductionCount()||!garden.CanStartScheme(plan)){
            BoardNotice(Ui.BenchInUse);return;
        }
        StartOrder(plan,"propagate",true);
    }
    // A server receipt is authoritative. Never re-submit a take on a delayed reply.
    private void ReconcileBench(){
        if(benchTake==null || native!=null || garden==null)return;
        var lot=state.bench[benchTake.crop];
        if(lot.recipe!=benchTake.recipe || lot.started>0 && lot.started!=benchTake.started){
            benchTake=null;return;
        }
        if(lot.started!=0)return;
        if(garden.CompleteItemsStorage?.GetItemsCount(benchTake.recipe)>0)
            garden.GetItems(benchTake.recipe);
        benchTake=null;
    }
    private void CheckBenchReceipt(float now){
        if(native!=null)return;
        var job=state.bench?[benchTarget];
        bool taking=waiting=="collect";
        if(job!=null && (taking?job.started==0:job.started>0)){
            waiting=null;
            string label=SeedLabel(benchTarget);
            BenchHint(taking?Ui.Stored(label,job.count):Ui.Started(label));
        }else if(now>finishTimeout && native==null){
            ++operationSerial;waiting=null;
            BenchHint(!taking&&!submitted?Ui.Cancel:Ui.CheckSpace);
        }
    }
}