using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
namespace Norvinsk.Harvest;

// Panel-only counters. The native picker and the server still recheck every selected item.
// Crop numbers index the planting stock. Soil, nutrient and full water follow.
// Keep G-02 last so the snapshot can send it separately from the stock array.
internal static class StashCounts
{
    private static readonly Dictionary<MongoId,int> Index = Enumerable.Range(0,Produce.Count)
        .Select(Produce.SeedFor).Append(Produce.Medium).Append(Produce.Nutrient).Append(TomatoBed.Water).Append(Produce.Gold)
        .Select((id,i)=>(id,i)).ToDictionary(x=>new MongoId(x.id),x=>x.i);

    private static readonly Dictionary<MongoId,int> ProduceIndex = Enumerable.Range(0,Produce.Count)
        .ToDictionary(i => new MongoId(Produce.Harvested(i)),i => i);
    internal static int[] Read(PmcData p) => Count(p, Index);
    internal static int[] PropagationStock(PmcData p) => Count(p, ProduceIndex);
    private static int[] Count(PmcData p, Dictionary<MongoId,int> index)
    {
        int[] counts=new int[index.Count];
        if(p.Inventory?.Items is not {} source || p.Inventory.Stash is not MongoId root || root.IsEmpty) return counts;
        var items=source.ToArray();
        var parents=new Dictionary<string,string?>(items.Length);
        foreach(var it in items) if(it!=null)parents[it.Id.ToString()]=it.ParentId;
        var stash=root.ToString();
        foreach(var it in items)
        {
            if(it==null || !index.TryGetValue(it.Template,out var n) || it.Upd?.StackObjectsCount is <=0)continue;
            if(it.Template==TomatoBed.Water && it.Upd?.FoodDrink!=null && it.Upd.FoodDrink.HpPercent!=60)continue;
            if(index==ProduceIndex && (it.Upd?.FoodDrink?.HpPercent is <=0 || it.Upd?.StackObjectsCount is not (null or 1)))continue;
            var path=it.ParentId;
            for(int i=0;i<32 && !string.IsNullOrEmpty(path);++i)
            {
                if(path==stash){ ++counts[n];break; }
                if(!parents.TryGetValue(path,out path))break;
            }
        }
        return counts;
    }
}