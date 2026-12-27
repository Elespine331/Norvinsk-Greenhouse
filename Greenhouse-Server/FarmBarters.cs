using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils;

namespace Norvinsk.Harvest;

// Stable root IDs are the keys in SPT's per-profile trader purchase history.
// One independent route per root. Native offers, rewards and item templates stay intact.
internal sealed record FarmExchange(string Number, MongoId Vendor, int Level, MongoId Product,
    string? SuccessQuest, params (string Template, int Count)[] Inputs)
{
    internal MongoId Id { get; } = new("676a00000000000000000" + Number);
    internal MongoId? VanillaRoot { get; set; }
    internal int UnitsPerTrade { get; init; } = 1;
}

internal static class FarmBarters
{
    private const string Tachometer = "5d03784a86f774203e7e0c4d";
    private const string MilitaryCable = "5d0375ff86f774186372f685";
    private const string Cofdm = "5c052f6886f7746b1e3db148";
    private const string Components = "6389c70ca33d8c4cdf4932c6";
    private const string Aesa = "5d03775b86f774203e7e0c4b";
    private const string Vpx = "5c05300686f7746dce784e5d";
    private const string Virtex = "5c05308086f7746b2101e90b";
    private const string GPhoneX = "5c1265fc86f7743f896a21c2";
    private static string Choice(int crop) => Produce.Food(crop, true);

    internal static readonly FarmExchange[] Offers =
    [
        // Reusable textbooks. One soil route and one mixed soil/hydroponic route.
        new("001", Traders.MECHANIC, 3, "6389c8fb46b54c634724d847", null,
            (Choice(1), 3), (Choice(2), 2), (KitchenCatalog.Stew, 3), (KitchenCatalog.Noodles, 4)),
        new("002", Traders.MECHANIC, 3, "6389c92d52123d5dd17f8876", null,
            (Choice(0), 3), (Choice(8), 3), (Choice(7), 3), (KitchenCatalog.Salad, 4), (KitchenCatalog.Cabbage, 3)),

        // Keep three types of raid electronics and the matching vanilla success gate.
        new("003", Traders.MECHANIC, 4, "6389c7f115805221fb410466", "639670029113f06a7c3b2377",
            (Tachometer, 5), (MilitaryCable, 7), (Cofdm, 6), (KitchenCatalog.Salad, 4), (Choice(8), 3)),
        new("004", Traders.MECHANIC, 4, "6389c85357baa773a825b356", "63967028c4a91c5cb76abd81",
            (Components, 20), (Aesa, 8), (Vpx, 8), (Choice(2), 3), (KitchenCatalog.Stew, 6)),
        new("005", Traders.MECHANIC, 4, "6389c7750ef44505c87f5996", "63966fbeea19ac7ed845db2e",
            (Virtex, 3), (GPhoneX, 5), (Vpx, 4), (Choice(0), 3), (KitchenCatalog.Beets, 4)),

        // A field kit, a medical component, and a first filter obtainable entirely from soil.
        new("006", Traders.THERAPIST, 2, "590c657e86f77412b013051d", "5a68665c86f774255929b4c7",
            (Produce.Food(3, false), 1), (Produce.Food(5, false), 1), (KitchenCatalog.Crackers, 1)) { UnitsPerTrade = 2 },
        new("007", Traders.THERAPIST, 2, "5af0534a86f7743b6f354284", null,
            (Produce.Food(4, false), 1), (KitchenCatalog.Noodles, 1)) { UnitsPerTrade = 2 },
        new("008", Traders.JAEGER, 2, TomatoBed.Filter, null,
            (Choice(3), 1), (KitchenCatalog.Beets, 2)) { UnitsPerTrade = 2 }
    ];

    // Look up the real root by merchant, template, LL and quest. The target in the quest's
    // reward is not the assort root. Reject missing/ambiguous gates instead of selling early.
    internal static bool Register(Trader trader, FarmExchange plan)
    {
        var shelf = trader.Assort;
        if (plan.SuccessQuest is { } quest)
        {
            if (trader.QuestAssort?.GetValueOrDefault("success") is not { } success) return false;
            var matches = shelf.Items.Where(x => x.ParentId == "hideout" && x.Template == plan.Product
                && shelf.LoyalLevelItems.GetValueOrDefault(x.Id) == plan.Level
                && success.GetValueOrDefault(x.Id) == (MongoId)quest).ToArray();
            if (matches.Length != 1) return false;
            var source = matches[0].Id;
            plan.VanillaRoot = source;
            foreach (var map in trader.QuestAssort.Values)
                if (map != null && map.TryGetValue(source, out var id)) map.Add(plan.Id, id);
        }

        shelf.Items.Add(new Item {
            Id = plan.Id, Template = plan.Product, ParentId = "hideout", SlotId = "hideout",
            // Same global stock convention as the native LL4 barters. The personal
            // restriction, including its reset, is managed by SPT for this root.
            Upd = new Upd { StackObjectsCount = 980000, UnlimitedCount = true,
                BuyRestrictionMax = 1, BuyRestrictionCurrent = 0 }
        });
        shelf.LoyalLevelItems.Add(plan.Id, plan.Level);
        shelf.BarterScheme.Add(plan.Id, [plan.Inputs.Select(x => new BarterScheme {
            Type = "ItemRequirement", Template = x.Template, Count = x.Count
        }).ToList()]);
        return true;
    }
}

[Injectable(typePriority: OnLoadOrder.Preload + 90)]
public sealed class FarmBarterLoad(TradersTable traders, TemplateTable templates, TraderAssortHelper assort,
    HttpResponseUtil http, ISptLogger<FarmBarterLoad> log) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var plans = FarmBarters.Offers.ToDictionary(p => p.Id);
        foreach (var p in plans.Values)
        {
            if (templates.Items.ContainsKey(p.Id) || traders.Any(kv =>
                kv.Value.Assort?.Items?.Any(x => x.Id == p.Id) == true ||
                kv.Value.Assort?.BarterScheme?.ContainsKey(p.Id) == true ||
                kv.Value.Assort?.LoyalLevelItems?.ContainsKey(p.Id) == true ||
                kv.Value.QuestAssort?.Values.Any(m => m?.ContainsKey(p.Id) == true) == true))
                throw new InvalidOperationException($"Greenhouse offer ID collision {p.Id}");
            if (p.UnitsPerTrade is not (1 or 2) || !templates.Items.ContainsKey(p.Product) || HarvestSupply.Fresh(p.Product)
                || !p.Inputs.Any(x => HarvestSupply.Fresh((MongoId)x.Template))
                || p.Inputs.Any(x => x.Count <= 0 || !templates.Items.ContainsKey(x.Template))
                || p.Inputs.DistinctBy(x => x.Template).Count() != p.Inputs.Length)
                throw new InvalidOperationException($"Invalid greenhouse barter {p.Id}");
        }
        foreach (var p in FarmBarters.Offers)
        {
            if (FarmBarters.Register(traders[p.Vendor], p)) continue;
            plans.Remove(p.Id);
            log.Warning($"[Norvinsk Greenhouse] Skipping {p.Id} because the matching original gated trade is missing or ambiguous.");
        }
        FarmBarterGuard.Install(plans, assort, http);
        log.Info($"[Norvinsk Greenhouse] {plans.Count} barters ready, {plans.Values.Count(p => p.SuccessQuest != null)} require quest completion.");
        return Task.CompletedTask;
    }
}