using EFT.Hideout;
using UnityEngine;
using UnityEngine.SceneManagement;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

internal sealed partial class Room(Transform shell) : IDisposable {
    private static readonly Vector3 DoorLo=new(6.68f,.009f,12.635f), DoorHi=new(7.92f,2.29f,13.32f);
    private readonly List<Action> undo=new();
    private readonly List<Obj> owned=new();
    private readonly List<Light> lights=new();
    private readonly List<Renderer> lamps=new();
    private readonly HashSet<int> scanned=new();
    private readonly List<Transform> styleRoots=new();
    private readonly Scene scene=shell.gameObject.scene;
    private GameObject root;
    private Transform door;
    // The pull projects 116 mm, with 14 mm clearance to the proud jamb.
    private const float TrackZ=13.368f;
    private int layer, polls;
    private float slide;
    private bool opened;
    private int lightMode=-2;
    private bool running;
    private HideoutController utility;
    private EFT.HideoutPlayerOwner walker;
    private Material warm, off;
    internal bool ShellActive=>shell!=null && shell.gameObject.activeInHierarchy && scene.isLoaded;
    internal bool Alive=>ShellActive && root!=null;
    [System.Diagnostics.Conditional("DEBUG")]
    private static void Info(string text)=>Plugin.Trace(text);
    private T Own<T>(T x) where T:Obj {owned.Add(x);return x;}
    private void Swap(Component part) {
        if(part==null)throw new InvalidDataException("Missing hideout mesh component.");
        var filter=part as MeshFilter;var col=part as MeshCollider;
        Mesh original=filter!=null?filter.sharedMesh:col.sharedMesh;
        if(original==null)throw new InvalidDataException("No mesh on "+part.name);
        if(!scanned.Add(part.GetInstanceID()))return;
        var m=LocalGeometry.Load(original);
        if(m==null)throw new InvalidDataException("Cut missed "+part.name);
        Own(m);
        if(filter!=null){
            undo.Add(()=>{if(filter!=null && filter.sharedMesh==m)filter.sharedMesh=original;});
            filter.sharedMesh=m;
        }else{
            undo.Add(()=>{if(col!=null && col.sharedMesh==m)col.sharedMesh=original;});
            col.sharedMesh=m;
        }
    }
    private static Transform Find(Transform t,string child){
        var match=t.Find(child);
        return match!=null ? match : throw new InvalidOperationException("Missing "+child);
    }
    private void Move(Transform t,Vector3 delta){
        var old=t.position;
        undo.Add(()=>{if(t!=null)t.position=old;});
        t.position=old+delta;
    }
    private const string RootName="Norvinsk Greenhouse - service corridor";
    internal static string CheckLayout(Scene scene,out GameObject gym,out GameObject style){
        gym=style=null;
        string conflict=null;
        // Recheck ownership after streaming. All of these objects are roots
        // of this bunker, even when the menu and a map are loaded alongside it.
        foreach(var obj in scene.GetRootGameObjects()){
            if(obj==null || !obj.activeInHierarchy)continue;
            switch(obj.name){
                case "Hideout extensions":return ReleaseGuard.Extension;
                case RootName:case "GreenhouseLab - service corridor":conflict=ReleaseGuard.Duplicate;break;
                case "23_gym":gym=obj;break;
                case "STYLE":style=obj;break;
            }
        }
        return conflict;
    }
    internal void Open(GameObject gym,GameObject style){
        var body=Find(shell,"Basement_Room_COLLIDER").GetComponent<MeshCollider>();
        if(body==null || body.sharedMesh==null)throw new InvalidDataException("Basement collider missing.");
        layer=body.gameObject.layer;
        if(Math.Abs(shell.position.x-5.642f)>.05f || Math.Abs(shell.position.z-4.591f)>.05f)
            throw new InvalidDataException("Unexpected coordinates, no cut.");
        if(style==null || gym==null)throw new InvalidDataException("Hideout style/gym absent.");
        root=new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root,scene);
        Swap(Find(shell,"Basement_Room_LOD0").GetComponent<MeshFilter>());
        Swap(Find(shell,"Basement_Room_SHADOW_LOD0").GetComponent<MeshFilter>());
        Swap(Find(shell,"Basement_Room_BALLISTIC_concrete").GetComponent<MeshCollider>());
        Swap(body);
        var area=Find(gym.transform,"level1/highlight_transform");
        Swap(Find(area,"Basement_Paint_Gym/Basement_Paint_Gym_LOD0").GetComponent<MeshFilter>());
        Move(Find(area,"Punching_bag_02"),new(.65f,0,0));
        var pad=Find(area,"gym_sportMat1");
        var padRotation=pad.rotation;
        undo.Add(()=>{if(pad!=null)pad.rotation=padRotation;});
        Move(pad,new(.794f,0,-.48f));
        pad.rotation=Quaternion.Euler(0,-84.4f,0)*padRotation;
        Swap(Find(style.transform,"Hideout_Stub/Hideout_Stub_LOD0").GetComponent<MeshFilter>());
        styleRoots.Add(style.transform);
        InspectStyle();
        Build();
        InitializeSite();
        BindBedActions();
        Physics.SyncTransforms();
        Info($"Site ready, collision layer {layer}");
    }
    private void InspectStyle(){
        var slot=new Bounds((DoorLo+DoorHi)*.5f,DoorHi-DoorLo);
        foreach(var style in styleRoots){
            if(style==null)continue;
            foreach(var filter in style.GetComponentsInChildren<MeshFilter>(false)){
                if(scanned.Contains(filter.GetInstanceID()) || filter.sharedMesh==null) continue;
                var r=filter.GetComponent<MeshRenderer>();
                if(r==null || !slot.Intersects(r.bounds))continue;
                if(r.bounds.size.x<3 && r.bounds.size.z<3)continue;
                if(!filter.name.Contains("wall",StringComparison.OrdinalIgnoreCase) &&
                   !filter.name.Contains("basement",StringComparison.OrdinalIgnoreCase)){
                    scanned.Add(filter.GetInstanceID());continue;
                }
                var mesh=filter.sharedMesh;
                // These two global decorative meshes span the hideout, but neither has
                // a single triangle at the gym entrance (EFT 48982).
                if((mesh.name=="Hideout_Wall_Asia_LOD0" && mesh.vertexCount==1196) ||
                   (mesh.name=="Hideout_Wall_Asia_SHADOW_LOD0" && mesh.vertexCount==612)){
                    scanned.Add(filter.GetInstanceID());continue;
                }
                try{Swap(filter);}catch(Exception e){Plugin.Journal.LogWarning("Style "+filter.name+" | "+e.Message);}
            }
        }
    }
    public void Dispose(){
        ++operationSerial;
        // UI objects may already be gone on scene unload. A stale reference
        // must never interrupt restoration of the original meshes and props.
        static void Clean(Action action){
            try{action();}catch(Exception e){Plugin.Journal.LogWarning("Scene cleanup: "+e.Message);}
        }
        Clean(ReleaseCrops);
        Clean(ReleaseBedActions);
        Clean(DisposeBoard);
        Clean(ReleasePicker);
        if(root!=null)Clean(()=>{root.SetActive(false);Obj.Destroy(root);});
        for(int i=undo.Count-1;i>=0;--i)Clean(undo[i]);
        foreach(var item in owned)if(item!=null)Obj.Destroy(item);
        Info("Retired scene instance and released "+owned.Count+" resources");
    }
    private Vector3? PlayerAt(){
        if(walker==null)walker=Obj.FindObjectOfType<EFT.HideoutPlayerOwner>();
        if(walker!=null && walker.HideoutPlayer!=null && walker.HideoutPlayer.gameObject.activeInHierarchy)
            return walker.HideoutPlayer.Position;
        var cam=Camera.main;
        return cam==null ? null : cam.transform.position;
    }
    internal bool OccupiedExtension=>SiteOccupant() is Vector3 p && Math.Abs(p.y)<3.3f &&
        p.x>1.3f && p.x<13.85f && p.z>12.25f;
    private bool Near(){
        if(SiteOccupant() is not Vector3 p || !walker.FirstPersonMode || walker.IsGuest)return false;
        return Math.Abs(p.y)<2.1f && new Vector2(p.x-7.3f,p.z-12.98f).sqrMagnitude<6.25f;
    }
    private bool DoorOccupied(){
        return SiteOccupant() is Vector3 p && Math.Abs(p.z-TrackZ)<.54f && p.x>6.22f && p.x<9.72f && Math.Abs(p.y)<2.35f;
    }
    internal void Frame(){
        SiteSafety();
        PumpCrops();
        BoardFrame();
        BedActionFrame();
        if(PickingSupplies())return;
        // Finish input-driven round trips on the next frame. Periodic snapshots
        // still use the production timer in TickBeds.
        if(request!=null || queuedCheck!=null || waiting!=null || native!=null || BoardOpen&&Time.unscaledTime>=nextBedUpdate){
            TickBeds();
            if(selecting)return;
        }
        UpdateFittings();
        // Keep produce actions separate from the sliding door, even if a
        // quick modifier press starts and ends inside one Unity input frame.
        static bool Held(KeyCode code)=>Input.GetKey(code)||Input.GetKeyDown(code)||Input.GetKeyUp(code);
        static bool Control()=>Held(KeyCode.LeftControl)||Held(KeyCode.RightControl);
        if(Input.GetKeyDown(KeyCode.F6) && TargetCrop()>=0)TrySiteCrop(false,true);
        else if(Input.GetKeyDown(KeyCode.F5) && TargetCrop()>=0)TrySiteCrop(true);
        else if(Input.GetKeyDown(KeyCode.F7))TrySiteCrop(Control(),Held(KeyCode.LeftShift)||Held(KeyCode.RightShift));
        else if(Input.GetKeyDown(KeyCode.F8) && Near())Toggle();
        var target=opened?1f:0f;
        if(slide!=target){
            if(!opened && DoorOccupied()){opened=true;Info("Service door obstacle, reopening");return;}
            float next=Mathf.MoveTowards(slide,target,Time.unscaledDeltaTime*1.55f);
            if(opened && SiteOccupant() is Vector3 p && InOpeningPath(p,slide,next))return;
            slide=next;
            door.position=new(7.30f+slide*1.34f,0,TrackZ);
        }
    }
    private void Toggle(){
        if(tier==0){
            SiteNotice(Ui.BuildHere);
            return;
        }
        if(opened && DoorOccupied()){Info("Service door closing blocked by occupant");return;}
        opened=!opened;
        Info("Service door "+(opened?"opening":"closing"));
    }
    internal void Poll(){
        if(++polls%10==0)InspectStyle();
        var setting=HideoutLocalData.GlobalLightingLevel;
        if(utility==null)utility=Obj.FindObjectOfType<HideoutController>();
        bool available=utility!=null && utility._energyController!=null && utility._energyController.IsEnergyGenerationOn;
        if(lightMode!=(int)setting || running!=available){
            lightMode=(int)setting;
            if(running!=available)nextBedUpdate=0;
            running=available;
            bool on=running && setting!=ELightingLevel.Off && setting!=ELightingLevel.Candles;
            foreach(var l in lights)l.enabled=on;
            foreach(var r in lamps)r.sharedMaterial=on?warm:off;
            UpdateBedPower(on);
            foreach(var l in emergency)l.enabled=!on;
            Info($"Lighting {setting} generator={running} grow lights={on} fixtures={lights.Count}");
        }
        BoardPoll();
        PollCrops();
    }
}
