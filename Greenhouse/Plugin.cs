using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using EFT.Hideout;
using UnityEngine;
using UnityEngine.SceneManagement;
using N=EFT.Communications;
using EFT.UI;

namespace GreenhouseLab;

[BepInDependency(ReleaseGuard.ExtensionId,BepInDependency.DependencyFlags.SoftDependency)]
[BepInPlugin(Id,"Elespine233-NorvinskGreenhouse",ReleaseVersion)]
public sealed class Plugin : BasePlugin {
    internal const string Id="com.elespine233.norvinskgreenhouse";
    internal const string ReleaseVersion="1.0.0";

    [System.Diagnostics.Conditional("DEBUG")]
    internal static void Trace(string message)=>Journal.LogDebug(message);
    internal static ManualLogSource Journal;
    internal static string Home {get;private set;}
    internal static string SceneWarning {get;private set;}

    public override void Load(){
        Journal=Log;
        string dll=typeof(Plugin).Assembly.Location;
        var plugins=IL2CPPChainloader.Instance?.Plugins;
        if(string.IsNullOrEmpty(dll) && plugins!=null && plugins.TryGetValue(Id,out var self))dll=self.Location;
        Home=Path.GetDirectoryName(dll);
        string process=Environment.ProcessPath;
        int? build=ReleaseGuard.ReadBuild(process);
        if(!build.HasValue && !string.Equals(process,BepInEx.Paths.ExecutablePath,StringComparison.OrdinalIgnoreCase))
            build=ReleaseGuard.ReadBuild(BepInEx.Paths.ExecutablePath);
        if(build.HasValue && build!=ReleaseGuard.TargetBuild){
            Log.LogWarning($"Norvinsk Greenhouse {ReleaseVersion} 适用于 EFT {ReleaseGuard.TargetBuild}。当前为 EFT {build}，温室已停用，请安装匹配的版本。");
            return;
        }
        Log.LogInfo($"Norvinsk Greenhouse {ReleaseVersion} | EFT "+(build?.ToString()??"unknown"));
        if(!build.HasValue)Log.LogInfo("无法确认 EFT 版本，将继续校验藏身处布局和模型。");
        SceneWarning=ReleaseGuard.CheckPlugins(BepInEx.Paths.PluginPath,dll,plugins?.Keys,s=>Log.LogWarning(s));
        if(SceneWarning!=null)Log.LogWarning("温室场景已停用。"+SceneWarning);
        // These patches work independently of the scene. Keep the native gym
        // recipe list and the market previews usable on a layout conflict.
        string graphics="Auto";
        try{
            graphics=Config.Bind("Performance","Graphics","Auto",
                "Auto, Low or Full. Auto uses Low with up to 4 GB VRAM or 16 GB RAM. Restart to apply.").Value;
        }catch(Exception ex){Log.LogWarning("Graphics setting unavailable: "+ex.Message);}
        RenderBudget.Select(graphics);
        GymFilter.Install();
        KitchenIngredients.Install();
        BorschtSearch.Install();
        AddComponent<CorridorDriver>();
    }
}

public sealed class CorridorDriver : MonoBehaviour {
    public CorridorDriver(IntPtr ptr):base(ptr){}
    private float checkAt;
    private Room room,preparing;
    private GameObject wall;
    private int previous,stable;
    private bool failed,notified;
    private string conflict;
    private IRoomProvider provider;
    private bool connected,annexFailed;
    private GameObject style;
    private Transform Style(Scene scene){
        if(style!=null && style.scene.handle==scene.handle)return style.transform;
        style=null;
        foreach(var obj in scene.GetRootGameObjects())if(obj!=null && obj.name=="STYLE"){style=obj;break;}
        return style==null?null:style.transform;
    }
    // Fika may load after this plugin. Read its registration on the first
    // driver tick, after BepInEx has finished loading both plugins.
    private static bool? fika;
    private static bool FikaLoaded=>fika??=IL2CPPChainloader.Instance?.Plugins.ContainsKey("com.fika.core")==true;
    internal static bool OtherWorld(){
        // Fika can keep a dormant bunker loaded between worlds. Wait for
        // the local hideout world before opening or updating that bunker.
        if(!Comfort.Common.Singleton<EFT.GameWorld>.Instantiated)return FikaLoaded;
        var world=Comfort.Common.Singleton<EFT.GameWorld>.Instance;
        if(world==null)return true;
        if(world.TryCast<global::HideoutGameWorld>()!=null){
            // Each interop read copies the string. Keep this check local to the current frame.
            var location=world.LocationId;
            return !string.IsNullOrEmpty(location) && location!="hideout";
        }
        // On EFT 48982 Fika 3.0.0 creates a plain ClientLocalGameWorld here.
        // Its raid hosts and clients are subclasses, so TryCast is too broad.
        if(!FikaLoaded || !Comfort.Common.Singleton<HideoutRepresentation>.Instantiated ||
           world.GetIl2CppType().Pointer!=Il2CppInterop.Runtime.Il2CppType.Of<global::ClientLocalGameWorld>().Pointer ||
           world.LocationId!="hideout")return true;
        var player=world.MainPlayer;
        return player==null || player.TryCast<EFT.HideoutPlayer>()==null || player.GameWorld!=world;
    }
    private Transform FindShell(Scene scene){
        if(wall==null || wall.scene.handle!=scene.handle){
            wall=null;
            foreach(var candidate in scene.GetRootGameObjects()){
                if(candidate!=null && candidate.name=="22_emergency_wall"){wall=candidate;break;}
            }
        }
        return wall!=null && wall.activeInHierarchy
            ?wall.transform.Find("level6/immediate_enable/Basement_Room"):null;
    }
    public void Update(){
        try{
            // Item inspection and LateUpdate's food models also work in raids.
            TomatoPack.Poll();
            float now=Time.unscaledTime;
            bool due=now>=checkAt;
            if(!due && room==null && preparing==null)return;
            if(due){checkAt=now+.65f;MealInHands.Observe();}
            if(!connected){provider=HeRooms.Connect();connected=true;}
            // During HE streaming a real bunker and even its representation
            // can exist before the player world. Never build in that gap.
            if(OtherWorld() || provider?.RaidCopy==true ||
               ((provider!=null || Plugin.SceneWarning==ReleaseGuard.Extension) &&
                (!Comfort.Common.Singleton<EFT.GameWorld>.Instantiated ||
                 !Comfort.Common.Singleton<HideoutRepresentation>.Instantiated))){
                LeaveHideout();
                return;
            }
            if((room!=null && !room.Alive) || (preparing!=null && !preparing.ShellActive)){
                LeaveHideout();
                return;
            }
            room?.Frame();
            preparing?.PumpSurfaces();
            if(!due)return;
            if(Ui.Refresh())room?.RefreshLanguage();
            if(room!=null && provider==null){room.Poll();return;}
            var scene=SceneManager.GetSceneByName("bunker_2");
            if(!scene.IsValid() || !scene.isLoaded){LeaveHideout();return;}
            string warning=conflict??Plugin.SceneWarning;
            if(warning!=null && warning!=ReleaseGuard.Extension){
                if(!notified)NotifyConflict(warning);
                return;
            }
            FarmLayout layout=default;
            if(provider!=null || warning==ReleaseGuard.Extension){
                var fallback=Style(scene);
                if(fallback==null || !fallback.gameObject.activeInHierarchy){LeaveHideout();return;}
                layout=annexFailed ? new(FarmPlace.Conflict,fallback) :
                    provider?.Resolve(scene,fallback)??new(FarmPlace.Unavailable,fallback);
                if(provider?.RaidCopy==true || OtherWorld()){LeaveHideout();return;}
            }
            if(layout.Place==FarmPlace.Corridor)layout=new(FarmPlace.Corridor,FindShell(scene));
            var shell=layout.Anchor;
            if(room!=null){
                if(room.Layout.Same(layout)){room.Poll();return;}
                if(room.BusyForLayout){room.Poll();return;}
                ResetRoom();stable=previous=0;return;
            }
            if(preparing!=null && !preparing.Layout.Same(layout))CancelPreparation();
            if(shell==null || !shell.gameObject.activeInHierarchy){
                stable=previous=0;failed=false;return;
            }
            int id=shell.GetInstanceID();
            if(previous!=id){previous=id;failed=false;stable=0;}
            if(failed || ++stable<2)return;
            if(!layout.Physical){
                room=new Room(shell,layout);room.OpenBoardOnly();room.Poll();return;
            }
            if(preparing==null){
                preparing=new Room(shell,layout);
                preparing.StartSurfaces();
            }
            if(stable<4 || preparing.Preparing)return;
            if(layout.Annex){
                room=preparing;preparing=null;room.OpenAnnex();
            }else{
                conflict=Room.CheckLayout(scene,out var gym,out var roomStyle);
                if(provider==null && IL2CPPChainloader.Instance?.Plugins.ContainsKey(ReleaseGuard.ExtensionId)==true)
                    conflict=ReleaseGuard.Extension;
                if(conflict!=null){
                    CancelPreparation();
                    Plugin.Journal.LogWarning("[Farm layout] "+conflict);
                    if(conflict!=ReleaseGuard.Extension)NotifyConflict(conflict);
                    return;
                }
                room=preparing;preparing=null;
                room.Open(gym,roomStyle);
            }
            Plugin.Journal.LogInfo("[Farm layout] active="+layout.Place+" scene="+scene.handle+" anchor="+id);
            room.Poll();
        }catch(Exception e){
            Plugin.Journal.LogError("温室场景初始化或更新失败，正在恢复原场景。请检查客户端资源和藏身处改造模组。"+e);
            if(room?.Layout.Annex==true || preparing?.Layout.Annex==true)annexFailed=true;
            failed=true;checkAt=Time.unscaledTime+3;
            ResetRoom();
        }
    }

    // Leaving the overview can keep the entire bunker loaded. Follow the
    // game's existing UI registration even while the screen is disabled.
    // Do not search a loaded scene for an inactive (or not yet created) UI.
    internal static HideoutScreenOverlay CurrentOverlay(){
        if(!CommonUI.Instantiated)return null;
        var ui=CommonUI.Instance;
        return ui==null?null:ui.HideoutScreenOverlay;
    }
    private void NotifyConflict(string warning){
        checkAt=Time.unscaledTime+3;
        try{
            var screen=CurrentOverlay();
            if(screen==null||!screen.isActiveAndEnabled||screen._hideoutRear==null)return;
            notified=true;
            N.NotificationManager.DisplayMessageNotification(Ui.Disabled+Ui.Conflict(warning),iconType:N.ENotificationIconType.Hideout);
        }catch(Exception e){
            notified=true;
            Plugin.Journal.LogWarning("温室提示未显示。"+e.GetBaseException().Message);
        }
    }
    private void CancelPreparation(){
        var old=preparing;preparing=null;
        old?.CancelSurfaces();
    }
    private void LeaveHideout(){
        wall=style=null;annexFailed=false;provider?.Forget();previous=stable=0;failed=false;
        if(room!=null || preparing!=null)ResetRoom();
    }
    private void ResetRoom(){
        CancelPreparation();
        ModelAssets.Clear();
        var old=room;room=null;
        try{old?.Dispose();}catch(Exception e){Plugin.Journal.LogWarning("Scene disposal: "+e.Message);}
    }
    public void LateUpdate()=>MealInHands.Tick();
    public void OnDisable(){MealInHands.Shutdown();TomatoPack.Clear();LeaveHideout();}
    public void OnDestroy(){
        MealInHands.Shutdown();
        TomatoPack.Clear();
        ResetRoom();
    }
}
