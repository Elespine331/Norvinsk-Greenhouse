using System.Reflection;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Enums.Hideout;

namespace Norvinsk.Harvest;

// SPT 5 registers a craft before removing its selected items. Reject stale
// handovers before that point and preserve the exact IDs chosen by the player.
internal static class KitchenGuard
{
    internal static string? Validate(PmcData pmc, HideoutSingleProductionStartRequestData request,
        KitchenPlan plan, out bool substitution, MongoId session = default)
    {
        substitution = false;
        if (plan.Retired) return "精选食材已并入常规料理，请使用同名常规配方";
        if (pmc.Hideout?.Areas?.Any(x => x.Type == plan.Area && x.Level >= plan.Level) != true)
            return plan.Bench ? "实验台尚未开放" :
                string.Format(UiErrors.Text(session, "营养部需要达到 {0} 级"), plan.Level);
        if (plan.Bench && Homestead.Level(pmc)<3)return "温室三级开放种料繁育";
        if (plan.Bench && Propagation.Occupied(pmc))
            return "实验台正在繁育，请先领取种料";
        if (pmc.Hideout.Production?.GetValueOrDefault(plan.Id) != null)
            return "这份配方已经开始制作，请先领取成品";
        if (pmc.Inventory?.Items is not { } stash || request.Tools?.Count > 0 ||
            request.Items?.Count != plan.Ingredients.Length)
            return "请重新核对食材数量";
        var needed = plan.Ingredients.Select(id => (MongoId)id).ToHashSet();
        foreach (var pick in request.Items)
        {
            if (pick == null || pick.Id.IsEmpty || pick.Count != 1 ||
                stash.Find(i => i.Id == pick.Id) is not { } item ||
                !needed.Remove(KitchenRecipes.Ingredient(plan, item.Template))
                || !TomatoBed.InStash(pmc, item) || stash.Any(i => i.ParentId == item.Id.ToString())
                || item.Upd?.StackObjectsCount is not (null or 1) || item.Upd?.FoodDrink?.HpPercent is <= 0)
                return "食材已变动，请检查仓库、品种与品质";
            substitution |= KitchenRecipes.Ingredient(plan, item.Template) != item.Template;
        }
        return null;
    }

    // The stock SingleProductionStart looks up each debit by exact template.
    // For a choice vegetable there is no such requirement. Pay using the
    // selected IDs, then register the original recipe with SPT's own clock.
    // Never relabel a player's food or mutate the shared recipe table.
    internal static ItemEventRouterResponse StartWithChoice(PmcData pmc,
        HideoutSingleProductionStartRequestData request, MongoId session)
    {
        var selected = request.Items!.Select(x => x.Id).ToHashSet();
        if (selected.Count != request.Items!.Count)
            return TomatoBed.Fail(session, "同一份食材不能重复上交");
        var id = request.RecipeId;
        try
        {
            return Homestead.HandOverUnits(pmc, session, selected, () =>
            {
                TomatoBed.Ticks.RegisterProduction(pmc, request, session);
                if (pmc.Hideout?.Production?.GetValueOrDefault(id)?.RecipeId != id)
                    throw new InvalidOperationException("Missing kitchen production");
            });
        }
        catch
        {
            // Validate rejected any existing order under this ID.
            pmc.Hideout?.Production?.Remove(id);
            throw;
        }
    }

    internal static bool Ready(PmcData pmc, MongoId recipe)
    {
        var lot = pmc.Hideout?.Production?.GetValueOrDefault(recipe);
        return lot != null && lot.RecipeId == recipe && lot.Interrupted != true && TomatoBed.Ripe(lot);
    }
}

// Serialize overlapping item events with planting and the existing powered hideout
// clock. The finalizer runs even if SPT fails to place the whole batch in the stash.
internal sealed class KitchenStartPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(HideoutController).GetMethod(nameof(HideoutController.SingleProductionStart))!;

    [PatchPrefix]
    internal static bool Before(PmcData __0, HideoutSingleProductionStartRequestData __1, MongoId __2,
        ref ItemEventRouterResponse __result, out bool __state)
    {
        __state = false;
        if (KitchenRecipes.Get(__1.RecipeId) is not { } plan) return true;
        Monitor.Enter(TomatoBed.Gate, ref __state);
        string? issue = KitchenGuard.Validate(__0, __1, plan, out bool substitution, __2);
        if (issue == null)
        {
            // Settle the previous interval before SPT inserts the new timed craft.
            TomatoBed.Ticks.UpdatePlayerHideout(__2);
            if (TomatoBed.Power(__0))
            {
                __1.Tools ??= [];
                if (!substitution) return true;
                __result = KitchenGuard.StartWithChoice(__0, __1, __2);
                return false;
            }
            issue = "请先启动发电机并检查燃料";
        }
        __result = TomatoBed.Fail(__2, issue);
        return false;
    }

    [PatchFinalizer]
    internal static void After(bool __state)
    {
        if (__state) Monitor.Exit(TomatoBed.Gate);
    }
}

internal sealed class KitchenTakePatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(HideoutController).GetMethod(nameof(HideoutController.TakeProduction))!;

    [PatchPrefix]
    internal static bool Before(PmcData __0, HideoutTakeProductionRequestData __1, MongoId __2,
        ref ItemEventRouterResponse __result, out bool __state)
    {
        __state = false;
        if (KitchenRecipes.Get(__1.RecipeId) == null) return true;
        Monitor.Enter(TomatoBed.Gate, ref __state);
        if (!KitchenGuard.Ready(__0, __1.RecipeId)) TomatoBed.Ticks.UpdatePlayerHideout(__2);
        if (KitchenGuard.Ready(__0, __1.RecipeId))
        {
            // Native take updates LastRecipe for the whole area. Preserve any pre-0.8 tomato succession first.
            if (Propagation.Ids.Contains(__1.RecipeId) && TomatoBed.Area(__0) is { } gym) TomatoBed.Migrate(gym);
            return true;
        }
        __result = TomatoBed.Fail(__2, Propagation.Ids.Contains(__1.RecipeId)
            ? "实验台还在繁育，或种料已经领完" : "营养部还在制作，或成品已经领完");
        return false;
    }

    [PatchFinalizer]
    internal static void After(bool __state)
    {
        if (__state) Monitor.Exit(TomatoBed.Gate);
    }
}

internal sealed class KitchenContinuousPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(HideoutController).GetMethod(nameof(HideoutController.ContinuousProductionStart))!;

    [PatchPrefix]
    internal static bool Before(HideoutContinuousProductionStartRequestData __1, MongoId __2,
        ref ItemEventRouterResponse __result)
    {
        if (__1.RecipeId is not MongoId id || KitchenRecipes.Get(id) == null) return true;
        __result = TomatoBed.Fail(__2, "营养部需要逐批交付食材");
        return false;
    }
}
