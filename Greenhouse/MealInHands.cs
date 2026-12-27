using Comfort.Common;
using EFT;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

// Work only on the current local controller's instance. No animation, event,
// collider, shared prefab or inventory state is edited. EFT pools these models.
internal sealed class MealInHands {
    private static MealInHands current;
    private static float next;
    private static bool warned;
    private static int rejected;
    private readonly int key;
    private readonly nint item,player;
    private readonly Player.MedsController controller;
    private readonly GameObject model;
    private readonly List<Renderer> masked=new();
    private readonly PackArt.Preview art=new();
    private TomatoPack.Display tomatoes;
    private GameObject plate, mouthful;
    private Mesh bite;
    private Renderer body,piece,spoon;
    private Transform root,level,lid;
    private bool potato;
    private float releaseAt;
    private Vector3 initial;

    private MealInHands(Player.MedsController hand,GameObject model,int key,nint item) {
        controller=hand;
        player=hand._player.Pointer;
        this.model=model;
        this.key=key;
        this.item=item;
    }

    internal static void Tick() {
        try{
            float time=Time.unscaledTime;
            if(current==null && time<next)return;
            next=time+.035f;
            var world=Singleton<GameWorld>.Instantiated?Singleton<GameWorld>.Instance:null;
            var p=world!=null?world.MainPlayer:null;
            if(p==null || !p.IsYourPlayer || p.PointOfView!=EPointOfView.FirstPerson ||
               p.IsAI || world.TryCast<HideoutGameWorld>()!=null) {
                Clear();
                if(p==null)next=time+.40f;
                return;
            }
            var hand=p.HandsController?.TryCast<Player.MedsController>();
            if(hand==null || hand.Destroyed || hand._item==null || hand._player?.Pointer!=p.Pointer) {
                // EFT switches controllers before the old hands have left the
                // camera. Keep the swap on that instance through its exit motion.
                if(current!=null && !current.Lowering(time,p))Clear();
                rejected=0;
                return;
            }
            var source=hand.ControllerGameObject;
            if(source==null || !source.activeInHierarchy){Clear();return;}
            var food=hand._item;
            if(current!=null) {
                if(current.controller==hand && current.model==source && current.item==food.Pointer &&
                   current.plate!=null && current.root!=null && current.body!=null && current.mouthful!=null) {
                    current.releaseAt=0;
                    current.Follow();
                    return;
                }
                Clear();
            }
            int id=hand.GetInstanceID();
            if(id==rejected)return;
            int key=PackArt.EdibleKey(food.StringTemplateId);
            if(key<0)return;
            var meal=new MealInHands(hand,source,key,food.Pointer);
            try {
                if(!meal.Attach()) {
                    rejected=id;
                    Notice("Unknown food rig for "+key+" on "+source.name);
                    return;
                }
                meal.Follow();
                current=meal;
            }catch{
                rejected=id;
                throw;
            }finally{
                if(current!=meal)meal.Release();
            }
        }catch(Exception ex){
            Clear();
            next=Time.unscaledTime+1;
            Notice(ex.GetBaseException().Message);
        }
    }

    private static void Notice(string message) {
        if(warned)return;
        warned=true;
        Plugin.Journal.LogWarning("Greenhouse meal kept the original hand model. "+message);
    }

    internal static void Clear() {
        var old=current;
        current=null;
        if(old==null)return;
        try{old.Release();}catch(Exception ex){Notice(ex.Message);}
    }

    private void Release() {
        foreach(var r in masked)if(r!=null)r.forceRenderingOff=false;
        masked.Clear();
        if(mouthful!=null){mouthful.SetActive(false);Obj.Destroy(mouthful);}
        if(bite!=null)Obj.Destroy(bite);
        art.Release();
        tomatoes?.Release();
    }

    private bool Attach() {
        potato=key is 32 or 33;
        var nodes=model.GetComponentsInChildren<Transform>(true);
        Transform Bone(string name) {
            foreach(var t in nodes)if(t!=null && t.name==name)return t;
            return null;
        }
        root=Bone(potato?"ifr_root":"salad_root");
        if(root==null)return false;
        level=potato?null:Bone("salad_food00");
        var parts=model.GetComponentsInChildren<Renderer>(true);
        Renderer Part(string name) {
            foreach(var r in parts)
                if(r!=null && string.Equals(r.gameObject.name,name,StringComparison.OrdinalIgnoreCase))return r;
            return null;
        }
        const string box="Item_barter_other_salad_box_";
        var shell=potato?Part("item_ifr_LOD0"):Part(box+"1st_person_container_LOD0_reset");
        var filling=potato?null:Part(box+"1st_person_olivier_LOD0");
        var label=potato?null:Part(box+"label_LOD0");
        piece=Part(potato?"item_galette_LOD0":box+"1st_person_piece_LOD0");
        if(!potato)spoon=Part("item_canned_spoon_LOD0");
        bool tray=key is 2 or 3;
        body=tray?filling:shell;
        if(shell==null || piece==null || body==null || body.forceRenderingOff ||
           (!potato && (spoon==null || filling==null)))return false;

        int layer=body.gameObject.layer;
        Material surface;
        if(tray) {
            tomatoes=TomatoPack.InHand(key,root,layer);
            if(tomatoes==null)return false;
            plate=tomatoes.Child;
            lid=Bone("salad_cover_root");
            surface=tomatoes.Skin;
        }else{
            var (width,depth,height,offset,angle)=Fit(key);
            var turn=Quaternion.AngleAxis(angle,Vector3.forward);
            surface=art.InHand(key,root,offset,layer,turn*Vector3.right*width,
                turn*Vector3.up*depth,Vector3.forward*height);
            plate=art.Root;
        }
        if(surface==null || plate==null)return false;
        initial=plate.transform.localPosition;
        bite=MealBite.Create(key);
        mouthful=new GameObject("GH bite "+key);
        mouthful.SetActive(false);
        mouthful.layer=piece.gameObject.layer;
        mouthful.transform.SetParent(piece.transform,false);
        mouthful.AddComponent<MeshFilter>().sharedMesh=bite;
        var render=mouthful.AddComponent<MeshRenderer>();
        render.sharedMaterial=surface;
        render.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;

        // Commit only after both replacements exist. Never unmask a renderer
        // hidden by another plugin before this meal.
        void Mask(Renderer r){
            if(r==null || r.forceRenderingOff)return;
            masked.Add(r);
            r.forceRenderingOff=true;
        }
        if(!tray)Mask(shell);
        Mask(filling);
        Mask(label);
        Mask(piece);
        return true;
    }

    // Spans are metres. The dish has a local XY rim, and +Z faces the spoon.
    // Hold the potato sack vertically, centred on the ration's grip.
    private static (float x,float y,float z,Vector3 center,float yaw) Fit(int k) => k switch {
        101 or 105 => (.162f,.204f,.180f,new(-.004f,.006f,.0192f),-1),
        102 => (.163f,.117f,.145f,new(-.002f,.004f,.0117f),-2),
        103 => (.164f,.118f,.149f,new(-.004f,.006f,.0184f),-4),
        104 => (.163f,.117f,.145f,new(-.002f,.004f,.0139f),-2),
        106 => (.164f,.210f,.190f,new(-.007f,.006f,.018f),0),
        107 => (.182f,.248f,.210f,new(-.013f,.006f,.0187f),-1),
        12 or 13 => (.158f,.136f,.116f,new(0,.003f,.028f),-9),
        22 or 23 => (.144f,.134f,.109f,new(0,.002f,.036f),-12),
        32 or 33 => (.192f,.207f,.169f,new(-.008f,.009f,0),0),
        42 or 43 => (.178f,.186f,.178f,new(0,0,.027f),64),
        52 or 53 => (.142f,.145f,.11f,new(0,0,.029f),-14),
        62 or 63 => (.211f,.218f,.20f,new(-.013f,-.006f,.031f),67),
        72 or 73 => (.17f,.175f,.133f,new(-.008f,.001f,.032f),51),
        82 or 83 => (.177f,.17f,.147f,new(-.004f,0,.033f),66),
        _ => throw new ArgumentOutOfRangeException(nameof(k))
    };

    private bool Lowering(float time,Player owner) {
        if(model==null || !model.activeInHierarchy || root==null || plate==null ||
           body==null || mouthful==null || owner.Pointer!=player)return false;
        // Bound the grace period even if a third-party controller retains an
        // active clone. A new consumable always goes through Clear immediately.
        if(releaseAt==0)releaseAt=time+1f;
        if(time>=releaseAt)return false;
        Follow(true);
        return true;
    }

    private void Follow(bool lowering=false) {
        bool show=body.enabled && body.gameObject.activeInHierarchy;
        if(show!=plate.activeSelf)plate.SetActive(show);
        if(tomatoes!=null && level!=null) {
            // The original lid opens over the tray. Lower the insert slightly
            // as the existing salad depletion bone moves down.
            float open=lid==null?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.70f,.10f,
                (lid.localRotation*Vector3.forward).z));
            float drop=Mathf.Clamp(.0375f-level.localPosition.z,0,.020f);
            plate.transform.localScale=new Vector3(1,.68f+.32f*open,1);
            plate.transform.localPosition=initial+Vector3.forward*open*(.0035f-drop*.30f);
        }
        bool taking=!lowering && show && piece!=null && piece.enabled && piece.gameObject.activeInHierarchy;
        if(taking) {
            var pos=piece.transform.position;
            var local=root.InverseTransformPoint(pos);
            if(potato)taking=local.y>.070f && local.z<.100f;
            else taking=spoon!=null && local.z>.026f &&
                (spoon.transform.TransformPoint(new Vector3(-.0013f,.0486f,.0055f))-pos).sqrMagnitude<.018f*.018f;
        }
        if(taking!=mouthful.activeSelf)mouthful.SetActive(taking);
    }
}
