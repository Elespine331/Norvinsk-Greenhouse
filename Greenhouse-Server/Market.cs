using System.Collections.Frozen;
using System.Reflection;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Generators.Loot;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Services.Items;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Ragfair;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Helpers.Ragfair;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Utils;

namespace Norvinsk.Harvest;

// Fresh produce and prepared meals share player-only supply. Starter goods have their own rules.
internal static class HarvestSupply
{
    private static readonly IEnumerable<int> Crops = Enumerable.Range(0, Produce.Count);
    internal static readonly FrozenSet<MongoId> Foods = Crops
        .SelectMany(i => new MongoId[] { Produce.Food(i, false), Produce.Food(i, true) })
        .Append((MongoId)Produce.RawPotato)
        .Concat(ProduceRegistration.DishIds.Select(id => (MongoId)id)).ToFrozenSet();
    internal static readonly FrozenSet<MongoId> Supplies = Crops
        .Select(i => (MongoId)Produce.SeedFor(i)).Append((MongoId)Produce.Medium).Append((MongoId)Produce.Nutrient).ToFrozenSet();
    // The booster is a world find, never a simulated flea offer or a resale at Fence.
    internal static bool Protected(Item item) => item.Template == Produce.Gold || Fresh(item);
    internal static bool Fresh(MongoId tpl) => Foods.Contains(tpl);
    internal static bool Fresh(Item item) => Fresh(item.Template);
}

[Injectable(InjectionType.Transient, TypePriority = OnLoadOrder.Preload + 1)]
public sealed class HarvestMarketLoad(HttpResponseUtil http, EventOutputHolder events, TemplateTable templates,
    ItemFilterService filters, RandomUtil random, ISptLogger<HarvestMarketLoad> log) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        ReleaseMarket.Install(templates, http, log);
        new HarvestDynamicStockPatch().Enable();
        new HarvestFleaSupplyPatch().Enable();
        new HarvestFenceResalePatch().Enable();
        HarvestBarterPatch.Reject = session => http.AppendErrorToOutput(events.GetOutput(session),
            UiErrors.Text(session, "温室作物和料理只能由玩家出售，请改用其他物品或货币收款。"), BackendErrorCodes.UnknownRagfairError);
        new HarvestBarterPatch().Enable();
        HarvestSealedFoodPatch.Draw = allowBoss => HarvestSealedFoodPatch.DrawFood(templates, filters, random, allowBoss);
        new HarvestSealedFoodPatch().Enable();
        return Task.CompletedTask;
    }
}

// UltimateFlea may rebuild the dynamic blacklist and CanSellOnRagfair when its pool loads.
// Keep the player flag independent of the stock-pool exclusion. No config files are edited.
[Injectable(InjectionType.Transient, TypePriority = OnLoadOrder.PostLoad + 1)]
public sealed class HarvestMarketReady(TemplateTable templates, ISptLogger<HarvestMarketReady> log) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (ReleaseMarket.Enabled)
        {
            var restored = ReleaseMarket.RestoreFlags(templates);
            int protectedCount = ReleaseMarket.Five.Count(id =>
                templates.Items.GetValueOrDefault(id)?.Properties?.CanSellOnRagfair == false);
            log.Info($"[Norvinsk Greenhouse] Vanilla flea restrictions {protectedCount}/5 active, {restored} flags restored after pool load. Trader barters unchanged.");
        }
        foreach (var id in HarvestSupply.Foods) templates.Items[id].Properties.CanSellOnRagfair = true;
        templates.Items[Produce.Gold].Properties.CanSellOnRagfair = false;
        foreach (var id in HarvestSupply.Supplies) templates.Items[id].Properties.CanSellOnRagfair = false;
        log.Debug($"[Norvinsk Greenhouse] {HarvestSupply.Foods.Count} player-supplied foods, {HarvestSupply.Supplies.Count} supplies at Jaeger.");
        return Task.CompletedTask;
    }
}

// In SPT 5 the only stock caller of this check is CreateOffersFromAssort for
// dynamic sellers. The global RagfairBlacklist.Custom would ALSO set the shared
// template's CanSellOnRagfair=false, preventing the client from listing the crop.
internal sealed class HarvestDynamicStockPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(RagfairServerHelper).GetMethod(nameof(RagfairServerHelper.IsItemValidRagfairItem),
            [typeof(KeyValuePair<bool, TemplateItem>)])!;

    [PatchPrefix]
    internal static bool Prefix(KeyValuePair<bool, TemplateItem> __0, ref bool __result)
    {
        if (!__0.Key || __0.Value is null || (!HarvestSupply.Fresh(__0.Value.Id)
            && !ReleaseMarket.Protects(__0.Value.Id) && __0.Value.Id != Produce.Gold
            && !HarvestSupply.Supplies.Contains(__0.Value.Id))) return true;
        __result = false;
        return false;
    }
}

// All SPT 5 offers, including restored player offers and any third-party offers,
// enter this holder before indexing. CreatedBy is assigned by SPT, not the nickname.
// A player asking for produce in payment is handled before listing by HarvestBarterPatch.
internal sealed class HarvestFleaSupplyPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(RagfairOfferHolder).GetMethod(nameof(RagfairOfferHolder.AddOffer), [typeof(RagfairOffer)])!;

    [PatchPrefix]
    internal static bool Prefix(RagfairOffer __0) =>
        __0.CreatedBy == OfferCreator.Player
        || (__0.Items?.Exists(HarvestSupply.Protected) != true
            && (__0.CreatedBy != OfferCreator.FakePlayer
                || (!ReleaseMarket.Matches(__0) &&
                    __0.Items?.Exists(i => HarvestSupply.Supplies.Contains(i.Template)) != true)));
}

// Fence has a separate direct resale path which bypasses its stock blacklist.
// Suppress only the restock operation. TradeHelper still removes the sale and pays the player.
internal sealed class HarvestFenceResalePatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(FenceService).GetMethod(nameof(FenceService.AddItemsToFenceAssort),
            [typeof(IEnumerable<Item>), typeof(Item)])!;

    [PatchPrefix]
    internal static bool Prefix(IEnumerable<Item> __0, Item __1)
    {
        if (HarvestSupply.Protected(__1)) return false;
        // __0 is the entire stash. Match the same sold subtree Fence would clone.
        return !__0.Any(HarvestSupply.Protected)
            || !__0.GetItemWithChildren(__1.Id, false).Exists(HarvestSupply.Protected);
    }
}

// The simulated buyer creates the seller's requested barter goods in a payout
// message. Refuse harvest items as payment BEFORE inventory or fee changes.
// This still allows players to sell either grade for money or other items.
internal sealed class HarvestBarterPatch : AbstractPatch
{
    internal static Func<MongoId, ItemEventRouterResponse> Reject = null!;

    protected override MethodBase GetTargetMethod() =>
        typeof(RagfairController).GetMethod(nameof(RagfairController.AddPlayerOffer))!;

    [PatchPrefix]
    internal static bool Prefix(AddOfferRequestData __1, MongoId __2, ref ItemEventRouterResponse __result)
    {
        if (__1.Requirements?.Exists(r => HarvestSupply.Fresh(r.Template)) != true) return true;
        __result = Reject(__2);
        return false;
    }
}

// The sealed weapon crate's side drops bypass RewardItemBlacklist. Re-roll only
// harvest items against the same SPT food criteria, keeping the count.
internal sealed class HarvestSealedFoodPatch : AbstractPatch
{
    internal static Func<bool, MongoId?> Draw = null!;

    protected override MethodBase GetTargetMethod() =>
        typeof(LootGenerator).GetMethod("GetSealedContainerNonWeaponModRewards",
            BindingFlags.NonPublic | BindingFlags.Instance)!;

    internal static MongoId? DrawFood(TemplateTable templates, ItemFilterService filters, RandomUtil random, bool allowBoss)
    {
        var food = templates.Items.Values.Where(t => t.Parent == BaseClasses.FOOD
            && !HarvestSupply.Fresh(t.Id) && string.Equals(t.Type, "item", StringComparison.OrdinalIgnoreCase)
            && t.Properties?.QuestItem == false && !filters.IsItemBlacklisted(t.Id)
            && filters.IsBossItem(t.Id) == allowBoss).Select(t => t.Id).ToList();
        return food.Count == 0 ? (MongoId?)null : random.GetArrayValue(food);
    }

    [PatchPostfix]
    internal static void Postfix(SealedAirdropContainerSettings __0, List<List<Item>> __result)
    {
        for (int i = __result.Count - 1; i >= 0; --i)
        {
            var group = __result[i];
            if (group.Count == 0 || !HarvestSupply.Fresh(group[0])) continue;
            if (Draw(__0.AllowBossItems) is MongoId replacement)
                group[0].Template = replacement;
            else
                __result.RemoveAt(i);
        }
    }
}