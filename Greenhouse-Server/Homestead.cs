using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Enums.Hideout;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Utils;

namespace Norvinsk.Harvest;

// The native producer is used only for its handover dialog and inventory event.
// No alternate hideout area type, fake reward, active production or character-wide timer.
internal sealed record Prerequisite(int Type, int Need);
internal sealed record BuildingPart(string Template, int Count);
internal sealed record WorkOrder(int Target,int Seconds,Prerequisite[] Areas,BuildingPart[] Materials)
{
    internal MongoId Id { get; } = new($"67690000000000000000060{Target}");
    internal HideoutProduction Handover()
    {
        List<Requirement> costs = [new(){Type="Area",AreaType=(int)HideoutAreas.Gym,RequiredLevel=1}];
        foreach (var part in Materials)
            costs.Add(new(){Type="Item",TemplateId=part.Template,Count=part.Count,IsFunctional=false,
                IsEncoded=false,IsSpawnedInSession=false});
        // The game requires a valid item for scheme loading. This is never produced.
        return new(){Id=Id,AreaType=HideoutAreas.Gym,EndProduct=Materials[0].Template,Count=1,
            Requirements=costs,ProductionTime=Seconds,NeedFuelForAllProductionTime=false,
            Continuous=false,ProductionLimitCount=0,Locked=false,IsEncoded=false,IsCodeProduction=false};
    }
}
internal static class Homestead
{
    internal static readonly WorkOrder[] Plans =
    [
        new(1, 3600, [new(22,6), new(23,1), new(4,1), new(8,1)],
        [
            new("590c2e1186f77425357b6124", 1), // 一套工具
            new("61bf7b6302b3924be92fa8c3", 3), // 金属零件
            new("57347c5b245977448d35f6e1", 3), // 螺栓
            new("57347c77245977448d35f6e2", 3), // 螺母
            new("5d1b392c86f77425243e98fe", 2), // 电灯泡
            new("59e35cbb86f7741778269d83", 2), // 波纹软管
            new("57347c1124597737fb1379e3", 1), // 管道胶带
        ]),
        new(2, 14400, [new(10,2), new(6,2)],
        [
            new("5d1b2fa286f77425227d1674", 1), // 电动马达
            new("5d1b327086f7742525194449", 1), // 压力表
            new("59e35cbb86f7741778269d83", 4), // 波纹软管
            new("5d1b313086f77425227d1678", 3), // 相位控制继电器
            new("5c06779c86f77426e00dd782", 5), // 电线
            new("590c2e1186f77425357b6124", 1), // 一套工具
            new("590c346786f77423e50ed342", 1), // Xenomorph发泡密封胶
        ]),
        new(3, 43200, [new(4,2), new(15,3), new(7,2), new(8,2)],
        [
            new("5d0375ff86f774186372f685", 2), // 军用电缆
            new("590a3b0486f7743954552bdb", 4), // 印制电路板
            new("5d1b39a386f774252339976f", 4), // 硅胶管
            new("590a3d9c86f774385926e510", 4), // 紫外线灯泡
            new("57347c2e24597744902c94a1", 2), // 供电单元
            new("619cc01e0a7c3a1a2731940c", 3), // 医疗工具
            new("590c639286f774151567fa95", 1), // 技术指导文件
            new("5d1b32c186f774252167a530", 1), // 模拟温度计
        ])
    ];
    internal static readonly Dictionary<MongoId,WorkOrder> Orders=Plans.ToDictionary(x=>x.Id);
    internal static InventoryHelper Inventory=null!;
    private const string Tier="gh10Level", End="gh10Finish";
    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    internal static int Minimum(int slot)=>slot switch{0 or 1=>1,2 or 3=>2,4 or 5=>3,_=>int.MaxValue};

    // Only use these fields in the greenhouse namespace. Never touch the gym's
    // native level, construction time, bonuses, workout state or interactions.
    private static long Read(BotHideoutArea area,string field)
    {
        if(!area.ExtensionData.TryGetValue(field,out var value))return 0;
        return long.TryParse(value?.ToString(),out long n)?n:-1;
    }

    // Call under TomatoBed.Gate. A late refresh can finish exactly one paid job.
    // Old 0.9 timers and retained plants stay usable, without inspecting stash contents.
    private static (int Level,long Finish) Resolve(PmcData p,long now)
    {
        if(TomatoBed.Area(p) is not { } area)return (0,0);
        if(!area.ExtensionData.ContainsKey(Tier))
        {
            int keep=Propagation.Occupied(p)?3:0;
            for(int slot=TomatoBed.Slots-1;slot>=0 && keep<Minimum(slot);slot--)
                if(TomatoBed.Lot(p,slot)!=null || TomatoBed.Continuation(p,slot)!=null)
                    keep=Minimum(slot);
            area.ExtensionData[Tier]=keep;
            return (keep,0);
        }
        long stored=Read(area,Tier), end=Read(area,End);
        if(stored is <0 or >3 || end<0 || (stored==3 && end!=0))return (0,-1);
        int level=(int)stored;
        if(end>0 && end<=now)
        {
            area.ExtensionData[Tier]=++level;
            area.ExtensionData.Remove(End);
            end=0;
        }
        return (level,end);
    }
    internal static int Level(PmcData p)=>Resolve(p,Now).Level;
    private static int Existing(PmcData p,int type)=>
        p.Hideout?.Areas?.FirstOrDefault(a=>(int)a.Type==type)?.Level??0;

    // All building components are single non-stackable, childless barter items.
    // Ignore equipped gear and any nested source outside the main stash.
    private static bool Unit(Item item)=>item.Upd?.StackObjectsCount is null or 1;
    private static Dictionary<MongoId,int> Available(PmcData p,WorkOrder plan)
    {
        var count=plan.Materials.ToDictionary(x=>(MongoId)x.Template,_=>0);
        if(p.Inventory?.Items is not {} list || p.Inventory.Stash is not MongoId root || root.IsEmpty)return count;
        var items=list.ToArray();
        var parents=new Dictionary<string,string?>(items.Length);
        var occupied=new HashSet<string>();
        foreach(var it in items)
        {
            parents[it.Id.ToString()]=it.ParentId;
            if(it.ParentId!=null)occupied.Add(it.ParentId);
        }
        string stash=root.ToString();
        foreach(var it in items)
        {
            if(!count.ContainsKey(it.Template)||!Unit(it)||occupied.Contains(it.Id.ToString()))continue;
            var id=it.ParentId;
            for(int i=0;i<32 && !string.IsNullOrEmpty(id);i++)
            {
                if(id==stash){count[it.Template]++;break;}
                if(!parents.TryGetValue(id,out id))break;
            }
        }
        return count;
    }

    internal static object Snapshot(PmcData p,bool panel)
    {
        long now=Now;
        var (level,finish)=Resolve(p,now);
        var plan=level<3?Plans[level]:null;
        var tally=plan!=null && panel && finish==0?Available(p,plan):null;
        return new {
            level,finish,now,next=plan?.Target??0,seconds=plan?.Seconds??0,recipe=plan?.Id.ToString()??"",
            areas=plan?.Areas.Select(r=>new{type=r.Type,need=r.Need,have=Existing(p,r.Type)}).ToArray()??[],
            materials=plan?.Materials.Select(r=>new{tpl=r.Template,count=r.Count,have=tally?[r.Template]??-1}).ToArray()??[]
        };
    }

    internal static ItemEventRouterResponse Start(PmcData p,HideoutSingleProductionStartRequestData req,
        MongoId session,WorkOrder job)
    {
        var (level,end)=Resolve(p,Now);
        if(end!=0 || job.Target!=level+1)
            return TomatoBed.Fail(session,"温室施工状态已变化，请刷新");
        if(TomatoBed.Area(p) is not {Level:>=1} area || Existing(p,22)<6 ||
            job.Areas.Any(x=>Existing(p,x.Type)<x.Need))
            return TomatoBed.Fail(session,"温室前置设施尚未就绪");
        if(p.Inventory?.Items is not {} stash || req.Items?.Count!=job.Materials.Sum(x=>x.Count) ||
            req.Tools?.Count>0)return TomatoBed.Fail(session,"请核对温室建造材料数量");
        var left=job.Materials.ToDictionary(x=>(MongoId)x.Template,x=>x.Count);
        var selected=new HashSet<MongoId>();
        foreach(var part in req.Items)
        {
            if(part==null || part.Count!=1 || part.Id.IsEmpty || !selected.Add(part.Id) ||
                stash.Find(x=>x.Id==part.Id) is not {} item || !Unit(item) ||
                !left.TryGetValue(item.Template,out int number)||number<=0 ||
                !TomatoBed.InStash(p,item)||stash.Any(child=>child.ParentId==item.Id.ToString()))
                return TomatoBed.Fail(session,"请核对仓库中的独立建造材料");
            left[item.Template]=number-1;
        }
        if(left.Values.Any(n=>n!=0))return TomatoBed.Fail(session,"温室建造物资不齐");

        return HandOverUnits(p, session, selected, () =>
        {
            area.ExtensionData[Tier]=level;
            area.ExtensionData[End]=Now+job.Seconds;
        });
    }

    // Only validated, unstacked items without children may enter this path.
    // Commit the order after the native inventory has receipted every debit.
    internal static ItemEventRouterResponse HandOverUnits(PmcData p, MongoId session,
        HashSet<MongoId> selected, Action commit)
    {
        var stash=p.Inventory?.Items ?? throw new InvalidOperationException("Missing inventory");
        var output=TomatoBed.Outputs.GetOutput(session);
        var deletes=output.ProfileChanges?[session]?.Items?.DeletedItems ?? throw new InvalidOperationException("Missing item output");
        var previous=deletes.ToList();
        var originals=stash.ToArray();
        var insured=p.InsuredItems?.ToArray();
        try
        {
            foreach(var id in selected)Inventory.RemoveItem(p,id,session,output);
            if(stash.Count+selected.Count!=originals.Length || deletes.Count!=previous.Count+selected.Count ||
                stash.Any(x=>selected.Contains(x.Id)))throw new InvalidOperationException("Incomplete handover");
            commit();
            return output;
        }
        catch
        {
            stash.Clear();stash.AddRange(originals);
            if(insured!=null && p.InsuredItems is {} list){list.Clear();list.AddRange(insured);}
            deletes.Clear();foreach(var old in previous)deletes.Add(old);
            throw;
        }
    }
}
