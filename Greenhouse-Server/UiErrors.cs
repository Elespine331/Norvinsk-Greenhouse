using System.Collections.Concurrent;
using System.Reflection;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.Models.Common;

namespace Norvinsk.Harvest;

// SPT's configured server language may differ from the player's EFT setting.
// Observe the existing locale request for errors outside the Hideout as well.
// No locale data is written to player profiles.
internal sealed class UiErrors : AbstractPatch
{
    private static readonly ConcurrentDictionary<MongoId, string> Languages = new();

    protected override MethodBase GetTargetMethod() =>
        typeof(DataCallbacks).GetMethod(nameof(DataCallbacks.GetLocalesGlobal))!;

    [PatchPostfix]
    internal static void After(string __0, MongoId __2)
    {
        const string prefix = "/client/locale/";
        if (__0.StartsWith(prefix, StringComparison.Ordinal))
            Remember(__2, __0[prefix.Length..]);
    }

    internal static void Remember(MongoId session, string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale)) return;
        if (Languages.TryGetValue(session, out var current) && locale == current) return;
        Languages[session] = locale.Split('-', '_', '?', '/')[0].ToLowerInvariant() switch
        {
            "ch" or "zh" or "cn" => "ch",
            "ru" => "ru",
            _ => "en"
        };
    }

    internal static string Text(MongoId session, string message)
    {
        Languages.TryGetValue(session, out var language);
        if (language == "ch") return message;
        bool ru = language == "ru";
        return message switch
        {
            "精选食材已并入常规料理，请使用同名常规配方" => ru
                ? "Отборные продукты теперь подходят для обычных рецептов. Выберите обычный рецепт этого блюда."
                : "Hand-selected ingredients now work in regular recipes. Use the regular recipe for this dish.",
            "实验台尚未开放" => ru
                ? "Стол для семян ещё недоступен."
                : "The propagation bench is not unlocked yet.",
            "营养部需要达到 {0} 级" => ru
                ? "Требуется пищеблок уровня {0}."
                : "Requires Nutrition Unit level {0}.",
            "温室三级开放种料繁育" => ru
                ? "Заготовка семян доступна с 3-го уровня теплицы."
                : "Propagation unlocks at Greenhouse level 3.",
            "实验台正在繁育，请先领取种料" => ru
                ? "Стол занят. Сначала заберите посадочный материал."
                : "The bench is in use. Collect the planting stock first.",
            "这份配方已经开始制作，请先领取成品" => ru
                ? "Приготовление уже начато. Сначала заберите готовую партию."
                : "This recipe is already in progress. Collect the finished batch first.",
            "请重新核对食材数量" => ru
                ? "Проверьте количество ингредиентов."
                : "Check ingredient quantities again.",
            "食材已变动，请检查仓库、品种与品质" => ru
                ? "Ингредиенты изменились. Проверьте вид и качество продуктов в схроне."
                : "Ingredients changed. Check the type and quality of the items in your stash.",
            "同一份食材不能重复上交" => ru
                ? "Один и тот же продукт нельзя передать дважды."
                : "You cannot hand over the same ingredient twice.",
            "请先启动发电机并检查燃料" => ru
                ? "Сначала включите генератор и проверьте запас топлива."
                : "Turn on the generator and check the fuel level first.",
            "实验台还在繁育，或种料已经领完" => ru
                ? "Заготовка ещё идёт или посадочный материал уже забрали."
                : "Propagation is still in progress or the planting stock has already been collected.",
            "营养部还在制作，或成品已经领完" => ru
                ? "Блюдо ещё готовится в пищеблоке или его уже забрали."
                : "The Nutrition Unit is still cooking or the food has already been collected.",
            "营养部需要逐批交付食材" => ru
                ? "Передавайте ингредиенты в пищеблок по одной партии."
                : "Hand over ingredients to the Nutrition Unit one batch at a time.",
            "温室施工状态已变化，请刷新" => ru
                ? "Состояние строительства теплицы изменилось. Обновите данные."
                : "Greenhouse construction status changed. Refresh the view.",
            "温室前置设施尚未就绪" => ru
                ? "Не все нужные для теплицы зоны убежища готовы."
                : "The required Hideout areas are not ready yet.",
            "请核对温室建造材料数量" => ru
                ? "Проверьте количество материалов для постройки теплицы."
                : "Check the quantities of Greenhouse construction materials.",
            "请核对仓库中的独立建造材料" => ru
                ? "Проверьте каждый строительный материал в схроне."
                : "Check the individual construction items in your stash.",
            "温室建造物资不齐" => ru
                ? "Не хватает материалов для постройки теплицы."
                : "Some Greenhouse construction materials are missing.",
            "此物品禁止在跳蚤市场交易。" => ru
                ? "Торговля этим предметом на Барахолке запрещена."
                : "This item cannot be traded on the Flea Market.",
            "温室作物和料理只能由玩家出售，请改用其他物品或货币收款。" => ru
                ? "Урожай и блюда из теплицы могут продавать только игроки. Выберите другие предметы или валюту для оплаты."
                : "Only players can sell Greenhouse produce and meals. Request other items or currency as payment.",
            "商人尚未解锁或忠诚度不足" => ru
                ? "Торговец недоступен или уровень лояльности слишком низок."
                : "Trader locked or loyalty level too low.",
            "这项兑换每次补货限兑一次" => ru
                ? "Этот обмен доступен один раз за поставку."
                : "This barter is limited to one per restock.",
            "兑换尚未解锁，请检查商人任务" => ru
                ? "Обмен ещё недоступен. Проверьте задания торговца."
                : "Barter locked. Check the trader’s tasks.",
            "本轮兑换额度已用完，请等下次补货" => ru
                ? "Лимит обмена исчерпан. Дождитесь следующей поставки."
                : "Barter limit reached. Wait for the next restock.",
            "商人的兑换配方已变化，请刷新货单" => ru
                ? "Условия обмена изменились. Обновите предложения торговца."
                : "The barter requirements have changed. Refresh the trader’s offers.",
            "交付物资已变化，请重新核对仓库、品种、品质和数量" => ru
                ? "Предметы изменились. Проверьте их вид, качество и количество в схроне."
                : "Items changed. Check the type, quality and quantity of the items in your stash.",
            "兑换物品已变化，请刷新货单" => ru
                ? "Предметы обмена изменились. Обновите предложения торговца."
                : "Barter items changed. Refresh the trader’s offers.",
            "温室床位状态已经变化，请刷新" => ru
                ? "Состояние участка изменилось. Обновите данные."
                : "Plot status changed. Refresh the view.",
            "温室等级不足，床位尚未启用" => ru
                ? "Улучшите теплицу, чтобы открыть этот участок."
                : "Upgrade the Greenhouse to unlock this plot.",
            "请按本格当前茬次投料" => ru
                ? "Используйте материалы для текущего цикла на этом участке."
                : "Use the supplies required for this plot’s current cycle.",
            "G-02 仅限土培" => ru
                ? "G-02 можно использовать только на грунтовых грядках."
                : "G-02 can only be used in soil plots.",
            "需要发电机供电" => ru
                ? "Требуется питание от генератора."
                : "Generator power required.",
            "水培需要一级集水器或仓库中有余量的普通滤水器" => ru
                ? "Для гидропоники нужен водосборник ур. 1 или обычный фильтр с остатком ресурса в схроне."
                : "Hydroponics require a level 1 Water Collector or a standard water filter with uses left in the stash.",
            "温室投料数量不符" => ru
                ? "Неверное количество материалов для теплицы."
                : "Incorrect quantity of Greenhouse supplies.",
            "请重新核对温室投料" => ru
                ? "Ещё раз проверьте материалы для теплицы."
                : "Check your Greenhouse supplies again.",
            "请使用仓库中独立且与本格配方相符的物资" => ru
                ? "Выберите в схроне отдельные предметы по рецепту этого участка."
                : "Select separate items from the stash that match this plot’s recipe.",
            "每茬仅可单独上交一包 G-02" => ru
                ? "За цикл можно передать только один отдельный пакет G-02."
                : "Hand over only one separate packet of G-02 per cycle.",
            "需要一瓶未饮用的 0.6 升装水（60/60）" => ru
                ? "Нужна полная бутылка воды объёмом 0,6 л (60/60)."
                : "A full 0.6 L water bottle (60/60) is required.",
            "发电机缺燃料" => ru
                ? "В генераторе закончилось топливо."
                : "Generator out of fuel.",
            "温室只支持手动播种" => ru
                ? "Посадка в теплице возможна только вручную."
                : "Plant crops manually in the Greenhouse.",
            "施工开始后无法取消，请等待完工" => ru
                ? "Начатое строительство нельзя отменить. Дождитесь завершения."
                : "Construction cannot be canceled once started. Wait for it to finish.",
            "实验台已投料，请在温室领取种料" => ru
                ? "Материалы переданы. Заберите посадочный материал в теплице."
                : "Supplies handed over. Collect the planting stock in the Greenhouse.",
            "本茬已投料，请在温室采收" => ru
                ? "Материалы на этот цикл переданы. Соберите урожай в теплице."
                : "Supplies handed over for this cycle. Harvest in the Greenhouse.",
            "温室完工后自动启用，无需领取物品" => ru
                ? "Теплица заработает автоматически после постройки. Забирать предметы не нужно."
                : "The Greenhouse activates automatically on completion. There is nothing to collect.",
            "作物尚未成熟、尚未确认采收或已经领完" => ru
                ? "Урожай ещё не созрел, сбор не подтверждён или урожай уже собран."
                : "The crop is not ripe, the harvest was not confirmed or it has already been collected.",
            _ => message
        };
    }
}
