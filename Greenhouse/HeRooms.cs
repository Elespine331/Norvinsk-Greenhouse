using System.Collections;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreenhouseLab;

// HE 5.0 PR #2 has no public live, hideout-only AddRoom. A server spot with
// built:true is unconditional (also in RaidCopy.Take). Use the exact revision's
// Site + Replan path only after Far exists. No patch, disk spot, build order,
// persistent improvement, raid snapshot entry or RoomReady subscription.
internal sealed class HeRooms : IRoomProvider {
    internal const string Revision="2.0.0+79ac54ecc8fad0b47d8a03086fb6bd9b0ab926ea";
    internal const string Far="6a70e5c0a1b2c3d4e5f60007", Farm="676700000000000000fe5001";
    const BindingFlags Static=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    const BindingFlags Instance=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    // HE 2.0.0 checks a cached AreaScreenSubstrate to distinguish the map
    // from a facility. Our substrate lives only while this facility is open.
    private static FieldInfo overviewScreen;
    internal static Action ShowFacility(EFT.Hideout.AreaScreenSubstrate window){
        var field=overviewScreen;
        if(field==null||window==null)return null;
        try{
            var original=(EFT.Hideout.AreaScreenSubstrate)field.GetValue(null);
            if(original!=null&&original.isActiveAndEnabled)return null;
            field.SetValue(null,window);
            return ()=>{
                try{
                    if(ReferenceEquals(field.GetValue(null),window))
                        field.SetValue(null,original!=null?original:null);
                }catch(Exception e){Log("HE map restore: "+e.GetBaseException().Message);}
            };
        }catch(Exception e){Log("HE map unchanged: "+e.GetBaseException().Message);return null;}
    }
    readonly ConfigEntry<bool> enabled;
    readonly Func<bool> raid, editing;
    readonly Func<string,object> plan;
    readonly FieldInfo ready;
    readonly IList rooms,spots,sites;
    readonly Type siteType,spotType;
    readonly MethodInfo update;
    readonly Action replan;
    readonly Action<GameObject,string> lockIcon;
    readonly bool supported;
    object installed;
    Transform far,frame,shell,farShell;
    int count=-1,roomCount=-1;
    Scene visit;
    bool visited;
    FarmPlace state;
    bool faulted;
    internal static HeRooms Connect(){
        var plugins=IL2CPPChainloader.Instance?.Plugins;
        if(plugins==null || !plugins.TryGetValue(ReleaseGuard.ExtensionId,out var p))return null;
        try {
            if(p.Instance is BasePlugin instance)
                return new HeRooms(instance.GetType().Assembly);
        }catch(Exception e){Log("API unavailable: "+e.GetBaseException().Message);}
        return new HeRooms();
    }
    private HeRooms(){}
    private HeRooms(Assembly a){
        Type T(string name)=>a.GetType("HideoutExtensions."+name,true);
        var ext=T("Extensions");
        // Obtain the negative raid guard before considering any spatial capability.
        raid=ext.GetProperty("InRaidCopy",Static)?.GetMethod?.CreateDelegate<Func<bool>>();
        if(raid==null || a.GetName().Version!=new Version(2,0,0,0) || a.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion!=Revision)return;
        enabled=(ConfigEntry<bool>)T("Plugin").GetField("Enabled",Static).GetValue(null);
        ready=T("Runner").GetField("Ready",Static);
        var api=T("HideoutExtensionsApi");
        lockIcon=api.GetMethod("AddUnmovable",Static)?.CreateDelegate<Action<GameObject,string>>();
        rooms=(IList)api.GetProperty("Rooms").GetValue(null);
        spots=(IList)api.GetProperty("Spots").GetValue(null);
        sites=(IList)ext.GetField("sites",Static).GetValue(null);
        siteType=T("Site");spotType=T("SpotInfo");
        update=siteType.GetMethod("Update",Instance);
        replan=ext.GetMethod("Replan",Static).CreateDelegate<Action>();
        var edit=ext.GetField("PlanEditing",Static)??throw new MissingFieldException("PlanEditing");
        editing=()=>edit.GetValue(null) is true;
        plan=T("FloorPlan").GetMethod("For",Static).CreateDelegate<Func<string,object>>();
        supported=enabled!=null && ready!=null && update!=null && sites!=null && spots!=null && rooms!=null;
        var overview=a.GetType("HideoutExtensions.OverviewIcons")?.GetField("areaScreen",Static);
        if(supported&&overview?.FieldType==typeof(EFT.Hideout.AreaScreenSubstrate)&&!overview.IsInitOnly)
            overviewScreen=overview;
        Log($"HE {Revision}, enabled={enabled?.Value}, API={supported}");
    }
    static void Log(string message)=>Plugin.Journal.LogInfo("[Farm layout] "+message);
    // On a build with no readable copy flag, allow the board only after
    // seeing a positive hideout world. An unloaded map is not evidence.
    public bool RaidCopy=>raid?.Invoke() ?? !Comfort.Common.Singleton<EFT.GameWorld>.Instantiated;
    public void Forget(){
        count=roomCount=-1; visited=false; visit=default; far=frame=shell=farShell=null;
        state=FarmPlace.Waiting; faulted=false;
    }
    static object Get(object obj,string property)=>obj.GetType().GetProperty(property).GetValue(obj);
    static string Id(object spot)=>(string)Get(spot,"Id");
    static bool In(Transform t,Scene scene)=>t!=null && t.gameObject.activeInHierarchy && t.gameObject.scene.handle==scene.handle;
    static bool At(Transform t,Vector3 pos)=>(t.position-pos).sqrMagnitude<.0001f &&
        (t.lossyScale-Vector3.one).sqrMagnitude<.0001f && Quaternion.Angle(t.rotation,Quaternion.identity)<.1f;
    static void Require(bool ok,string message){
        if(!ok)throw new InvalidOperationException(message);
    }
    public FarmLayout Resolve(Scene scene,Transform fallback){
        FarmLayout UiOnly(FarmPlace reason)=>new(reason,fallback,lockIcon);
        if(!supported)return UiOnly(FarmPlace.Unavailable);
        if(!visited || visit.handle!=scene.handle){Forget();visit=scene;visited=true;}
        if(!enabled.Value){
            // HE retains its fixtures until unload when switched off mid-visit.
            if(rooms.Count==0 && spots.Count==0)return new(FarmPlace.Corridor,null);
            return UiOnly(FarmPlace.Conflict);
        }
        if(faulted)return UiOnly(FarmPlace.Conflict);
        if(ready.GetValue(null) is not true || spots.Count==0)return UiOnly(FarmPlace.Unavailable);
        if(RaidCopy || editing())return UiOnly(FarmPlace.Conflict);
        try{
            // The API lists are stable for a visit. HE rebuilds Shell on edits.
            // Count and Unity object lifetimes are the only idle checks.
            if(count!=spots.Count || roomCount!=rooms.Count ||
                state==FarmPlace.Far && (!In(frame,scene)||!In(shell,scene)||!In(far,scene)||!In(farShell,scene))){
                state=Inspect(scene);
                count=spots.Count;roomCount=rooms.Count;
            }
            return state==FarmPlace.Far?new(state,frame,lockIcon):UiOnly(state);
        }catch(Exception e){
            faulted=true;
            Plugin.Journal.LogWarning("[Farm layout] HE management only: "+e.GetBaseException().Message);
            return UiOnly(FarmPlace.Conflict);
        }
    }
    FarmPlace Inspect(Scene scene){
        object from=null;
        foreach(var s in spots){
            var id=Id(s);
            if(id==Farm){Require(ReferenceEquals(s,installed),"occupied room id");continue;}
            var room=Get(s,"Room");
            var lo=(float[])Get(room,"Min");var hi=(float[])Get(room,"Max");
            if(id==Far){
                Require(from==null && Math.Abs(lo[0]-1.6f)<.01f && Math.Abs(lo[1]-29.95f)<.01f &&
                    Math.Abs(hi[0]-14.4f)<.01f && Math.Abs(hi[1]-37)<.01f &&
                    Math.Abs((float)Get(room,"Floor"))<.01f && Math.Abs((float)Get(room,"Height")-3.1f)<.01f,"Far bounds changed");
                from=s;
            }else Require(!(lo[0]<14.59f && hi[0]>1.41f && lo[1]<46.19f && hi[1]>37.01f),"spot overlaps annex: "+id);
        }
        Require(from!=null,"missing Far definition");
        Transform Built(string id){
            foreach(var r in rooms)if(Id(Get(r,"Spot"))==id)return (Transform)Get(r,"Root");
            return null;
        }
        far=Built(Far);
        if(far==null)return FarmPlace.Waiting;
        Require(In(far,scene)&&At(far,new(1.6f,0,29.95f)),"unexpected Far frame");
        Require(plan(Far)==null && plan(Farm)==null,"custom HE floor plan");
        frame=Built(Farm);
        if(frame==null){
            Require((installed==null || !spots.Contains(installed)) && !RaidCopy && !CorridorDriver.OtherWorld(),"stale site or raid");
            Require(Room.AnnexVacant(),"annex volume occupied");
            Register(()=>{frame=Built(Farm);CheckShell(scene);});
        }else CheckShell(scene);
        return FarmPlace.Far;
    }
    void CheckShell(Scene scene){
        Transform ActiveShell(Transform parent){
            // Replan disables old walls before Unity destroys them at frame end.
            for(int i=parent.childCount-1;i>=0;--i){
                var t=parent.GetChild(i);
                if(t.name=="Shell" && In(t,scene))return t;
            }
            return null;
        }
        Require(In(frame,scene)&&At(frame,new(1.6f,0,37.2f)) && frame.parent==far.parent,"missing or moved extension");
        shell=ActiveShell(frame);farShell=ActiveShell(far);
        Require(shell!=null && farShell!=null,"incomplete shell");
    }
    void Register(Action verify){
        const string spec="""
        {"id":"676700000000000000fe5001","name":"Norvinsk Greenhouse","state":"built",
         "room":{"min":[1.6,37.2],"max":[14.4,46],"floor":0,"height":3.2,"style":"hideout","lamps":2},
         "opening":{"from":"6a70e5c0a1b2c3d4e5f60007","position":[11.25,0,37.1],"facing":180}}
        """;
        var spot=System.Text.Json.JsonSerializer.Deserialize(spec,spotType);
        var site=Activator.CreateInstance(siteType,spot);
        update.Invoke(site,null);
        Require(siteType.GetProperty("Phase",Instance).GetValue(site).ToString()=="Built","HE declined spot");
        installed=spot;
        try{
            sites.Add(site);spots.Add(spot);
            replan();
            Require(rooms.Cast<object>().Any(r=>ReferenceEquals(Get(r,"Spot"),spot)),"HE skipped farm");
            verify();
        }catch{
            sites.Remove(site);spots.Remove(spot);installed=null;
            for(int i=rooms.Count-1;i>=0;--i)if(ReferenceEquals(Get(rooms[i],"Spot"),spot))rooms.RemoveAt(i);
            if(siteType.GetField("Room",Instance)?.GetValue(site) is {} partial && Get(partial,"Root") is Transform t && t!=null){
                t.gameObject.SetActive(false);UnityEngine.Object.Destroy(t.gameObject);
            }
            if(!RaidCopy && !CorridorDriver.OtherWorld())replan();
            throw;
        }
    }
}
