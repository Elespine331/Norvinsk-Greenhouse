using System.Collections.Frozen;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.Common.Models.Logging;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Helpers.Ragfair;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Ragfair;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils;
using Path = System.IO.Path;

namespace Norvinsk.Harvest;

internal sealed record ReleaseMarketOptions
{
    public bool ProtectVanillaFive { get; init; } = true;

    internal static ReleaseMarketOptions Read(string path)
    {
        if (!File.Exists(path)) return new();
        return JsonSerializer.Deserialize<ReleaseMarketOptions>(File.ReadAllText(path), new JsonSerializerOptions
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            AllowDuplicateProperties = false
        }) ?? throw new JsonException("Expected a JSON object");
    }
}

// Only the two textbooks and three electronics in the vanilla 5.0 ban list.
// Do not add these to a global blacklist. Trader offers and recipes still need them.
internal static class ReleaseMarket
{
    internal static readonly FrozenSet<MongoId> Five = FarmBarters.Offers
        .Where(p => p.Number is "001" or "002" or "003" or "004" or "005")
        .Select(p => p.Product).ToFrozenSet();

    internal static bool Enabled { get; private set; } = true;
    internal static bool Protects(MongoId template) => Enabled && Five.Contains(template);
    internal static bool Matches(RagfairOffer offer) => Enabled && offer.CreatedBy != OfferCreator.Trader &&
        (offer.Items?.Exists(i => Five.Contains(i.Template)) == true ||
         offer.Requirements?.Any(r => Five.Contains(r.TemplateId)) == true);

    internal static void Install(TemplateTable templates, HttpResponseUtil http, ISptLogger<HarvestMarketLoad> log)
    {
        var assembly = typeof(ModMetadata).Assembly;
        var folder = Path.GetDirectoryName(assembly.Location);
        try
        {
            Enabled = ReleaseMarketOptions.Read(Path.Combine(folder!, "Harvest-market.json")).ProtectVanillaFive;
        }
        catch (Exception e)
        {
            Enabled = true;
            log.Warning($"[Norvinsk Greenhouse] Invalid Harvest-market.json. Using ProtectVanillaFive=true. {e.Message}");
        }

        log.Info($"[Norvinsk Greenhouse] Server {new ModMetadata().Version} loaded. ProtectVanillaFive={Enabled}.");
        try { ReleaseChecks.WarnConflicts(assembly, message => log.Warning(message)); }
        catch (Exception e) { log.Warning($"[Norvinsk Greenhouse] Compatibility check skipped. {e.Message}"); }
        if (!Enabled) return;

        TemplateSync.Refresh = () => RestoreFlags(templates);
        PlayerPurchase.Reject = (session, output) => http.AppendErrorToOutput(output,
            UiErrors.Text(session, "此物品禁止在跳蚤市场交易。"), BackendErrorCodes.UnknownRagfairError);
        new TemplateSync().Enable();
        new ScheduledSales().Enable();
        new PlayerPurchase().Enable();
        new PublicListings().Enable();
    }

    internal static int RestoreFlags(TemplateTable templates)
    {
        int changes = 0;
        if (Enabled)
            foreach (var id in Five)
                if (templates.Items.GetValueOrDefault(id)?.Properties is { CanSellOnRagfair: true } properties)
                {
                    properties.CanSellOnRagfair = false;
                    changes++;
                }
        return changes;
    }

    // A live flea pool reload may reset the flags. Recheck before client sync.
    // The actual trade guards remain independent of those mutable flags.
    private sealed class TemplateSync : AbstractPatch
    {
        internal static Action Refresh = null!;
        protected override MethodBase GetTargetMethod() =>
            typeof(DataCallbacks).GetMethod(nameof(DataCallbacks.GetTemplateItems))!;
        [PatchPrefix] internal static void Before() => Refresh();
    }

    // A listing from an older installation must remain in the holder for withdrawal
    // or normal expiry. Only filter the work list for SPT's simulated buyers.
    private sealed class ScheduledSales : AbstractPatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(RagfairOfferHelper).GetMethod("GetProfileOffers", BindingFlags.NonPublic | BindingFlags.Instance)!;
        [PatchPostfix] internal static void After(ref List<RagfairOffer> __result)
        {
            if (__result?.Exists(Matches) == true) __result = __result.FindAll(o => !Matches(o));
        }
    }

    private sealed class PublicListings : AbstractPatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(RagfairOfferHelper).GetMethod("IsDisplayableOffer", BindingFlags.NonPublic | BindingFlags.Instance)!;
        [PatchPrefix] internal static bool Before(RagfairOffer __3, PmcData __5, ref bool __result)
        {
            if (__3.CreatedBy != OfferCreator.Player || __3.User?.Id == __5?.Id || !Matches(__3)) return true;
            __result = false;
            return false;
        }
    }

    private sealed class PlayerPurchase : AbstractPatch
    {
        internal static Action<MongoId, ItemEventRouterResponse> Reject = null!;
        protected override MethodBase GetTargetMethod() =>
            typeof(TradeController).GetMethod("BuyPmcItemFromRagfair", BindingFlags.NonPublic | BindingFlags.Instance)!;
        [PatchPrefix] internal static bool Before(MongoId __0, RagfairOffer __2, ItemEventRouterResponse __4)
        {
            if (!Matches(__2)) return true;
            Reject(__0, __4);
            return false;
        }
    }
}
