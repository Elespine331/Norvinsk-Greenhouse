using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace Norvinsk.Harvest;

// The bench owns one queue alongside the six beds. Keep 401/402 in the
// kitchen so existing saves (including orders already under way) still work.
internal static class Propagation
{
    // One ordinary portion goes to propagation, regardless of the entry point.
    internal static int Count(int crop) => FarmSpecies.SeedCount(crop);
    private static KitchenPlan Recover(int crop)
    {
        var number = FarmSpecies.BenchNumber(crop).ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
        return new KitchenPlan(number, Produce.SeedFor(crop), 1, Produce.Growth(crop).BenchMinutes,
            Count(crop), Produce.Harvested(crop)) { Bench = true };
    }
    internal static readonly KitchenPlan[] Plans = Enumerable.Range(0, Produce.Count).Select(Recover).ToArray();
    internal static readonly HashSet<MongoId> Ids = Plans.Select(plan => plan.Id).ToHashSet();
    private static Production? Lot(PmcData pmc, KitchenPlan plan) =>
        pmc.Hideout?.Production?.GetValueOrDefault(plan.Id) is { SptIsComplete: not true } p &&
        p.RecipeId == plan.Id ? p : null;
    internal static bool Occupied(PmcData pmc) => Plans.Any(x => Lot(pmc,x) != null);
    internal static object[] Snapshot(PmcData pmc, bool includeStock)
    {
        int[] counts = includeStock ? StashCounts.PropagationStock(pmc) : [];
        return Plans.Select((plan,i) =>
        {
            var job = Lot(pmc,plan);
            return (object)new {
                crop=i, recipe=plan.Id.ToString(), count=plan.Servings, minutes=plan.Minutes,
                have=includeStock ? counts[i] : -1, started=job?.StartTimestamp ?? 0L,
                elapsed=(int)(job?.Progress ?? 0), total=job?.ProductionTime ?? 0,
                interrupted=job?.Interrupted == true,
                ready=KitchenGuard.Ready(pmc,plan.Id)
            };
        }).ToArray();
    }
}