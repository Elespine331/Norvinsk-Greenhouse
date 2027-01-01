using Cinemachine;
using EFT.Hideout;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Same Cinemachine brain and blend as the other hideout facilities. No
    // second renderer, no change to any existing camera or AreaData instance.
    private CinemachineVirtualCamera bedCamera;
    private HideoutScreenRear cameraRear,restoreMap;
    private bool viewFailed;
    private void PrepareBedView(){
        if(!Layout.Physical || bedCamera!=null || viewFailed)return;
        var view=new GameObject("Greenhouse area view");
        view.SetActive(false);
        view.transform.SetParent(root.transform,false);
        try{
            bedCamera=view.AddComponent<CinemachineVirtualCamera>();
            bedCamera.m_Lens=new LensSettings(56f,5f,.045f,150f,0f);
            bedCamera.Priority=AreaData.AREA_CAMERA_PRIORITY;
        }catch(Exception e){
            viewFailed=true;bedCamera=null;Obj.Destroy(view);
            Info("Overview retaining map camera: "+e.GetBaseException().Message);
        }
    }
    private void ShowBedView(){
        if(bedCamera==null || viewFailed)return;
        try{
            // Only the sealed corridor needs an exterior view. All built plots and
            // the propagation tab share the original default greenhouse framing.
            bool outside=tier==0&&!Layout.Annex;
            var eye=outside?new Vector3(6.83f,1.63f,11.24f):new Vector3(6.83f,1.74f,13.86f);
            var rotation=outside?Quaternion.Euler(12f,28f,0):Quaternion.Euler(17f,-9f,0);
            bedCamera.transform.SetPositionAndRotation(Layout.World(eye),rotation);
            bedCamera.gameObject.SetActive(true);
            restoreMap=null;cameraRear=screen._hideoutRear;
            cameraRear.FadeAreaIconsContainer(true);
        }catch(Exception e){
            HideBedView();viewFailed=true;
            Info("Overview camera fallback: "+e.GetBaseException().Message);
        }
    }
    private void HideBedView(){
        if(bedCamera!=null && bedCamera.gameObject.activeSelf)bedCamera.gameObject.SetActive(false);
        var rear=cameraRear;cameraRear=null;
        // Closed dereferences the game's screen controller. It is already gone
        // on the frame the player leaves the hideout through the bottom bar.
        if(rear==null||screen==null||screen._hideoutRear!=rear)return;
        restoreMap=rear;
        RestoreMapIcons();
    }
    private void RestoreMapIcons(){
        var rear=restoreMap;
        if(rear==null||screen==null||screen._hideoutRear!=rear){restoreMap=null;return;}
        if(!rear.isActiveAndEnabled||rear._firstPerson)return;
        var ui=rear._hideoutScreenOverlay;
        if(ui==null||ui!=screen||!ui.isActiveAndEnabled||ui._areaSubstrate?.isActiveAndEnabled==true||
           ui._areaScreenSuspended||ui._customizationPanel?.isActiveAndEnabled==true)return;
        restoreMap=null;
        if(!rear._dataSelected && rear._areaIconsContainerCanvasGroup?.alpha>=.999f)return;
        // FadeAreaIconsContainer sets the rear's own selection flag. Balance
        // our call on the way back to the map, including the flag we just set.
        try{
            rear.FadeAreaIconsContainer(false);
            rear.InvalidateAreaIconsLayout();
        }
        catch(Exception e){Info("Overview icon cleanup: "+e.GetBaseException().Message);}
    }
}