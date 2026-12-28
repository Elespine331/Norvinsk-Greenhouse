using EFT;
using EFT.CameraControl;
using EFT.Hideout;
using HarmonyLib;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

internal sealed partial class Room {
    private static readonly Vector3 PlantIconPoint=new(7.3f,1f,15.6f);
    private AreaWorldPanel greenhousePin,plantDisplaySource;
    private Transform greenhousePinLayer;
    private HideoutScreenRear plantDisplayRear;
    private Il2CppSystem.Action<AreaPanel> greenhouseSelected;
    private float retryPinAt,findPlantSourceAt,refreshPinAt,settlePinUntil;
    private bool plantHover,pinVisible;
    private int pinTier;
    private Vector3 pinPosition;
    private static Room plantPanelOwner;
    private static bool? plantHoverInstalled;

    // Both custom panels use an initialized, non-producing area for Show only.
    // Never edit that area's data, feed it into AreaSelected, or append a panel
    // to the game's view list (which also owns keyboard navigation and focus).
    private AreaData PlantDisplayData(){
        if(screen==null)return null;
        var rear=screen._hideoutRear;
        if(rear==null)return null;
        if(rear!=plantDisplayRear){
            plantDisplayRear=rear;plantDisplaySource=null;findPlantSourceAt=0;
        }
        if(plantDisplaySource!=null){
            var data=plantDisplaySource.Data;
            if(data?.Template?.Type is EAreaType.RestSpace or EAreaType.Vents or EAreaType.Security)return data;
            plantDisplaySource=null;
        }
        if(Time.unscaledTime<findPlantSourceAt)return null;
        findPlantSourceAt=Time.unscaledTime+.5f;
        var panels=rear._areaWorldPanels;
        if(panels==null || !InstallPlantHover())return null;
        foreach(var entry in panels){
            if(entry==null || entry.Data==null || entry.Data.Template==null)continue;
            var type=entry.Data.Template.Type;
            if(type==EAreaType.RestSpace){plantDisplaySource=entry;break;}
            if(type is EAreaType.Vents or EAreaType.Security)plantDisplaySource=entry;
        }
        if(plantDisplaySource==null)return null;
        plantPanelOwner=this;
        return plantDisplaySource.Data;
    }

    // AreaPanel forwards pointer events to the area's shared Hover signal.
    // Keep the native border and labels, but confine feedback to our own views.
    private static bool InstallPlantHover(){
        if(plantHoverInstalled.HasValue)return plantHoverInstalled.Value;
        plantHoverInstalled=false;
        try{
            var patch=new Harmony(Plugin.Id+".pin");
            foreach(var type in new[]{typeof(AreaPanel),typeof(AreaWorldPanel)}){
                patch.Patch(AccessTools.DeclaredMethod(type,"PointerEnterHandler",Type.EmptyTypes),
                    prefix:new HarmonyMethod(typeof(Room),nameof(PlantPointerIn)));
                patch.Patch(AccessTools.DeclaredMethod(type,"PointerExitHandler",Type.EmptyTypes),
                    prefix:new HarmonyMethod(typeof(Room),nameof(PlantPointerOut)));
            }
            plantHoverInstalled=true;
        }catch(Exception e){Info("Overview native hover unavailable: "+e.GetBaseException().Message);}
        return plantHoverInstalled.Value;
    }
    private static bool PlantPointerIn(AreaPanel __instance)=>PlantPointer(__instance,true);
    private static bool PlantPointerOut(AreaPanel __instance)=>PlantPointer(__instance,false);
    private static bool PlantPointer(AreaPanel panel,bool on){
        var room=plantPanelOwner;
        if(room==null || panel==null || (panel!=room.greenhousePin && panel!=room.nativeRail))return true;
        try{
            if(on)room.DressPlantPanel(panel);
            room.SetPlantHover(on);
        }
        catch(Exception e){Info("Overview greenhouse hover: "+e.GetBaseException().Message);}
        return false;
    }
    private void SetPlantHover(bool on){
        if(plantHover==on)return;
        plantHover=on;
        if(greenhousePin!=null && pinVisible){
            greenhousePin.SetLabelsVisibility(on);
            var icon=greenhousePin.AreaIconCreated;
            if(icon!=null)icon.SetHover(on);
        }
        if(nativeRail!=null){
            var icon=nativeRail.AreaIconCreated;
            if(icon!=null)icon.SetHover(on);
        }
    }

    private void DressPlantPanel(AreaPanel panel){
        if(panel==null)return;
        var title=panel.AreaName;
        if(title!=null && title.text!=Ui.Name){title.text=Ui.Name;Ui.Fit(title);}
        var icon=panel.AreaIconCreated;
        if(icon==null)return;
        var image=icon._areaIconImage;
        var sprite=PlantSprite();
        if(image!=null && sprite!=null && image.sprite!=sprite){
            image.sprite=sprite;image.preserveAspect=true;
        }
        var bg=icon.BackgroundImage;
        var face=hasRipe?icon._readyToPerformSprite:icon._defaultSprite;
        if(bg!=null && face!=null && bg.sprite!=face)bg.sprite=face;
        var level=icon._currentAreaLevel;
        if(level!=null){
            var value=tier.ToString("D2");
            if(level.text!=value)level.text=value;
            if(!level.gameObject.activeSelf)level.gameObject.SetActive(true);
        }
        static void Suppress(GameObject go){if(go!=null && go.activeSelf)go.SetActive(false);}
        Suppress(panel._statusObject);
        Suppress(icon._readyToUpgradeIcon);
        Suppress(icon._upgradingIcon);
        Suppress(icon._constructingIcon);
        Suppress(icon._lockedIcon);
        if(icon._nextAreaLevel!=null)Suppress(icon._nextAreaLevel.gameObject);
        if(panel._progressTextField!=null)Suppress(panel._progressTextField.gameObject);
    }

    private void SelectPlantPin(AreaPanel clicked){
        if(!pinVisible || greenhousePin==null || clicked!=greenhousePin || screen==null)return;
        try{
            var rear=screen._hideoutRear;
            if(rear==null || rear!=plantDisplayRear || rear._firstPerson || !greenhousePin.isActiveAndEnabled)return;
            Info("Overview greenhouse map clicked");
            OpenGreenhouse();
        }catch(Exception e){Info("Overview greenhouse click: "+e.GetBaseException().Message);}
    }

    // Match the client's viewport-to-screen mapping, including render scaling.
    // The standard camera can place the entire north wing above the top edge.
    // Inset continuously instead of hopping between gaps in neighboring icons.
    private static bool ProjectPlantPin(out Vector3 pos){
        pos=default;
        var camera=CameraManager.Instance?.Camera;
        if(camera==null)return false;
        var v=camera.WorldToViewportPoint(PlantIconPoint);
        if(v.z<=0 || !float.IsFinite(v.z) || !float.IsFinite(v.x) || !float.IsFinite(v.y))return false;
        float w=Screen.width,h=Screen.height;
        if(w<=0 || h<=0)return false;
        float scale=Math.Min(w/1920f,h/1080f);
        pos=new Vector3(Math.Clamp(v.x*w,150*scale,w-100*scale),
            Math.Clamp(v.y*h,188*scale,h-102*scale),
            Vector3.Distance(camera.transform.position,PlantIconPoint));
        return true;
    }

    private bool HidePlantPin(){
        if(pinVisible){
            SetPlantHover(false);
            pinVisible=false;
            if(greenhousePin!=null)greenhousePin.gameObject.SetActive(false);
        }
        return false;
    }
    private bool TickGreenhousePin(bool visible){
        try{
            if(!visible || screen==null)return HidePlantPin();
            var rear=screen._hideoutRear;
            if(rear==null || rear._firstPerson || !rear.isActiveAndEnabled)return HidePlantPin();
            var layer=rear._areaIconsContainer;
            if(layer==null || !layer.gameObject.activeInHierarchy)return HidePlantPin();
            float now=Time.unscaledTime;
            if(now<retryPinAt || !ProjectPlantPin(out var pos))return HidePlantPin();
            if(greenhousePin!=null && (layer!=greenhousePinLayer || rear!=plantDisplayRear))ReleasePlantPin();
            if(greenhousePin!=null && (!pinVisible || now>=refreshPinAt)){
                var source=PlantDisplayData();
                if(source==null || source.Pointer!=greenhousePin.Data?.Pointer)ReleasePlantPin();
                else if(!greenhousePin.gameObject.activeSelf)pinVisible=false;
            }
            if(greenhousePin==null){
                pinVisible=false;
                var data=PlantDisplayData();
                if(data==null || rear._areaPanelTemplate==null || PlantSprite()==null){
                    retryPinAt=now+.5f;return false;
                }
                greenhousePinLayer=layer;
                greenhousePin=Obj.Instantiate(rear._areaPanelTemplate,layer,false);
                greenhousePin.name="Greenhouse world panel";
                greenhouseSelected=(System.Action<AreaPanel>)SelectPlantPin;
                greenhousePin.Show(data,greenhouseSelected);
                settlePinUntil=now+.6f;
                Info($"Overview native greenhouse pin at {PlantIconPoint} projected={pos}");
            }
            if(!pinVisible){
                greenhousePin.gameObject.SetActive(true);
                greenhousePin.SetPointOfView(false);
                greenhousePin.SetLabelsVisibility(plantHover);
            }
            if(!pinVisible || pinTier!=tier || now>=refreshPinAt){
                // Show can defer SetInfo until after the first layout pass.
                var icon=greenhousePin.AreaIconCreated;
                if(now>=settlePinUntil && (icon==null || icon._areaIconImage==null))
                    throw new InvalidOperationException("Missing area icon");
                DressPlantPanel(greenhousePin);
                pinTier=tier;refreshPinAt=now+(now<settlePinUntil ? .06f : .4f);
            }
            if(!pinVisible || (pos-pinPosition).sqrMagnitude>.0025f){
                greenhousePin.SetPosition(pos);
                pinPosition=pos;pinVisible=true;
            }
            return true;
        }catch(Exception e){
            Info("Overview native greenhouse pin fallback: "+e.GetBaseException().Message);
            ReleasePlantPin();retryPinAt=Time.unscaledTime+5f;
            return false;
        }
    }

    private void ReleasePlantPin(){
        var old=greenhousePin;
        greenhousePin=null;greenhousePinLayer=null;pinVisible=false;greenhouseSelected=null;
        if(old==null)return;
        try{old.Close();}
        catch(Exception e){Info("Overview closing greenhouse pin: "+e.GetBaseException().Message);}
        if(old!=null){
            var go=old.gameObject;
            go.SetActive(false);Obj.Destroy(go);
        }
    }
    private void DisposeGreenhousePin(){
        if(plantPanelOwner==this)plantPanelOwner=null;
        ReleasePlantPin();
        plantDisplaySource=null;plantDisplayRear=null;plantHover=false;
        findPlantSourceAt=retryPinAt=refreshPinAt=settlePinUntil=0;
    }
}
