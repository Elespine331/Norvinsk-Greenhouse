using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Norvinsk.Harvest;

public sealed partial class ProduceRegistration
{
    // Both catalogs call this while their static fields are being initialized.
    private static Dictionary<string, LocaleDetails> HarvestLabel(string key) => key switch
    {
        "garlic_seed" => new()
        {
            ["ch"] = Label("种蒜瓣", "种蒜瓣",
                "挑出来留种的蒜瓣，薄皮还在。一份够种一个土培格。纸包上画了个小箭头，提醒你把尖头朝上。"),
            ["en"] = Label("Garlic cloves", "Cloves",
                "Garlic cloves set aside for planting, skins still on. Enough for one soil plot. A little arrow on the packet reminds you to plant them pointy end up."),
            ["ru"] = Label("Зубчики чеснока", "Зубчики",
                "На посадку отобрали зубчики чеснока в целой шелухе. Хватит на одну грядку. Стрелочка на пакетике напоминает, что сажать надо острым концом вверх.")
        },
        "garlic" => new()
        {
            ["ch"] = Label("大蒜", "大蒜",
                "蒜味很冲，切开一瓣，在烤过的黑面包上蹭几下就够了。要是两个人一起值夜班，最好两个人都吃。"),
            ["en"] = Label("Garlic", "Garlic",
                "Pungent stuff. A few rubs with a cut clove are all a slice of toasted rye needs. If you're sharing the night watch, make sure you both have some."),
            ["ru"] = Label("Чеснок", "Чеснок",
                "Ядрёный чеснок. Достаточно слегка натереть гренку из чёрного хлеба половинкой зубчика. Если в ночную смену заступаете вдвоём, лучше поесть обоим.")
        },
        "garlic_choice" => new()
        {
            ["ch"] = Label("精选大蒜", "精选大蒜",
                "蒜头紧实，瓣大皮薄。菜谱上写着「两瓣蒜」的时候，多半没算到蒜瓣能有这么大。"),
            ["en"] = Label("Hand-selected garlic", "Garlic+",
                "Tight bulbs with big, thin-skinned cloves. Whoever wrote “two cloves of garlic” in the recipe probably had smaller ones in mind."),
            ["ru"] = Label("Отборный чеснок", "Чеснок+",
                "Плотные головки, крупные зубчики в тонкой шелухе. Когда в рецепте писали «два зубчика чеснока», наверняка имели в виду зубчики помельче.")
        },
        "radish_seed" => new()
        {
            ["ch"] = Label("樱桃萝卜种子", "樱桃萝卜种",
                "一小包圆滚滚的樱桃萝卜种子，够播一个土培格。背面还贴着封锁前的价签。劝你别翻过来看。"),
            ["en"] = Label("Radish seeds", "Radish seed",
                "A packet of little round radish seeds, enough for one soil plot. The price sticker on the back dates from before the blockade. Do yourself a favor and don't turn the packet over."),
            ["ru"] = Label("Семена редиса", "Редис с.",
                "Мелкие круглые семена редиса. Пакетика хватит на одну грядку. На обороте сохранился старый ценник, ещё до блокады наклеили. Лучше не переворачивать.")
        },
        "radish" => new()
        {
            ["ch"] = Label("樱桃萝卜", "樱桃萝卜",
                "一把刚洗净的樱桃萝卜，红皮白瓤，嚼到最后才有点辣。切成薄片，撒一撮盐，趁还没出水赶紧吃。"),
            ["en"] = Label("Radish", "Radish",
                "A handful of freshly washed radishes, red outside and white inside, with a little bite at the end. Slice them thin, sprinkle with salt and dig in before the salt draws the juice out."),
            ["ru"] = Label("Редис", "Редис",
                "Горсть мытой редиски. Под красной кожицей белая мякоть, остроту чувствуешь не сразу. Нарезать тонкими кружочками, посолить и съесть, пока редиска не пустила сок.")
        },
        "radish_choice" => new()
        {
            ["ch"] = Label("精选樱桃萝卜", "精选小萝卜",
                "颗颗圆润爽脆，切开来一点也不空心。有人用折刀把一颗萝卜刻成了玫瑰花。剩下的全递给他了。"),
            ["en"] = Label("Hand-selected radishes", "Radishes+",
                "Round, crisp radishes without a single hollow center. Someone carved one into a rose with a pocketknife. He was promptly handed the rest."),
            ["ru"] = Label("Отборный редис", "Редис+",
                "Круглая, хрустящая редиска без пустот внутри. Один умелец перочинным ножом вырезал из редиски розочку. Ему тут же вручили остальные.")
        },
        "pepper_seed" => new()
        {
            ["ch"] = Label("甜椒种子", "甜椒种",
                "从熟透的甜椒里取出淡黄色的籽，摊在旧报纸上晾干。每包播一个土培格。有几粒还粘着一小截天气预报。"),
            ["en"] = Label("Sweet pepper seeds", "Pepper seed",
                "Pale yellow seeds from a ripe sweet pepper, dried on an old newspaper. One packet sows one soil plot. A few seeds still have bits of the weather forecast stuck to them."),
            ["ru"] = Label("Семена сладкого перца", "Перец с.",
                "Светло-жёлтые семена спелого сладкого перца подсушили на старой газете. Пакетика хватит на одну грядку. К паре семечек прилипли обрывки прогноза погоды.")
        },
        "pepper" => new()
        {
            ["ch"] = Label("甜椒", "甜椒",
                "刚掰开甜椒，清甜的汁水就顺着手指往下淌。抖掉籽，切几条尝尝，剩下的留着炖莱乔。"),
            ["en"] = Label("Sweet pepper", "Pepper",
                "Snap open a sweet pepper and the juice runs down your fingers. Shake out the seeds, cut a few strips to snack on and save the rest for lecho."),
            ["ru"] = Label("Сладкий перец", "Перец",
                "Разломишь перец, и по пальцам сразу потечёт сладкий сок. Вытряхнуть семечки, отрезать пару ломтиков на пробу, остальное оставить на лечо.")
        },
        "pepper_choice" => new()
        {
            ["ch"] = Label("精选甜椒", "精选甜椒",
                "果肉厚实，熟透了还脆生生的。纵着切成两半，去掉籽，正好用来盛米饭。今晚能少洗两只碗。"),
            ["en"] = Label("Hand-selected sweet peppers", "Pepper+",
                "Thick flesh, still crisp even when fully ripe. Slice one lengthwise, scoop out the seeds and fill both halves with rice. That's two fewer bowls to wash tonight."),
            ["ru"] = Label("Отборный сладкий перец", "Перец+",
                "Мясистый перец, спелый, а всё ещё хрустит. Разрежь вдоль, вынь семечки и разложи рис по половинкам. Вечером на две миски меньше мыть.")
        },
        "strawberry_seed" => new()
        {
            ["ch"] = Label("草莓苗", "草莓苗",
                "根上裹着湿布的草莓苗，一份刚好种满 H1 水培箱。箱边那块写着「生菜」的小牌子，翻过来就是「草莓」。"),
            ["en"] = Label("Strawberry seedlings", "Berry plants",
                "Strawberry seedlings with their roots wrapped in damp cloth. Enough to fill hydroponic tray H1. Turn the little “Lettuce” sign over and it reads “Strawberries.”"),
            ["ru"] = Label("Рассада клубники", "Рассада",
                "Рассада клубники с корнями, завёрнутыми во влажную ткань. Хватит на весь гидропонный лоток H1. Перевернёшь табличку «Салат», а там «Клубника».")
        },
        "strawberry" => new()
        {
            ["ch"] = Label("草莓", "草莓",
                "这颗草莓没长翅膀，也不会飞。可在诺文斯克尝上一口，你就能理解，为什么有人愿意爬上几千米高的雪山，去摘这么一颗。"),
            ["en"] = Label("Strawberry", "Strawberry",
                "This strawberry has no wings. It won't fly away. But take one bite here in Norvinsk and you'll understand why someone would climb thousands of metres up a snowy mountain just to pick one."),
            ["ru"] = Label("Клубника", "Клубника",
                "У этой клубники нет крыльев. Никуда она не улетит. Но стоит здесь, в Норвинске, попробовать одну ягодку, и сразу понимаешь, зачем кому-то лезть на заснеженную гору высотой в несколько тысяч метров ради одной такой ягоды.")
        },
        "strawberry_choice" => new()
        {
            ["ch"] = Label("精选草莓", "精选草莓",
                "连果蒂边都红透了，在走廊里就能闻到香味。值班的人把最大的一颗留给了来接班的那位。"),
            ["en"] = Label("Hand-selected strawberries", "Strawberry+",
                "Red right up to the stems. You can smell them from the hallway. The guard saved the biggest one for the guy coming to relieve him."),
            ["ru"] = Label("Отборная клубника", "Клубника+",
                "Ягоды покраснели до самых хвостиков. Запах чувствуется уже в коридоре. Дежурный оставил самую крупную ягоду сменщику.")
        },
        "potatoes" => new()
        {
            ["ch"] = Label("俄式蒜香煎土豆", "蒜香土豆",
                "土豆片和洋葱一起煎到边缘金黄，临出锅才撒上蒜末。平时吃饭得喊三遍。今天还没开口，凳子就不够了。"),
            ["en"] = Label("Russian-style fried potatoes with garlic", "Garlic spuds",
                "Sliced potatoes fried with onions until golden at the edges. The minced garlic went in at the last minute. It usually takes three calls to get everyone to dinner. Tonight we ran out of chairs before the first one."),
            ["ru"] = Label("Жареная картошка с чесноком по-русски", "Жарен. карт.",
                "Ломтики картошки обжарили с луком до румяной корочки, под конец добавили рубленый чеснок. Обычно к ужину приходится звать по три раза. Сегодня ещё никого не звали, а табуреток уже не хватило.")
        },
        "pickles" => new()
        {
            ["ch"] = Label("腌渍三蔬", "腌渍三蔬",
                "樱桃萝卜和小黄瓜加上几枝莳萝一起腌，萝卜皮把腌汁染成了淡粉色。菜还没吃完，想喝腌汁的人已经排上队了。"),
            ["en"] = Label("Pickled trio", "Pickles",
                "Radishes and mini cucumbers pickled with a few sprigs of dill. The radish skins have tinted the brine a pale pink. There's already a line for the brine and we haven't even finished the pickles."),
            ["ru"] = Label("Ассорти из солений с укропом", "Соленья",
                "Редиску и мелкие огурчики засолили с несколькими веточками укропа. От редиски рассол чуть порозовел. Соленья ещё не доели, а за рассолом уже очередь.")
        },
        "lecho" => new()
        {
            ["ch"] = Label("莱乔（Лечо）", "莱乔",
                "甜椒切成宽条，和番茄、洋葱一起炖软。以前每到秋天，阳台上总要码上整整一排这样的罐头。那时候还嫌占地方。"),
            ["en"] = Label("Lecho", "Lecho",
                "Wide strips of sweet pepper stewed with tomatoes and onions until tender. Every fall, jars of lecho lined the shelf on the balcony. To think we used to complain about the space they took up."),
            ["ru"] = Label("Лечо", "Лечо",
                "Сладкий перец нарезали широкими полосками и потушили с помидорами и луком. Каждую осень на балконе выстраивался целый ряд таких банок. И ведь ещё жаловались, что место занимают.")
        },
        "dessert" => new()
        {
            ["ch"] = Label("炼乳草莓", "炼乳草莓",
                "一碗新鲜草莓，浇上稠稠的炼乳。碗底积了一小汪粉红色的甜汁。拿勺子刮了半天，最后还是端起碗喝了。"),
            ["en"] = Label("Strawberries with condensed milk", "Berries",
                "Fresh strawberries drizzled with thick condensed milk. A little pool of pink syrup collects at the bottom. After chasing it around with a spoon, you end up tipping the bowl to your lips."),
            ["ru"] = Label("Клубника со сгущёнкой", "Десерт",
                "Свежая клубника под густым слоем сгущёнки. На дне осталось немного розового сиропа. За ним можно долго гоняться ложкой. Проще выпить прямо из миски.")
        },
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown greenhouse label")
    };
}
