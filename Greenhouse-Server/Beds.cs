using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums.Hideout;
using SPTarkov.Server.Core.Models.Eft.Hideout;

namespace Norvinsk.Harvest;

// Native production is keyed by recipeId. Never share an ID across two beds,
// not even when both are growing the same variety at the same time.
internal sealed record Planting(int Slot, int Crop, int Batch, int Hours, int Yield, bool Gold = false)
{
    internal MongoId Id { get; } = new(Gold
        ? $"67670000000000000009{Slot}{Crop:D2}{Batch}"
        : Slot == 0 && Crop == 0
        ? $"67670000000000000000008{Batch}"
        : $"67670000000000000008{Slot}{Crop:D2}{Batch}");
    internal int Units => Gold ? Yield * 2 : Yield;
    internal int Seconds => Hours * (Gold ? 1800 : 3600);
    internal bool Hydro => Slot >= 4;

    internal IEnumerable<string> Inputs()
    {
        if (Batch == 1) yield return Produce.SeedFor(Crop);
        yield return TomatoBed.Water;
        yield return Hydro ? Produce.Nutrient : Produce.Medium;
        if (Gold) yield return Produce.Gold;
    }

    internal HideoutProduction Recipe()
    {
        List<Requirement> cost = [new() { Type = "Area", AreaType = (int)HideoutAreas.Gym, RequiredLevel = 1 }];
        foreach (string id in Inputs())
            cost.Add(new() { Type = "Item", TemplateId = id, Count = 1, IsFunctional = false,
                IsEncoded = false, IsSpawnedInSession = false });
        return new()
        {
            Id = Id, AreaType = HideoutAreas.Gym, Requirements = cost, EndProduct = Produce.Harvested(Crop),
            ProductionTime = Seconds, Count = Units, NeedFuelForAllProductionTime = true,
            Continuous = false, ProductionLimitCount = 0, Locked = false, IsEncoded = false, IsCodeProduction = false
        };
    }

    // One source portion, even in a bumper harvest. A single ordinary cabbage
    // leaves nothing to eat. Lettuce retains two portions. Only one packet
    // of G-02 can occur in the checked cost for this particular recipe.
    internal (int Fresh, int Choice, int Seed) Split(bool tended, bool seeds)
    {
        int fresh = Units - (seeds ? 1 : 0);
        int choice = Math.Min(fresh, (Gold ? 1 : 0) + (tended ? 1 : 0));
        return (fresh, choice, seeds ? Propagation.Count(Crop) : 0);
    }
    internal IEnumerable<string> Output(bool tended, bool seeds, bool legacyBaked = false)
    {
        var portion = Split(tended, seeds);
        for (int i = 0; i < portion.Fresh; i++)
            yield return i < portion.Choice ? Produce.Food(Crop, true) :
                legacyBaked ? Produce.Food(Crop, false) : Produce.Harvested(Crop);
        for (int i = 0; i < portion.Seed; i++) yield return Produce.SeedFor(Crop);
    }
}

internal static partial class TomatoBed
{
    internal const int Slots = 6;
    private static IEnumerable<Planting> Build()
    {
        for (int slot = 0; slot < 4; slot++)
        {
            yield return new(slot, 0, 1, 6, 2);
            yield return new(slot, 0, 2, 4, 2);
            yield return new(slot, 0, 3, 4, 2);
            yield return new(slot, 1, 1, 5, 2);
            yield return new(slot, 2, 1, 7, 1);
            yield return new(slot, 3, 1, 6, 3);
            yield return new(slot, 4, 1, 4, 2);
            yield return new(slot, 5, 1, 5, 2);
            yield return new(slot, 6, 1, 3, 3);
        }
        yield return new(4, 7, 1, 4, 3);
        yield return new(5, 8, 1, 5, 2);
        yield return new(5, 8, 2, 4, 2);
    }

    // Independent recipe IDs let the native handover, timer, saved order and
    // production row agree. The flag is never stored on an area or on a player.
    private static readonly Planting[] Standard = Build().ToArray();
    private static readonly Dictionary<MongoId,Planting> Boosted = Standard.Where(x=>!x.Hydro)
        .ToDictionary(x=>x.Id, x=>new Planting(x.Slot,x.Crop,x.Batch,x.Hours,x.Yield,true));
    internal static readonly Planting[] Plans = Standard.Concat(Boosted.Values).ToArray();
    private static readonly Dictionary<MongoId, Planting> ById = Plans.ToDictionary(x => x.Id);
    private static readonly Dictionary<string, Planting> ByKey = Plans.ToDictionary(x => x.Id.ToString());
    private static readonly Planting[][] PerBed = Enumerable.Range(0, Slots)
        .Select(s => Plans.Where(x => x.Slot == s).ToArray()).ToArray();
    internal static readonly MongoId[] Recipes = Plans.Select(x => x.Id).ToArray();
    internal static readonly object[] Schemes = Standard.Select(x =>
        new { slot = x.Slot, crop = x.Crop, batch = x.Batch, recipe = x.Id.ToString(),
            goldRecipe = Boosted.GetValueOrDefault(x.Id)?.Id.ToString(), units = x.Yield }).ToArray();

    internal static Planting? Plan(MongoId id) => ById.GetValueOrDefault(id);
    internal static Production? Lot(PmcData p, int slot)
    {
        if (p.Hideout?.Production is not { } production || (uint)slot >= Slots) return null;
        foreach (var plan in PerBed[slot])
            if (production.GetValueOrDefault(plan.Id) is { SptIsComplete: not true } x && x.RecipeId == plan.Id)
                return x;
        return null;
    }

    // The native LastRecipe belongs to the whole gym and changes on every harvest.
    // Freeze its 0.7 value before the first native take, even if it is on H1/H2.
    // Active legacy production, care, seed choice and clock cursor stay untouched.
    internal static void Migrate(BotHideoutArea area)
    {
        const string first = "gh08Last0";
        if (area.ExtensionData.ContainsKey(first)) return;
        var old = area.LastRecipe is MongoId id ? Plan(id) : null;
        area.ExtensionData[first] = old is { Slot: 0, Crop: 0 } ? old.Id.ToString() : "";
    }

    internal static Planting? Continuation(PmcData p, int slot)
    {
        if (Area(p) is not { } area || (uint)slot >= Slots) return null;
        Migrate(area);
        var last = ByKey.GetValueOrDefault(area.ExtensionData.GetValueOrDefault($"gh08Last{slot}")?.ToString() ?? "");
        if (last == null || last.Slot != slot) return null;
        return PerBed[slot].FirstOrDefault(x => !x.Gold && x.Crop == last.Crop && x.Batch == last.Batch + 1);
    }

    // Called only after the native stash operation marked the lot complete.
    // EventOutputHolder may remove the production immediately after this call.
    internal static void Commit(BotHideoutArea area, Production lot)
    {
        if (lot.SptIsComplete != true || Plan(lot.RecipeId) is not { } done) return;
        area.ExtensionData[$"gh08Last{done.Slot}"] = done.Id.ToString();
        area.ExtensionData[$"gh08Picked{done.Slot}"] = lot.StartTimestamp ?? 0L;
    }

    internal static object Snapshot(PmcData p, int slot)
    {
        var lot = Lot(p, slot);
        var plan = lot == null ? Continuation(p, slot) : Plan(lot.RecipeId);
        var active = lot != null ? plan : null;
        bool tended = lot != null && Flag(lot, Care);
        var picked = active?.Split(tended, false) ?? default;
        var saved = active?.Split(tended, true) ?? default;
        return new
        {
            gold = active?.Gold ?? false, units = picked.Fresh, choice = picked.Choice,
            savedUnits = saved.Fresh, savedChoice = saved.Choice, packets = saved.Seed,
            slot, crop = plan?.Crop ?? -1, next = plan?.Batch ?? 1, batch = lot == null ? 0 : plan!.Batch,
            recipe = lot?.RecipeId.ToString() ?? "", started = lot?.StartTimestamp ?? 0L,
            elapsed = (int)(lot?.Progress ?? 0), total = lot?.ProductionTime ?? 0,
            legacyPotato = lot != null && plan?.Crop == 3 && !Flag(lot, RawHarvest),
            tended, ready = lot != null && Ripe(lot)
        };
    }
}