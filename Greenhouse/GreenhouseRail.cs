using EFT.Hideout;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Use the game's actual scroll container and panel template. Do not add a
    // fake area to the save, the production list or the keyboard navigation list.
    private AreaPanel nativeRail,gymRail;
    private Il2CppSystem.Action<AreaPanel> railSelected;
    private Sprite plantSprite;
    private float railCheckAt,railInitUntil;
    private bool railActive,hasRipe;
    private int railTier;
    // The original producer also lights the gym's title and map icon. Only
    // suppress its production decoration while this is an exclusively farm
    // queue. Do not mutate AreaData, skill, upgrade or interaction flags.
    private float checkGymAt;
    private AreaWorldPanel gymWorld;
    private void TrimGymNotifications(){
        if(Time.unscaledTime<checkGymAt||!screen.isActiveAndEnabled)return;
        checkGymAt=Time.unscaledTime+.25f;
        if(garden==null||state==null||garden.Schemes.Count!=RecipeCount||
           !state.beds.Any(b=>b.batch>0)&&state.bench?.Any(b=>b.started>0)!=true)return;
        var sub=screen._areaSubstrate;
        if(gymWorld==null&&screen._hideoutRear?._areaWorldPanels is {} panels)
            foreach(var item in panels)if(item?.Data?.Template?.Type==EFT.EAreaType.Gym){gymWorld=item;break;}
        void Fix(AreaPanel panel){
            if(panel==null||panel.Data?.Template?.Type!=EFT.EAreaType.Gym||panel.AreaIconCreated==null)return;
            var icon=panel.AreaIconCreated;
            if(icon._producingIcon!=null&&icon._producingIcon.activeSelf)icon._producingIcon.SetActive(false);
            if(icon._producingReadyState!=null&&icon._producingReadyState.activeSelf)icon._producingReadyState.SetActive(false);
            if(icon._producingImage!=null&&icon._producingImage!=icon.BackgroundImage&&icon._producingImage.fillAmount>0)
                icon._producingImage.fillAmount=0;
            if(icon.BackgroundImage!=null&&icon.BackgroundImage.sprite==icon._readyToPerformSprite&&icon._defaultSprite!=null)
                icon.BackgroundImage.sprite=icon._defaultSprite;
            if(panel._statusObject!=null&&panel._statusObject.activeSelf)panel._statusObject.SetActive(false);
        }
        Fix(gymRail);Fix(gymWorld);
        if(sub!=null&&sub.isActiveAndEnabled&&sub._dataToShow?.Template?.Type==EFT.EAreaType.Gym){
            Fix(sub._areaPanel);
            var details=sub._areaDetailsPanel;
            if(details==null||details._data?.Template?.Type!=EFT.EAreaType.Gym)return;
            // "Items ready" can be a separate AreaDetails chip, even if all
            // recipe rows were filtered. Leave fuel / power / other areas alone.
            static void HideReceipt(AreaDetailsData data,DetailsPanel row){
                if(data!=null && data.Type is EDetailsType.ItemsReady or EDetailsType.Producing &&
                   row!=null && row.gameObject.activeSelf)row.gameObject.SetActive(false);
            }
            HideReceipt(details._importantDetails,details._importantDetailsPanel);
            if(details._views!=null)
                foreach(var entry in details._views)HideReceipt(entry.Key,entry.Value);
        }
    }
    private Sprite PlantSprite(){
        if(plantSprite==null){
            var tex=Art(-3);
            int n=tex.width;
            plantSprite=Sprite.Create(tex,new Rect(.16f*n,.16f*n,.68f*n,.68f*n),new Vector2(.5f,.5f),100f);
        }
        return plantSprite;
    }
    private void DropRail(){
        var old=nativeRail;
        nativeRail=null;gymRail=null;gymWorld=null;railSelected=null;railCheckAt=0;railActive=false;
        if(old==null)return;
        try{old.Close();}catch(Exception e){Info("Overview rail close: "+e.GetBaseException().Message);}
        if(old!=null){old.gameObject.SetActive(false);Obj.Destroy(old.gameObject);}
    }
    private void SelectPlantRail(AreaPanel panel){
        if(nativeRail==null || nativeRail!=panel || !panel.isActiveAndEnabled || screen==null || selecting)return;
        try{
            Info("Overview greenhouse rail clicked");
            OpenGreenhouse();
        }catch(Exception e){Info("Overview rail click: "+e.GetBaseException().Message);}
    }
    private bool TickRail(){
        var bar=screen._areasPanel;
        if(bar==null || !bar.isActiveAndEnabled)return false;
        float now=Time.unscaledTime;
        if(now<railCheckAt && (nativeRail==null||railTier==tier&&railActive==boardUp))return nativeRail!=null;
        railCheckAt=now+.5f;
        try{
            var c=bar._areaPanelsContainer;
            if(c==null || bar._areaPanelTemplate==null)return false;
            var data=PlantDisplayData();
            if(nativeRail!=null && (nativeRail.transform.parent!=c || data==null || nativeRail.Data?.Pointer!=data.Pointer))
                DropRail();
            if(data==null)return false;
            if(nativeRail==null){
                nativeRail=Obj.Instantiate(bar._areaPanelTemplate,c,false);
                nativeRail.name="Greenhouse area shortcut";
                railSelected=(System.Action<AreaPanel>)SelectPlantRail;
                nativeRail.Show(data,railSelected);
                railInitUntil=now+.7f;gymRail=null;
            }
            if(!nativeRail.gameObject.activeSelf)nativeRail.gameObject.SetActive(true);
            if(gymRail==null || gymRail.transform.parent!=c){
                foreach(var entry in c.GetComponentsInChildren<AreaPanel>(true))
                    if(entry!=null && (int?)entry.Data?.Template?.Type==23){gymRail=entry;break;}
            }
            if(gymRail!=null){
                int a=gymRail.transform.GetSiblingIndex(),b=nativeRail.transform.GetSiblingIndex();
                if(b!=a+1)nativeRail.transform.SetSiblingIndex(b<a?a:a+1);
            }
            DressPlantPanel(nativeRail);
            var icon=nativeRail.AreaIconCreated;
            if(icon!=null && (railActive!=boardUp || now<railInitUntil))icon.SetSelectedStatus(boardUp);
            if(now<railInitUntil)railCheckAt=now+.08f;
            else if(icon==null || icon._areaIconImage==null)throw new InvalidOperationException("Missing rail icon");
            railTier=tier;railActive=boardUp;
            return true;
        }catch(Exception e){
            DropRail();railCheckAt=now+5;
            Info("Overview rail fallback: "+e.GetBaseException().Message);
            return false;
        }
    }

    private int requestedBed=-1,highlighted=-1;
    private float switchUntil;
    private HideoutScreenRear bedside;
    private bool backToBed;
    private void OpenGreenhouse(){
        if(screen==null || !screen.isActiveAndEnabled || selecting || screen._hideoutRear==null ||
           screen._hideoutRear._firstPerson || screen._areaScreenSuspended || screen._customizationPanel?.isActiveAndEnabled==true)return;
        if(ActiveScreen()){ToggleBoard(true);return;}
        if(screen._areaSubstrate?.isActiveAndEnabled==true){
            screen.ReturnToPreviousState();
            switchUntil=Time.unscaledTime+2f;
        }
    }
    private bool BedPanelReady=>uiFailures<3 && uiRoot!=null && screen!=null && !selecting &&
        !boardUp && !backToBed && switchUntil<=0 && screen._hideoutRear!=null &&
        screen._hideoutRear._firstPerson && screen._hideoutRear._hideoutScreenOverlay==screen;
    private void OpenBedPanel(int slot){
        if(slot<0||slot>=6||!Unlocked(slot)||!BedPanelReady)return;
        var rear=screen._hideoutRear;
        // Keep the actual role and player position under HideoutScreenRear's
        // control. No second cursor, no raw F key, no change to the current RPC.
        rear.EnterHideoutMode(false,false,null);
        bedside=rear;requestedBed=slot;switchUntil=Time.unscaledTime+3f;nextFindUi=0;
    }
    private void ReturnFromBed(){
        var rear=bedside;
        backToBed=false;requestedBed=-1;switchUntil=0;bedside=null;
        if(rear==null||rear._firstPerson||!rear.isActiveAndEnabled)return;
        var ui=rear._hideoutScreenOverlay;
        if(ui==null||ui._hideoutRear!=rear||!ui.isActiveAndEnabled||ui._areaScreenSuspended||
           ui._areaSubstrate?.isActiveAndEnabled==true||ui._customizationPanel?.isActiveAndEnabled==true)return;
        // The overlay also closes the bottom rail, top bar and input owner.
        // Calling rear.EnterHideoutMode(true, ...) only moves the player.
        ui.EnterHideoutMode();
        Info("Overview returned to first person");
    }
    private void CompleteTransition(){
        if(backToBed){ReturnFromBed();return;}
        if(switchUntil<=0)return;
        if(Time.unscaledTime>=switchUntil || (requestedBed>=0 && (bedside==null||screen!=null&&bedside!=screen._hideoutRear))){
            Info("Overview switch cancelled");
            ReturnFromBed();return;
        }
        if(screen==null||uiRoot==null||!ActiveScreen())return;
        switchUntil=0;screenVisible=true;
        if(!uiRoot.gameObject.activeSelf)uiRoot.gameObject.SetActive(true);
        ToggleBoard(true);
        requestedBed=-1;
    }
    private void CloseGreenhouse(){
        if(!BoardOpen||selecting)return;
        backToBed=bedside!=null;
        ToggleBoard(false);
    }
}