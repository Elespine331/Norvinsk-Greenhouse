using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Items;
using SPTarkov.Server.Core.Services.Modding.Custom;

namespace Norvinsk.Harvest;

public static class Produce
{
    public const string Seed = "676700000000000000000071";
    public const string Tomato = "676700000000000000000072";
    public const string Choice = "676700000000000000000073";
    public const string SeedOffer = "676700000000000000000074";
    public const string Medium = "676700000000000000000075";
    public const string MediumOffer = "676700000000000000000076";
    public const int MediumPrice = 12_500;
    public const int SeedPrice = 6_000;
    public const int TomatoPrice = 75_000;
    public const int ChoicePrice = TomatoPrice * 5 / 4;

    public const int Count = 9;
    public const string Gold = "676900000000000000000502";
    public const string RawPotato = "676900000000000000000501";
    public static string Harvested(int crop) => crop == 3 ? RawPotato : Food(crop, false);
    private const string Prefix = "676800000000000000000";
    public const string Nutrient = Prefix + "091";
    public const string NutrientOffer = Prefix + "094";
    public const int NutrientPrice = 9_000;

    // Save and inventory IDs are stable. Never reuse or renumber an existing crop.
    // Suffix 01x through 08x: seed, common, choice, then Jaeger's seed offer.
    private static string NewId(int crop, int slot)
    {
        if (crop < 1 || crop >= Count) throw new ArgumentOutOfRangeException(nameof(crop));
        return Prefix + (crop * 10 + slot).ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
    }

    public static string SeedFor(int crop) => crop == 0 ? Seed : NewId(crop, 1);
    public static string Food(int crop, bool choice) =>
        crop == 0 ? (choice ? Choice : Tomato) : NewId(crop, choice ? 3 : 2);
    internal static string OfferFor(int crop) => crop == 0 ? SeedOffer : NewId(crop, 4);
}

// Register before post-DB work, the handbook, profiles, and trader restock caches.
[Injectable(typePriority: OnLoadOrder.Preload + 70)]
public sealed partial class ProduceRegistration(
    CustomItemService items,
    TemplateTable templates,
    TradersTable traders,
    ItemFilterService filters,
    ItemConfig itemConfig,
    PmcConfig pmcConfig,
    TraderConfig traderConfig,
    ScavCaseConfig scavCase) : IOnLoad
{
    // Reuse non-consumable supplies and unbuffed food with native eating animations.
    private const string TeaPacket = "5bc9be8fd4351e00334cae6e";
    private const string SodaPacket = "59e35abd86f7741778269d82";
    private const string Buckwheat = "6389c6463485cf0eeb260715";
    private const string PlasticBottle = "5d40412b86f7743cb332ac3a";
    private const string SaladBox = "67586b7e49c2fa592e0d8ed9";
    private const string Iskra = "590c5d4b86f774784e1b9c45";
    private const string Household = "5b47574386f77428ca22b2f0";
    private const string Food = "5b47574386f77428ca22b336";

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var shelf = traders[Traders.JAEGER].Assort
            ?? throw new InvalidOperationException("Missing Jaeger assortment");
        var ids = HarvestSupply.Foods.Concat(HarvestSupply.Supplies).Append((MongoId)Produce.Gold).ToArray();
        MongoId[] offers = [Produce.MediumOffer, Produce.NutrientOffer,
            .. Enumerable.Range(0, Produce.Count).Select(i => (MongoId)Produce.OfferFor(i))];
        if (Crops.Length != Produce.Count || ids.Concat(offers).Distinct().Count() != Produce.Count * 4 + 6 + DishCount
            || ids.Any(templates.Items.ContainsKey) || shelf.Items.Any(i => offers.Contains(i.Id))
            || offers.Any(shelf.BarterScheme.ContainsKey) || offers.Any(shelf.LoyalLevelItems.ContainsKey))
            throw new InvalidOperationException("Greenhouse item or offer ID is already in use or invalid");
        string[] sources = [TeaPacket, SodaPacket, Buckwheat, PlasticBottle, SaladBox, Iskra];
        if (!sources.All(id => templates.Items.ContainsKey(id)))
            throw new InvalidOperationException("Missing greenhouse package templates for 48982");

        Register(Produce.Medium, SodaPacket, Household, Produce.MediumPrice, "gh_tomato_medium",
            Supply("orange", .58), new()
            {
                ["en"] = Label("Fortified potting mix", "Potting mix",
                    "A bag of potting soil with slow-release fertilizer mixed in. Each plot takes one bag and a full 0.6 L bottle of water per crop. Who'd have thought the day would come when you'd have to pay for a bag of dirt in Tarkov?"),
                ["ch"] = Label("温室肥料土包", "肥料土",
                    "一包掺了缓释肥的栽培土。每个土格每茬用一包，另需一满瓶0.6升水。谁能想到有一天，在塔科夫连一包泥巴都要花钱买。"),
                ["ru"] = Label("Питательный грунт для теплицы", "Грунт",
                    "Пакет торфяного грунта с удобрением длительного действия. На один урожай с одной грядки уходит пакет грунта и полная бутылка воды (0,6 л). Кто бы мог подумать, что в Таркове придётся платить даже за пакет грязи.")
            });
        Register(Produce.Nutrient, PlasticBottle, Household, Produce.NutrientPrice, "gh_hydro_concentrate",
            Supply("violet", .36), new()
            {
                ["en"] = Label("Hydroponic nutrient concentrate (single dose)", "Concentrate",
                    "Mineral concentrate in an old soda bottle. Dilute one bottle to make one batch. Someone went over the words “НЕ ПИТЬ” (DO NOT DRINK) three times to make them stand out. Apparently, once wasn't enough."),
                ["ch"] = Label("水培浓缩营养液（单次稀释）", "营养液",
                    "装在旧饮料瓶里的矿物质浓缩液，每瓶供一次稀释。瓶身上的「НЕ ПИТЬ（不要喝）」被特意描粗了三遍。据说第一遍不够明显。"),
                ["ru"] = Label("Концентрат для гидропоники (одна доза)", "Концентрат",
                    "Минеральный концентрат для гидропоники в старой бутылке из-под лимонада. Одной бутылки хватит на одну порцию раствора. Надпись «НЕ ПИТЬ» трижды обвели жирным маркером. Говорят, с первого раза кто-то не разглядел.")
            });
        for (int i = 0; i < Crops.Length; i++)
        {
            var crop = Crops[i];
            Register(Produce.SeedFor(i), crop.SeedSource, Household, crop.SeedCost, crop.Code + "_seed",
                Supply("blue", crop.SeedWeight), crop.SeedLabel);
            Register(Produce.Food(i, false), crop.FoodSource, Food, crop.Price, crop.Code,
                Fruit("green", crop, crop.Energy, crop.Water), crop.Normal);
            Register(Produce.Food(i, true), crop.FoodSource, Food, crop.Price * 5 / 4, crop.Code + "_choice",
                Fruit("yellow", crop, crop.ChoiceEnergy, crop.ChoiceWater), crop.Choice);
        }

        // Use the seed potato's non-edible parent. Only the kitchen creates the
        // original ordinary baked food. Keep its old ID and the rare grade.
        Register(Produce.RawPotato, Buckwheat, Food, 50_000, "gh_potato_raw",
            new TemplateItemProperties { Width = 1, Height = 2, Weight = .56, BackgroundColor = "green",
                CanSellOnRagfair = true, ExaminedByDefault = true, ExamineExperience = 0, LootExperience = 0 },
            new()
            {
                ["ch"] = Label("生土豆", "生土豆",
                    "一小袋刚从土里刨出来的土豆。个头小的留作种薯，剩下的可以烤着吃，也可以切进炖锅。最好在生火前就把种薯挑出来。"),
                ["en"] = Label("Freshly dug potatoes", "Raw potatoes",
                    "A small sack of potatoes, still earthy. Set the little ones aside for planting and roast the rest or dice them into a stew. Best do the sorting before you light the stove."),
                ["ru"] = Label("Свежий картофель", "Картошка",
                    "Мешочек картошки, ещё в земле. Мелочь отложить на посадку, остальное запечь или покрошить в рагу. Перебрать лучше до того, как растопишь печку.")
            });
        // A small non-food packet. No vendor/recipe produces it. GoldenLoot alone
        // puts it in raid containers, independently of automatic loot pools.
        var gold = Supply("yellow", .08);
        gold.Width = gold.Height = 1;
        gold.StackMaxSize = 1;
        Register(Produce.Gold, SodaPacket, Household, 50_000, "gh_g02_granules", gold, new()
        {
            ["ch"] = Label("G-02 黄金颗粒（高效肥料增效剂）", "G-02",
                "一种来源不明的进口肥料增效剂。包装上的农业技术显然领先于地球，其生产商的地址却无法在地图上找到。封锁前，没人相信一小袋颗粒能够使作物产量翻倍。封锁后，已有三名 PMC 为最后一袋肥料发生争执。注意：请勿在两名农民同时在场时展示本物品。"),
            ["en"] = Label("G-02 Golden Granules (high-efficiency fertilizer booster)", "G-02",
                "An imported fertilizer booster of dubious origin. The technology described on the packet is light-years ahead of anything on Earth. The manufacturer's address, however, is nowhere on the map. Before the blockade, nobody believed one little packet could double a harvest. Since the blockade, three PMCs have already had a falling-out over the last packet. Warning: Never show this product to two farmers at once."),
            ["ru"] = Label("Золотые гранулы G-02 (высокоэффективный усилитель удобрений)", "G-02",
                "Импортная добавка к удобрениям неизвестного происхождения. Судя по упаковке, до таких агротехнологий землянам ещё расти и расти. Адрес производителя на карте Земли тоже найти не удалось. До блокады никто не верил, что горсть гранул из маленького пакетика удвоит урожай. После блокады трое ЧВК уже успели рассориться из-за последнего пакетика. Внимание! Не показывать в присутствии двух фермеров одновременно.")
        });
        RegisterDishes();

        // SPT caches loot filters when the service is constructed. Update both representations.
        // A global item ban would also interfere with player offers and trader buyback.
        itemConfig.LootableItemBlacklist.UnionWith(ids);
        filters.AddItemToLootableBlacklistCache(ids);
        itemConfig.RewardItemBlacklist.UnionWith(ids);
        scavCase.RewardItemBlacklist.UnionWith(ids);
        traderConfig.Fence.Blacklist.UnionWith(ids);
        foreach (var id in ids)
            if (!pmcConfig.GlobalLootBlacklist.Contains(id)) pmcConfig.GlobalLootBlacklist.Add(id);

        for (int i = 0; i < Crops.Length; i++)
            Stock(shelf, Produce.OfferFor(i), Produce.SeedFor(i), Crops[i].SeedCost);
        Stock(shelf, Produce.NutrientOffer, Produce.Nutrient, Produce.NutrientPrice);
        Stock(shelf, Produce.MediumOffer, Produce.Medium, Produce.MediumPrice);
        return Task.CompletedTask;
    }

    private static void Stock(TraderAssort shelf, MongoId offer, MongoId template, int price)
    {
        shelf.Items.Add(new Item
        {
            Id = offer, Template = template, ParentId = "hideout", SlotId = "hideout",
            Upd = new Upd { StackObjectsCount = 980000, UnlimitedCount = true }
        });
        shelf.BarterScheme.Add(offer, [[new BarterScheme
        {
            Type = "ItemRequirement", Template = Money.ROUBLES, Count = price
        }]]);
        shelf.LoyalLevelItems.Add(offer, 1);
    }

    private static TemplateItemProperties Supply(string color, double weight) => new()
    {
        Weight = weight, BackgroundColor = color, CanSellOnRagfair = false,
        ExaminedByDefault = true, ExamineExperience = 0, LootExperience = 0
    };

    private static TemplateItemProperties Fruit(string color, Crop crop, int energy, int hydration) =>
        Edible(color, crop.Weight, crop.Width, crop.Height, energy, hydration);

    private static TemplateItemProperties Edible(string color, double weight, int width, int height, int energy, int hydration) => new()
    {
        BackgroundColor = color, Weight = weight, Width = width, Height = height,
        CanSellOnRagfair = true,
        ExaminedByDefault = true, MaxResource = 1,
        EffectsHealth = new()
        {
            [HealthFactor.Energy] = new EffectsHealthProperties { Value = energy },
            [HealthFactor.Hydration] = new EffectsHealthProperties { Value = hydration }
        }
    };

    private static LocaleDetails Label(string name, string shortName, string description) =>
        new() { Name = name, ShortName = shortName, Description = description };

    private void Register(string id, string source, string category, int price, string name,
        TemplateItemProperties overrides, Dictionary<string, LocaleDetails> labels)
    {
        overrides.Name = overrides.ShortName = overrides.Description = name;
        var result = items.CreateItemFromClone(new NewItemFromCloneDetails
        {
            NewId = id, ItemTplToClone = source, ParentId = templates.Items[source].Parent,
            NewItemName = name, OverrideProperties = overrides, Locales = labels,
            AddToHandbook = true, HandbookParentId = category, HandbookPriceRoubles = price,
            AddToFleaPriceDb = true, FleaPriceRoubles = price, AddToWeaponShelf = false
        }, typeof(ProduceRegistration).Assembly);
        if (!result.Success)
            throw new InvalidOperationException($"Greenhouse registration failed for {id}. {string.Join(", ", result.Errors ?? [])}");
    }
}