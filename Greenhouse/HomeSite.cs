using UnityEngine;
using N=EFT.Communications;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Permission belongs to the current room and its server snapshot. The physical
    // equipment can briefly lag that snapshot while someone walks out of the way.
    private int equipmentLevel;
    private float nextSiteOwner;
    private GameObject reserveBed,doorSeal;
    private readonly Light[] soilWorkLights=new Light[2];
    private readonly Renderer[] soilTubes=new Renderer[2];
    private bool bedPower;

    private bool SiteSlotOpen(int slot)=>slot is >=0 and <6 && slot/2<tier;

    private Vector3? SiteOccupant(){
        // Keep the avatar's last position in the overview, never the moving camera.
        if(walker==null && Time.unscaledTime>=nextSiteOwner){
            nextSiteOwner=Time.unscaledTime+.35f;
            walker=Obj.FindObjectOfType<EFT.HideoutPlayerOwner>();
        }
        var player=walker==null?null:walker.HideoutPlayer;
        return player==null?null:player.Position;
    }
    private static bool NeedsExit(Vector3 p)=>Math.Abs(p.y)<2.35f && p.x>1.3f && p.x<13.85f &&
        p.z>TrackZ-.30f && p.z<20.95f;
    private static int SafeEquipment(int requested,int current,Vector3? at){
        if(at is not Vector3 p || Math.Abs(p.y)>=2.35f)return requested;
        // Preserve both the transition plate and the deck while backing out.
        if(requested<3 && p.x>4.85f && p.x<9.75f && p.z<20.95f &&
           p.z>(current==3?15.78f:16.16f))return 3;
        if(requested==3 && current!=3 && p.x>=9.50f && p.x<=12.65f &&
           p.z>15.10f && p.z<16.80f)return 2;
        return requested;
    }
    // If the leaf is moving into its parking recess, stop short of somebody
    // standing against the inside wall. A player behind the leaf can still exit.
    private static bool InOpeningPath(Vector3 p,float position,float next){
        float leading=7.30f+1.34f*position+.635f;
        return Math.Abs(p.y)<2.35f && Math.Abs(p.z-TrackZ)<.45f &&
               p.x>leading && p.x<7.30f+1.34f*next+.635f+.42f;
    }
    private void SiteSafety(){
        if(tier==3 && equipmentLevel==3)return;
        Vector3? at=SiteOccupant();
        if(tier==0){
            if(at is Vector3 p && NeedsExit(p))opened=true;
            else if(opened && !DoorOccupied())opened=false;
        }
        int safe=SafeEquipment(tier,equipmentLevel,at);
        while(safe>1 && equipment[safe-1]==null)--safe;
        if(safe==equipmentLevel)return;
        ShowEquipment(safe);
        equipmentLevel=safe;
    }
    private void InitializeSite(){
        // Fittings builds the leaf in its parked position. Set the initial
        // collider before the first physics sync, without crossing the avatar.
        opened=SiteOccupant() is Vector3 p && NeedsExit(p);
        slide=opened?1:0;
        door.position=new(7.30f+slide*1.34f,0,TrackZ);
        doorSeal=Label("reserve",new(0,.807f,-.0368f),.48f,.144f,false,door).gameObject;
        foreach(var l in lights)if(l.name=="GH working light")
            soilWorkLights[l.transform.position.x<7?0:1]=l;
        foreach(var r in lamps)if(r.name=="GH grow tubes")
            soilTubes[r.bounds.center.x<7?0:1]=r;
        // Removable lockout bar clipped to the rim. Leave both original card
        // pockets readable, and do not add a collision surface in the aisle.
        reserveBed=new GameObject("GH bed 02 reserve");
        reserveBed.transform.SetParent(root.transform,false);
        equipmentParent=reserveBed.transform;
        try{
            const float x=8.78f;
            foreach(float dx in new[]{-.55f,.55f}){
                Box("rim clip",new(x+dx,1.009f,15.236f),new(.05f,.016f,.071f),metal);
                Box("reserve upright",new(x+dx,1.078f,15.222f),new(.042f,.15f,.025f),trim);
                Fix(new(x+dx,1.04f,15.209f),Vector3.back,.008f,1);
            }
            Box("reserve crossbar",new(x,1.142f,15.198f),new(1.256f,.079f,.026f),trim);
            Label("stripe",new(x,1.142f,15.1844f),1.232f,.062f);
            Box("reserve plate",new(x,1.142f,15.178f),new(.484f,.151f,.011f),metal);
            Label("reserve",new(x,1.142f,15.1719f),.474f,.142f);
            BakeHardware();
        }finally{equipmentParent=null;}
        UpdateBedPower(false);
        SiteSafety();
    }
    private void UpdateBedPower(bool on){
        bedPower=on;
        for(int i=0;i<2;i++){
            bool live=on && tier>i;
            if(soilWorkLights[i]!=null)soilWorkLights[i].enabled=live;
            if(soilTubes[i]!=null)soilTubes[i].sharedMaterial=live?warm:off;
        }
    }
    private void ApplySiteLevel(int level){
        if(level is <0 or >3)level=0;
        if(tier==level)return;
        bool installing=tier==0 && level>0;
        tier=level;
        if(installing)opened=true;
        if(bedFocus>=0 && !SiteSlotOpen(bedFocus))HideBedAction();
        for(int i=0;i<bedPoints.Length;i++){
            var zone=bedPoints[i]?.Zone;
            if(zone!=null)zone.gameObject.SetActive(SiteSlotOpen(i));
        }
        doorSeal.SetActive(tier==0);
        reserveBed.SetActive(tier<2);
        UpdateBedPower(bedPower);
        SiteSafety();
        Info($"Site level={tier}, physical={equipmentLevel}, unlocked plots={tier*2}");
    }
    private static void SiteNotice(string message){
        Info("Site | "+message);
        try{N.NotificationManager.DisplayMessageNotification(message,iconType:N.ENotificationIconType.Hideout);}
        catch(Exception ex){Info("Site notice skipped: "+ex.GetBaseException().Message);}
    }
    private void TrySiteCrop(bool seeds,bool change=false){
        int slot=TargetCrop();
        if(slot>=0 && !SiteSlotOpen(slot)){
            SiteNotice(tier==0?"请在藏身处总览建设温室。":slot<4?"温室二级启用 02 号土床。":"温室三级启用水培间。");
            return;
        }
        TryCropStep(seeds,change);
    }
}
