using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Enums.Hideout;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils;

namespace Norvinsk.Harvest;

[Injectable(InjectionType.Transient, TypePriority = OnLoadOrder.Preload + 2)]
public sealed class HarvestClockLoad(HideoutTable hideout, GlobalTable globals, TemplateTable templates,
    TimeUtil clock, ProfileHelper profiles) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        PowerClockPatch.Source = new PowerClock(hideout, globals, templates, clock);
        HideoutTickGuard.Profiles = profiles;
        new HideoutTickGuard().Enable();
        new PowerClockPatch().Enable();
        new TomatoTickPatch().Enable();
        return Task.CompletedTask;
    }
}

// SPT snapshots generator.Active *before* draining the fuel for a tick. A very long tick
// (including offline time) can therefore span BOTH powered and unpowered time. Sample
// the actual fuel once, without touching slots, and share the resulting window across all six crops.
internal sealed class PowerClock(HideoutTable hideout, GlobalTable globals, TemplateTable templates,
    TimeUtil clock)
{
    internal sealed record Window(long Start, long Now, double Seconds);
    private const string Cursor = "ghClockThrough";

    internal Window Sample(PmcData profile, bool on)
    {
        long now = clock.GetTimeStamp();
        long last = profile.Hideout!.SptUpdateLastRunTimestamp ?? now;
        var generator = profile.Hideout.Areas?.FirstOrDefault(a => a.Type == HideoutAreas.Generator);
        if (!on || generator?.Active != true || generator.Slots == null || last <= 0 || last >= now)
            return new(last, now, 0);

        double fuel = 0;
        foreach (var slot in generator.Slots)
        {
            var tank = slot.Items?.FirstOrDefault();
            if (tank == null) continue;
            double amount = tank.Upd?.Resource?.Value
                ?? templates.Items.GetValueOrDefault(tank.Template)?.Properties?.MaxResource ?? 0;
            if (amount > 0 && double.IsFinite(amount)) fuel += amount;
        }
        if (fuel <= 0) return new(last, now, 0);
        double saving = profile.GetSkillBonusMultipliedBySkillLevel(SkillTypes.HideoutManagement,
            globals.Configuration.SkillsSettings.HideoutManagement.ConsumptionReductionPerLevel);
        double? flow = hideout.Settings.GeneratorFuelFlowRate *
            (1d + profile.GetBonusValueFromProfile(BonusType.FuelConsumption) / 100d - saving);
        if (flow is not double rate || !double.IsFinite(rate)) return new(last, now, 0);
        return new(last, now, rate <= 0 ? now - last : Math.Min(now - last, fuel / rate));
    }

    // The cursor travels with the actual Production, including across a save/reload.
    // A backwards clock never pays the same interval twice, even when SPT moves its
    // own previous-tick stamp back. A new batch receives its own clean cursor.
    internal static void Advance(Production crop, Window window)
    {
        lock (TomatoBed.Gate)
        {
            if (crop.InProgress != true || crop.Interrupted == true || crop.SptIsComplete == true ||
                crop.StartTimestamp is not > 0 || crop.ProductionTime is not > 0 ||
                crop.Progress is not double progress || !double.IsFinite(progress) || progress < 0 ||
                progress >= crop.ProductionTime.Value) return;
            var state = crop.ExtensionData ??= new();
            long through = Math.Max(crop.StartTimestamp.Value, window.Start);
            if (state.TryGetValue(Cursor, out object? data))
            {
                long prior = data switch
                {
                    long stamp => stamp,
                    JsonElement { ValueKind: JsonValueKind.Number } n when n.TryGetInt64(out long stamp) => stamp,
                    _ => long.TryParse(data?.ToString(), out long value) ? value : window.Now
                };
                through = Math.Max(through, prior);
            }
            state[Cursor] = Math.Max(window.Now, through);
            if (window.Start <= 0 || window.Now <= through || window.Seconds <= 0 || !double.IsFinite(window.Seconds))
                return;
            double seconds = Math.Min(window.Now - through, window.Seconds - (through - window.Start));
            if (seconds > 0) crop.Progress = Math.Min(crop.ProductionTime.Value, progress + seconds);
        }
    }
}

internal static partial class TomatoBed
{
    internal static bool Growing(PmcData p)
    {
        if (p.Hideout?.Production is not { Count: > 0 } production) return false;
        foreach (var id in Recipes.Concat(Propagation.Ids))
            if (production.GetValueOrDefault(id) is { InProgress: true, SptIsComplete: not true } lot &&
                lot.RecipeId == id && !Ripe(lot)) return true;
        return false;
    }
}

// A periodic SPT tick can overlap the explicit tick from a bed check. Enclose
// reading the previous timestamp, native fuel consumption, all crops, and
// writing the new timestamp in the SAME gate already used for bed actions.
// This synchronous API runs entirely on the caller's thread in SPT 5.
internal sealed class HideoutTickGuard : AbstractPatch
{
    internal static ProfileHelper Profiles = null!;

    protected override MethodBase GetTargetMethod()
    {
        var method = typeof(HideoutHelper).GetMethod(nameof(HideoutHelper.UpdatePlayerHideout), [typeof(MongoId)])!;
        if (method.ReturnType != typeof(void) || method.IsDefined(typeof(AsyncStateMachineAttribute), false))
            throw new NotSupportedException("Expected synchronous SPT 5 hideout tick");
        return method;
    }

    [PatchPrefix]
    internal static void Before(MongoId __0, out bool __state)
    {
        __state = false;
        if (Monitor.IsEntered(TomatoBed.Gate)) return; // already held by sow/check/tend
        if (Profiles.GetPmcProfile(__0) is not { Hideout: not null } player ||
            TomatoBed.Area(player)?.Level is not >= 1) return; // no greenhouse producer
        Monitor.Enter(TomatoBed.Gate, ref __state);
    }

    [PatchFinalizer]
    internal static void After(bool __state)
    {
        if (__state) Monitor.Exit(TomatoBed.Gate);
    }
}

internal sealed class PowerClockPatch : AbstractPatch
{
    internal static PowerClock Source = null!;
    // HideoutHelper makes a new HideoutProperties object per player and tick.
    // Key by that object so simultaneous profiles cannot inherit each other's fuel.
    internal static readonly ConditionalWeakTable<HideoutProperties, PowerClock.Window> Windows = new();

    protected override MethodBase GetTargetMethod() => typeof(HideoutHelper)
        .GetMethod("UpdateAreasWithResources", BindingFlags.Instance | BindingFlags.NonPublic)!;

    [PatchPrefix]
    internal static void Prefix(PmcData __1, HideoutProperties __2)
    {
        lock (TomatoBed.Gate)
            if (TomatoBed.Growing(__1))
                Windows.AddOrUpdate(__2, Source.Sample(__1, __2.IsGeneratorOn));
    }
}

internal sealed class TomatoTickPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(HideoutHelper)
        .GetMethod("UpdateProductionProgress", BindingFlags.Instance | BindingFlags.NonPublic)!;

    [PatchPrefix]
    internal static bool Prefix(PmcData __0, MongoId __1, HideoutProperties __3)
    {
        if (TomatoBed.Plan(__1) == null && !Propagation.Ids.Contains(__1)) return true;
        lock (TomatoBed.Gate)
            if (PowerClockPatch.Windows.TryGetValue(__3, out var window) &&
                __0.Hideout?.Production?.GetValueOrDefault(__1) is { } crop && crop.RecipeId == __1)
                PowerClock.Advance(crop, window);
        return false;
    }
}