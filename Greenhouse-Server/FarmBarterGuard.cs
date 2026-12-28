using System.Reflection;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Helpers.Commerce;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Ragfair;
using SPTarkov.Server.Core.Models.Eft.Trade;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Utils;

namespace Norvinsk.Harvest;

// SPT 5 grants the purchase before debiting the client's item IDs. Validate the entire
// handover first. Native placement, payment, purchase history and quest checks remain in force.
internal static class FarmBarterGuard
{
    private static IReadOnlyDictionary<MongoId, FarmExchange> offers = null!;
    private static TraderAssortHelper assort = null!;
    private static HttpResponseUtil http = null!;

    internal static void Install(IReadOnlyDictionary<MongoId, FarmExchange> plans,
        TraderAssortHelper helper, HttpResponseUtil response)
    {
        offers = plans;
        assort = helper;
        http = response;
        new Desk().Enable();
        new Flea().Enable();
        new PurchaseScope().Enable();
        new BundleDelivery().Enable();
    }

    private static string? Validate(PmcData pmc, MongoId session, FarmExchange plan, MongoId trader,
        int? count, int? scheme, List<IdWithCount>? items)
    {
        if (trader != plan.Vendor || pmc.TradersInfo?.GetValueOrDefault(trader) is not { Unlocked: true } info
            || info.Disabled == true || (info.LoyaltyLevel ?? 0) < plan.Level)
            return "商人尚未解锁或忠诚度不足";
        if (count != 1 || scheme is not (0 or null)) return "这项兑换每次补货限兑一次";

        // Use the same session-specific quest gates, blacklist and persistent purchase
        // counters as the merchant. Locked offers can exist in client-side caches.
        var shelf = assort.GetAssort(session, trader, false);
        var root = shelf.Items.Find(i => i.Id == plan.Id && i.Template == plan.Product);
        if (root?.Upd == null || shelf.LoyalLevelItems.GetValueOrDefault(plan.Id) != plan.Level ||
            // Validate the original as well if another mod warmed SPT's quest cache before our registration.
            (plan.SuccessQuest != null && (plan.VanillaRoot is not { } source ||
                !shelf.Items.Exists(x => x.Id == source && x.Template == plan.Product))))
            return "兑换尚未解锁，请检查商人任务";
        if (root.Upd.BuyRestrictionCurrent != 0 || root.Upd.BuyRestrictionMax != 1 || root.Upd.StackObjectsCount is not > 0)
            return "本轮兑换额度已用完，请等下次补货";

        if (shelf.BarterScheme.GetValueOrDefault(plan.Id) is not [var recipe]
            || recipe.Count != plan.Inputs.Length
            || !plan.Inputs.All(part => recipe.Exists(r => r.Template == (MongoId)part.Template && r.Count == part.Count)))
            return "商人的兑换配方已变化，请刷新货单";

        const string invalid = "交付物资已变化，请重新核对仓库、品种、品质和数量";
        if (pmc.Inventory?.Items is not { } stash || items == null || items.Count == 0) return invalid;
        var need = plan.Inputs.ToDictionary(x => (MongoId)x.Template, x => x.Count);
        var seen = new HashSet<MongoId>();
        foreach (var part in items)
        {
            if (part == null || part.Id.IsEmpty || !seen.Add(part.Id)
                || stash.Find(i => i.Id == part.Id) is not { } item
                || !need.TryGetValue(item.Template, out var left) || part.Count is not double n
                || !(n >= 1 && n <= left && n == Math.Truncate(n)) || (item.Upd?.StackObjectsCount ?? 1) < n
                || item.Upd?.FoodDrink?.HpPercent is <= 0 || !TomatoBed.InStash(pmc, item)
                || stash.Exists(child => child.ParentId == item.Id.ToString()))
                return invalid;
            need[item.Template] = left - (int)n;
        }
        return need.Values.Any(n => n != 0) ? invalid : null;
    }

    // Both trader and flea orders enter the synchronous TradeHelper after the
    // applicable guard acquired the gate. Scope the bundle to this one receipt.
    private sealed record Bundle(FarmExchange Plan, MongoId Session, ItemEventRouterResponse Output);
    [ThreadStatic] private static Bundle? pending;

    private sealed class PurchaseScope : AbstractPatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(TradeHelper).GetMethod(nameof(TradeHelper.BuyItem))!;

        [PatchPrefix]
        internal static void Before(ProcessBuyTradeRequestData __1, MongoId __2,
            ItemEventRouterResponse __4, out Bundle? __state)
        {
            __state = pending;
            pending = Monitor.IsEntered(TomatoBed.Gate) && __1.Count == 1 &&
                offers.TryGetValue(__1.ItemId, out var plan) && plan.UnitsPerTrade == 2 &&
                plan.Vendor == __1.TransactionId ? new Bundle(plan, __2, __4) : null;
        }

        [PatchFinalizer]
        internal static void After(Bundle? __state) => pending = __state;
    }

    private sealed class BundleDelivery : AbstractPatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(InventoryHelper).GetMethod(nameof(InventoryHelper.AddItemsToStash))!;

        [PatchPrefix]
        internal static bool Before(MongoId __0, AddItemsDirectRequest __1, ItemEventRouterResponse __3)
        {
            if (pending is not { } order || order.Session != __0 || !ReferenceEquals(order.Output, __3))
                return true;
            pending = null;
            var groups = __1.ItemsWithModsToAdd?.ToList();
            if (groups is not [{ Count: 1 }] || groups[0][0].Template != order.Plan.Product ||
                groups[0][0].Upd?.StackObjectsCount != 1 || __1.Callback is not { } purchase)
            {
                http.AppendErrorToOutput(__3, UiErrors.Text(__0, "兑换物品已变化，请刷新货单"), BackendErrorCodes.ItemsMissingFromStash);
                return false;
            }

            // Each non-stackable unit needs an independent root. InventoryHelper
            // preflights both footprints together, then clones and places each root.
            // Its per-root callback books ONE offer for this two-unit purchase.
            var second = groups[0][0] with { Id = new MongoId() };
            groups.Add([second]);
            __1.ItemsWithModsToAdd = groups;
            bool booked = false;
            __1.Callback = units =>
            {
                if (booked) return;
                booked = true;
                purchase(units);
            };
            return true;
        }
    }

    // Hold the same gate used by planting, harvesting and cooking until native settlement
    // returns. All other purchases and all sales bypass both hooks.
    private sealed class Desk : AbstractPatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(TradeController).GetMethod(nameof(TradeController.ConfirmTrading))!;

        [PatchPrefix]
        internal static bool Before(PmcData __0, ProcessBaseTradeRequestData __1, MongoId __2,
            ref ItemEventRouterResponse __result, out bool __state)
        {
            __state = false;
            if (__1 is not ProcessBuyTradeRequestData buy || !offers.TryGetValue(buy.ItemId, out var plan)) return true;
            Monitor.Enter(TomatoBed.Gate, ref __state);
            var reason = Validate(__0, __2, plan, buy.TransactionId, buy.Count, buy.SchemeId, buy.SchemeItems);
            if (reason == null) return true;
            __result = TomatoBed.Fail(__2, reason);
            return false;
        }

        [PatchFinalizer]
        internal static void After(bool __state) { if (__state) Monitor.Exit(TomatoBed.Gate); }
    }

    // This entry point reduces the flea offer count after calling BuyItem, even when
    // payment failed. Reject stale orders before entering it. Player listings bypass it.
    private sealed class Flea : AbstractPatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(TradeController).GetMethod("BuyTraderItemFromRagfair", BindingFlags.Instance | BindingFlags.NonPublic)!;

        [PatchPrefix]
        internal static bool Before(MongoId __0, PmcData __1, RagfairOffer __2, OfferRequest __3,
            ItemEventRouterResponse __4, out bool __state)
        {
            __state = false;
            if (!offers.TryGetValue(__2.Root, out var plan)) return true;
            Monitor.Enter(TomatoBed.Gate, ref __state);
            var reason = Validate(__1, __0, plan, __2.User.Id, __3.Count, 0, __3.Items);
            if (reason == null) return true;
            http.AppendErrorToOutput(__4, UiErrors.Text(__0, reason), BackendErrorCodes.ItemsMissingFromStash);
            return false;
        }

        [PatchFinalizer]
        internal static void After(bool __state) { if (__state) Monitor.Exit(TomatoBed.Gate); }
    }
}