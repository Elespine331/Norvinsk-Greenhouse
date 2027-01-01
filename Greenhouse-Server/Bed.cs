using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Enums.Hideout;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Utils;

namespace Norvinsk.Harvest;

internal static partial class TomatoBed
{
    internal const string Water="5448fee04bdc2dbc018b4567";
    internal const string Care="gh07Care";
    internal const string RawHarvest="gh09RawPotato";
    internal const string Seeds="gh07Seeds";
    internal const string Filter="5d1b385e86f774252167b98a";
    internal static BotHideoutArea? Area(PmcData p) =>
        p.Hideout?.Areas?.FirstOrDefault(a=>a.Type==HideoutAreas.Gym);
    internal static bool Hydro(PmcData p) =>
        p.Hideout?.Areas?.Any(a=>a.Type==HideoutAreas.WaterCollector && a.Level>=1)==true ||
        p.Inventory?.Items?.Any(i=>i.Template==Filter && i.Upd?.StackObjectsCount is not <=0 &&
            (i.Upd?.Resource==null || i.Upd.Resource.Value>0) && InStash(p,i))==true;
    internal static bool Power(PmcData p)=>p.Hideout?.Areas?.Any(a=>a.Type==HideoutAreas.Generator && a.Active==true)==true;
    internal static bool Flag(Production lot,string key) =>
        lot.ExtensionData?.GetValueOrDefault(key) is true or JsonElement {ValueKind:JsonValueKind.True};
    internal static bool Ripe(Production lot) =>
        lot.ProductionTime is > 0 && lot.Progress>=lot.ProductionTime && lot.SptIsComplete!=true;
    internal static bool InStash(PmcData p,Item item) {
        var inv=p.Inventory;
        if(inv?.Items==null || inv.Stash is not MongoId stash || stash.IsEmpty)return false;
        for(int i=0;i<32;++i) {
            if(item.ParentId == stash.ToString())return true;
            if(string.IsNullOrEmpty(item.ParentId) || inv.Items.FirstOrDefault(x=>x.Id.ToString()==item.ParentId) is not {} parent)break;
            item=parent;
        }
        return false;
    }
    internal static readonly object Gate=new();
    internal static HideoutHelper Ticks=null!;
    internal static HttpResponseUtil Http=null!;
    internal static EventOutputHolder Outputs=null!;
    internal static ItemEventRouterResponse Fail(MongoId sessionId,string reason) =>
        Http.AppendErrorToOutput(Outputs.GetOutput(sessionId),UiErrors.Text(sessionId,reason),SPTarkov.Server.Core.Models.Enums.BackendErrorCodes.ItemsMissingFromStash);
    internal static string? CheckInputs(PmcData p, HideoutSingleProductionStartRequestData request) {
        var plan=Plan(request.RecipeId);
        if(plan==null || Area(p)?.Level is not >=1 || Lot(p,plan.Slot)!=null)
            return "温室床位状态已经变化，请刷新";
        if(Homestead.Level(p)<Homestead.Minimum(plan.Slot))return "温室等级不足，床位尚未启用";
        var next=Continuation(p,plan.Slot);
        if(next!=null ? next.Crop!=plan.Crop || next.Batch!=plan.Batch : plan.Batch!=1)
            return "请按本格当前茬次投料";
        if(plan.Gold && plan.Hydro)return "G-02 仅限土培";
        if(!Power(p))return "需要发电机供电";
        if(plan.Hydro && !Hydro(p))return "水培需要一级集水器或仓库中有余量的普通滤水器";
        var needed=plan.Inputs().Select(id=>new MongoId(id)).ToHashSet();
        if(p.Inventory?.Items==null || request.Tools?.Count>0 || request.Items?.Count!=needed.Count)
            return "温室投料数量不符";
        request.Tools??=[];
        foreach(var source in request.Items) {
            if(source==null || source.Id.IsEmpty || source.Count!=1)return "请重新核对温室投料";
            var item=p.Inventory.Items.Find(x=>x.Id==source.Id);
            if(item==null || !needed.Remove(item.Template) || !InStash(p,item)
                || p.Inventory.Items.Any(x=>x.ParentId==item.Id.ToString()) || item.Upd?.StackObjectsCount is <=0)
                return "请使用仓库中独立且与本格配方相符的物资";
            if(item.Template==Produce.Gold && item.Upd?.StackObjectsCount is not (null or 1))
                return "每茬仅可单独上交一包 G-02";
            // A pristine 0.6 L bottle normally has no FoodDrink update.
            if(item.Template==Water && item.Upd?.FoodDrink!=null && item.Upd.FoodDrink.HpPercent!=60)
                return "需要一瓶未饮用的 0.6 升装水（60/60）";
        }
        return null;
    }
}

[Injectable(typePriority:OnLoadOrder.Preload+80)]
public sealed class BedRecipes(InventoryHelper inventory, HideoutTable table, HideoutHelper ticks, HttpResponseUtil http, EventOutputHolder events,
    ISptLogger<BedRecipes> log) : IOnLoad {
    public Task OnLoadAsync(CancellationToken token) {
        var all=table.Production.Recipes;
        if(all.Any(x=>TomatoBed.Plan(x.Id)!=null))throw new InvalidOperationException("Duplicate greenhouse recipe");
        foreach(var plan in TomatoBed.Plans)all.Add(plan.Recipe());
        foreach(var job in Homestead.Plans)
        {
            if(all.Any(x=>x.Id==job.Id))throw new InvalidOperationException("Duplicate construction ID");
            all.Add(job.Handover());
        }
        Homestead.Inventory=inventory;
        TomatoBed.Ticks=ticks; TomatoBed.Http=http; TomatoBed.Outputs=events;
        new UiErrors().Enable();
        new SowPatch().Enable();
        new ContinuousPatch().Enable();
        new HarvestPatch().Enable();
        new CancelBedPatch().Enable();
        new DeleteBedPatch().Enable();
        new PackPatch().Enable();
        log.Info($"[Norvinsk Greenhouse] {Homestead.Plans.Length} construction stages and {TomatoBed.Plans.Length} planting recipes ready.");
        return Task.CompletedTask;
    }
}

// Guard both native entry points. No inventory writes in the auxiliary route.
// SPT consumes the selected items and runs placement / output / skill bookkeeping.
internal sealed class SowPatch : AbstractPatch {
    protected override MethodBase GetTargetMethod()=>typeof(HideoutController).GetMethod(nameof(HideoutController.SingleProductionStart))!;
    [PatchPrefix]
    internal static bool Before(PmcData __0, HideoutSingleProductionStartRequestData __1,MongoId __2,
        ref ItemEventRouterResponse __result,out bool __state){
        if(Homestead.Orders.TryGetValue(__1.RecipeId,out var order))
        {
            __state=false;
            lock(TomatoBed.Gate)__result=Homestead.Start(__0,__1,__2,order);
            return false;
        }
        __state=TomatoBed.Plan(__1.RecipeId)!=null;
        if(!__state)return true;
        Monitor.Enter(TomatoBed.Gate);
        var error=TomatoBed.CheckInputs(__0,__1);
        if(error==null) {
            TomatoBed.Ticks.UpdatePlayerHideout(__2);
            if(TomatoBed.Power(__0))return true;
            error="发电机缺燃料";
        }
        __result=TomatoBed.Fail(__2,error);
        return false;
    }
    // Older jobs have no marker. Finish those exactly as they were planted.
    [PatchPostfix]
    internal static void Started(PmcData __0,HideoutSingleProductionStartRequestData __1, bool __runOriginal) {
        if(__runOriginal && TomatoBed.Plan(__1.RecipeId) is { Crop:3 } &&
           __0.Hideout?.Production?.GetValueOrDefault(__1.RecipeId) is {} job)
            (job.ExtensionData??=new())[TomatoBed.RawHarvest]=true;
    }
    [PatchFinalizer]
    internal static void After(bool __state){if(__state) Monitor.Exit(TomatoBed.Gate);}
}
internal sealed class ContinuousPatch : AbstractPatch {
    protected override MethodBase GetTargetMethod()=>typeof(HideoutController).GetMethod(nameof(HideoutController.ContinuousProductionStart))!;
    [PatchPrefix]
    internal static bool Before(HideoutContinuousProductionStartRequestData __1,MongoId __2,
        ref ItemEventRouterResponse __result){
        if(__1.RecipeId is not MongoId id || (TomatoBed.Plan(id)==null&&!Homestead.Orders.ContainsKey(id)))return true;
        __result=TomatoBed.Fail(__2,"温室只支持手动播种");
        return false;
    }
}
// The stock discard/cancel handlers clear a lot without returning its inputs.
// Neither beds nor the bench have discard UI. Permit cleanup of completed or interrupted bench jobs.
internal sealed class CancelBedPatch : AbstractPatch {
    protected override MethodBase GetTargetMethod()=>typeof(HideoutController).GetMethod(nameof(HideoutController.CancelProduction))!;
    [PatchPrefix]
    internal static bool Before(MongoId __0,PmcData __1,HideoutCancelProductionRequestData __2,
        ref ItemEventRouterResponse __result) => Protect(__0,__1,__2.RecipeId,ref __result);
    internal static bool Protect(MongoId session,PmcData p,MongoId id,ref ItemEventRouterResponse result){
        var plan=TomatoBed.Plan(id);
        if(Homestead.Orders.ContainsKey(id)){result=TomatoBed.Fail(session,"施工开始后无法取消，请等待完工");return false;}
        if(plan==null && !Propagation.Ids.Contains(id))return true;
        lock(TomatoBed.Gate){
            if(plan==null){
                if(p.Hideout?.Production?.GetValueOrDefault(id) is not { SptIsComplete:not true, Interrupted:not true } lot ||
                   lot.RecipeId!=id)return true;
                result=TomatoBed.Fail(session,"实验台已投料，请在温室领取种料");
                return false;
            }
            if(TomatoBed.Lot(p,plan.Slot)?.RecipeId!=id)return true;
            result=TomatoBed.Fail(session,"本茬已投料，请在温室采收");
            return false;
        }
    }
}
internal sealed class DeleteBedPatch : AbstractPatch {
    protected override MethodBase GetTargetMethod()=>typeof(HideoutController).GetMethod(nameof(HideoutController.HideoutDeleteProductionCommand))!;
    [PatchPrefix]
    internal static bool Before(MongoId __0,PmcData __1,HideoutDeleteProductionRequestData __2,
        ref ItemEventRouterResponse __result) => CancelBedPatch.Protect(__0,__1,__2.RecipeId,ref __result);
}
internal sealed class HarvestPatch : AbstractPatch {
    [ThreadStatic] internal static Production? Cut;
    protected override MethodBase GetTargetMethod()=>typeof(HideoutController).GetMethod(nameof(HideoutController.TakeProduction))!;
    [PatchPrefix]
    internal static bool Before(PmcData __0,HideoutTakeProductionRequestData __1,MongoId __2,
        ref ItemEventRouterResponse __result,out bool __state){
        if(Homestead.Orders.ContainsKey(__1.RecipeId))
        {
            __state=false;
            __result=TomatoBed.Fail(__2,"温室完工后自动启用，无需领取物品");
            return false;
        }
        __state=TomatoBed.Plan(__1.RecipeId)!=null;
        if(!__state)return true;
        Monitor.Enter(TomatoBed.Gate);
        var lot=TomatoBed.Lot(__0,TomatoBed.Plan(__1.RecipeId)!.Slot);
        if(lot!=null && lot.RecipeId==__1.RecipeId && TomatoBed.Ripe(lot)
            && lot.ExtensionData?.ContainsKey(TomatoBed.Seeds)==true && TomatoBed.Area(__0) is { } area) {
            TomatoBed.Migrate(area);
            Cut=lot;
            return true;
        }
        __result=TomatoBed.Fail(__2,"作物尚未成熟、尚未确认采收或已经领完");
        return false;
    }
    [PatchFinalizer]
    internal static void After(PmcData __0,bool __state){
        if(!__state)return;
        try{
            if(Cut!=null && TomatoBed.Area(__0) is { } area)TomatoBed.Commit(area,Cut);
        }finally{Cut=null;Monitor.Exit(TomatoBed.Gate);}
    }
}
internal sealed class PackPatch : AbstractPatch {
    protected override MethodBase GetTargetMethod()=>typeof(HideoutController).GetMethod("UnstackRewardIntoValidSize",BindingFlags.NonPublic|BindingFlags.Instance)!;
    [PatchPostfix]
    internal static void Pack(HideoutProduction __0,List<List<Item>> __1) {
        // Run BEFORE SPT checks free space. If placement fails the whole batch is still ripe.
        var lot=HarvestPatch.Cut;
        if(lot==null || lot.RecipeId!=__0.Id || TomatoBed.Plan(__0.Id) is not { } plan)return;
        var templates=plan.Output(TomatoBed.Flag(lot,TomatoBed.Care),TomatoBed.Flag(lot,TomatoBed.Seeds),
            plan.Crop==3 && !TomatoBed.Flag(lot,TomatoBed.RawHarvest));
        __1.Clear();
        foreach(var tpl in templates)__1.Add([new Item{Id=new MongoId(),Template=tpl}]);
    }
}

public sealed class BedOrder : IRequestData {
    [JsonPropertyName("uiLanguage")] public string? UiLanguage { get; set; }
    [JsonPropertyName("panel")] public bool Panel { get; set; }
    [JsonPropertyName("slot")] public int Slot { get; set; }
    [JsonPropertyName("action")] public string? Action { get; set; }
    [JsonPropertyName("recipe")] public string? Recipe { get; set; }
    [JsonPropertyName("started")] public long Started { get; set; }
}
[Injectable]
public sealed class BedRouter(JsonUtil json,ProfileHelper profiles) : StaticRouter(json,
    [new RouteAction<BedOrder>("/norvinsk/bed01",(url,body,session,output,token)=>
       ValueTask.FromResult(Read(profiles.GetPmcProfile(session),session,body)))]) {
    internal static string Read(PmcData? p,MongoId session,BedOrder? cmd) {
        if(p?.Hideout==null) return """{"result":"offline"}""";
        lock(TomatoBed.Gate){
            UiErrors.Remember(session,cmd?.UiLanguage);
            var slot=cmd?.Slot??0;
            var lot=TomatoBed.Lot(p,slot);
            var action=cmd?.Action??"info";
            var result="ok";
            if((uint)slot>=TomatoBed.Slots)result="stale";
            else if(action=="check" || action=="checkSeed"){
                if(TomatoBed.Growing(p))TomatoBed.Ticks.UpdatePlayerHideout(session);
            }else if(action!="info"){
                if(lot==null || cmd!.Recipe!=lot.RecipeId.ToString() || cmd.Started!=lot.StartTimestamp)result="stale";
                else{
                    if(!TomatoBed.Ripe(lot))TomatoBed.Ticks.UpdatePlayerHideout(session);
                    var ready=TomatoBed.Ripe(lot);
                    if(action=="tend" && !ready && TomatoBed.Power(p) && lot.Progress*2>=lot.ProductionTime)
                        (lot.ExtensionData??=new())[TomatoBed.Care]=true;
                    else if((action=="pick"||action=="seed") && ready)
                        (lot.ExtensionData??=new())[TomatoBed.Seeds]=action=="seed";
                    else result="wait";
                }
            }
            var stock=cmd?.Panel==true ? StashCounts.Read(p) : null;
            return JsonSerializer.Serialize(new { result,power=TomatoBed.Power(p),hydro=TomatoBed.Hydro(p),
                build=Homestead.Snapshot(p,cmd?.Panel==true),stock=stock?[..^1],goldStock=stock?[^1]??0,
                beds=Enumerable.Range(0,TomatoBed.Slots).Select(i=>TomatoBed.Snapshot(p,i)),
                bench=Propagation.Snapshot(p,cmd?.Panel==true),schemes=TomatoBed.Schemes });
        }
    }
}