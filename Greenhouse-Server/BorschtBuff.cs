using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables.Globals;

namespace Norvinsk.Harvest;

// Run immediately after ProduceRegistration. Native single-serving foods use
// StimulatorBuffs with afterUse, leaving their energy and hydration intact.
[Injectable(typePriority: OnLoadOrder.Preload + 71)]
public sealed class BorschtBuff(TemplateTable templates, GlobalTable globals, ISptLogger<BorschtBuff> log) : IOnLoad
{
    internal const int Endurance = 15, Stress = 20, Attention = 20, Perception = 15;
    internal const int WeightPercent = 20, Minutes = 60;
    internal const string Group = "Buffs_food_norvinsk_borscht_" + KitchenCatalog.Borscht;

    private static StimulatorBuff Skill(string name, int levels) => new()
    {
        BuffType = "SkillRate", SkillName = name, Value = levels, AbsoluteValue = true,
        Chance = 1, Delay = 1, Duration = Minutes * 60
    };

    private static List<StimulatorBuff> Effects() =>
    [
        Skill(nameof(SkillTypes.Endurance), Endurance),
        Skill(nameof(SkillTypes.StressResistance), Stress),
        Skill(nameof(SkillTypes.Attention), Attention),
        Skill(nameof(SkillTypes.Perception), Perception),
        // Native WeightLimit effects (M.U.L.E. and 2A2-b-TG) use a signed fraction.
        new()
        {
            BuffType = "WeightLimit", SkillName = "", Value = WeightPercent / 100d, AbsoluteValue = false,
            Chance = 1, Delay = 1, Duration = Minutes * 60
        }
    ];

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        MongoId id = KitchenCatalog.Borscht;
        var dish = templates.Items.GetValueOrDefault(id);
        var buffs = globals.Configuration?.Health?.Effects?.Stimulator?.Buffs;
        if (dish?.Properties is not { MaxResource: 1, FoodEffectType: "afterUse" } food ||
            dish.Id != id || buffs == null)
        {
            log.Warning("[Norvinsk Greenhouse] Borscht skill bonus skipped. Expected a single-serving food and native stimulator table.");
            return Task.CompletedTask;
        }

        // Leave existing effects and other templates alone, including a third-party
        // item that already references this key before its group is registered.
        if (!string.IsNullOrEmpty(food.StimulatorBuffs) ||
            templates.Items.Any(pair => pair.Key != id && pair.Value?.Properties is { } props &&
                (ReferenceEquals(props, food) || props.StimulatorBuffs == Group)) ||
            !buffs.TryAdd(Group, Effects()))
        {
            log.Warning("[Norvinsk Greenhouse] Borscht skill bonus skipped to preserve an existing food effect or buff group.");
            return Task.CompletedTask;
        }

        food.StimulatorBuffs = Group;
        log.Info("[Norvinsk Greenhouse] Borscht ready.");
        return Task.CompletedTask;
    }
}
