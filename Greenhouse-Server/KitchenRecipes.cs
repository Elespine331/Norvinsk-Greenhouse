using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Enums.Hideout;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Norvinsk.Harvest;

// The nutrition unit already handles crafting level, duration, handover, skill gain,
// carry-over, cancellation and receipt. Every plan uses one whole unit of each input.
internal sealed record KitchenPlan(string Number, string Product, int Level, int Minutes, int Servings,
    params string[] Ingredients)
{
    internal bool Bench { get; init; }
    internal bool Retired => Number is "302" or "303";
    internal bool AcceptsBothGrades => Number is "201" or "202" or "203" or "204" or "205" or "206" or "207"
        or "208" or "209" or "210" or "211" or "304" or "306";
    internal HideoutAreas Area => Bench ? HideoutAreas.Gym : HideoutAreas.Kitchen;
    internal MongoId Id { get; } = new("676900000000000000000" + Number);
}

internal static class KitchenRecipes
{
    private const string Rye = "57347d3d245977448f7b7f61";
    private const string Biscuit = "5448ff904bdc2d6f028b456e";
    private const string Herring = "57347d9c245977448b40fa85";
    private const string InstantNoodles = "656df4fec921ad01000481a2";
    private const string Jerky = "65815f0e647e3d7246384e14";
    private const string Peas = "57347d692459774491567cf1";
    private const string Sausage = "635a758bfefc88a93f021b8a";
    private const string CannedBeef = "57347d7224597744596b4e72";
    private const string CondensedMilk = "5734773724597737fd047c14";

    private static string Crop(int index, bool selected = false) => Produce.Food(index, selected);
    // Match only a dish's ingredient slots. Never change the template of the
    // actual stash item handed to SPT, or treat a raw potato as a baked one.
    private static readonly Dictionary<MongoId, MongoId> OrdinaryByChoice = Enumerable.Range(0, Produce.Count)
        .ToDictionary(i => (MongoId)Crop(i, true), i => (MongoId)Crop(i));
    private static readonly MongoId ChoicePotato = Crop(3, true);

    internal static MongoId Ingredient(KitchenPlan plan, MongoId template)
    {
        // Only the garlic skillet can take a choice potato in its raw potato slot.
        if (plan.Number == "208" && template == ChoicePotato) return Produce.RawPotato;
        return plan.AcceptsBothGrades && OrdinaryByChoice.TryGetValue(template, out var ordinary) ? ordinary : template;
    }

    internal static readonly KitchenPlan[] Plans =
    [
        new("201", KitchenCatalog.Salad, 1, 11, 2, Crop(0), Crop(7), Crop(8), Rye),
        new("202", KitchenCatalog.Crackers, 1, 8, 2, Crop(6), Biscuit, Herring),
        new("203", KitchenCatalog.Noodles, 1, 13, 2, Crop(0), InstantNoodles, Jerky),
        new("204", KitchenCatalog.Beets, 2, 16, 2, Crop(1), Crop(3), Peas),
        new("205", KitchenCatalog.Cabbage, 2, 24, 3, Crop(2), Crop(5), Sausage),
        new("206", KitchenCatalog.Stew, 3, 32, 3, Crop(3), Crop(4), Crop(5), CannedBeef),
        new("207", KitchenCatalog.Borscht, 3, 40, 3, Crop(1), Crop(2), Crop(6), CannedBeef),
        new("208", KitchenCatalog.Potatoes, 1, 14, 3, Produce.RawPotato, Crop(9), Crop(5)),
        new("209", KitchenCatalog.Pickles, 1, 12, 2, Crop(10), Crop(8), Crop(6)),
        new("210", KitchenCatalog.Lecho, 2, 24, 3, Crop(11), Crop(0), Crop(5)),
        new("211", KitchenCatalog.Dessert, 3, 10, 2, Crop(12), CondensedMilk),
        new("304", KitchenCatalog.Beets, 2, 16, 2, Crop(1), Produce.RawPotato, Peas),
        new("306", KitchenCatalog.Stew, 3, 32, 3, Produce.RawPotato, Crop(4), Crop(5), CannedBeef),
        // Existing crafts still need their original recipe for timing and collection.
        new("302", KitchenCatalog.Crackers, 1, 6, 2, Crop(6, true), Biscuit, Herring),
        new("303", KitchenCatalog.Noodles, 1, 10, 2, Crop(0, true), InstantNoodles, Jerky),
        new("410", Crop(3), 1, 10, 1, Produce.RawPotato),
        new("401", Produce.SeedFor(0), 1, 5, Propagation.Count(0), Crop(0)),
        new("402", Produce.SeedFor(8), 1, 5, Propagation.Count(8), Crop(8))
    ];
    private static readonly Dictionary<MongoId, KitchenPlan> Index = Plans.Concat(Propagation.Plans).ToDictionary(p => p.Id);
    internal static KitchenPlan? Get(MongoId id) => Index.GetValueOrDefault(id);

    internal static HideoutProduction Recipe(KitchenPlan plan)
    {
        List<Requirement> cost = [new() {
            Type = "Area", AreaType = (int)plan.Area, RequiredLevel = plan.Level
        }];
        foreach (string id in plan.Ingredients)
            cost.Add(new() { Type = "Item", TemplateId = id, Count = 1,
                IsFunctional = false, IsEncoded = false, IsSpawnedInSession = false });
        return new()
        {
            Id = plan.Id, AreaType = plan.Area, Requirements = cost, EndProduct = plan.Product,
            ProductionTime = plan.Minutes * 60,
            Count = plan.Servings, NeedFuelForAllProductionTime = plan.Bench,
            Continuous = false, ProductionLimitCount = 0, Locked = false, IsEncoded = false, IsCodeProduction = false
        };
    }
}

[Injectable(typePriority: OnLoadOrder.Preload + 81)]
public sealed class KitchenLoad(HideoutTable hideout, TemplateTable templates, ISptLogger<KitchenLoad> log) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var all = hideout.Production.Recipes;
        if (all.Any(r => KitchenRecipes.Get(r.Id) != null))
            throw new InvalidOperationException("A greenhouse kitchen recipe ID is already in use");
        foreach (var plan in KitchenRecipes.Plans.Concat(Propagation.Plans))
        {
            if (!templates.Items.ContainsKey(plan.Product) || plan.Ingredients.Any(id => !templates.Items.ContainsKey(id))
                || plan.Ingredients.Distinct().Count() != plan.Ingredients.Length)
                throw new InvalidOperationException($"Invalid nutrition unit recipe {plan.Id}");
        }
        all.AddRange(KitchenRecipes.Plans.Select(KitchenRecipes.Recipe));
        all.AddRange(Propagation.Plans.Select(KitchenRecipes.Recipe));
        new KitchenStartPatch().Enable();
        new KitchenContinuousPatch().Enable();
        new KitchenTakePatch().Enable();
        log.Info($"[Norvinsk Greenhouse] {ProduceRegistration.DishCount} dishes and {Propagation.Plans.Length} propagation recipes ready.");
        return Task.CompletedTask;
    }
}
