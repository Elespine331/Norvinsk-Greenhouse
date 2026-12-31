using EFT.Hideout;
using EFT.InputSystem;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.UI;
using Obj=UnityEngine.Object;
using UText=UnityEngine.UI.Text;
using UButton=UnityEngine.UI.Button;
namespace GreenhouseLab;

// Child of the game's hideout overview, sharing its scaling, raycaster and
// window stack. No extra area ID, inventory, timer or second producer.
internal sealed partial class Room {
    private sealed record BoardOrder(View Seen,int Crop,int Level,bool Seed,bool Gold);
    private BoardOrder panelOrder,askSeed;
    private float seedUntil;
    private HideoutScreenOverlay screen;
    private RectTransform uiRoot;
    private bool lastBusy;
    private int drawnTier;
    private float nextUiUpdate,nextFindUi,tipUntil;
    private int focused, uiFailures;
    private bool boardUp,screenVisible;
    private bool BoardOpen=>boardUp && screenVisible && uiRoot!=null;
    private int[] supplies;
    private string notice;
    private readonly Dictionary<int,Texture2D> deskTextures=new();
    private static Room activeRoom;
    private static Harmony escPatch;
    private void BoardNotice(string msg){
        notice=msg;tipUntil=Time.unscaledTime+6f;nextUiUpdate=0;
    }
    private void BoardSnapshot(Snapshot snap){
        if(snap.stock?.Length==12)supplies=snap.stock;
        else if(BoardOpen)supplies=null;
        bool ready=Array.Exists(snap.beds,b=>b.ready)||snap.bench?.Any(x=>x.ready)==true;
        if(ready!=hasRipe){hasRipe=ready;railCheckAt=refreshPinAt=0;}
        nextUiUpdate=0;
    }
    private void ToggleBoard(bool open){
        if(open==boardUp || selecting)return;
        boardUp=open;buildPage=false;goldPreview=null;revealRecipe=null;
        benchPage=false;benchOrder=null;
        confirm=null;askSeed=null;panelOrder=null;tipUntil=0;nextUiUpdate=0;
        if(open){
            activeRoom=this;
            focused=Array.FindIndex(state?.beds??Array.Empty<View>(),v=>v.slot<4&&Unlocked(v.slot)&&v.batch==0&&v.next==1);
            if(focused<0)focused=0;
            highlighted=requestedBed>=0?requestedBed:focused;
            if(requestedBed is >=0 and <4)focused=requestedBed;
            if(requestedBed>=0)Info("Overview focused "+BedNames[highlighted]);
            ShowBedView();
            if(nativeRail!=null && nativeRail.isActiveAndEnabled && screen._areasPanel!=null){
                try{screen._areasPanel.JumpToAreaPanel(nativeRail);}
                catch(Exception e){Info("Overview rail scroll: "+e.GetBaseException().Message);}
            }
            nextBedUpdate=0;
            if(request!=null && pending=="info" && queuedCheck==null && waiting==null)queuedCheck=(target,"info");
            RefreshNative();
        }else{
            CloseNative();
            HideBedView();
            if(activeRoom==this)activeRoom=null;
            if(!backToBed)bedside=null;
            if(railActive && nativeRail!=null && nativeRail.AreaIconCreated!=null){
                nativeRail.AreaIconCreated.SetSelectedStatus(false);railActive=false;
            }
        }
        Info("Overview greenhouse "+(open?"opened":"closed"));
    }
    private static bool EscapeBoard(HideoutScreenOverlay __instance,ECommand __0,ref InputNode.ETranslateResult __result){
        var r=activeRoom;
        if(r==null||!r.BoardOpen||r.selecting||__0!=ECommand.Escape||__instance!=r.screen)return true;
        if(!r.DismissPlots())r.CloseGreenhouse();
        __result=InputNode.ETranslateResult.BlockAll;
        return false;
    }
    // AreasPanel consumes the command before the overlay while the cursor
    // is still over the rail. Reuse the same guard, including the handover modal.
    private static bool EscapeRail(AreasPanel __instance,ECommand __0,ref InputNode.ETranslateResult __result){
        if(__0!=ECommand.Escape)return true;
        var r=activeRoom;
        if(r==null||r.screen==null||r.screen._areasPanel!=__instance||!__instance._captureCommands)return true;
        return EscapeBoard(r.screen,__0,ref __result);
    }
    private void InstallEscape(){
        if(escPatch!=null)return;
        try{
            var m=AccessTools.DeclaredMethod(typeof(HideoutScreenOverlay),"TranslateCommand");
            if(m==null)return;
            var rail=AccessTools.DeclaredMethod(typeof(AreasPanel),"TranslateCommand");
            escPatch=new Harmony(Plugin.Id+".overview");
            escPatch.Patch(m,prefix:new HarmonyMethod(typeof(Room),nameof(EscapeBoard)));
            if(rail!=null)escPatch.Patch(rail,prefix:new HarmonyMethod(typeof(Room),nameof(EscapeRail)));
        }catch(Exception e){Info("Overview use close button: "+e.GetBaseException().Message);}
    }
    private bool Unlocked(int i)=>SiteSlotOpen(i);
    private bool BoardBusy=>benchOrder!=null || native!=null || panelOrder!=null || selecting || waiting!=null || (queuedCheck.HasValue&&queuedCheck.Value.command!="info") || (request!=null&&pending!="info");
    private void BoardAction(int i,bool seeds,bool gold=false){
        if(!BoardOpen||state==null||BoardBusy)return;
        if(!Unlocked(i))return;
        var seen=state.beds[i];int c=selection[i];
        highlighted=i;nextUiUpdate=0;
        if(!seeds && seen.batch==0 && i<4 && seen.next==1)focused=i;
        if(seeds && !seen.ready)return;
        var order=new BoardOrder(seen,c,tier,seeds,gold);
        if(seeds && (order!=askSeed || Time.unscaledTime>seedUntil)){
            askSeed=order;seedUntil=Time.unscaledTime+10f;
            BoardNotice(Ui.ConfirmSeeds(BedNames[i],Receipt(seen,true),seen.savedUnits==0?Ui.NoFresh:""));
            tipUntil=seedUntil;return;
        }
        askSeed=null;confirm=null;
        if(seen.batch==0 && !state.power){BoardNotice(Ui.TurnOn);return;}
        if(seen.batch==0&&i>=4&&!state.hydro){BoardNotice(Ui.HydroNeeded);return;}
        panelOrder=order;
        UseBed(i,"board");
    }
    // Reconcile against a fresh server snapshot. Never turn a delayed Tend click
    // into a harvest, or an old harvest click into a new planting.
    private void ApplyBoardOrder(){
        var job=panelOrder;panelOrder=null;
        if(!BoardOpen||job==null||job.Level!=tier||target!=job.Seen.slot||!Unlocked(target))return;
        var a=job.Seen;var b=bed;
        if(state.result!="ok"||a.started!=b.started||a.recipe!=b.recipe||a.batch!=b.batch||
           a.crop!=b.crop||a.next!=b.next||a.ready!=b.ready||a.tended!=b.tended||selection[target]!=job.Crop){
            BoardNotice(Ui.PlotChanged);return;
        }
        Info($"Overview click {BedNames[target]} crop={job.Crop} seed={job.Seed} batch={b.batch}");
        ActOnBed(job.Seed?"checkSeed":"check",true,job.Gold);
    }
    private int kitchenFrame;
    private void ToKitchen(){
        if(!BoardOpen||BoardBusy)return;
        if(KitchenPanel()==null){BoardNotice(Ui.NoKitchen);return;}
        // The old stage and its input handlers live until the end of the
        // current frame. Let them retire before selecting another facility.
        ToggleBoard(false);
        kitchenFrame=Time.frameCount+1;
    }
    private AreaPanel KitchenPanel(){
        var panels=screen?._areasPanel?._areaPanelsContainer;
        if(panels!=null)foreach(var panel in panels.GetComponentsInChildren<AreaPanel>(true))
            if(panel!=null && panel.Data?.Template?.Type==EFT.EAreaType.Kitchen && panel._onSelected!=null)
                return panel;
        return null;
    }
    private void EnterKitchen(){
        if(kitchenFrame==0||Time.frameCount<kitchenFrame)return;
        kitchenFrame=0;
        if(boardUp||!ActiveScreen())return;
        // Use the same selection callback as the native bottom rail. It
        // coordinates both the camera and the asynchronous facility window.
        if(KitchenPanel() is {} panel){
            panel._onSelected.Invoke(panel);
            return;
        }
        SiteNotice(Ui.NoKitchen);
    }
    private void DisposeBoard(){
        kitchenFrame=0;
        benchOrder=null;benchPage=false;
        CloseNative();
        HideBedView();DisposeGreenhousePin();DropRail();
        if(plantSprite!=null){Obj.Destroy(plantSprite);plantSprite=null;}
        if(activeRoom==this)activeRoom=null;
        if(uiRoot!=null){uiRoot.gameObject.SetActive(false);Obj.Destroy(uiRoot.gameObject);}
        uiRoot=null;screen=null;
        screenVisible=false;boardUp=false;panelOrder=null;askSeed=null;
        foreach(var t in deskTextures.Values)if(t!=null)Obj.Destroy(t);
        deskTextures.Clear();
    }
    private void UiFailure(Exception e){
        ++uiFailures;
        if(bedside!=null)backToBed=true;
        Plugin.Journal.LogWarning("Overview unavailable, preserving first person: "+e);
        DisposeBoard();nextFindUi=Time.unscaledTime+(uiFailures>=3?25:4);
    }
    private void BoardPoll(){
        if(uiFailures>=3 && Time.unscaledTime<nextFindUi)return;
        try{
            if(screen==null||uiRoot==null||!screen.isActiveAndEnabled||screen._hideoutRear==null){
                if(Time.unscaledTime<nextFindUi)return;
                var found=CorridorDriver.CurrentOverlay();
                if(found==null && utility!=null)found=utility._hideoutScreenOverlay;
                if(found==null||!found.isActiveAndEnabled||found._hideoutRear==null)return;
                if(found==screen&&uiRoot!=null)return;
                DisposeBoard();restoreMap=null;screen=found;
                BuildDesk();PrepareBedView();InstallEscape();
            }
        }catch(Exception e){UiFailure(e);}
    }
    private bool ActiveScreen(){
        if(!screen.isActiveAndEnabled)return false;
        var rear=screen._hideoutRear;
        if(rear==null||rear._firstPerson||screen._areaScreenSuspended)return false;
        if(screen._customizationPanel!=null && screen._customizationPanel.isActiveAndEnabled)return false;
        if(screen._areaSubstrate!=null&&screen._areaSubstrate.isActiveAndEnabled)return false;
        return screen._areasPanel!=null && screen._areasPanel.gameObject.activeInHierarchy;
    }
    private void BoardFrame(){
        try{
            RetirePanels();
            if(switchUntil>0 || backToBed)CompleteTransition();
            if(uiRoot==null || screen==null)return;
            EnterKitchen();
            // The gym filters its own recipe view, even if this overlay is gone.
            bool available=ActiveScreen();
            TrimGymNotifications();
            if(!available && boardUp&&!selecting)ToggleBoard(false);
            bool changed=screenVisible!=available;
            screenVisible=available;
            if(changed)uiRoot.gameObject.SetActive(available);
            if(available&&!boardUp&&restoreMap!=null)RestoreMapIcons();
            TickGreenhousePin(available&&!boardUp);
            if(!available)return;
            if(boardUp && screen._hideoutCameraController!=null)screen._hideoutCameraController.SuppressEdgePan();
            TickRail();
            float now=Time.unscaledTime;
            if(changed || Screen.width!=layoutWidth || Screen.height!=layoutHeight){
                ScaleBoard();layoutWidth=Screen.width;layoutHeight=Screen.height;
            }
            if(available && uiFailures>0 && now>=nextFindUi+2f)uiFailures=0;
            if(!boardUp || selecting)return;
            bool busy=BoardBusy;
            if(changed||drawnTier!=tier||busy!=lastBusy||now>=nextUiUpdate){
                RefreshNative();
                drawnTier=tier;lastBusy=busy;
            }
        }catch(Exception e){UiFailure(e);}
    }
    private int layoutWidth,layoutHeight;
    private void ScaleBoard(){
        var frame=uiRoot.parent.Cast<RectTransform>().rect;
        float s=Math.Min(frame.width/1920f,frame.height/1080f);
        if(s>0&&Math.Abs(uiRoot.localScale.x-s)>.001f)uiRoot.localScale=new Vector3(s,s,1);
    }
}
