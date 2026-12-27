using EFT.Hideout;
using UnityEngine;

namespace GreenhouseLab;

internal sealed partial class Room {
    private sealed record BenchLot(int crop,string recipe,int count,int minutes,int have,long started,int elapsed,int total,bool ready,bool interrupted);
    private static readonly string[] benchIds=new[]{411,403,404,405,406,407,408,409,412}
        .Select(n=>"676900000000000000000"+n).ToArray();
    private static bool ValidBench(BenchLot[] rows){
        if(rows==null)return true; // Previously released bed-only service.
        if(rows.Length!=benchIds.Length)return false;
        for(int i=0;i<rows.Length;i++){
            var row=rows[i];
            if(row==null||row.crop!=i||row.recipe!=benchIds[i]||row.count is <1 or >6||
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
        if(bench && tier!=3){BoardNotice("温室三级开放实验台");return;}
        buildPage=false;
        nextUiUpdate=0;
        tipUntil=0;askSeed=null;confirm=null;
        goldPreview=null;benchPage=bench;nextBedUpdate=0;
        ShowBedView();
        Info("Overview tab "+(bench?"bench":"plots"));
    }
    private void BenchAction(int index,bool collect){
        if(!BoardOpen||!benchPage||tier!=3||BoardBusy||state?.bench?.Length!=9)return;
        var row=state.bench[index];
        if(row.crop!=index||collect!=row.ready)return;
        if(!collect && (row.have<1||!state.power||state.bench.Any(x=>x.started>0)))return;
        benchOrder=row;
        UseBed(target,"bench");
    }
    private void ApplyBenchOrder(){
        var seen=benchOrder;benchOrder=null;
        if(!BoardOpen||!benchPage||tier!=3||seen==null||state.bench?.Length!=9)return;
        var current=state.bench[seen.crop];
        if(state.result!="ok"||current.crop!=seen.crop||current.recipe!=seen.recipe||
           seen.started!=current.started||seen.ready!=current.ready){
            BoardNotice("实验台状态已变化，请重新选择");return;
        }
        if(!FindGarden()){BenchHint("繁育配方尚未加载，请确认两端温室版本一致");return;}
        if(home.IsClientBusy){BenchHint("仓库正在结算，请稍候");return;}
        benchTarget=seen.crop;
        if(current.ready){
            if(garden.CompleteItemsStorage.GetItemsCount(current.recipe)<1){
                BoardNotice("种料正在分装，请稍后领取");return;
            }
            ++operationSerial;
            benchTake=current;waiting="collect";
            finishTimeout=Time.unscaledTime+14;nextBedUpdate=Time.unscaledTime+1;
            Info($"Seed bench take once {current.recipe} storage={garden.CompleteItemsStorage.GetItemsCount(current.recipe)} all={garden.CompleteItemsCount}");
            native=home.GetProducedItems(garden,current.recipe,false);
            return;
        }
        if(!state.power||current.have<1||state.bench.Any(x=>x.started>0)){
            BoardNotice("请重新核对供电、材料和实验台状态");return;
        }
        var plan=garden.Schemes[current.recipe].Cast<ProductionScheme>();
        home.RecalculatePlayerItems();
        foreach(var requirement in plan.requirements){
            var item=requirement.TryCast<ItemRequirement>();
            if(item!=null)item.Test(home.AllStashItems);
            else requirement.TryCast<AreaRequirement>()?.Test(home._areaDataIndex);
            if(!requirement.Fulfilled){BoardNotice("繁育需要一份对应的普通鲜品");return;}
        }
        if(!garden.CanStartByProductionCount()||!garden.CanStartScheme(plan)){
            BoardNotice("实验台正在使用，请稍后再试");return;
        }
        StartOrder(plan,"propagate",true);
    }
    // A server receipt is authoritative. Never re-submit a take on a delayed reply.
    private void ReconcileBench(){
        if(benchTake==null || native!=null || state.bench?.Length!=9 || garden==null)return;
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
            string label=benchTarget==3?"种薯":benchTarget==5?"洋葱种球":CropNames[benchTarget]+"种子";
            BenchHint(taking?label+" × "+job.count+" 已入库":label+" 开始繁育");
        }else if(now>finishTimeout && native==null){
            ++operationSerial;waiting=null;
            BenchHint(!taking&&!submitted?"已取消上交":"请核对实验台状态和仓库空间");
        }
    }
}