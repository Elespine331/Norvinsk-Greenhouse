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
        if(bedCamera!=null || viewFailed)return;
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
            // Preserve the location on first-person entry. Place the target in
            // the left half of the 16:9 safe area, clear of the controls.
            var at=bedCamera.transform;
            (Vector3 eye,float yaw,float pitch)=tier==0 ? (new Vector3(6.83f,1.63f,11.24f),28f,12f) :
                benchPage && tier==3 && equipmentLevel==3 ? (new Vector3(10.39f,1.69f,13.76f),39f,14f) : highlighted switch{
                4 when tier==3 && equipmentLevel==3 => (new Vector3(7.56f,1.71f,16.82f),-27f,15f),
                5 when tier==3 && equipmentLevel==3 => (new Vector3(7.08f,1.61f,16.81f),73f,16f),
                2 or 3 => (new Vector3(8.02f,1.74f,13.84f),47f,17f),
                _ => (new Vector3(6.83f,1.74f,13.86f),-9f,17f)
            };
            at.SetPositionAndRotation(eye,Quaternion.Euler(pitch,yaw,0));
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