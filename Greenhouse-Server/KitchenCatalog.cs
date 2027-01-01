using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Spt.Mod;

namespace Norvinsk.Harvest;

// Template numbers are shared with the client's art catalog. They are stable across saves.
// Reuse the regular food service for handbook, effects, default loot exclusions and barter.
internal static class KitchenCatalog
{
    internal const string Salad = "676900000000000000000101";
    internal const string Crackers = "676900000000000000000102";
    internal const string Noodles = "676900000000000000000103";
    internal const string Beets = "676900000000000000000104";
    internal const string Cabbage = "676900000000000000000105";
    internal const string Stew = "676900000000000000000106";
    internal const string Borscht = "676900000000000000000107";
    internal const string Potatoes = "676900000000000000000108";
    internal const string Pickles = "676900000000000000000109";
    internal const string Lecho = "676900000000000000000110";
    internal const string Dessert = "676900000000000000000111";
}

public sealed partial class ProduceRegistration
{
    private sealed record Dish(string Id, string Code, int Price, int Width, double Weight, int Energy, int Water,
        Dictionary<string, LocaleDetails> Labels);

    private static readonly Dish[] Dishes =
    [
        new(KitchenCatalog.Salad, "gh_garden_salad", 160_000, 2, .49, 46, 58, new()
        {
            ["ch"] = Label("鲜蔬沙拉", "鲜蔬沙拉",
                "生菜、黄瓜、新鲜番茄和黑麦面包块。配料表上难得看不到防腐剂。吃完请记得，你还在塔科夫。"),
            ["en"] = Label("Greenhouse garden salad", "Salad",
                "Lettuce, cucumber, fresh tomatoes and rye croutons. For once, there's not a single preservative on the ingredient list. When you're done, try to remember you're still in Tarkov."),
            ["ru"] = Label("Салат из свежих овощей", "Овощ. салат",
                "Листья салата, огурцы, свежие помидоры и ржаные сухарики. Редкий случай, когда в составе не значатся консерванты. Когда доедите, не забудьте, что вы всё ещё в Таркове.")
        }),
        new(KitchenCatalog.Crackers, "gh_herring_crackers", 115_000, 1, .23, 44, 9, new()
        {
            ["ch"] = Label("莳萝鲱鱼脆饼", "鲱鱼脆饼",
                "军用饼干上铺着鲱鱼片，撒了些鲜莳萝。成功让一种军粮有了餐厅菜品的味道，并使你的双手永久失去隐蔽性，至少在鱼面前如此。"),
            ["en"] = Label("Herring and dill crackers", "Herring",
                "Military crackers topped with slices of herring and fresh dill. A field ration that tastes like something you'd order in a restaurant. Your hands have permanently lost the element of surprise. At least as far as fish are concerned."),
            ["ru"] = Label("Галеты с сельдью и укропом", "Сельдь",
                "На армейских галетах ломтики селёдки, посыпанные свежим укропом. Из сухпайка вышла ресторанная закуска. По запаху рук вас теперь до конца жизни опознает любая рыба.")
        }),
        new(KitchenCatalog.Noodles, "gh_tomato_noodles", 115_000, 1, .36, 62, 17, new()
        {
            ["ch"] = Label("番茄肉干拌面", "番茄拌面",
                "用新鲜番茄熬成酱汁，再混入泡软的肉干和面条。一种不需要方便面调料包的方便面。省下来的调料包在抽屉里逐渐形成了战略储备。"),
            ["en"] = Label("Tomato and jerky noodles", "Noodles",
                "Fresh tomatoes simmered down to a sauce and tossed with noodles and softened jerky. Instant noodles that don't need the seasoning packet. The unused packets in the drawer are gradually forming a strategic reserve."),
            ["ru"] = Label("Лапша с томатами и вяленым мясом", "Лапша",
                "Свежие помидоры уварили в соус, добавили размоченное вяленое мясо и лапшу. Лапша быстрого приготовления, которой не нужен пакетик с приправой. В ящике стола из таких пакетиков потихоньку складывается стратегический запас.")
        }),
        new(KitchenCatalog.Beets, "gh_beet_salad", 120_000, 1, .53, 76, 24, new()
        {
            ["ch"] = Label("甜菜豌豆沙拉", "甜菜沙拉",
                "甜菜、土豆和罐头豌豆拌成的红色沙拉。有人看到桌子上的红色痕迹后问要不要叫 Therapist，厨师说不用，拿个盘子就行。"),
            ["en"] = Label("Beet and pea salad", "Beet salad",
                "A red salad of beets, potatoes and canned peas. Someone saw the red stains on the table and asked if they should call Therapist. “No,” said the cook. “Just get a plate.”"),
            ["ru"] = Label("Свекольный салат с горошком", "Свекольный",
                "Красный салат из свёклы, картошки и консервированного горошка. Увидев красные потёки на столе, кто-то спросил, не позвать ли Терапевта. «Не надо, — ответил повар. — Дай лучше тарелку».")
        }),
        new(KitchenCatalog.Cabbage, "gh_skillet_cabbage", 135_000, 2, .57, 64, 19, new()
        {
            ["ch"] = Label("香肠炒卷心菜", "炒卷心菜",
                "用煎香肠剩下的油炒洋葱和卷心菜，香到足以让人暂时忘记藏身处的空气过滤器还没换。锅底焦香的部分属于厨师。"),
            ["en"] = Label("Skillet cabbage with beef sausage", "Cabbage fry",
                "Onions and cabbage fried in the fat left over from cooking the sausage. The smell alone makes you forget, briefly, that you still haven't changed the air filter in the Hideout. The crispy bits on the bottom of the pan belong to the cook."),
            ["ru"] = Label("Жареная капуста с говяжьей колбасой", "Кап. с колб.",
                "На жире, оставшемся после жарки колбасы, подрумянили лук и капусту. Пахнет так, что на время забываешь про воздушный фильтр в убежище, который давно пора сменить. Всё, что прижарилось ко дну сковородки, принадлежит повару.")
        }),
        new(KitchenCatalog.Stew, "gh_beef_stew", 115_000, 2, .52, 78, 35, new()
        {
            ["ch"] = Label("牛肉蔬菜炖锅", "牛肉炖锅",
                "一锅用罐头牛肉和自家蔬菜做的热炖菜。盖子还没揭开，一位 PMC 就主动提出帮忙洗碗。这在整个诺文斯克或许比找到显卡还罕见。"),
            ["en"] = Label("Beef and vegetable stew", "Beef stew",
                "A pot of hot stew made with canned beef and homegrown vegetables. Before the lid even came off, a PMC volunteered to do the dishes. In all of Norvinsk, that may be rarer than finding a graphics card."),
            ["ru"] = Label("Овощное рагу с говядиной", "Рагу",
                "Целая кастрюля горячего рагу из говяжьей тушёнки и овощей со своей грядки. Ещё крышку не успели снять, а один боец ЧВК уже вызвался помыть посуду. Такое в Норвинске, пожалуй, увидишь реже, чем видеокарту.")
        }),
        new(KitchenCatalog.Borscht, "gh_borscht", 145_000, 2, .56, 68, 50, new()
        {
            ["ch"] = Label("诺文斯克红菜汤", "红菜汤",
                "甜菜、卷心菜和罐头牛肉慢慢炖成一锅，临出锅才撒上鲜莳萝。喝到一半，楼上传来一声闷响。有那么一瞬间，你以为是邻居又在挪家具。"),
            ["en"] = Label("Norvinsk borscht", "Borscht",
                "Beets and cabbage simmered with canned beef and finished with a handful of fresh dill. Halfway through the bowl you hear a thud upstairs. For a second you think the neighbors are moving furniture again."),
            ["ru"] = Label("Борщ по-норвински", "Борщ",
                "Свёклу и капусту долго томили с говяжьей тушёнкой. Свежий укроп добавили в самом конце. Не успел ты съесть и полтарелки, как наверху что-то глухо бухнуло. На секунду показалось, что соседи опять двигают мебель.")
        }),
        new(KitchenCatalog.Potatoes, "gh_garlic_potatoes", 76_000, 2, .34, 76, 4, HarvestLabel("potatoes")),
        new(KitchenCatalog.Pickles, "gh_pickled_trio", 100_000, 1, .36, 22, 58, HarvestLabel("pickles")),
        new(KitchenCatalog.Lecho, "gh_lecho", 105_000, 2, .32, 52, 38, HarvestLabel("lecho")),
        new(KitchenCatalog.Dessert, "gh_strawberry_dessert", 135_000, 1, .31, 85, 55, HarvestLabel("dessert"))
    ];

    internal static IEnumerable<string> DishIds => Dishes.Select(d => d.Id);
    internal static int DishCount => Dishes.Length;

    private void RegisterDishes()
    {
        foreach (var dish in Dishes)
        {
            string source = dish.Width == 2 ? Iskra : SaladBox;
            var food = Edible("default", dish.Weight, dish.Width, 1, dish.Energy, dish.Water);
            // Leave the inventory template alone. Herring crackers are finger food.
            if (dish.Id == KitchenCatalog.Crackers) SetMealAnimation(food, Iskra);
            else if (source == Iskra) SetMealAnimation(food, SaladBox);
            Register(dish.Id, source, Food, dish.Price, dish.Code, food, dish.Labels);
        }
    }
}
