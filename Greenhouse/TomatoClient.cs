using System.Text.Json;
using UnityEngine;
using EFT.Hideout;
using N=EFT.Communications;
using SPTushonka.Common.Http;
namespace GreenhouseLab;

internal sealed partial class Room {
    private sealed record View(int slot,int crop,int next,int batch,string recipe,long started,int elapsed,int total,bool tended,bool ready,bool legacyPotato,
        bool gold,int units,int choice,int savedUnits,int savedChoice,int packets);
    private sealed record Scheme(int slot,int crop,int batch,string recipe,string goldRecipe,int units);
    private sealed record Snapshot(string result,bool power,bool hydro,View[] beds,Scheme[] schemes,int[] stock,BenchLot[] bench,int goldStock,Construction build);
    private Snapshot state;
    private int target;
    private View bed=>state?.beds[target];
    private const string Route="/norvinsk/bed01";
    private Task<string> request;
    private string pending,waiting;
    private float nextBedUpdate,confirmUntil,finishTimeout;
    private (int slot,int crop,int batch,long started,bool seeds)? confirm;
    private bool seedPick,firstScan=true;
    private (int slot,string command)? queuedCheck;
    private bool selecting,delegated,wasVisible,submitted,panelPicker;
    private CursorLockMode oldCursor;
    private EFT.UI.HandoverItemsWindow handover;
    private float findWindowUntil;
    // A take RPC can fail locally after the server has already placed the goods.
    // Reconcile the native completed list from a later snapshot, never repeat the payout.
    private readonly View[] pendingTakes=new View[6];
    private void ReconcileTakes(){
        if(garden==null)return;
        foreach(var sent in pendingTakes){
            if(sent==null)continue;
            var current=state.beds[sent.slot];
            if(current.recipe==sent.recipe && current.started==sent.started)continue;
            if(current.recipe!=sent.recipe && garden.CompleteItemsStorage?.GetItemsCount(sent.recipe)>0){
                garden.GetItems(sent.recipe);
                Info("Bed: cleared collected recipe, remaining "+garden.CompleteItemsCount);
            }
            pendingTakes[sent.slot]=null;
            if(waiting!="pick"||sent.slot!=target)
                BedHint(BedNames[sent.slot]+" 已采收 · 若仓库未更新，请重新进入游戏");
        }
    }
    // The usual hideout production screen already owns the pointer. In first
    // person the player owns it, so lend it to the native picker while open.
    private void ReleasePicker(){
        selecting=false;handover=null;panelPicker=false;
        if(!delegated)return;
        delegated=false;
        if(walker!=null)walker.enabled=true;
        Cursor.lockState=oldCursor;
        Cursor.visible=wasVisible;
        Info("Bed: handover closed, controls returned");
    }
    private bool PickingSupplies(){
        if(!selecting)return false;
        if(handover==null&&!delegated && Time.unscaledTime<findWindowUntil)
            handover=EFT.UI.ItemUiContext.Instance?.HandoverItemsWindow ?? UnityEngine.Object.FindObjectOfType<EFT.UI.HandoverItemsWindow>();
        if(panelPicker && handover!=null && handover.isActiveAndEnabled){
            findWindowUntil=0;
            return true;
        }
        if(!panelPicker && handover!=null && handover.isActiveAndEnabled && walker!=null){
            if(!delegated && walker.enabled){
                oldCursor=Cursor.lockState;wasVisible=Cursor.visible;delegated=true;
                walker.enabled=false;
                Info("Bed: handover open "+handover.name+" cursor="+oldCursor);
            }
            if(delegated){
                Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            }
            return true;
        }
        if(!delegated && Time.unscaledTime<findWindowUntil)return true;
        ReleasePicker();
        // Cancelled selection has no native production callback. Give the
        // callback and the next server read up to two seconds to arrive.
        finishTimeout=Time.unscaledTime+(submitted?14:2);
        nextBedUpdate=Time.unscaledTime+.35f;
        return false;
    }
    private Il2CppSystem.Threading.Tasks.Task native;
    private HideoutRepresentation home;
    private ItemsProducerBase garden;

    private void BedHint(string text){
        if(waiting=="build"){BuildHint(text);return;}
        if(benchOrder!=null||waiting is "propagate" or "collect"){BenchHint(text);return;}
        string tag=BedNames[target];
        if(BoardOpen)BoardNotice(tag+"   "+text);
        Info($"Bed {tag} | "+text);
        try{N.NotificationManager.DisplayMessageNotification("温室 "+tag+" · "+text,iconType:N.ENotificationIconType.Hideout);}
        catch(Exception ex){Info("Bed hint failed: "+ex.Message);}
    }
    private void BedQuery(string command) {
        pending=command;
        var body=JsonSerializer.Serialize(new {action=command is "change" or "board" or "bench"?"check":command,slot=target,panel=BoardOpen,
                                   recipe=bed?.recipe??"",started=bed?.started??0L});
        request=RequestHandler.PostJsonAsync(Route,body);
    }
    private long operationSerial;
    private void UseBed(int slot,string command){
        if(native!=null){if(command=="board")panelOrder=null;BedHint("正在等待仓库结算，请稍候");return;}
        if(waiting==null && request!=null && pending=="info"){queuedCheck=(slot,command);return;}
        if(request!=null||waiting!=null||selecting){BedHint("正在确认仓库和床位，请稍候");return;}
        target=slot;
        try{BedQuery(command);}catch(Exception e){BedFailure(e);}
    }
    private bool syncWarning;
    private void BedFailure(Exception error) {
        if(!syncWarning)Plugin.Journal.LogWarning("Greenhouse sync failed. Check the server mod and version. "+error.GetBaseException().Message);
        syncWarning=true;
        if(pending!="info"||waiting!=null)BedHint("温室同步失败，请先核对仓库和种植进度");
        request=null;waiting=null;queuedCheck=null;confirm=null;panelOrder=null;benchOrder=null;ReleasePicker();
        nextBedUpdate=Time.unscaledTime+(benchTake!=null||pendingTakes.Any(v=>v!=null)?2:20);
    }
    private void TickBeds(){
        try{
            float now=Time.unscaledTime;
            if(selecting)return;
            if(native!=null && native.IsCompleted){
                var done=native;native=null;
                if(benchTake!=null)nextBedUpdate=now;
                if(done.IsCanceled||done.IsFaulted){
                    Info("Native production: "+done.Exception?.Message);
                    BedHint(waiting=="pick"?"正在核对采收结果，请稍候":done.IsCanceled?"已取消":"请检查物资和仓库空位");
                    waiting=null;nextBedUpdate=now;
                }
            }
            if(request==null){
                if(queuedCheck is {} hold && waiting==null){queuedCheck=null;target=hold.slot;BedQuery(hold.command);}
                else if(now>=nextBedUpdate)BedQuery("info");
                return;
            }
            if(!request.IsCompleted)return;
            var query=request;request=null;
            var value=JsonSerializer.Deserialize<Snapshot>(query.GetAwaiter().GetResult());
            if(value?.beds?.Length!=6 || !ValidSite(value.build) || value.schemes?.Length!=39 || !ValidBench(value.bench) ||
               value.beds.Where((v,i)=>v==null||v.slot!=i||v.crop< -1||v.crop>8||v.next<1||v.next>3||
                  v.batch<0||v.batch>3||v.batch>0&&v.crop<0).Any())
                throw new InvalidDataException("Unexpected greenhouse data. Check that both mods are the same version.");
            syncWarning=false;
            var cmd=pending;
            var prev=bed;int priorTier=tier;state=value;
            ReadSite(value.build,now);
            BoardSnapshot(value);
            if(prev==null||prev.batch!=bed.batch||prev.ready!=bed.ready||prev.tended!=bed.tended||cmd!="info")
                Info($"Bed server slot={target} op={cmd} status={state.result} batch={bed.batch} next={bed.next} growth={bed.elapsed}/{bed.total} care={bed.tended} ready={bed.ready} hydro={state.hydro}");
            nextBedUpdate=now+(waiting!=null ? .70f : state.beds.Where(v=>v.batch>0&&!v.ready)
                .Select(v=>Math.Clamp(v.total-v.elapsed,2,10)).DefaultIfEmpty(30).Min());
            if(value.build.finish>0)nextBedUpdate=Math.Min(nextBedUpdate,now+Math.Clamp(value.build.finish-value.build.now,1,30));
            if(state.bench!=null)foreach(var lot in state.bench)
                if(lot.started>0 && !lot.ready)nextBedUpdate=Math.Min(nextBedUpdate,now+Math.Clamp(lot.total-lot.elapsed,1,10));
            foreach(var v in state.beds)DrawBed(v);
            if(firstScan){firstScan=false;FindGarden();}
            ReconcileTakes();
            ReconcileBench();
            if(waiting=="build"){
                if(value.build.finish>0||tier>priorTier){
                    waiting=null;
                    if(value.build.finish>0)BuildHint("材料已上交，离线也会继续施工");
                }else if(native==null && now>finishTimeout){
                    ++operationSerial;waiting=null;
                    BuildHint(submitted?"未收到施工确认，请刷新后检查仓库":"已取消上交");
                }
                return;
            }
            if(waiting is "propagate" or "collect"){CheckBenchReceipt(now);return;}
            if(waiting!=null){
                if(waiting=="sow"&&bed.batch>0){
                    waiting=null;
                    BedHint(bed.gold
                        ? "G-02 · "+CropNames[bed.crop]+"第 "+bed.batch+" 茬 · "+Receipt(bed,false)
                        : CropNames[bed.crop]+(bed.batch==1?" 已播种":" 已补料")+" · 第 "+bed.batch+" 茬 · "+TimeLeft());
                }else if(waiting=="pick"&&bed.batch==0){
                    waiting=null;
                    int c=prev.crop;
                    BedHint(CropNames[c]+"已入库 · "+Receipt(prev,seedPick)+(bed.next>1?" · 植株保留，可继续补料":" · 可重新播种"));
                }else if(now>finishTimeout && native==null){
                    ++operationSerial;
                    waiting=null;BedHint(bed.batch==0&&!submitted?"已取消上交 · 未开始种植":"未收到结算确认，请检查仓库空位和物资");
                }
                return;
            }
            if(cmd=="bench"){ApplyBenchOrder();return;}
            if(cmd=="board"){ApplyBoardOrder();return;}
            if(cmd is "check" or "checkSeed" or "change"){
                if(TargetCrop()!=target){confirm=null;BedHint("请对准对应的床位再操作");return;}
                ActOnBed(cmd);return;
            }
            if(cmd=="info")return;
            if(state.result!="ok"){BedHint("状态已更新 · "+TimeLeft());return;}
            if(cmd=="tend"){BedHint("已照料 · "+Receipt(bed,false));return;}
            if(cmd=="pick"||cmd=="seed")TakeCrop(cmd=="seed");
        }catch(Exception e){BedFailure(e);}
    }
    // The server uses this same split for its atomic, space-checked payout.
    private static string Receipt(View lot,bool seeds){
        int c=lot.crop, count=seeds?lot.savedUnits:lot.units, special=seeds?lot.savedChoice:lot.choice;
        var note=count==0?"":count+" 份收成"+(special>0?"（含精选 "+special+"）":"");
        if(seeds)note+=(count>0?" + ":"")+lot.packets+(c==3?" 份种薯":c==5?" 份种球":" 袋种子");
        return note;
    }
    private string TimeLeft(){
        int left=Math.Max(0,bed.total-bed.elapsed);
        return bed.ready?"已成熟":bed.batch==0?"请重新查看床位":$"{(state.power?"剩余":"断电暂停")} {left/3600:D2}:{left/60%60:D2}:{left%60:D2}";
    }
    private bool Confirmed(bool seeds){
        var key=(target,selection[target],bed.next,bed.started,seeds);
        if(confirm!=key||Time.unscaledTime>confirmUntil){
            confirm=key;confirmUntil=Time.unscaledTime+10;
            return false;
        }
        confirm=null;return true;
    }
    private void ActOnBed(string command,bool remote=false,bool gold=false){
        if(!Unlocked(target)){BedHint("请先升级温室");return;}
        bool seeds=command=="checkSeed";
        if(command=="change"){
            confirm=null;
            if(target>=4||bed.batch!=0||bed.next!=1){
                BedHint(CropNames[selection[target]]+" · 仅空土床可换种");return;
            }
            selection[target]=(selection[target]+1)%7;
            BedHint(CropNames[selection[target]]+" · F6 换种，F7 查看投料");return;
        }
        int c=selection[target];
        string crop=CropNames[c];
        if(bed.batch==0){
            if(seeds){BedHint("成熟后 F5 留种 · 空土床 F6 换种");return;}
            if(!running||!state.power){BedHint("请先启动发电机");return;}
            if(target>=4&&!state.hydro){BedHint("水培需要一级集水器或仓库中有余量的普通滤水器");return;}
            if(!remote && !Confirmed(false)){
                BedHint(crop+" · "+(bed.next==1?"种料、":"补料 · ")+"满瓶水、"+(target<4?"肥料土包":"营养液")+
                    "各一份 · 再按 F7 确认"+(bed.next==1&&target<4?"，F6 换种":""));
                return;
            }
            SowCrop(remote,gold);return;
        }
        if(bed.ready){
            if(!remote && seeds && !Confirmed(true)){
                BedHint(crop+"留种 · "+Receipt(bed,true)+" · 再按 F5 确认");return;
            }
            confirm=null;BedQuery(seeds?"seed":"pick");return;
        }
        if(seeds){BedHint(crop+" · 成熟后可留种 · "+TimeLeft());return;}
        if(!bed.tended && bed.elapsed*2>=bed.total && state.power){BedQuery("tend");return;}
        BedHint(crop+" · 第 "+bed.batch+" 茬 · "+TimeLeft()+(bed.tended?" · 已照料":" · 过半后可照料"));
    }
    private bool FindGarden(){
        if(home==null)home=UnityEngine.Object.FindObjectOfType<EFT.TarkovApplication>()?._hideout;
        if(home?.ProductionController==null){Info("Bed: awaiting hideout");return false;}
        if(garden!=null)return SetCapacity();
        foreach(var a in home.AreaDatas){
            if((int)a.Template.Type!=23)continue;
            var list=home.ProductionController.GetAreaProducers(a);
            Info($"Bed: gym level {a.CurrentLevel}, producers {list?.Count??0}, registered {home.AreaSchemesByType(a.Template.Type)?.Count??0}");
            if(list==null)continue;
            foreach(var p in list)if(p.Schemes!=null&&p.Schemes.ContainsKey("676700000000000000000081")){
                garden=p;
                Info($"Bed: native producer has {p.Schemes.Count} recipes; active {p.ProducingItems.Count}, ready {p.CompleteItemsCount}");return SetCapacity();
            }
        }
        return false;
    }
    private int RecipeCount=>state.schemes.Length+state.schemes.Count(x=>x.goldRecipe!=null)+(state.bench?.Length??0)+3;
    private bool SetCapacity(){
        // Lift the count only on a producer containing *exclusively* our own recipes.
        // The server still authorizes each individual slot. No global skill changes.
        if(state==null)return false;
        int limit=state.bench?.Length==9?7:6;
        bool shared=garden.Schemes.Count!=RecipeCount;
        if(shared||garden.MaxProducingItems<limit){
            if(!Enumerable.Range(1,3).All(i=>garden.Schemes.ContainsKey(HomeOrders.Id(i))) ||
               !state.schemes.All(p=>garden.Schemes.ContainsKey(p.recipe) && (p.goldRecipe==null || garden.Schemes.ContainsKey(p.goldRecipe))) ||
               limit==7 && !state.bench.All(p=>garden.Schemes.ContainsKey(p.recipe)))return false;
            if(shared)return true; // Respect third-party limits without blocking collection.
            garden.MaxProducingItems=limit;
            Info("Bed producer capacity="+garden.MaxProducingItems);
        }
        return true;
    }
    private bool Available(){
        if(!FindGarden()){BedHint("种植配方尚未加载，请确认两端温室版本一致");return false;}
        if(home.IsClientBusy){BedHint("仓库正在结算，请稍后");return false;}
        return true;
    }
    private void SowCrop(bool remote,bool gold){
        if(!Available())return;
        var match=state.schemes.Single(x=>x.slot==target && x.crop==selection[target] && x.batch==bed.next);
        if(gold && (!remote || match.goldRecipe==null || state.goldStock<1)){
            BedHint("请核对 G-02 库存，未上交物资");return;
        }
        var plan=garden.Schemes[gold?match.goldRecipe:match.recipe].Cast<ProductionScheme>();
        home.RecalculatePlayerItems();
        // The gym has no recipe selection panel. Its UI does not normally populate
        // the requirement counters, so use the same test as a production view.
        var stash=home.AllStashItems;
        var missing=new List<string>();
        foreach(var req in plan.requirements){
            var item=req.TryCast<ItemRequirement>();
            if(item!=null)item.Test(stash);
            else req.TryCast<AreaRequirement>()?.Test(home._areaDataIndex);
            if(item!=null && !item.Fulfilled)
                missing.Add(item.TemplateId switch {
                    "5448fee04bdc2dbc018b4567"=>"0.6L 满瓶水", "676700000000000000000075"=>"肥料土包",
                    "676800000000000000000091"=>"营养液", "676900000000000000000502"=>"G-02 黄金颗粒", _=>CropNames[selection[target]]+"种料"});
            Info($"Bed cost: {req.Type} enough={req.Fulfilled} have={item?.UserItemsCount}");
        }
        if(missing.Count>0){BedHint("仓库缺少"+string.Join("、",missing)+" · 可向野格购买种料，向治疗师购买水");return;}
        Info($"Bed plan available={garden.CanStartScheme(plan)} capacity={garden.CanStartByProductionCount()} slots={garden.MaxProducingItems}");
        if(!garden.CanStartScheme(plan)||!garden.CanStartByProductionCount()){
            BedHint("床位忙，请先完成当前批次");return;
        }
        StartOrder(plan,"sow",remote,gold);
    }
    private void StartOrder(ProductionScheme plan,string operation,bool remote,bool gold=false){
        waiting=operation;finishTimeout=Time.unscaledTime+14;nextBedUpdate=Time.unscaledTime+1;
        long serial=++operationSerial;
        var prod=garden;
        submitted=false;panelPicker=remote;selecting=true;findWindowUntil=Time.unscaledTime+1.1f;
        goldPreview=null;
        BedHint(operation=="build"?"请核对建造材料 · 回车确认 · Esc 取消":gold?"本茬额外上交 1 包 G-02 · 用时减半，收成翻倍，至少 1 份精选 · Esc 取消":operation=="sow"?"请选择满瓶水 · 回车确认 · Esc 取消":"请核对种料来源 · 回车确认 · Esc 取消");
        Il2CppSystem.Action start=(System.Action)(()=>{
            try{
                if(serial!=operationSerial||!Alive)return;
                submitted=true;
                if(operation!="build" && !prod.ProducingItems.ContainsKey(plan._id))prod.StartProducing(plan);
                finishTimeout=Time.unscaledTime+14;
                nextBedUpdate=Time.unscaledTime+.35f;
                Info("Bed: native started "+plan._id);
            }catch(Exception failure){Plugin.Journal.LogWarning("Greenhouse handover failed: "+failure.Message);}
        });
        native=home.StartSingleProduction(plan,start);
    }
    private void TakeCrop(bool seed){
        if(!Available())return;
        Info($"Bed: native take ready={garden.CompleteItemsCount} active={garden.ProducingItems.Count}");
        if(garden.CompleteItemsStorage.GetItemsCount(bed.recipe)<1){BedHint("收成尚未备好，请稍后采收");return;}
        ++operationSerial;
        seedPick=seed;pendingTakes[target]=bed;waiting="pick";finishTimeout=Time.unscaledTime+14;nextBedUpdate=Time.unscaledTime+1;
        native=home.GetProducedItems(garden,bed.recipe,false);
    }
}