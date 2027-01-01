using Comfort.Common;
using EFT;
using UnityEngine;

namespace GreenhouseLab;

// Work only on the current local controller's instance. No animation, event,
// collider, shared prefab or inventory state is edited. EFT pools these models.
internal sealed class MealInHands {
    private static MealInHands current;
    private static bool warned;
    private static int rejected;
    private readonly int key;
    private readonly nint item,player;
    private readonly Player.MedsController controller;
    private readonly GameObject model;
    private readonly List<Renderer> masked=new();
    private readonly PackArt.Preview art=new();
    private ModelAssets tomatoes;
    private GameObject plate;
    private Renderer body,piece,spoon;
    private Transform root;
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

    // Check the food-to-renderer path once during inventory plug-in
    // initialization. On 48982 lazy IL2CPP bindings alone can stall the first
    // weapon change. Exercise the smallest complete, two-part food with its
    // real basis. Nothing is added to a player, an EFT prefab or the world.
    // All assets follow the normal bounded cache lifetime, even on failure.
    internal static void CheckBindings(){
        const int test=32;
        GameObject probe=null;
        var preview=new PackArt.Preview();
        try{
            probe=new GameObject("GH food binding check");
            probe.SetActive(false);
            var filter=probe.AddComponent<MeshFilter>();
            var renderer=probe.AddComponent<MeshRenderer>();
            var (x,y,z,offset,_)=Fit(test);
            var skin=preview.InHand(test,probe.transform,offset,0,Vector3.right*x,Vector3.up*y,Vector3.forward*z);
            if(skin==null)return;
            filter.sharedMesh=preview.Resources.Mouthful(test);
            renderer.sharedMaterial=skin;
            if(probe.GetComponentsInChildren<Transform>(true).Length!=1 ||
               probe.GetComponentsInChildren<Renderer>(true).Length!=1 ||
               preview.Resources.Portions?.Length!=2 || filter.sharedMesh==null)
                throw new InvalidDataException("Incomplete first-person food binding");
            // The check above doesn't call the actual controller or its
            // mount paths. Compile just those local helpers here, never
            // invoke them on a dummy player or touch the game's methods.
            if(System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported){
                const System.Reflection.BindingFlags mask=System.Reflection.BindingFlags.Static |
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly |
                    System.Reflection.BindingFlags.NonPublic;
                foreach(var type in new[]{typeof(MealInHands),typeof(Tableware),typeof(Tableware.Slot),
                                          typeof(TinLid),typeof(FreshPortion),typeof(ProduceSleeve),
                                          typeof(RootPortion),typeof(OtherPortion)}){
                    foreach(var method in type.GetMethods(mask)){
                        if(!method.ContainsGenericParameters && !method.IsAbstract)
                            System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(method.MethodHandle);
                    }
                }
            }
        }catch(Exception ex){
            Plugin.Journal.LogWarning("Food bindings will initialize on demand. "+ex.GetBaseException().Message);
        }finally{
            if(probe!=null)UnityEngine.Object.Destroy(probe);
            preview.Release();
        }
    }

    private static Player owner;
    private static System.Action<Player.AbstractHandsController,Player.AbstractHandsController> listener;
    private static bool awake,pending;
    private static float giveUp;
    private static nint expected;
    private static void Change(Player.AbstractHandsController before,Player.AbstractHandsController after){
        // Limit retries to the specific incoming food/medicine controller.
        // A weapon change must never start a polling window.
        expected=after?.TryCast<Player.MedsController>()?.Pointer??0;
        awake=true;
    }
    // Called from the driver's existing slow scene check only. No scene search.
    internal static void Observe(){
        try{Bind();}
        catch(Exception e){Notice(e.GetBaseException().Message);}
    }
    private static void Bind(){
        Tableware.Prune();
        var w=Singleton<GameWorld>.Instantiated?Singleton<GameWorld>.Instance:null;
        var where=w==null||w.TryCast<HideoutGameWorld>()!=null?null:w.LocationId;
        var p=string.IsNullOrEmpty(where)||string.Equals(where,"hideout",StringComparison.OrdinalIgnoreCase)?null:w.MainPlayer;
        if(p!=null && (!p.IsYourPlayer||p.IsAI))p=null;
        if(p!=null && owner!=null && p.Pointer==owner.Pointer)return;
        if(!ReferenceEquals(owner,null))Shutdown();
        if(p==null)return;
        listener??=(System.Action<Player.AbstractHandsController,Player.AbstractHandsController>)Change;
        p.OnHandsControllerChanged+=listener;
        owner=p;
        awake=true;
    }
    internal static void Shutdown(){
        if(owner!=null && listener!=null){
            try{owner.OnHandsControllerChanged-=listener;}
            catch(Exception e){Notice(e.Message);}
        }
        owner=null;expected=0;awake=false;pending=false;rejected=0;
        Clear();Tableware.Clear();
    }
    internal static void Tick(){
        if(!awake && !pending && current==null)return;
        try{
            var p=owner;
            if(p==null||p.PointOfView!=EPointOfView.FirstPerson){
                pending=awake=false;Clear();return;
            }
            float time=Time.unscaledTime;
            if(awake){awake=false;pending=true;giveUp=time+1.2f;rejected=0;}
            var hand=p.HandsController?.TryCast<Player.MedsController>();
            if(hand==null || hand.Destroyed || hand._item==null || hand._player?.Pointer!=p.Pointer) {
                if(current!=null && !current.Lowering(time,p))Clear();
                pending=expected!=0 && time<giveUp;
                return;
            }
            if(expected!=0 && hand.Pointer!=expected && time<giveUp){
                if(current!=null && !current.Lowering(time,p))Clear();
                pending=true;return;
            }
            expected=0;
            var source=hand.ControllerGameObject;
            if(source==null || !source.activeInHierarchy){
                pending=time<giveUp;Clear();return;
            }
            var food=hand._item;
            if(current!=null){
                if(current.controller==hand && current.model==source && current.item==food.Pointer &&
                    current.plate!=null && current.root!=null && current.body!=null) {
                    current.releaseAt=0;current.Follow();return;
                }
                Clear();
            }
            pending=false;
            int id=hand.GetInstanceID();
            if(id==rejected)return;
            int key=PackArt.EdibleKey(food.StringTemplateId);
            if(key<0)return;
            var meal=new MealInHands(hand,source,key,food.Pointer);
            try{
                if(!meal.Attach()){
                    rejected=id;Notice("Unknown food rig for "+key+" on "+source.name);
                    return;
                }
                meal.Follow();current=meal;
            }catch{
                rejected=id;throw;
            }finally{
                if(current!=meal)meal.Release();
            }
        }catch(Exception ex){
            Clear();awake=pending=false;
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

    private Tableware.Slot cover;
    private Transform hinge;
    private Quaternion lidYaw;
    private Tableware.Slot basePart,serving,taken,stock;
    private bool byHand,wasTaking,direct;
    private bool Berries=>key is 232 or 233;
    private bool Single=>key is 2 or 3 or 232 or 233;
    private Transform tip,middle,heel;
    private int bites;
    private float lastScoop=-10,lower;
    private void Release(){
        foreach(var r in masked){
            try{if(r!=null)r.forceRenderingOff=false;}
            catch(Exception ex){Notice(ex.Message);}
        }
        masked.Clear();
        try{Tableware.Park();}
        finally{
            try{art.Release();}
            finally{ModelAssets.Return(ref tomatoes);}
        }
    }
    private void Mask(Renderer r){
        if(r==null||r.forceRenderingOff)return;
        masked.Add(r);r.forceRenderingOff=true;
    }
    private Mesh Portion(int index){
        if(tomatoes!=null)return tomatoes.Mesh;
        var pieces=art.Resources.Portions;
        return pieces[Berries?0:Math.Min(index,pieces.Length-1)];
    }
    private bool Attach(){
        potato=key is 32 or 33;
        direct=RootPortion.Applies(key);
        byHand=!direct && !potato && (key<100 || key==102 || key>=200);
        bool packet=potato||byHand;
        var nodes=model.GetComponentsInChildren<Transform>(true);
        Transform Bone(string name){
            foreach(var t in nodes)if(t!=null && t.name==name)return t;
            return null;
        }
        var parts=model.GetComponentsInChildren<Renderer>(true);
        Renderer Part(string name){
            foreach(var r in parts)
                if(r!=null && string.Equals(r.gameObject.name,name,StringComparison.OrdinalIgnoreCase))return r;
            return null;
        }
        if(direct){
            const string name="bone_item_food_sausage";
            root=Bone(name);
            tip=Bone(name+"_top");middle=Bone(name+"_middle");heel=Bone(name+"_bottom");
            body=Part("item_food_sausage_body_LOD0");
            var a=Part("item_food_sausage_top_LOD0");
            var b=Part("item_food_sausage_middle_LOD0");
            var c=Part("item_food_sausage_bottom_LOD0");
            if(root==null || tip==null || middle==null || heel==null ||
               body==null || body.forceRenderingOff || a==null || b==null || c==null)return false;
            int handLayer=body.gameObject.layer;
            var skin=art.InHand(key,root,Vector3.zero,handLayer,Vector3.right,Vector3.up,Vector3.forward);
            if(skin==null || art.Resources?.Portions?.Length!=4)return false;
            basePart=Tableware.Place(root,handLayer,Portion(0),skin,Vector3.zero);
            plate=basePart.Node;
            Mask(body);Mask(a);Mask(b);Mask(c);
            return true;
        }
        root=Bone(packet?"ifr_root":"salad_root");
        if(root==null)return false;
        const string box="Item_barter_other_salad_box_";
        body=packet?Part("item_ifr_LOD0"):Part(box+"1st_person_container_LOD0_reset");
        var filling=packet?null:Part(box+"1st_person_olivier_LOD0");
        var label=packet?null:Part(box+"label_LOD0");
        piece=Part(packet?"item_galette_LOD0":box+"1st_person_piece_LOD0");
        if(!packet)spoon=Part("item_canned_spoon_LOD0");
        if(piece==null || body==null || body.forceRenderingOff ||
           (!packet && (spoon==null || filling==null)))return false;
        int layer=body.gameObject.layer;
        var (width,depth,height,offset,angle)=byHand?(1f,1f,1f,Vector3.zero,0f):Fit(key);
        var turn=Quaternion.AngleAxis(angle,Vector3.forward);
        Material surface;
        if(key is 2 or 3){
            tomatoes=TomatoPack.InHand(key);
            surface=tomatoes?.Skin;
        }else{
            surface=art.InHand(key,root,offset,layer,turn*Vector3.right*width,
                turn*Vector3.up*depth,Vector3.forward*height);
        }
        if(surface==null)return false;
        var assets=tomatoes??art.Resources;
        if(byHand){
            var lip=new Vector3(-.006f,.079f,-.003f);
            basePart=Tableware.Sleeve(root,layer,lip);
            if(Berries)stock=Tableware.Place(root,layer,assets.Portions[1],surface,lip);
            else{
                float y=key switch{
                    12 or 13 or 52 or 53 or 102=>-.001f,22 or 23 or 222 or 223=>.001f,
                    62 or 63=>.002f,72 or 73=>.003f,202=>-.002f,203=>0f,_=>-.009f
                };
                stock=Tableware.Place(root,layer,Portion(0),surface,lip+new Vector3(-.009f,y,0));
                stock.Mount.localRotation=Quaternion.Euler(0,0,12);
            }
        }else{
            basePart=Tableware.Place(root,layer,assets.Mesh,surface,offset);
            serving=Tableware.Place(root,layer,assets.Portions[1],surface,offset);
            var bounds=assets.Portions[1].bounds;
            bottom=potato?bounds.min.y:bounds.min.z;
            if(!potato && (hinge=Bone("salad_cover_root"))!=null){
                var rim=assets.Mesh.bounds;
                var pivot=offset+turn*new Vector3(0,rim.extents.y,rim.max.z+.0007f);
                cover=Tableware.Place(root,layer,assets.Portions[2],surface,pivot);
                lidYaw=turn;
            }
        }
        plate=basePart.Node;
        initial=plate.transform.localPosition;
        var grip=Single?new Vector3(-.009f,-.005f,.004f):new Vector3(-.003f,-.017f,.0085f);
        taken=Tableware.Place(piece.transform,piece.gameObject.layer,byHand?Portion(0):assets.Mouthful(key),
            surface,byHand?grip:Vector3.zero);
        if(byHand)taken.Mount.localRotation=Quaternion.Euler(4,-10,Single?37:25);
        if(key is 213 or 233)taken.Mount.localScale=Vector3.one*.90f;
        if(key==213)stock.Mount.localScale=Vector3.one*.90f;
        Mask(body);Mask(filling);Mask(label);Mask(piece);
        return true;
    }


    // Spans are metres. The dish has a local XY rim, and +Z faces the spoon.
    // Hold the potato sack vertically, centred on the ration's grip.
    private static (float x,float y,float z,Vector3 center,float yaw) Fit(int k) => k switch {
        101 or 105 => (.162f,.204f,.180f,new(-.004f,.006f,.0192f),-1),
        103 => (.164f,.118f,.149f,new(-.004f,.006f,.0184f),-4),
        104 => (.163f,.117f,.145f,new(-.002f,.004f,.0139f),-2),
        106 => (.164f,.210f,.190f,new(-.007f,.006f,.018f),0),
        108 or 110 => (.166f,.210f,.182f,new(-.005f,.006f,.018f),-1),
        109 or 111 => (.162f,.128f,.145f,new(-.003f,.006f,.013f),-2),
        107 => (.182f,.248f,.210f,new(-.013f,.006f,.0187f),-1),
        32 or 33 => (.192f,.207f,.169f,new(-.008f,.009f,0),0),
        _ => throw new ArgumentOutOfRangeException(nameof(k))
    };

    private bool Lowering(float time,Player owner) {
        if(model==null || !model.activeInHierarchy || root==null || plate==null ||
           body==null || (!direct && taken?.Node==null) || owner.Pointer!=player)return false;
        // Bound the grace period even if a third-party controller retains an
        // active clone. A new consumable always goes through Clear immediately.
        if(releaseAt==0)releaseAt=time+1f;
        if(time>=releaseAt)return false;
        Follow(true);
        return true;
    }

    private float bottom;
    private void Follow(bool lowering=false) {
        bool show=body.enabled && body.gameObject.activeInHierarchy;
        basePart.Visible(show);
        if(cover!=null){
            cover.Visible(show && hinge!=null);
            if(show && hinge!=null)cover.Mount.localRotation=lidYaw*hinge.localRotation;
        }
        if(direct){
            int stage=heel.localScale.x<.4f?3:middle.localScale.x<.4f?2:tip.localScale.x<.4f?1:0;
            if(stage>bites){bites=stage;basePart.Filter.sharedMesh=Portion(stage);}
            return;
        }
        // OnHandsControllerChanged can precede the last visible trip to the
        // mouth. Finish that trip. Never initiate another one after cancellation.
        bool taking=(!lowering || wasTaking) && show && piece!=null && piece.enabled && piece.gameObject.activeInHierarchy;
        if(taking){
            var pos=piece.transform.position;
            var local=root.InverseTransformPoint(pos);
            if(potato||byHand)taking=local.y>.070f && local.z<.100f;
            else taking=spoon!=null && local.z>.026f &&
                (spoon.transform.TransformPoint(new Vector3(-.0013f,.0486f,.0055f))-pos).sqrMagnitude<.018f*.018f;
        }
        if(taking&&!wasTaking && Time.unscaledTime-lastScoop>.60f){
            lastScoop=Time.unscaledTime;
            bites=Math.Min(3,bites+1);
            if(byHand){
                if(Berries && bites==2)stock.Filter.sharedMesh=art.Resources.Portions[2];
                taken.Mount.localRotation=Single?Quaternion.Euler(3,12*bites-25,46-9*bites):
                    Quaternion.Euler(8,bites*23-45,25);
                taken.Filter.sharedMesh=Portion(bites-1);
            }
        }
        bool dropped=wasTaking&&!taking;
        wasTaking=taking;
        taken.Visible(taking);
        if(stock!=null){
            stock.Visible(show && bites<3 && (!taking || Berries));
            if(!Berries && dropped && bites is 1 or 2)stock.Filter.sharedMesh=Portion(bites);
        }
        if(serving!=null){
            serving.Visible(show);
            // Scale about the lowest point of the actual filling. Sliding it
            // down through a shallow plate can push it through the player's hand.
            float done=potato?bites/3f:Math.Min(2,bites)*.5f;
            if(lower==done)return;
            lower=Mathf.MoveTowards(lower,done,Time.unscaledDeltaTime*1.9f);
            float span=1f-(potato?.055f:.112f)*lower;
            float lost=(potato?.34f:key==107?.67f:.61f)*lower;
            serving.Mount.localPosition=initial+(potato?Vector3.up:Vector3.forward)*(bottom*lost);
            serving.Mount.localScale=potato?new Vector3(span,1-lost,span):new Vector3(span,span,1-lost);
        }
    }
}
