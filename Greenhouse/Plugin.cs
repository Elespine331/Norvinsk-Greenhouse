using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using EFT.Hideout;
using UnityEngine;
using N=EFT.Communications;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

[BepInPlugin(Id,"Elespine233-NorvinskGreenhouse",ReleaseVersion)]
public sealed class Plugin : BasePlugin {
    internal const string Id="com.elespine233.norvinskgreenhouse";
    internal const string ReleaseVersion="0.10.4";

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
        GymFilter.Install();
        KitchenIngredients.Install();
        BorschtSearch.Install();
        AddComponent<CorridorDriver>();
    }
}

public sealed class CorridorDriver : MonoBehaviour {
    public CorridorDriver(IntPtr ptr):base(ptr){}
    private float checkAt;
    private Room room;
    private int previous,stable;
    private bool failed,notified;
    private string conflict;
    public void Update(){
        try{
            if(room!=null && room.Alive)room.Frame();
            TomatoPack.Poll();
            if(Time.unscaledTime<checkAt)return;
            string warning=conflict??Plugin.SceneWarning;
            if(warning!=null){
                if(!notified)NotifyConflict(warning);
                return;
            }
            checkAt=Time.unscaledTime+.65f;
            if(room!=null){
                if(!room.Alive){ResetRoom();stable=0;return;}
                room.Poll();return;
            }
            var wall=GameObject.Find("22_emergency_wall");
            var shell=wall==null?null:wall.transform.Find("level6/immediate_enable/Basement_Room");
            if(shell==null || !shell.gameObject.activeInHierarchy){
                stable=previous=0;failed=false;return;
            }
            int id=shell.GetInstanceID();
            if(previous!=id){previous=id;failed=false;stable=0;}
            if(failed || ++stable<4)return;
            var scene=shell.gameObject.scene;
            if(!scene.name.Contains("bunker",StringComparison.OrdinalIgnoreCase))return;
            // Other plugins may have loaded after us. Check the registry and
            // existing room roots once, before touching a wall or gym prop.
            if(IL2CPPChainloader.Instance?.Plugins.ContainsKey(ReleaseGuard.ExtensionId)==true)
                conflict=ReleaseGuard.Extension;
            else conflict=Room.ExistingOwner(scene);
            if(conflict!=null){
                Plugin.Journal.LogWarning("温室场景已停用。"+conflict);
                NotifyConflict(conflict);return;
            }
            room=new Room(shell);
            room.Open();
            room.Poll();
        }catch(Exception e){
            Plugin.Journal.LogError("温室场景初始化或更新失败，正在恢复原场景。请检查客户端资源和藏身处改造模组。"+e);
            failed=true;checkAt=Time.unscaledTime+3;
            ResetRoom();
        }
    }

    private void NotifyConflict(string warning){
        checkAt=Time.unscaledTime+3;
        try{
            var screen=Obj.FindObjectOfType<HideoutScreenOverlay>();
            if(screen==null||!screen.isActiveAndEnabled||screen._hideoutRear==null)return;
            notified=true;
            N.NotificationManager.DisplayMessageNotification("温室场景已停用。"+warning,iconType:N.ENotificationIconType.Hideout);
        }catch(Exception e){
            notified=true;
            Plugin.Journal.LogWarning("温室提示未显示。"+e.GetBaseException().Message);
        }
    }
    private void ResetRoom(){
        var old=room;room=null;
        try{old?.Dispose();}catch(Exception e){Plugin.Journal.LogWarning("Scene disposal: "+e.Message);}
    }
    public void LateUpdate()=>MealInHands.Tick();
    public void OnDisable()=>MealInHands.Clear();
    public void OnDestroy(){
        MealInHands.Clear();
        ResetRoom();
    }
}
