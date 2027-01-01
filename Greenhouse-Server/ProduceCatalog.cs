using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Norvinsk.Harvest;

public sealed partial class ProduceRegistration
{
    // Index is the stable crop number used in saves. Food dimensions apply to both grades.
    private sealed record Crop(string Code, int SeedCost, int Price,
        int Width, int Height, double Weight, int Energy, int Water, int ChoiceEnergy, int ChoiceWater,
        Dictionary<string, LocaleDetails> SeedLabel, Dictionary<string, LocaleDetails> Normal,
        Dictionary<string, LocaleDetails> Choice, double SeedWeight = .014,
        string SeedSource = TeaPacket, string FoodSource = SaladBox);

    private static readonly Crop[] Crops =
    [
        // 0
        new("gh_tomato", Produce.SeedPrice, Produce.TomatoPrice, 1, 1, 0.32, 22, 28, 27, 35,
            new()
            {
                ["ch"] = Label("樱桃番茄种子", "番茄种", "从旧茶叶罐里翻出来的一包番茄种子，一份播一个土格。现在，翻到一个茶叶罐里没有茶叶，反而是件值得高兴的事。"),
                ["en"] = Label("Cherry tomato seeds", "T. seeds", "A packet of cherry tomato seeds found in an old tea tin. Enough to sow one plot. These days it's good news when you open a tea tin and find there's no tea in it."),
                ["ru"] = Label("Семена томата черри", "Семена", "Бумажный пакетик с семенами томата черри откопали в старой жестянке из-под чая. Хватит на одну грядку. Дожили. Открываешь банку чая и радуешься, что чая там нет.")
            },
            new()
            {
                ["ch"] = Label("新鲜樱桃番茄", "樱桃番茄", "地堡里长出来的一盒酸甜小番茄，洗干净的旧餐盒还残留着莳萝味。食用前无需寻找开罐器，这一点本身就值得庆祝。"),
                ["en"] = Label("Fresh cherry tomatoes", "Tomatoes", "A box of sweet, tangy cherry tomatoes grown in the bunker. The old lunch box still smells faintly of dill, even after a good wash. No need to hunt down a can opener before you eat. That alone is worth celebrating."),
                ["ru"] = Label("Свежие томаты черри", "Черри", "Кисло-сладкие помидорки черри, выращенные в бункере. Старый лоток отмыли на совесть, а укропом всё равно пахнет. Можно пообедать, не разыскивая консервный нож. Уже повод для праздника.")
            },
            new()
            {
                ["ch"] = Label("精选樱桃番茄", "精品番茄", "整串红透才舍得摘下来的番茄，颗颗完整。据说有人拿军用装备换过一盒。没人知道那个人亏了还是赚了。"),
                ["en"] = Label("Hand-selected cherry tomatoes", "Choice", "They waited until the whole cluster turned red before picking these tomatoes. Not a split skin in the lot. Word is someone traded military gear for a box. Nobody knows who got the better deal."),
                ["ru"] = Label("Отборные томаты черри", "Отборные", "Дождались, пока покраснеет вся кисть, и только тогда сорвали. Ни один помидор не треснул. Говорят, кто-то отдал за такой лоток комплект армейского снаряжения. Кто из двоих прогадал, до сих пор неясно.")
            }),
        // 1
        new("gh_beet", 5_000, 80_000, 1, 1, 0.37, 34, 15, 40, 18,
            new()
            {
                ["ch"] = Label("甜菜种子", "甜菜种", "干瘪丑陋的小种球，一粒能长出几株苗。每包播一个土格。很难想象这么不体面的东西，竟然是罗宋汤的起点。"),
                ["en"] = Label("Beet seeds", "Beet seed", "Each of these ugly, shriveled little beet seed clusters can produce several seedlings. One packet sows one plot. Hard to believe a pot of borscht starts with something this sorry-looking."),
                ["ru"] = Label("Семена свёклы", "Свёкла с.", "Мелкие сморщенные клубочки. Из каждого может проклюнуться сразу несколько ростков свёклы. Пакетика хватит на одну грядку. Трудно поверить, что с такой невзрачной мелочи начинается борщ.")
            },
            new()
            {
                ["ch"] = Label("新鲜甜菜", "甜菜", "刚洗净的几颗甜菜，汁水足以把双手染成红色。如果有人因此递给你一卷绷带，记得解释一下。"),
                ["en"] = Label("Fresh beets", "Beets", "A few freshly washed beets. Plenty of juice to stain both hands red. If someone offers you a roll of bandages, you might want to explain."),
                ["ru"] = Label("Свежая свёкла", "Свёкла", "Свёклу только что вымыли. Пары штук хватит, чтобы обе руки стали красными от сока. Если кто-нибудь протянет вам бинт, не забудьте объяснить, в чём дело.")
            },
            new()
            {
                ["ch"] = Label("精选甜菜", "精选甜菜", "切开后红得均匀，几乎没有白筋。如今在塔科夫煮一锅像样的罗宋汤，所需的人脉可能比找一把好枪还多。"),
                ["en"] = Label("Hand-selected beets", "Beets+", "Deep red all the way through, with hardly a white streak. These days, making a decent pot of borscht in Tarkov may take more connections than getting hold of a good gun."),
                ["ru"] = Label("Отборная свёкла", "Свёкла+", "На срезе свёкла ровного бордового цвета, почти без белых прожилок. Для кастрюли приличного борща в Таркове сейчас, пожалуй, нужно больше связей, чем для покупки хорошего ствола.")
            }),
        // 2
        new("gh_cabbage", 6_000, 170_000, 2, 2, 1.35, 52, 36, 62, 44,
            new()
            {
                ["ch"] = Label("卷心菜种子", "甘蓝种", "纸包里装着几粒深色种子，认真注明了品种和分装日期。唯一没写的是封锁什么时候结束。每包播一个土格。"),
                ["en"] = Label("Cabbage seeds", "Cab. seed", "A few dark seeds in a paper packet, carefully labeled with the variety and packing date. The only thing they forgot to put on there was when the blockade would end. One packet sows one plot."),
                ["ru"] = Label("Семена капусты", "Капуста с.", "Несколько тёмных семечек в бумажном пакетике. Аккуратно подписаны сорт и дата фасовки. Не указали только, когда снимут блокаду. Хватит на одну грядку.")
            },
            new()
            {
                ["ch"] = Label("新鲜卷心菜", "卷心菜", "一整颗脆生生的卷心菜。最近有人在仓库里为它腾出了四个格子，而没有抱怨。"),
                ["en"] = Label("Fresh cabbage", "Cabbage", "A whole head of crisp cabbage. Someone recently cleared four slots in their stash for one of these without a word of complaint."),
                ["ru"] = Label("Свежая капуста", "Капуста", "Целый кочан свежей хрустящей капусты. На днях кто-то освободил под него четыре клетки в схроне. Даже не выругался.")
            },
            new()
            {
                ["ch"] = Label("精选卷心菜", "精选卷心菜", "一颗紧实饱满、毫无虫眼的卷心菜。种植者坚称它的外叶保存率比自己的防弹衣还好。"),
                ["en"] = Label("Hand-selected cabbage", "Cabbage+", "A firm, full head of cabbage. The bugs haven't managed a single bite. The grower swears the outer leaves have held up better than his body armor."),
                ["ru"] = Label("Отборная капуста", "Капуста+", "Тугой, увесистый кочан без единой дырочки от гусениц. Тот, кто его вырастил, клянётся, что наружные листья сохранились лучше, чем его бронежилет.")
            }),
        // 3
        new("gh_potato", 6_500, 65_000, 1, 2, 0.48, 63, 5, 75, 7,
            new()
            {
                ["ch"] = Label("种薯", "种薯", "特意从晚餐里救出来的几颗带芽小土豆。每袋播一个土格。负责做饭的人对此颇有意见。"),
                ["en"] = Label("Seed potatoes", "Seed spuds", "A few small, sprouting potatoes rescued from dinner. One bag is enough to plant one plot. The cook has strong feelings about this."),
                ["ru"] = Label("Семенной картофель", "На посадку", "Несколько мелких проросших картофелин, вовремя спасённых от участи стать ужином. Пакета хватит на одну грядку. У повара на этот счёт особое мнение.")
            },
            new()
            {
                ["ch"] = Label("袋装烤土豆", "烤土豆", "留好种薯后，剩下的小土豆刷净烤熟装袋。如果在战局中饿了，撕开它就行。这次既不用开罐器，也不用瞪着罐头上的保质期。"),
                ["en"] = Label("Baked potatoes", "Potatoes", "Once the seed potatoes were set aside, the rest were scrubbed, baked and bagged. Hungry on a raid? Just tear the bag open. No can opener, no squinting at the expiration date on a tin."),
                ["ru"] = Label("Печёный картофель", "Картофель", "Картошку на посадку отложили, остальную мелочь оттёрли щёткой, запекли и ссыпали в пакет. Проголодаетесь в рейде — ешьте прямо из пакета. Не придётся ни искать консервный нож, ни разбирать срок годности на банке.")
            },
            new()
            {
                ["ch"] = Label("精选烤土豆", "精选烤土豆", "大小均匀、外皮金黄的烤土豆，内里松软。据说某位 PMC 为此专门在仓库里藏了一撮盐，谁也不许动。"),
                ["en"] = Label("Hand-selected baked potatoes", "Potatoes+", "Evenly sized baked potatoes with golden skins and fluffy centers. Rumor has it a PMC keeps a pinch of salt hidden in his stash just for these. Nobody else is allowed to touch it."),
                ["ru"] = Label("Отборный печёный картофель", "Карт.+", "Печёные картофелины одна к одной, с золотистой кожурой и рассыпчатой мякотью. Говорят, один боец ЧВК специально для них припрятал в схроне щепотку соли. Трогать никому не велено.")
            }, SeedWeight: .36, SeedSource: Buckwheat, FoodSource: Iskra),
        // 4
        new("gh_carrot", 5_000, 70_000, 1, 2, 0.42, 30, 23, 36, 28,
            new()
            {
                ["ch"] = Label("胡萝卜种子", "萝卜种", "极小的胡萝卜种子，纸包折了两道，每份播一个土格。拆包时请远离藏身处的通风口，上次的人还没找齐。"),
                ["en"] = Label("Carrot seeds", "Carrot seed", "Tiny carrot seeds in a paper packet folded over twice. Enough for one plot. Open well away from the vents in the Hideout. The last guy still hasn't found them all."),
                ["ru"] = Label("Семена моркови", "Морковь с.", "Семена моркови такие мелкие, что край бумажного пакетика загнули дважды. Хватит на одну грядку. Вскрывать подальше от вентиляционных решёток в убежище. В прошлый раз открыли рядом. До сих пор собирают.")
            },
            new()
            {
                ["ch"] = Label("新鲜胡萝卜", "胡萝卜", "一捆洗净的胡萝卜，掰开就能吃。不能真的改善夜视能力，但比一整套夜视仪便宜得多。"),
                ["en"] = Label("Fresh carrots", "Carrots", "A bunch of freshly washed carrots. Snap one in half and dig in. They won't improve your night vision, but they're a lot cheaper than a set of NVGs."),
                ["ru"] = Label("Свежая морковь", "Морковь", "Пучок мытой моркови. Разломил пополам — и ешь. Ночное зрение не улучшает, зато стоит куда дешевле ПНВ в полном комплекте.")
            },
            new()
            {
                ["ch"] = Label("精选胡萝卜", "精选胡萝卜", "清甜、细嫩，连芯也不发硬。在诺文斯克，未经工业加工却有甜味的东西已经可以被当作甜点了。"),
                ["en"] = Label("Hand-selected carrots", "Carrots+", "Sweet and tender right down to the core. In Norvinsk, anything that tastes sweet without the help of a factory qualifies as dessert."),
                ["ru"] = Label("Отборная морковь", "Морковь+", "Сладкая, нежная, даже сердцевина мягкая. В Норвинске всё сладкое, к чему не приложил руку пищекомбинат, уже считается десертом.")
            }),
        // 5
        new("gh_onion", 5_500, 75_000, 1, 1, 0.31, 16, 10, 20, 13,
            new()
            {
                ["ch"] = Label("洋葱种球", "种球", "挑出来晒干的小洋葱种球，每袋播一个土格。暂时别吃，忍住这一顿，未来还有许多顿。"),
                ["en"] = Label("Onion sets", "Onion sets", "Small onion sets, sorted and dried in the sun. One bag is enough to plant one plot. Try to resist eating them just yet. Hold out for one meal and there'll be plenty more."),
                ["ru"] = Label("Лук-севок", "Севок", "Мелкие луковички отобрали на посадку и подсушили на солнце. Пакета хватит на одну грядку. Обойдитесь за сегодняшним ужином без лука, и его хватит ещё на много ужинов.")
            },
            new()
            {
                ["ch"] = Label("新鲜洋葱", "洋葱", "几颗鲜洋葱，可以让一块干巴巴的黑面包变成一顿有尊严的饭。切的时候流泪，应该不算心理创伤。"),
                ["en"] = Label("Fresh onions", "Onions", "A few fresh onions can turn a dry hunk of black bread into a meal you can eat with dignity. Crying while you chop them probably doesn't count as psychological trauma."),
                ["ru"] = Label("Свежий лук", "Лук", "Несколько свежих луковиц. С ними даже кусок засохшего чёрного хлеба превращается во вполне достойный обед. Слёзы при нарезке за психотравму, надо полагать, не считаются.")
            },
            new()
            {
                ["ch"] = Label("精选洋葱", "精选洋葱", "外皮完整、内里清甜的上等洋葱。连不吃洋葱的 PMC 都说不错，至于为什么他以前不吃，谁也没问。"),
                ["en"] = Label("Hand-selected onions", "Onions+", "Choice onions with intact skins and sweet, mild flesh. Even the PMC who doesn't eat onions said they were good. Nobody asked why he used to avoid them."),
                ["ru"] = Label("Отборный лук", "Лук+", "Отборные луковицы в целой шелухе, сочные и сладковатые. Даже один боец ЧВК, который лука в рот не брал, сказал, что вкусно. А почему раньше не ел, никто не спросил.")
            }, SeedWeight: .15),
        // 6
        new("gh_dill", 4_000, 42_000, 1, 1, 0.08, 7, 5, 9, 7,
            new()
            {
                ["ch"] = Label("莳萝种子", "莳萝种", "从干花序上收集的莳萝种子，一份播一个土格。它终于能让地下室闻起来像厨房，而不是一间地下室。"),
                ["en"] = Label("Dill seeds", "Dill seed", "Dill seeds gathered from dried flower heads. Enough to sow one plot. At last, the basement can smell like a kitchen instead of a basement."),
                ["ru"] = Label("Семена укропа", "Укроп с.", "Семена укропа, собранные с высохших зонтиков. Пакетика хватит на одну грядку. Наконец-то в подвале запахнет кухней. До сих пор в нём пахло подвалом.")
            },
            new()
            {
                ["ch"] = Label("新鲜莳萝", "莳萝", "几枝扎成一束的鲜莳萝。食用价值不高，改善罐头鲱鱼的能力却远超其体积。"),
                ["en"] = Label("Fresh dill", "Dill", "A few sprigs of fresh dill tied together. Little nutritional value, but what they can do for a tin of herring is out of all proportion to their size."),
                ["ru"] = Label("Свежий укроп", "Укроп", "Несколько веточек свежего укропа, перевязанных бечёвкой. Самим укропом сыт не будешь. Зато для банки консервированной селёдки он делает удивительно много при таких скромных размерах.")
            },
            new()
            {
                ["ch"] = Label("精选莳萝", "精选莳萝", "只挑最香的嫩梢。你可以靠它让一锅罐头炖菜闻起来像家里的饭。当然，厨房里是谁做饭，还是得自己负责。"),
                ["en"] = Label("Hand-selected dill", "Dill+", "Only the most fragrant young tips made the cut. A few will make a pot of canned stew smell like a home-cooked meal. You'll still have to sort out who's doing the cooking."),
                ["ru"] = Label("Отборный укроп", "Укроп+", "Отобрали самые душистые молодые верхушки. С ними даже рагу из консервов пахнет как дома. За то, кого вы пустили к плите, укроп ответственности не несёт.")
            }),
        // 7
        new("gh_lettuce", 5_000, 50_000, 1, 1, 0.23, 11, 30, 14, 37,
            new()
            {
                ["ch"] = Label("生菜种子", "生菜种", "一包生菜种子，够播满一组水培架。纸包里夹着一张手绘的水培架示意图。图纸右下角还写着一句警告：别关水泵。"),
                ["en"] = Label("Lettuce seeds", "Lettuce seed", "A packet of lettuce seeds with a hand-drawn sketch of a hydroponic rack tucked inside. Enough to plant one full rack. A warning in the lower right corner reads, “Don't turn off the pump.”"),
                ["ru"] = Label("Семена салата", "Салат с.", "В бумажный пакетик с семенами салата вложили нарисованную от руки схему гидропонного стеллажа. Семян хватит на весь стеллаж. В правом нижнем углу чья-то приписка «Насос не выключать!»")
            },
            new()
            {
                ["ch"] = Label("新鲜生菜", "生菜", "一棵新鲜的水培生菜。第一次吃到它的人仔细检查了一遍背面，才相信这是食物，而不是用来装饰藏身处的植物。"),
                ["en"] = Label("Fresh lettuce", "Lettuce", "A fresh head of hydroponic lettuce. The first person to try it had to turn it over and inspect the underside before they believed it was food. They'd assumed it was there to brighten up the Hideout."),
                ["ru"] = Label("Свежий листовой салат", "Салат", "Кустик свежего салата с гидропоники. Первый, кому его подали, долго разглядывал листья с изнанки, прежде чем поверил, что это еда. Думал, в убежище завели комнатные растения.")
            },
            new()
            {
                ["ch"] = Label("精选生菜", "精选生菜", "叶心的几片尤其鲜嫩。鲜脆多汁，不过热量实在有限。饿到肚子叫的时候，请勿让它单独承担晚餐的职责。"),
                ["en"] = Label("Hand-selected lettuce", "Lettuce+", "The leaves at the heart are especially tender. Crisp, juicy and very short on calories. If your stomach's already growling, please don't ask this lettuce to handle dinner on its own."),
                ["ru"] = Label("Отборный листовой салат", "Салат+", "Сочный, хрустящий салат. Особенно нежны несколько листочков в самой сердцевине. Калорий маловато. Если в животе уже урчит, не возлагайте на салат всю ответственность за ужин.")
            }),
        // 8
        new("gh_cucumber", 6_000, 75_000, 1, 2, 0.45, 15, 42, 19, 52,
            new()
            {
                ["ch"] = Label("迷你黄瓜种子", "黄瓜种", "从老熟黄瓜里洗出来的干籽，每包播满一组水培架。为了收集这些种子，有一根黄瓜成功避开了所有人的嘴。"),
                ["en"] = Label("Mini cucumber seeds", "Cuke seed", "Seeds washed out of a fully ripe cucumber and dried. One packet is enough to plant a whole hydroponic rack. To make this possible, one cucumber managed to dodge everybody's teeth."),
                ["ru"] = Label("Семена мини-огурца", "Огурцы с.", "Семена вымыли из перезревшего огурца и высушили. Пакетика хватит на целый гидропонный стеллаж. Одному огурцу всё-таки удалось дожить до старости, так никому и не попав на зуб.")
            },
            new()
            {
                ["ch"] = Label("新鲜迷你黄瓜", "小黄瓜", "几根尚未被腌进罐子的脆嫩小黄瓜。此物在过去相当普通，现在已经到了拿来招待客人的地步。"),
                ["en"] = Label("Fresh mini cucumbers", "Cucumbers", "A few crisp little cucumbers that haven't made it into a pickle jar yet. These used to be an everyday sight. Now they're something you set out for guests."),
                ["ru"] = Label("Свежие мини-огурцы", "Огурцы", "Несколько молодых хрустящих огурчиков, которые пока не успели засолить. Когда-то самое обычное дело. Теперь такие ставят на стол, когда приходят гости.")
            },
            new()
            {
                ["ch"] = Label("精选迷你黄瓜", "精选小黄瓜", "每根都水灵饱满，轻轻一咬就响。某位老 PMC 建议不要在敌人附近食用，因为它比预想中更吵。"),
                ["en"] = Label("Hand-selected mini cucumbers", "Cucumbers+", "Plump and juicy, with a crunch at the slightest bite. An old PMC advises against eating these anywhere near the enemy. They're louder than you'd think."),
                ["ru"] = Label("Отборные мини-огурцы", "Огурцы+", "Крепкие, сочные огурчики. Чуть надкусишь — уже хрустят. Один ветеран ЧВК советует не есть их вблизи противника. Хрустят они куда громче, чем кажется.")
            }),
        // 9
        new("gh_garlic", 4_500, 45_000, 1, 1, .15, 12, 4, 15, 5,
            HarvestLabel("garlic_seed"), HarvestLabel("garlic"), HarvestLabel("garlic_choice"), SeedWeight: .08),
        // 10
        new("gh_radish", 4_000, 38_000, 1, 1, .19, 10, 18, 13, 22,
            HarvestLabel("radish_seed"), HarvestLabel("radish"), HarvestLabel("radish_choice")),
        // 11
        new("gh_pepper", 6_000, 85_000, 1, 1, .34, 23, 25, 28, 31,
            HarvestLabel("pepper_seed"), HarvestLabel("pepper"), HarvestLabel("pepper_choice")),
        // 12
        new("gh_strawberry", 7_500, 125_000, 1, 1, .27, 28, 32, 35, 40,
            HarvestLabel("strawberry_seed"), HarvestLabel("strawberry"), HarvestLabel("strawberry_choice"), SeedWeight: .12),
    ];
}
