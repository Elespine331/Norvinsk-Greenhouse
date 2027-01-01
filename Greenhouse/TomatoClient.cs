using System.Text.Json;
using UnityEngine;
using EFT.Hideout;
using N=EFT.Communications;
using SPTushonka.Common.Http;
namespace GreenhouseLab;

// Build once from the shared species table. The selector, response checks and
// native Gym filter must agree on each exact recipe, including legacy tomato IDs.
internal static class PlantOptions {
    internal const int SoilSlots=4;
    internal static readonly int[][] Crops=new int[FarmSpecies.Slots][];
    internal static readonly Dictionary<(int Slot,int Crop,int Batch),(string Recipe,string Gold)> Plans=new();
    static PlantOptions(){
        for(int slot=0;slot<Crops.Length;slot++){
            Crops[slot]=Enumerable.Range(0,FarmSpecies.Count).Where(c=>FarmSpecies.Supports(c,slot)).ToArray();
            foreach(int crop in Crops[slot])
                for(int batch=1;batch<=FarmSpecies.Batches(crop);batch++)
                    Plans.Add((slot,crop,batch),(FarmSpecies.PlantId(slot,crop,batch),
                        FarmSpecies.Hydro(slot)?null:FarmSpecies.PlantId(slot,crop,batch,true)));
        }
    }
}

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
    private float nextBedUpdate,confirmUntil,finishTimeout,requestUntil;
    private (int slot,int crop,int batch,long started,bool seeds)? confirm;
    private bool seedPick,firstScan=true;
    private (int slot,string command)? queuedCheck;
    private bool selecting,delegated,wasVisible,submitted,panelPicker;
    private CursorLockMode oldCursor;
    private EFT.UI.HandoverItemsWindow handover;
    private float findWindowUntil;
    private bool searchedPicker;
    // A take RPC can fail locally after the server has already placed the goods.
    // Reconcile the native completed list from a later snapshot, never repeat the payout.
    private readonly View[] pendingTakes=new View[FarmSpecies.Slots];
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
                BedHint(Ui.Harvested(BedNames[sent.slot]));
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
        if(handover==null&&!delegated && Time.unscaledTime<findWindowUntil){
            handover=EFT.UI.ItemUiContext.Instance?.HandoverItemsWindow;
            // Context registration may lag by a frame. Try a scene fallback
            // only once per handover, never once per frame while waiting.
            if(handover==null && !searchedPicker){
                searchedPicker=true;
                handover=UnityEngine.Object.FindObjectOfType<EFT.UI.HandoverItemsWindow>();
            }
        }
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
        try{N.NotificationManager.DisplayMessageNotification(Ui.Notify(tag,text),iconType:N.ENotificationIconType.Hideout);}
        catch(Exception ex){Info("Bed hint failed: "+ex.Message);}
    }
    private void BedQuery(string command) {
        pending=command;
        var body=JsonSerializer.Serialize(new {action=command is "change" or "board" or "bench"?"check":command,slot=target,panel=BoardOpen,uiLanguage=Ui.Language,
                                   recipe=bed?.recipe??"",started=bed?.started??0L});
        requestUntil=Time.unscaledTime+25;
        request=RequestHandler.PostJsonAsync(Route,body);
    }
    private long operationSerial;
    private void UseBed(int slot,string command){
        if(native!=null){if(command=="board")panelOrder=null;BedHint(Ui.Wait);return;}
        if(waiting==null && request!=null && pending=="info"){queuedCheck=(slot,command);return;}
        if(request!=null||waiting!=null||selecting){BedHint(Ui.CheckPlot);return;}
        target=slot;
        try{BedQuery(command);}catch(Exception e){BedFailure(e);}
    }
    private bool syncWarning;
    private void BedFailure(Exception error) {
        if(!syncWarning)Plugin.Journal.LogWarning("Greenhouse sync failed. Check the server mod and version. "+error.GetBaseException().Message);
        syncWarning=true;
        if(pending!="info"||waiting!=null)BedHint(Ui.Sync);
        ++operationSerial;
        request=null;waiting=null;queuedCheck=null;confirm=null;panelOrder=null;benchOrder=null;ReleasePicker();
        nextBedUpdate=Time.unscaledTime+(benchTake!=null||pendingTakes.Any(v=>v!=null)?2:20);
    }
    private static bool ValidSnapshot(Snapshot value){
        if(value?.beds?.Length!=FarmSpecies.Slots || !ValidSite(value.build) || !ValidBench(value.bench) ||
           value.schemes?.Length!=PlantOptions.Plans.Count || value.goldStock<0 ||
           value.stock is {} counts && (counts.Length!=WaterStock+1 || counts.Any(n=>n<0)))return false;
        // Allow the server to reorder plans. Reject a duplicate that could mask
        // a missing slot or a mismatched regular / G-02 production.
        var seen=new HashSet<string>(value.schemes.Length,StringComparer.Ordinal);
        foreach(var p in value.schemes)
            if(p==null || !PlantOptions.Plans.TryGetValue((p.slot,p.crop,p.batch),out var plan) ||
               p.recipe!=plan.Recipe || p.goldRecipe!=plan.Gold || p.units<1 || !seen.Add(p.recipe))return false;
        for(int i=0;i<value.beds.Length;i++){
            var v=value.beds[i];
            if(v==null || v.slot!=i || v.started<0 || v.elapsed<0 || v.total<0)return false;
            if(v.batch==0){
                if(v.gold || v.tended || v.ready || !string.IsNullOrEmpty(v.recipe))return false;
                if(v.next==1 ? v.crop!=-1 : !PlantOptions.Plans.ContainsKey((i,v.crop,v.next)))return false;
            }else if(v.next!=v.batch || !PlantOptions.Plans.TryGetValue((i,v.crop,v.batch),out var active) ||
                     string.IsNullOrEmpty(v.recipe) || v.recipe!=(v.gold?active.Gold:active.Recipe) ||
                     v.units<1 || v.savedUnits!=v.units-1 || v.packets!=FarmSpecies.SeedCount(v.crop) ||
                     v.choice<0 || v.choice>v.units || v.savedChoice<0 || v.savedChoice>v.savedUnits)return false;
        }
        return true;
    }
    private void TickBeds(){
        try{
            float now=Time.unscaledTime;
            if(selecting)return;
            // Only reconcile a stalled production, never re-submit it. Time
            // spent in the handover window is excluded by PickingSupplies.
            if(native!=null && !native.IsCompleted && now>finishTimeout){
                ++operationSerial;
                native=null;
                nextBedUpdate=now;
                finishTimeout=now+2;
                Info("Native production acknowledgement timed out, reconciling");
            }
            if(native!=null && native.IsCompleted){
                var done=native;native=null;
                if(benchTake!=null)nextBedUpdate=now;
                if(done.IsCanceled||done.IsFaulted){
                    Info("Native production: "+done.Exception?.Message);
                    BedHint(waiting=="pick"?Ui.CheckHarvest:done.IsCanceled?Ui.Canceled:Ui.CheckItems);
                    waiting=null;nextBedUpdate=now;
                }
            }
            if(request==null){
                if(queuedCheck is {} hold && waiting==null){queuedCheck=null;target=hold.slot;BedQuery(hold.command);}
                else if(now>=nextBedUpdate)BedQuery("info");
                return;
            }
            if(!request.IsCompleted){
                if(now>requestUntil)BedFailure(new TimeoutException("No hideout snapshot"));
                return;
            }
            var query=request;request=null;
            var value=JsonSerializer.Deserialize<Snapshot>(query.GetAwaiter().GetResult());
            if(!ValidSnapshot(value))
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
            // The native production controller can arrive after the first
            // snapshot. Retry on existing data arrivals, never per frame.
            if(firstScan||garden==null&&plantBadge.HasOrder&&
               (home!=null||Comfort.Common.Singleton<HideoutRepresentation>.Instantiated)){
                firstScan=false;FindGarden();
            }
            ReconcileTakes();
            ReconcileBench();
            if(waiting=="build"){
                if(value.build.finish>0||tier>priorTier){
                    waiting=null;
                    if(value.build.finish>0)BuildHint(Ui.Offline);
                }else if(native==null && now>finishTimeout){
                    ++operationSerial;waiting=null;
                    BuildHint(submitted?Ui.NoResponse:Ui.Cancel);
                }
                return;
            }
            if(waiting is "propagate" or "collect"){CheckBenchReceipt(now);return;}
            if(waiting!=null){
                if(waiting=="sow"&&bed.batch>0){
                    waiting=null;
                    BedHint(bed.gold
                        ? Ui.GoldSown(CropLabel(bed.crop),bed.batch,Receipt(bed,false))
                        : bed.batch==1?Ui.Sown(CropLabel(bed.crop),bed.batch,TimeLeft())
                        : Ui.Refilled(CropLabel(bed.crop),bed.batch,TimeLeft()));
                }else if(waiting=="pick"&&bed.batch==0){
                    waiting=null;
                    int c=prev.crop;
                    BedHint(Ui.Received(CropLabel(c),Receipt(prev,seedPick))+(bed.next>1?Ui.Kept:Ui.Replant));
                }else if(now>finishTimeout && native==null){
                    ++operationSerial;
                    waiting=null;BedHint(bed.batch==0&&!submitted?Ui.NoPlant:Ui.Unconfirmed);
                }
                return;
            }
            if(cmd=="bench"){ApplyBenchOrder();return;}
            if(cmd=="board"){ApplyBoardOrder();return;}
            if(cmd is "check" or "checkSeed" or "change"){
                if(TargetCrop()!=target){confirm=null;BedHint(Ui.FacePlot);return;}
                ActOnBed(cmd);return;
            }
            if(cmd=="info")return;
            if(state.result!="ok"){BedHint(Ui.Updated+TimeLeft());return;}
            if(cmd=="tend"){BedHint(Ui.Tended+Receipt(bed,false));return;}
            if(cmd=="pick"||cmd=="seed")TakeCrop(cmd=="seed");
        }catch(Exception e){BedFailure(e);}
    }
    // The server uses this same split for its atomic, space-checked payout.
    private static string Receipt(View lot,bool seeds){
        int c=lot.crop, count=seeds?lot.savedUnits:lot.units, special=seeds?lot.savedChoice:lot.choice;
        var note=count==0?"":Ui.Yield(count)+(special>0?Ui.Selected(special):"");
        if(seeds)note+=(count>0?" + ":"")+Ui.PlantingStock(c,lot.packets);
        return note;
    }
    private string TimeLeft(){
        int left=Math.Max(0,bed.total-bed.elapsed);
        return bed.ready?Ui.Ready:bed.batch==0?Ui.Recheck:$"{(state.power?Ui.Remaining:Ui.NoPower)} {left/3600:D2}:{left/60%60:D2}:{left%60:D2}";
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
        if(!Unlocked(target)){BedHint(Ui.UpgradeFirst);return;}
        bool seeds=command=="checkSeed";
        int c=selection[target];
        var options=PlantOptions.Crops[target];
        int current=Array.IndexOf(options,c);
        if(current<0 || bed.crop>=0 && c!=bed.crop){confirm=null;BedHint(Ui.PlotChanged);return;}
        string crop=CropLabel(c);
        if(command=="change"){
            confirm=null;
            if(options.Length==1 || bed.batch!=0 || bed.next!=1){
                BedHint(crop+Ui.OnlyEmpty);return;
            }
            selection[target]=options[(current+1)%options.Length];
            BedHint(CropLabel(selection[target])+Ui.CycleControls);return;
        }
        if(bed.batch==0){
            if(seeds){BedHint(Ui.SeedControls);return;}
            // In an HE menu-only layout the local lighting controller never
            // runs. The fresh server power check still applies to every order.
            if(!state.power || Layout.Physical && !running){BedHint(Ui.StartGenerator);return;}
            if(FarmSpecies.Hydro(target)&&!state.hydro){BedHint(Ui.HydroFilter);return;}
            if(!remote && !Confirmed(false)){
                string medium=FarmSpecies.Hydro(target)?Ui.Solution:Ui.Soil;
                BedHint(bed.next==1?Ui.FirstInputs(SeedLabel(c),medium)+(options.Length>1?Ui.Change:"")
                    :Ui.MoreInputs(crop,medium));
                return;
            }
            SowCrop(remote,gold);return;
        }
        if(bed.ready){
            if(!remote && seeds && !Confirmed(true)){
                BedHint(Ui.SaveConfirm(crop,Receipt(bed,true)));return;
            }
            confirm=null;BedQuery(seeds?"seed":"pick");return;
        }
        if(seeds){BedHint(crop+Ui.WhenReady+TimeLeft());return;}
        if(!bed.tended && bed.elapsed*2>=bed.total && state.power){BedQuery("tend");return;}
        BedHint(Ui.Cycle(crop,bed.batch,TimeLeft())+(bed.tended?Ui.CareDone:Ui.CareAfter));
    }
    private bool FindGarden(){
        if(home==null && Comfort.Common.Singleton<HideoutRepresentation>.Instantiated)
            home=Comfort.Common.Singleton<HideoutRepresentation>.Instance;
        if(home==null)home=UnityEngine.Object.FindObjectOfType<EFT.TarkovApplication>()?._hideout;
        if(home?.ProductionController==null){Info("Bed: awaiting hideout");return false;}
        if(garden!=null)return SetCapacity();
        foreach(var a in home.AreaDatas){
            if((int)a.Template.Type!=23)continue;
            var list=home.ProductionController.GetAreaProducers(a);
            Info($"Bed: gym level {a.CurrentLevel}, producers {list?.Count??0}, registered {home.AreaSchemesByType(a.Template.Type)?.Count??0}");
            if(list==null)continue;
            foreach(var p in list)if(p.Schemes!=null&&p.Schemes.ContainsKey(PlantOptions.Plans[(0,0,1)].Recipe)){
                garden=p;checkedSchemes=-1;soleGymProducer=list.Count==1;
                checkGymAt=0;
                Info($"Bed: native producer has {p.Schemes.Count} recipes; active {p.ProducingItems.Count}, ready {p.CompleteItemsCount}");return SetCapacity();
            }
        }
        return false;
    }
    private static int RecipeCount=>GymFilter.RecipeCount;
    private int checkedSchemes=-1;
    private bool ownProducer,hasFarmPlans;
    private bool SetCapacity(){
        // Confirm every ID on this producer before changing its limit or hiding
        // its notification. Counts alone cannot distinguish third-party crafts.
        if(state==null||garden?.Schemes==null)return false;
        int count=garden.Schemes.Count;
        if(checkedSchemes!=count){
            hasFarmPlans=count>=RecipeCount && GymFilter.ContainsFarm(garden);
            ownProducer=hasFarmPlans && count==RecipeCount;
            checkedSchemes=count;
        }
        const int limit=FarmSpecies.Slots+1; // Six plots plus the propagation bench.
        if(ownProducer && garden.MaxProducingItems<limit){
            garden.MaxProducingItems=limit;
            Info("Bed producer capacity="+garden.MaxProducingItems);
        }
        return hasFarmPlans;
    }
    private bool Available(){
        if(!FindGarden()){BedHint(Ui.MissingPlans);return false;}
        if(home.IsClientBusy){BedHint(Ui.Busy);return false;}
        return true;
    }
    private void SowCrop(bool remote,bool gold){
        if(!Available())return;
        if(!PlantOptions.Plans.TryGetValue((target,selection[target],bed.next),out var match)){BedHint(Ui.PlotChanged);return;}
        if(gold && (!remote || match.Gold==null || state.goldStock<1)){
            BedHint(Ui.CheckGold);return;
        }
        var plan=garden.Schemes[gold?match.Gold:match.Recipe].Cast<ProductionScheme>();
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
                    "5448fee04bdc2dbc018b4567"=>Ui.Water, "676700000000000000000075"=>Ui.Soil,
                    "676800000000000000000091"=>Ui.Solution, "676900000000000000000502"=>Ui.Gold, _=>SeedLabel(selection[target])});
            Info($"Bed cost: {req.Type} enough={req.Fulfilled} have={item?.UserItemsCount}");
        }
        if(missing.Count>0){BedHint(Ui.Missing(string.Join(Ui.Language=="ch"?"、":", ",missing)));return;}
        Info($"Bed plan available={garden.CanStartScheme(plan)} capacity={garden.CanStartByProductionCount()} slots={garden.MaxProducingItems}");
        if(!garden.CanStartScheme(plan)||!garden.CanStartByProductionCount()){
            BedHint(Ui.BusyPlot);return;
        }
        StartOrder(plan,"sow",remote,gold);
    }
    private void StartOrder(ProductionScheme plan,string operation,bool remote,bool gold=false){
        waiting=operation;finishTimeout=Time.unscaledTime+14;nextBedUpdate=Time.unscaledTime+1;
        long serial=++operationSerial;
        var prod=garden;
        submitted=false;panelPicker=remote;selecting=true;searchedPicker=false;findWindowUntil=Time.unscaledTime+1.1f;
        goldPreview=null;
        BedHint(operation=="build"?Ui.Materials:gold?Ui.GoldHandIn:operation=="sow"?Ui.ChooseWater:Ui.ChooseStock);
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
        if(garden.CompleteItemsStorage.GetItemsCount(bed.recipe)<1){BedHint(Ui.NotRipe);return;}
        ++operationSerial;
        seedPick=seed;pendingTakes[target]=bed;waiting="pick";finishTimeout=Time.unscaledTime+14;nextBedUpdate=Time.unscaledTime+1;
        native=home.GetProducedItems(garden,bed.recipe,false);
    }
}