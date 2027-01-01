using System.Globalization;
using TMPro;

namespace GreenhouseLab;

internal static class Ui {
    // Read the active EFT locale on the Unity thread, independent of OS culture.
    internal static string Language {get;private set;}="en";
    private static string lastCulture;
    internal static bool Refresh(){
        var locale=EFT.LocalizationManager.Instance?.Culture;
        if(locale==lastCulture || string.IsNullOrWhiteSpace(locale))return false;
        lastCulture=locale;
        var language=locale.Split('-', '_')[0].ToLowerInvariant() switch {
            "ch" or "zh" or "cn"=>"ch", "ru"=>"ru", _=>"en"
        };
        if(language==Language)return false;
        Language=language;
        return true;
    }

    internal static string Pick(string ch,string en,string ru)=>Language switch {
        "ch"=>ch, "ru"=>ru, _=>en
    };

    // Keep the game's font and fallback atlas on each cloned control.
    internal static void Fit(TMP_Text label,bool wrap=false){
        if(label==null||Language=="ch")return;
        float size=label.fontSize;
        if(size<=0)return;
        label.fontSizeMax=size;
        label.fontSizeMin=Math.Min(size,Math.Max(11f,size*.65f));
        label.enableAutoSizing=true;
        label.enableWordWrapping=wrap;
    }

    internal static string Name=>Pick("温室","Greenhouse","Теплица");
    internal static string DoorSwitch=>Pick("温室门开关","Greenhouse door switch","Выключатель двери теплицы");
    internal static string DoorAction(bool built,bool opened)=>!built
        ?Pick("检查门锁","Check lock","Проверить замок")
        :opened?Pick("关门","Close door","Закрыть дверь"):Pick("开门","Open door","Открыть дверь");
    internal static string DoorBlocked=>Pick("请先离开滑门轨道。","Step clear of the sliding door.","Отойдите от раздвижной двери.");
    internal static string Open=>Pick("打开种植区","Open planting menu","Открыть меню посадки");
    internal static string SoilPlot(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("土培格 {0}","Soil plot {0}","Грядка {0}"),arg0);
    internal static string HydroTray(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("水培箱 {0}","Hydroponic tray {0}","Гидропонный лоток {0}"),arg0);
    internal static string BuildFirst=>Pick("请在藏身处总览建设温室。","Build the Greenhouse in the Hideout overview first.","Сначала постройте теплицу на экране убежища.");
    internal static string BuildHere=>Pick("请先在藏身处总览中选择「温室」并完成建造。","Select the Greenhouse in the Hideout overview and finish construction first.","Выберите теплицу на экране убежища и завершите строительство.");
    internal static string BedTwo=>Pick("温室二级启用 02 号土床。","Soil bed 02 unlocks at Greenhouse level 2.","Грядка 02 откроется на 2-м уровне теплицы.");
    internal static string HydroLevel=>Pick("温室三级启用水培间。","Hydroponics unlock at Greenhouse level 3.","Гидропоника откроется на 3-м уровне теплицы.");
    internal static string Built(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("温室 {0:D2} 级已完工","Greenhouse level {0:D2} complete","Теплица построена до уровня {0:D2}"),arg0);
    internal static string Beds=>Pick("土培床","Soil beds","Грядки");
    internal static string Irrigation=>Pick("灌溉系统","Irrigation system","Система полива");
    internal static string HydroBench=>Pick("水培间与实验台","Hydroponics and propagation bench","Гидропоника и стол для семян");
    internal static string RewardOne=>string.Format(CultureInfo.InvariantCulture,
        Pick("启用土培格 01A、01B，可种植 {0} 种作物。","Grow {0} crops in soil plots 01A and 01B.","На грядках 01A и 01B можно выращивать {0} культур."),
        PlantOptions.Crops[0].Length);
    internal static string RewardTwo=>Pick("接通 02 号土床的水路，增加 02A、02B，四格可同时种植。","Connect bed 02 to the water supply to use plots 02A and 02B. Grow in four plots at once.","Подведите воду к грядке 02. С участками 02A и 02B можно засевать четыре участка одновременно.");
    internal static string RewardThree=>string.Format(CultureInfo.InvariantCulture,
        Pick("H1 可种生菜或草莓，H2 可种迷你黄瓜。实验台可用全部 {0} 种普通鲜品繁育种料。",
             "Grow lettuce or strawberries in H1 and mini cucumbers in H2. Use regular produce from all {0} crops at the propagation bench.",
             "На H1 можно выращивать салат или клубнику, на H2 — мини-огурцы. На столе можно получить посадочный материал из обычного урожая всех {0} культур."),
        FarmSpecies.Count);
    internal static string Build=>Pick("建造温室","Build Greenhouse","Построить теплицу");
    internal static string UpgradeTo(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("升级至 {0:D2} 级","Upgrade to level {0:D2}","Улучшить до ур. {0:D2}"),arg0);
    internal static string BackTo(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("返回 {0:D2} 级温室","Back to level {0:D2}","К теплице (ур. {0:D2})"),arg0);
    internal static string Finished=>Pick("温室已全部建成。","The Greenhouse is fully upgraded.","Теплица полностью улучшена.");
    internal static string BadRecord=>Pick("温室施工记录异常，已暂停上交。请检查存档。","Invalid construction data. Handovers are paused. Check your profile.","Ошибка данных строительства. Передача материалов приостановлена. Проверьте сохранение.");
    internal static string BuildingOffline=>Pick("材料已上交，离线期间继续施工。","Materials handed over. Construction continues offline.","Материалы переданы. Строительство продолжится и вне игры.");
    internal static string BedsAvailable=>Pick("原有床位照常使用。"," Existing plots remain usable."," Доступные грядки можно использовать как обычно.");
    internal static string BuildDesc=>Pick("把健身区后面的空房改成温室。施工期间无需供电。","Turn the room behind the Gym into a Greenhouse. Construction requires no power.","Оборудуйте теплицу за тренажёрным залом. Электричество для строительства не требуется.");
    internal static string UpgradeDesc=>Pick("升级期间原有床位照常使用，离线施工无需供电。","Keep using your plots during the upgrade. Work continues offline without power.","Во время улучшения грядки доступны. Работы идут и вне игры, без электричества.");
    internal static string TimeRemaining=>Pick("剩余时间","Time left","Осталось");
    internal static string Hours(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0} 小时","{0} h","{0} ч"),arg0);
    internal static string Wall=>Pick("易碎墙","Defective Wall","Аварийная стена");
    internal static string Gym=>Pick("健身区","Gym","Тренажёрный зал");
    internal static string Generator=>Pick("发电机","Generator","Генератор");
    internal static string Kitchen=>Pick("营养部","Nutrition Unit","Пищеблок");
    internal static string Workbench=>Pick("工作台","Workbench","Верстак");
    internal static string WaterCollector=>Pick("集水器","Water Collector","Водосборник");
    internal static string Illumination=>Pick("照明","Illumination","Освещение");
    internal static string Medstation=>Pick("医疗站","Medstation","Медблок");
    internal static string Area(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("设施 {0}","Area {0}","Зона {0}"),arg0);
    internal static string Requirements=>Pick("建造要求","Construction requirements","Требования для постройки");
    internal static string UpgradeNeeds(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("升级至 {0:D2} 级所需条件","Requirements for level {0:D2}","Требования для уровня {0:D2}"),arg0);
    internal static string Removed=>Pick("已拆除","Dismantled","Разобрана");
    internal static string NotRemoved=>Pick("待拆除","Dismantle first","Нужно разобрать");
    internal static string Level(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0} 级","Lvl {0}","Ур. {0}"),arg0);
    internal static string Bonuses=>Pick("当前加成","Current bonuses","Текущие бонусы");
    internal static string Unlocks=>Pick("建成后解锁","Unlocks on completion","После постройки");
    internal static string SoilOne=>Pick("土培 01A、01B","Soil plots 01A, 01B","Грядки 01A, 01B");
    internal static string SoilTwo=>Pick("土培 02A、02B","Soil plots 02A, 02B","Грядки 02A, 02B");
    internal static string HydroTwo=>Pick("水培 H1、H2 及种料繁育","Hydroponics H1, H2 and propagation","Гидропоника H1, H2 и заготовка семян");
    internal static string MaxLevel=>Pick("已达到最高等级","Maximum level reached","Достигнут максимальный уровень");
    internal static string Paused=>Pick("施工暂停","Construction paused","Строительство приостановлено");
    internal static string AreasNeeded=>Pick("前置设施未满足","Required Hideout areas not ready","Не готовы нужные зоны убежища");
    internal static string Checking=>Pick("正在清点物资…","Checking materials…","Проверка материалов…");
    internal static string NoMaterials=>Pick("仓库材料不足","Not enough materials in the stash","В схроне не хватает материалов");
    internal static string CanBuild=>Pick("可以建造","Ready to construct","Можно построить");
    internal static string CanUpgrade=>Pick("可以升级","Ready to upgrade","Можно улучшить");
    internal static string Finalizing=>Pick("正在验收","Finishing up","Завершение работ");
    internal static string Constructing=>Pick("建造中","Constructing","Строительство");
    internal static string Upgrading=>Pick("升级中","Upgrading","Улучшение");
    internal static string CheckGym=>Pick("请确认健身区已建成并重新进入藏身处","Make sure the Gym is built, then re-enter the Hideout.","Убедитесь, что тренажёрный зал построен, и снова войдите в убежище.");
    internal static string Busy=>Pick("仓库正在结算，请稍后","Stash update in progress. Please wait.","Схрон обновляется. Подождите.");
    internal static string StockChanged=>Pick("物资已变化，请核对仓库","Materials have changed. Check your stash.","Материалы изменились. Проверьте схрон.");
    internal static string Mismatch=>Pick("建造清单不一致，请确认两端温室版本相同","Construction lists differ. Check that client and server mod versions match.","Списки материалов не совпадают. Сверьте версии мода на клиенте и сервере.");
    internal static string BenchLevel=>Pick("温室三级开放实验台","The propagation bench unlocks at Greenhouse level 3.","Стол для семян откроется на 3-м уровне теплицы.");
    internal static string BenchChanged=>Pick("实验台状态已变化，请重新选择","Bench status changed. Select again.","Состояние стола изменилось. Повторите выбор.");
    internal static string BenchLoad=>Pick("繁育配方尚未加载，请确认两端温室版本一致","Propagation recipes not loaded. Check client and server mod versions.","Рецепты заготовки семян не загружены. Сверьте версии мода на клиенте и сервере.");
    internal static string BenchBusy=>Pick("仓库正在结算，请稍候","Updating stash. Please wait.","Схрон обновляется. Подождите.");
    internal static string Packing=>Pick("种料正在分装，请稍后领取","Packing planting stock. Collect it later.","Идёт фасовка посадочного материала. Заберите его позже.");
    internal static string BenchCheck=>Pick("请重新核对供电、材料和实验台状态","Check power, ingredients and bench status.","Проверьте питание, материалы и состояние стола.");
    internal static string Regular=>Pick("繁育需要一份对应的普通鲜品","Use one regular fresh item of the matching crop.","Нужна одна порция свежего урожая нужной культуры обычного качества.");
    internal static string BenchInUse=>Pick("实验台正在使用，请稍后再试","Bench in use. Try again later.","Стол занят. Повторите попытку позже.");
    internal static string Stored(object arg0,object arg1)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0} × {1} 已入库","Added to stash: {0} × {1}","В схрон добавлено: {0} × {1}"),arg0,arg1);
    internal static string Started(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0} 开始繁育","Propagation started: {0}","Начата заготовка: {0}"),arg0);
    internal static string Cancel=>Pick("已取消上交","Handover canceled","Передача отменена");
    internal static string CheckSpace=>Pick("请核对实验台状态和仓库空间","Check the bench and free space in your stash.","Проверьте стол и свободное место в схроне.");
    internal static string Recipes=>Pick("温室配方尚未加载，请确认两端版本一致","Greenhouse recipes not loaded. Check client and server mod versions.","Рецепты теплицы не загружены. Сверьте версии мода на клиенте и сервере.");
    internal static string Plant=>Pick("种植","Planting","Посадка");
    internal static string Bench=>Pick("种料繁育","Propagation","Семена");
    internal static string Upgrade=>Pick("升级","Upgrade","Улучшить");
    internal static string Save(int crop)=>crop switch {
        3=>Pick("留种","Save tubers","На посадку"),
        5=>Pick("留种","Save sets","На посадку"),
        9=>Pick("留蒜瓣","Save cloves","На посадку"),
        12=>Pick("留苗","Save seedlings","На рассаду"),
        _=>Pick("留种","Save seeds","На семена")
    };
    internal static string GoldHint=>Pick(
        "G-02 · 本茬用时减半，产量翻倍。确认上交才扣 1 包。",
        "G-02 · Half the time, double the yield. One pack spent on handover.",
        "G-02 · Вдвое быстрее, двойной урожай. При сдаче уйдёт 1 пакет.");
    internal static string GoldRemoveHint=>Pick(
        "撤下 G-02，恢复普通种植。尚未扣除物资。",
        "Remove G-02 to grow normally. No supplies spent yet.",
        "Уберите G-02 для обычной посадки. Материалы ещё в схроне.");
    internal static string GoldMissing=>Pick("仓库没有 G-02，请撤下增效剂","No G-02 in stash. Remove the booster.","В схроне нет G-02. Уберите усилитель.");
    internal static string GoldPreview=>Pick("本茬加 1 包 G-02 · 用时减半 · 收成翻倍 · 至少 1 份精选","1 G-02 this cycle · Half the time · Double yield · At least 1 hand-selected item","1 пакет G-02 на цикл · Вдвое быстрее · Двойной урожай · Минимум 1 отборная порция");
    internal static string PowerOff=>Pick("发电机已关闭","Generator off","Генератор выключен");
    internal static string BenchInfo=>Pick("每批用 1 份普通鲜品 · 土豆须用生土豆","1 regular fresh item per batch · Use raw potatoes","1 порция обычного свежего урожая · Картофель только сырой");
    internal static string Current(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("当前床位  {0}    ·    Esc 返回","Plot {0}    ·    Esc to go back","Участок {0}    ·    Esc для возврата"),arg0);
    internal static string UnlockHydro=>Pick("温室 03 级开放水培和实验台","Hydroponics and bench unlock at Greenhouse level 03","Гидропоника и стол для семян доступны с уровня 03");
    internal static string HydroNeed=>Pick("水培需要集水器或可用滤水器","Hydroponics require a Water Collector or a usable water filter","Для гидропоники нужен водосборник или пригодный фильтр для воды");
    internal static string Details=>Pick("设施详情","Area info","О зоне");
    internal static string InProgress=>Pick("施工中  ›","Building  ›","Стройка  ›");
    internal static string NextLevel=>Pick("升级  ›","Upgrade  ›","Улучшить  ›");
    internal static string Remove=>Pick("撤下","Remove","Убрать");
    internal static string Confirm=>Pick("确认留种","Confirm","Подтвердить");
    internal static string Tend=>Pick("照料","Tend","Уход");
    internal static string GoldGrade=>Pick("精选 1 份\n照料后 2 份","1 selected\n2 if tended","Отборных: 1\nС уходом: 2");
    internal static string Grade(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("精选 {0}","Hand-selected: {0}","Отборных: {0}"),arg0);
    internal static string ConfirmSeeds(object arg0,object arg1,object arg2)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0}   {1}{2} · 再点确认","{0}   {1}{2} · Click again to confirm","{0}   {1}{2} · Нажмите ещё раз для подтверждения"),arg0,arg1,arg2);
    internal static string NoFresh=>Pick("，不收鲜品",", no fresh produce",", без свежего урожая");
    internal static string TurnOn=>Pick("先打开藏身处发电机，再上交种植材料。","Turn on the Hideout generator before handing over supplies.","Включите генератор в убежище перед передачей материалов.");
    internal static string HydroNeeded=>Pick("水培需要一级集水器或仓库里有余量的滤水器。","Hydroponics require a level 1 Water Collector or a water filter with uses left in the stash.","Для гидропоники нужен водосборник ур. 1 или фильтр с остатком ресурса в схроне.");
    internal static string PlotChanged=>Pick("床位状态已刷新，请重新选择操作。","Plot status updated. Select an action again.","Состояние участка обновлено. Выберите действие заново.");
    internal static string NoKitchen=>Pick("未找到营养部。","Nutrition Unit not found.","Пищеблок не найден.");
    internal static string Full=>Pick("暂无空闲土格","Soil plots full","Грядки заняты");
    internal static string Plot(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("土培  {0}","Soil  {0}","Грядка  {0}"),arg0);
    internal static string Aim=>Pick("面向土培格或水培架按 F7 · 空土培格和空 H1 可按 F6 换种","Face a plot or tray and press F7 · F6 changes crops on an empty soil plot or empty H1","Наведитесь на грядку или лоток и нажмите F7 · F6 меняет культуру на свободной грядке или свободном H1");
    internal static string Disabled=>Pick("温室场景已停用。","Greenhouse scene disabled. ","Сцена теплицы отключена. ");
    internal static string Duplicate=>Pick(ReleaseGuard.Duplicate,"Multiple Greenhouse clients detected. Exit the game, back up your files and keep only one copy in BepInEx/plugins/NorvinskGreenhouse.","Найдено несколько копий клиента теплицы. Выйдите из игры, сделайте резервную копию и оставьте один экземпляр в BepInEx/plugins/NorvinskGreenhouse.");
    internal static string FixedLocation=>Pick("温室位置由当前布局决定，无法单独移动。","The greenhouse position is fixed by the layout.","Расположение теплицы задано планировкой.");
    internal static string Extension=>Access(FarmPlace.Unavailable);
    internal static string Access(FarmPlace place)=>place switch{
        FarmPlace.Waiting=>Pick("建成 HE 最远房间后开放入口，仍可管理和收获。","Build the HE Far Room for access. You can still manage and harvest.","Постройте дальнюю комнату HE для входа. Управление и сбор урожая доступны."),
        FarmPlace.Conflict=>Pick("布局冲突，实体入口已暂停。仍可管理和收获。","Layout conflict. Entry paused. Management and harvest are available.","Конфликт планировки. Вход закрыт. Управление и сбор урожая доступны."),
        FarmPlace.Unavailable=>Pick("请检查 HE 版本和服务端。仍可管理和收获。","Check the HE build and server. Management and harvest are available.","Проверьте версию HE и сервер. Управление и сбор урожая доступны."),
        _=>""
    };
    internal static string MissingPath=>Pick(ReleaseGuard.MissingPath,"Greenhouse client not found. Install the complete client in BepInEx/plugins/NorvinskGreenhouse and restart.","Клиент теплицы не найден. Установите клиент целиком в BepInEx/plugins/NorvinskGreenhouse и перезапустите игру.");
    internal static string Harvested(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0} 已采收 · 若仓库未更新，请重新进入游戏","{0} harvested · Restart the game if the stash has not updated","Урожай с участка {0} собран · Если схрон не обновился, перезапустите игру"),arg0);
    internal static string Notify(object arg0,object arg1)=>
        string.Format(CultureInfo.InvariantCulture,Pick("温室 {0} · {1}","Greenhouse {0} · {1}","Теплица {0} · {1}"),arg0,arg1);
    internal static string Wait=>Pick("正在等待仓库结算，请稍候","Waiting for the stash to update","Ожидание обновления схрона");
    internal static string CheckPlot=>Pick("正在确认仓库和床位，请稍候","Checking stash and plot. Please wait.","Проверка схрона и участка. Подождите.");
    internal static string Sync=>Pick("温室同步失败，请先核对仓库和种植进度","Greenhouse sync failed. Check your stash and crop progress.","Сбой синхронизации теплицы. Проверьте схрон и состояние посадок.");
    internal static string CheckHarvest=>Pick("正在核对采收结果，请稍候","Checking harvest results. Please wait.","Проверка урожая. Подождите.");
    internal static string Canceled=>Pick("已取消","Canceled","Отменено");
    internal static string CheckItems=>Pick("请检查物资和仓库空位","Check supplies and free space in your stash.","Проверьте материалы и свободное место в схроне.");
    internal static string Offline=>Pick("材料已上交，离线也会继续施工","Materials handed over. Work continues offline.","Материалы переданы. Работы продолжатся и вне игры.");
    internal static string NoResponse=>Pick("未收到施工确认，请刷新后检查仓库","Construction not confirmed. Refresh and check your stash.","Начало работ не подтверждено. Обновите данные и проверьте схрон.");
    internal static string GoldSown(object arg0,object arg1,object arg2)=>
        string.Format(CultureInfo.InvariantCulture,Pick("G-02 · {0}第 {1} 茬 · {2}","G-02 · {0} · Cycle {1} · {2}","G-02 · {0} · Цикл {1} · {2}"),arg0,arg1,arg2);
    internal static string Sown(object arg0,object arg1,object arg2)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0} 已播种 · 第 {1} 茬 · {2}","{0} planted · Cycle {1} · {2}","Посадка: {0} · Цикл {1} · {2}"),arg0,arg1,arg2);
    internal static string Refilled(object arg0,object arg1,object arg2)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0} 已补料 · 第 {1} 茬 · {2}","{0} resupplied · Cycle {1} · {2}","Запасы пополнены: {0} · Цикл {1} · {2}"),arg0,arg1,arg2);
    internal static string Received(object arg0,object arg1)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0}已入库 · {1}","Stashed {0} · {1}","В схроне: {0} · {1}"),arg0,arg1);
    internal static string Kept=>Pick(" · 植株保留，可继续补料"," · Refill to regrow"," · Пополните запасы");
    internal static string Replant=>Pick(" · 可重新播种"," · Plot free"," · Можно сажать");
    internal static string NoPlant=>Pick("已取消上交 · 未开始种植","Handover canceled · Nothing planted","Передача отменена · Посадка не начата");
    internal static string Unconfirmed=>Pick("未收到结算确认，请检查仓库空位和物资","Transfer not confirmed. Check stash space and supplies.","Передача не подтверждена. Проверьте место в схроне и материалы.");
    internal static string FacePlot=>Pick("请对准对应的床位再操作","Face the correct plot first.","Сначала наведитесь на нужный участок.");
    internal static string Updated=>Pick("状态已更新 · ","Status updated · ","Состояние обновлено · ");
    internal static string Tended=>Pick("已照料 · ","Tended · ","Уход выполнен · ");
    internal static string Yield(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0} 份收成","Yield {0}","Урожай {0}"),arg0);
    internal static string Selected(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("（含精选 {0}）"," (hand-selected: {0})"," (отборных: {0})"),arg0);
    internal static string PlantingStock(int crop,int count)=>string.Format(CultureInfo.InvariantCulture,crop switch {
        3=>Pick("{0} 份种薯","Seed potatoes × {0}","Семенной картофель × {0}"),
        5=>Pick("{0} 份种球","Onion sets × {0}","Лук-севок × {0}"),
        9=>Pick("{0} 瓣种蒜","Garlic cloves × {0}","Зубчики чеснока × {0}"),
        12=>Pick("{0} 株草莓苗","Strawberry seedlings × {0}","Рассада клубники × {0}"),
        _=>Pick("{0} 袋种子","Seed packets × {0}","Пакеты семян × {0}")
    },count);
    internal static string Ready=>Pick("已成熟","Ready to harvest","Урожай созрел");
    internal static string Recheck=>Pick("请重新查看床位","Check the plot again","Проверьте участок ещё раз");
    internal static string Remaining=>Pick("剩余","Time left","Осталось");
    internal static string NoPower=>Pick("断电暂停","Paused (no power)","Пауза (нет питания)");
    internal static string UpgradeFirst=>Pick("请先升级温室","Upgrade the Greenhouse first.","Сначала улучшите теплицу.");
    internal static string OnlyEmpty=>Pick(" · 仅空土培格和空 H1 可换种"," · Change crops only on an empty soil plot or empty H1"," · Смена культуры доступна только на свободной грядке или свободном H1");
    internal static string CycleControls=>Pick(" · F6 换种，F7 查看投料"," · F6 change crop, F7 view supplies"," · F6 сменить культуру, F7 проверить материалы");
    internal static string SeedControls=>Pick("成熟后 F5 留种 · 空土培格或空 H1 按 F6 换种","F5 saves planting stock when ripe · F6 changes crops on an empty soil plot or empty H1","F5 заготовить материал после созревания · F6 сменить культуру на свободной грядке или свободном H1");
    internal static string StartGenerator=>Pick("请先启动发电机","Turn on the generator first.","Сначала включите генератор.");
    internal static string HydroFilter=>Pick("水培需要一级集水器或仓库中有余量的普通滤水器","Hydroponics require a level 1 Water Collector or a standard water filter with uses left in the stash.","Для гидропоники нужен водосборник ур. 1 или обычный фильтр с остатком ресурса в схроне.");
    internal static string FirstInputs(object arg0,object arg1)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0}、满瓶水、{1}各一份 · 再按 F7 确认","1 × {0}, 1 full water bottle, 1 × {1} · F7 again to confirm","{0}, полная бутылка воды и {1} (по 1 ед.) · Ещё раз F7 для подтверждения"),arg0,arg1);
    internal static string MoreInputs(object arg0,object arg1)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0} · 补料 · 满瓶水、{1}各一份 · 再按 F7 确认","{0} · Resupply: 1 full water bottle and 1 × {1} · F7 again to confirm","{0} · Пополнение: полная бутылка воды и {1} (по 1 ед.) · Ещё раз F7 для подтверждения"),arg0,arg1);
    internal static string Change=>Pick("，F6 换种",", F6 change crop",", F6 сменить культуру");
    internal static string SaveConfirm(object arg0,object arg1)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0}留种 · {1} · 再按 F5 确认","Save planting stock for {0} · {1} · F5 again to confirm","Оставить для посадки · {0} · {1} · Ещё раз F5 для подтверждения"),arg0,arg1);
    internal static string WhenReady=>Pick(" · 成熟后可留种 · "," · Save planting stock when ripe · "," · Материал для посадки можно собрать после созревания · ");
    internal static string Cycle(object arg0,object arg1,object arg2)=>
        string.Format(CultureInfo.InvariantCulture,Pick("{0} · 第 {1} 茬 · {2}","{0} · Cycle {1} · {2}","{0} · Цикл {1} · {2}"),arg0,arg1,arg2);
    internal static string CareDone=>Pick(" · 已照料"," · Tended"," · Уход выполнен");
    internal static string CareAfter=>Pick(" · 过半后可照料"," · Tend after the halfway point"," · Уход доступен со второй половины цикла");
    internal static string MissingPlans=>Pick("种植配方尚未加载，请确认两端温室版本一致","Planting recipes not loaded. Check client and server mod versions.","Рецепты посадки не загружены. Сверьте версии мода на клиенте и сервере.");
    internal static string CheckGold=>Pick("请核对 G-02 库存，未上交物资","Check your G-02 stock. No supplies were handed over.","Проверьте запасы G-02. Материалы не переданы.");
    internal static string Water=>Pick("0.6L 满瓶水","Full 0.6 L water bottle","Полная бутылка воды 0,6 л");
    internal static string Soil=>Pick("肥料土包","Potting mix","Питательный грунт");
    internal static string Solution=>Pick("营养液","Nutrient concentrate","Концентрат для гидропоники");
    internal static string Gold=>Pick("G-02 黄金颗粒","G-02 Golden Granules","Золотые гранулы G-02");
    internal static string Missing(object arg0)=>
        string.Format(CultureInfo.InvariantCulture,Pick("仓库缺少{0} · 可向野格购买种料，向治疗师购买水","Missing: {0} · Buy planting stock from Jaeger and water from Therapist.","В схроне нет: {0} · Посадочный материал продаёт Егерь, воду — Терапевт."),arg0);
    internal static string BusyPlot=>Pick("床位忙，请先完成当前批次","Plot in use. Finish the current cycle first.","Участок занят. Сначала завершите текущий цикл.");
    internal static string Materials=>Pick("请核对建造材料 · 回车确认 · Esc 取消","Check construction materials · Enter to confirm · Esc to cancel","Проверьте стройматериалы · Enter подтвердить · Esc отменить");
    internal static string GoldHandIn=>Pick("本茬额外上交 1 包 G-02 · 用时减半，收成翻倍，至少 1 份精选 · Esc 取消","Add 1 G-02 this cycle · Half the time, double yield, at least 1 hand-selected item · Esc to cancel","Добавить 1 пакет G-02 на цикл · Время вдвое меньше, двойной урожай, минимум 1 отборная порция · Esc отменить");
    internal static string ChooseWater=>Pick("请选择满瓶水 · 回车确认 · Esc 取消","Select a full water bottle · Enter to confirm · Esc to cancel","Выберите полную бутылку воды · Enter подтвердить · Esc отменить");
    internal static string ChooseStock=>Pick("请核对种料来源 · 回车确认 · Esc 取消","Check the source item · Enter to confirm · Esc to cancel","Проверьте исходный продукт · Enter подтвердить · Esc отменить");
    internal static string NotRipe=>Pick("收成尚未备好，请稍后采收","Harvest not ready. Try again later.","Урожай ещё не готов. Попробуйте позже.");

    internal static string Conflict(string warning)=>warning
        .Replace(ReleaseGuard.Duplicate,Duplicate)
        .Replace(ReleaseGuard.Extension,Extension)
        .Replace(ReleaseGuard.MissingPath,MissingPath);
}

internal sealed partial class Room {
    private static string CropLabel(int index)=>Ui.Language switch {
        "ch"=>CropNames[index], "ru"=>RuCrops[index], _=>EnCrops[index]
    };
    private static string SeedLabel(int index)=>Ui.Language switch {
        "ch"=>index switch {3=>"种薯",5=>"洋葱种球",9=>"种蒜瓣",12=>"草莓苗",_=>CropNames[index]+"种子"},
        "ru"=>RuSeeds[index], _=>EnSeeds[index]
    };
    private static readonly string[] EnCrops=["Cherry tomatoes","Beet","Cabbage","Potatoes","Carrot","Onion","Dill","Lettuce","Mini cucumbers",
        "Garlic","Radish","Sweet pepper","Strawberry"];
    private static readonly string[] RuCrops=["Томаты черри","Свёкла","Капуста","Картофель","Морковь","Лук","Укроп","Салат","Мини-огурцы",
        "Чеснок","Редис","Сладкий перец","Клубника"];
    private static readonly string[] EnSeeds=["Cherry tomato seeds","Beet seeds","Cabbage seeds","Seed potatoes","Carrot seeds","Onion sets","Dill seeds","Lettuce seeds","Mini cucumber seeds",
        "Garlic cloves","Radish seeds","Sweet pepper seeds","Strawberry seedlings"];
    private static readonly string[] RuSeeds=["Семена томата черри","Семена свёклы","Семена капусты","Семенной картофель","Семена моркови","Лук-севок","Семена укропа","Семена салата","Семена мини-огурца",
        "Зубчики чеснока","Семена редиса","Семена сладкого перца","Рассада клубники"];
}
