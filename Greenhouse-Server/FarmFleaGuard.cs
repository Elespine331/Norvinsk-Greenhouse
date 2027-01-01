using System.Reflection;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Ragfair;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Utils;

namespace Norvinsk.Harvest;

// SPT 5.0 checks the level here, but can still accept a prohibited offer from
// a stale client. Match the server's current templates before it charges tax.
// Buying from traders, including through the flea UI, never enters this method.
[Injectable(typePriority: OnLoadOrder.Preload + 91)]
public sealed class FarmFleaGuard(TemplateTable templates, HttpResponseUtil http, EventOutputHolder events) : IOnLoad
{
    // The opt-out retains the prior behaviour of following the effective template.
    // G-02 has its own existing policy and is never part of the five-item switch.
    private bool Banned(MongoId id) => ReleaseMarket.Protects(id)
        || ((id == Produce.Gold || ReleaseMarket.Five.Contains(id) || HarvestSupply.Supplies.Contains(id))
            && templates.Items.TryGetValue(id, out var item) && item.Properties?.CanSellOnRagfair == false);

    private bool Reject(PmcData pmc, AddOfferRequestData request)
    {
        // Simulated buyers can also supply goods requested as barter payments.
        if (request.Requirements?.Exists(r => Banned(r.Template)) == true) return true;
        if (request.Items is not { Count: > 0 } roots || pmc.Inventory?.Items is not { } inventory) return false;
        return roots.Any(id => inventory.GetItemWithChildren(id).Exists(item => Banned(item.Template)));
    }

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        PlayerOffer.Guard = this;
        new PlayerOffer().Enable();
        return Task.CompletedTask;
    }

    private sealed class PlayerOffer : AbstractPatch
    {
        internal static FarmFleaGuard Guard = null!;
        protected override MethodBase GetTargetMethod() =>
            typeof(RagfairController).GetMethod(nameof(RagfairController.AddPlayerOffer))!;

        [PatchPrefix]
        internal static bool Before(PmcData __0, AddOfferRequestData __1, MongoId __2, ref ItemEventRouterResponse __result)
        {
            if (!Guard.Reject(__0, __1)) return true;
            __result = Guard.Error(__2);
            return false;
        }
    }

    private ItemEventRouterResponse Error(MongoId session) =>
        http.AppendErrorToOutput(events.GetOutput(session), UiErrors.Text(session, "此物品禁止在跳蚤市场交易。"),
            BackendErrorCodes.UnknownRagfairError);
}