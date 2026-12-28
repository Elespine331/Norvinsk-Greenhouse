using EFT;
using EFT.Interactive;
using EFT.UI;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

internal sealed partial class Room {
    // The native action panel consumes the owner's bindable state and handles
    // the user's interaction binding, including rebinding and key transitions.
    private sealed record BedPoint(BoxCollider Zone,InteractableObject Source,AvailableInteractionState Menu);
    private readonly BedPoint[] bedPoints=new BedPoint[6];
    private HideoutPlayerOwner bedOwner;
    private AvailableInteractionState previousBedMenu;
    private int bedMask,bedFocus=-1,bedPressed=-1,bedEpoch;
    private float bedRetryAt;

    internal void RefreshLanguage(){
        tipUntil=0;
        nextUiUpdate=railCheckAt=refreshPinAt=0;
        HideBedAction();
        for(int i=0;i<bedPoints.Length;i++){
            if(bedPoints[i] is not { } point)continue;
            var action=point.Menu.Actions[0];
            action.Name=Ui.Open;
            action.TargetName=i<4?Ui.SoilPlot(BedNames[i]):Ui.HydroTray(BedNames[i]);
        }
    }

    private void BindBedActions(){
        ReleaseBedActions();
        int interact=LayerMask.NameToLayer("Interactive");
        if(interact<0){Plugin.Journal.LogWarning("Bed interaction unavailable. Use the Hideout overview.");return;}
        var weak=new WeakReference<Room>(this);
        int count=0,epoch=bedEpoch;
        GameObject building=null;
        try{
            for(int i=0;i<bedPoints.Length;i++){
                var parent=crops[i]?.Site;
                if(parent==null)continue;
                int slot=i;
                // Keep the faces just outside the existing tray and rack solids.
                // The two half-trays meet at the physical partition. The H zones
                // inherit the rack group's active state when the hydro bay is installed.
                bool soil=slot<4;
                float x=soil?(slot<2?5.82f:8.78f)+(slot%2==0?-.36f:.36f):slot==4?5.877f:8.729f;
                var go=building=new GameObject("GH interaction "+BedNames[slot]){layer=interact};
                go.SetActive(false);
                go.transform.SetParent(parent,false);
                go.transform.localPosition=soil?new(x,1.24f,15.59f):new(x,1.18f,18.13f);
                var zone=go.AddComponent<BoxCollider>();
                zone.isTrigger=true;
                zone.size=soil?new(.72f,1.04f,.84f):new(.85f,1.74f,2.63f);
                var source=go.AddComponent<InteractableObject>();
                var menu=new AvailableInteractionState();
                var action=new InteractionAction{
                    Name=Ui.Open,
                    TargetName=soil?Ui.SoilPlot(BedNames[slot]):Ui.HydroTray(BedNames[slot]),
                    Action=(System.Action)(()=>{
                        // The engine may still be dispatching input. Recheck the
                        // target in Frame before changing view or opening a panel.
                        if(weak.TryGetTarget(out var r)&&r.bedEpoch==epoch&&r.bedFocus==slot&&r.SiteSlotOpen(slot))r.bedPressed=slot;
                    })
                };
                menu.Actions.Add(action);
                menu.InitSelected();
                bedPoints[slot]=new(zone,source,menu);
                building=null;
                go.SetActive(SiteSlotOpen(slot));
                ++count;
            }
            bedMask=(1<<interact)|(1<<layer);
            Info($"Bed actions: {count} native targets on Interactive layer {interact}");
        }catch(Exception e){
            if(building!=null)Obj.Destroy(building);
            ReleaseBedActions();
            Plugin.Journal.LogWarning("Bed interaction unavailable. Use the Hideout overview. "+e.GetBaseException().Message);
        }
    }

    private int AimBed(HideoutPlayerOwner owner){
        if(owner==null||!owner.isActiveAndEnabled||!owner.FirstPersonMode||owner.IsGuest||
           owner.InShootingRange||owner._exitScreenVisible||!BedPanelReady)return -1;
        var player=owner.HideoutPlayer;
        if(player==null||!player.gameObject.activeInHierarchy||player.IsInventoryOpened)return -1;
        var pos=player.Position;
        if(pos.z<13.35f||pos.z>20.8f||pos.x<3.1f||pos.x>11.6f||Math.Abs(pos.y)>1.3f)return -1;
        var ray=player.InteractionRay;
        if(ray.direction.sqrMagnitude<.5f){
            var camera=player.CameraPosition;
            if(camera==null)return -1;
            ray=new Ray(camera.position,camera.forward);
        }
        if(!Physics.Raycast(ray,out RaycastHit hit,2.05f,bedMask,QueryTriggerInteraction.Collide))return -1;
        var collider=hit.collider;
        var other=player.InteractableObject;
        for(int i=0;i<bedPoints.Length;i++){
            var point=bedPoints[i];
            if(point==null||point.Zone!=collider)continue;
            if(!SiteSlotOpen(i) || (i<4 ? pos.z>16.22f : pos.z<16.35f))return -1;
            // Native probes are cached for a few frames. Never displace an
            // unrelated device while that cache is catching up to the camera.
            if(other!=null && other!=point.Source)return -1;
            return i;
        }
        return -1;
    }

    private void HideBedAction(){
        int old=bedFocus;
        var owner=bedOwner;
        var prior=previousBedMenu;
        bedFocus=bedPressed=-1;
        bedOwner=null;
        previousBedMenu=null;
        if(old<0||owner==null)return;
        var panel=owner.AvailableInteractionState;
        if(panel!=null&&panel.Value==bedPoints[old]?.Menu)panel.Value=prior;
    }

    private void BedActionFrame(){
        if(tier==0||bedMask==0||Time.unscaledTime<bedRetryAt)return;
        try{
            if(walker==null)walker=Obj.FindObjectOfType<HideoutPlayerOwner>();
            if(walker==null){HideBedAction();bedRetryAt=Time.unscaledTime+.6f;return;}
            if(bedOwner!=walker&&bedFocus>=0)HideBedAction();
            int slot=AimBed(walker);
            if(slot<0){HideBedAction();return;}
            var panel=walker.AvailableInteractionState;
            if(panel==null){HideBedAction();return;}
            // The native command can clear the menu immediately after invoking
            // its selected action. Preserve that press only for the same slot.
            bool pressed=bedPressed==slot;
            var current=panel.Value;
            bool ours=bedFocus>=0 && current==bedPoints[bedFocus].Menu;
            if(!ours){
                HideBedAction();
                if(current!=null && (current.SelectedAction!=null||current.Actions?.Count>0||
                   !string.IsNullOrEmpty(current.Error)))return;
                previousBedMenu=current;
            }
            if(pressed){
                HideBedAction();
                Info("Bed action: open "+BedNames[slot]);
                OpenBedPanel(slot);
                return;
            }
            if(bedFocus==slot)return;
            bedOwner=walker;
            bedFocus=slot;bedPressed=-1;
            panel.Value=bedPoints[slot].Menu;
        }catch(Exception e){
            bedRetryAt=Time.unscaledTime+2;
            Info("Bed action paused: "+e.GetBaseException().Message);
            try{HideBedAction();}catch(Exception cleanup){Info("Bed action cleanup: "+cleanup.Message);}
        }
    }

    private void ReleaseBedActions(){
        ++bedEpoch;
        bedMask=0;bedRetryAt=0;
        try{HideBedAction();}catch(Exception e){Info("Bed action release: "+e.Message);}
        foreach(var point in bedPoints)if(point!=null && point.Zone!=null){
            point.Zone.gameObject.SetActive(false);
            Obj.Destroy(point.Zone.gameObject);
        }
        Array.Clear(bedPoints);
    }
}