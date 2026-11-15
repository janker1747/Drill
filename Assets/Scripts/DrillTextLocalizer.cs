using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Localizes scene-authored captions while preserving the original text for language changes.</summary>
public sealed class DrillTextLocalizer : MonoBehaviour
{
    private sealed class TextState { public string original, translated; }
    private readonly Dictionary<TMP_Text, TextState> states = new Dictionary<TMP_Text, TextState>();
    private TMP_Text[] labels = System.Array.Empty<TMP_Text>();
    private float nextScan;

    private static readonly Dictionary<string,string> Exact = new Dictionary<string,string>
    {
        {"АРТЕФАКТЫ","ARTIFACTS"},{"ГЕОРАЗВЕДКА","GEOLOGY"},{"ГЛУБИНА","DEPTH"},
        {"РИКОШЕТ БУРА","DRILL RICOCHET"},{"ЗАБЛОКИРОВАНО","LOCKED"},{"ЗАПУСТИТЬ","LAUNCH"},
        {"ЗАРАБОТАНО","EARNED"},{"ЗДОРОВЬЕ","HEALTH"},{"ИССЛЕДОВАТЬ","RESEARCH"},
        {"ИТОГИ ЗАБЕГА","RUN RESULTS"},{"КАТОК","ROLLER"},{"ЛЕДЯНОЙ СЛЕД","ICE TRAIL"},
        {"МАГАЗИН","SHOP"},{"МАСТЕРСКАЯ","WORKSHOP"},{"МУЗЫКА","MUSIC"},{"НАЖМИ","TAP"},
        {"НАЖМИ В ЦЕНТРЕ","TAP IN THE CENTER"},{"НАЗАД","BACK"},{"НАСТРОЙКИ","SETTINGS"},
        {"НАЧАТЬ СПУСК","START DESCENT"},{"ОСОБЫЕ МОДУЛИ","SPECIAL MODULES"},{"ОЧИСТИТЬ","CLEAR"},
        {"ПАУЗА","PAUSED"},{"ПИЛОТ НА СВЯЗИ","PILOT ONLINE"},{"ПИЛОТЫ","PILOTS"},
        {"ПОДГОТОВКА К СПУСКУ","PREPARE FOR DESCENT"},{"ПОРОДА","ROCK"},{"ПОРОДЫ","ROCKS"},
        {"ПОРОДЫ В ЗАБЕГЕ","RUN ROCKS"},{"ПОСЛЕ","AFTER"},{"ПОСЛЕДНИЙ ЗАБЕГ","LAST RUN"},
        {"ПРОДОЛЖИТЬ","RESUME"},{"ПРОПУСТИТЬ","SKIP"},{"РЕАКТИВНЫЙ СТАРТ","JET START"},
        {"СЕЙЧАС","CURRENT"},{"СКОРОСТЬ","SPEED"},{"СТРЕЛКИ НА ЭКРАНЕ","ON-SCREEN ARROWS"},
        {"СУПЕР МОДУЛЬ","SUPER MODULE"},{"СУПЕР УЛУЧШЕНИЯ","SUPER UPGRADES"},
        {"СУПЕРУЛУЧШЕНИЯ","SUPER UPGRADES"},
        {"СЛОТЫ БОНУСОВ","BONUS SLOTS"},{"КРЕПЛЕНИЯ ОБВЕСОВ","ATTACHMENT MOUNTS"},
        {"Ещё один обычный бонус в забеге. До пяти слотов.","One more bonus per run. Up to five slots."},
        {"Ещё один обвес на машине. До пяти креплений.","One more attachment on the drill. Up to five mounts."},
        {"УЛУЧШЕНИЯ","UPGRADES"},{"УЛУЧШИТЬ","UPGRADE"},{"УРОН","DAMAGE"},{"УРОН БУРА","DRILL DAMAGE"},
        {"УСТАНОВЛЕНО","INSTALLED"},{"ХОДЫ","MOVES"},{"ЭФФЕКТЫ","EFFECTS"},
        {"ВЫБЕРИТЕ ПРЕДМЕТ","CHOOSE AN ITEM"},{"УЛУЧШИТЕ ПРЕДМЕТ","UPGRADE AN ITEM"},
        {"ЧИСЛА: БЫЛО → СТАНЕТ","VALUES: BEFORE → AFTER"},{"ОБРАЗЦЫ ПОРОД","ROCK SAMPLES"},
        {"ОБРАЗЦЫ АРТЕФАКТОВ","ARTIFACT SAMPLES"},{"БАЗОВАЯ ПОРОДА","BASIC ROCK"},
        {"ИЗУЧЕНО","RESEARCHED"},{"НЕ ИЗУЧЕНО","NOT RESEARCHED"},{"ОТКРЫТ ДЛЯ ЗАБЕГОВ","UNLOCKED"},
        {"ОТКРОЙТЕ ДЛЯ ЗАБЕГОВ","UNLOCK FOR RUNS"},{"НЕ ХВАТАЕТ МОНЕТ","NOT ENOUGH COINS"},
        {"ОТКРЫТ","UNLOCKED"},{"СКОРО","COMING SOON"},{"НОВЫЙ РЕКОРД","NEW RECORD"},
        {"ПЕРВЫЙ СПУСК ВПЕРЕДИ","FIRST DESCENT AHEAD"},{"ВЫБРАНА","SELECTED"},{"ВЫБРАТЬ","SELECT"},
        {"ОТКРОЙТЕ ПРЕДЫДУЩУЮ","UNLOCK PREVIOUS SLOT"},{"ИЗУЧЕННЫЕ ПОРОДЫ — НАЖМИТЕ ДЛЯ ВЫБОРА","TAP A RESEARCHED ROCK"},
        {"ДОПОЛНИТЕЛЬНАЯ ПОРОДА ДЛЯ ЗАБЕГА","OPTIONAL ROCK FOR THE RUN"},
        {"Пока нет изученных пород.\nОткройте их в георазведке.","No researched rocks yet.\nResearch them in the geology shop."},
        {"Улучшения сохраняются между забегами.","Upgrades persist between runs."},
        {"Улучшение установлено навсегда.","Upgrade permanently installed."},
        {"Недостаточно монет или достигнут предел.","Not enough coins or maximum level reached."},
        {"ПРОНЕСЛО!","SAFE!"},{"КАТОК УСИЛЕН","ROLLER UPGRADED"},{"ПРОВЕРКА КАТКА","ROLLER SPIN"},
        {"УСИЛЕННЫЙ БОНУС","ENHANCED BONUS"},{"БОНУС КАТКА","ROLLER BONUS"},
        {"УЖЕ УСТАНОВЛЕНО","ALREADY ACTIVE"},{"Три разных символа — без усиления.","Three different symbols: no upgrade."},
        {"УРОВЕНЬ I","LEVEL I"},{"МАКС.","MAX"},{"ПЕРЕРАБОТКА","PROCESSING"},{"ГОТОВО","DONE"},
        {"Поймай момент и начни забег на глубине 500–2000 м.","Time your tap to start the run at 500–2000 m."},
        {"Остаток урона пробивает камни по прямой. До трёх камней за удар.","Excess damage carries straight ahead. Up to three rocks per hit."},
        {"Каждый десятый шаг оставляет мину, замораживающую Каток на 3 с.","Every tenth step leaves a mine that freezes the Roller for 3 s."},
        {"ДОСТУПНО К ПОКУПКЕ","AVAILABLE TO BUY"},{"УСТАНОВЛЕНО И ВКЛЮЧЕНО","INSTALLED AND ENABLED"},
        {"УСТАНОВЛЕНО - ВЫКЛЮЧЕНО","INSTALLED - DISABLED"},{"ВЫКЛЮЧИТЬ","DISABLE"},{"ВКЛЮЧИТЬ","ENABLE"},
        {"МАКСИМАЛЬНЫЙ УРОВЕНЬ","MAXIMUM LEVEL"},{"МАКСИМУМ","MAXIMUM"},{"ВЫБРАНО","SELECTED"},
        {"БАЗОВАЯ","BASIC"},{"У породы нет дополнительного эффекта.","This rock has no additional effect."},
        {"ИСКАТЬ В СЛЕДУЮЩЕМ СКАНЕ","SEARCH IN THE NEXT SCAN"},{"ОСОБЫЕ МОДУЛИ БУРА","SPECIAL DRILL MODULES"},
        {"ВОССТ.","RECOV."},{"НАЖМИТЕ ПОРОДУ, ЧТОБЫ ВЫБРАТЬ","TAP A ROCK TO SELECT"},
        {"Откройте ячейку навсегда.","Permanently unlock this slot."},
        {"Урон одного удара по камню","Damage dealt to a rock per hit"},{"ЗАПАС ХОДОВ","MOVE CAPACITY"},
        {"ВОССТАНОВЛЕНИЕ","RECOVERY"},{"ПРОЧНОСТЬ КОРПУСА","HULL STRENGTH"},{"СКОРОСТЬ ДВИЖЕНИЯ","MOVE SPEED"},
        {"Больше ходов в запасе","Increase maximum moves"},{"Меньше секунд на один ход","Recover moves faster"},
        {"Больше здоровья при старте","Start with more health"},{"Быстрее переезд между клетками","Move between cells faster"},
        {"Описание эффекта породы","Rock effect description"},{"НАЖМИ В ЦЕНТРЕ ШКАЛЫ","TAP IN THE CENTER OF THE METER"},
        {"ПОРОДА ИЗУЧЕНА","ROCK RESEARCHED"},{"Артефакт открыт для будущих находок.","Artifact unlocked for future runs."},
        {"Открытие недоступно или монет недостаточно.","Unavailable or not enough coins."},{"Каталог пуст","Catalog is empty"},
        {"Все бонусы уже усилены до II уровня.","All bonuses are already at level II."}
    };
    private static readonly string[,] Fragments = {
        {"МОНЕТЫ:","COINS:"},{"НЕ ХВАТАЕТ МОНЕТ:","NOT ENOUGH COINS:"},
        {"МОНЕТ","COINS"},{"монет","coins"},{"РЕКОРД:","RECORD:"},
        {"Глубина:","Depth:"},{"ГЛУБИНА","DEPTH"},{"ЗАРАБОТАНО","EARNED"},
        {"ДОПОЛНИТЕЛЬНЫЕ","OPTIONAL"},{"ЯЧЕЙКА ","SLOT "},{"ОБНОВИТЬ:","REROLL:"},
        {"ОТКРЫТЬ ЗА ","UNLOCK FOR "},{"ИССЛЕДОВАТЬ ЗА ","RESEARCH FOR "},{"НАНЯТЬ ЗА ","HIRE FOR "},
        {"ОТКРОЕТСЯ НА ","UNLOCKS AT "},{"УСТАНОВИТЬ  ","INSTALL  "},{"АНАЛИЗ: ","RESEARCH: "},
        {"СЛОТЫ: ","SLOTS: "},{" — ВЫБЕРИТЕ ОДИН"," — CHOOSE ONE"},
        {"ХАРАКТЕРИСТИКИ","STATS"},{"МЕХАНИКА","GAMEPLAY"},{"УСЛОВНОЕ УСИЛЕНИЕ","CONDITIONAL"},
        {"УДАРНЫЙ БУР","IMPACT DRILL"},{"КРЕЙСЕР","CRUISER"},{"ПОДРЫВНИК","DEMOLITION"},
        {"БРОНИРОВАННЫЙ","ARMORED"},{"СТАРАТЕЛЬ","PROSPECTOR"},{"КАТАЛИЗАТОР","CATALYST"},
        {"УРОВЕНЬ ","LEVEL "},{"Ур. ","Lv. "},{"ЗАРЯД ×","CHARGE ×"},{"КОМБО:","COMBO:"},
        {"ЩИТ ×","SHIELD ×"},{"УДАР 10","HIT 10"},{"СКОРОСТЬ ","SPEED "},{"ОПЫТ +1:","XP +1:"},
        {"МОНЕТЫ +1:","COINS +1:"},{"БЕСПЛАТНЫЕ ХОДЫ:","FREE STEPS:"},{"КАТОК!","ROLLER!"},
        {"КАТОК ","ROLLER "},{" Мт"," m"},{"ВСЕГО ","TOTAL "},{"ПОРОДЫ ","ROCKS "},{"БОНУСЫ ","BONUSES "},
        {"Нет бонуса. Следующий шанс:","No bonus. Next chance:"},{"ЗАЛП ×","SALVO ×"},
        {"ЛЁД ","ICE "},{"СМОЛА ","SLIME "},{"ПЕРЕГРЕВ ","OVERHEAT "},{"ОГОНЬ ","FIRE "},{"МЕТКА ","MARK "},
        {"Разогнанный двигатель","Tuned Engine"},{"Реактивный ускоритель","Jet Booster"},{"Ледышка","Ice Rocket"},
        {"Смолёт","Slime Rocket"},{"Разрядник","Discharge Rocket"},{"Перегрев","Overheat"},{"Маячок","Beacon"},{"Ударная ракета","Impact Rocket"},
        {" кл/с"," cells/s"}
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        var root = new GameObject("Drill text localization");
        DontDestroyOnLoad(root);
        root.AddComponent<DrillTextLocalizer>();
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 1f;
            labels = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }
        bool english = DrillLanguage.IsEnglish;
        foreach (var label in labels)
        {
            if (label == null || !label.isActiveAndEnabled) continue;
            if (!states.TryGetValue(label, out var state)) states[label] = state = new TextState();
            string current = label.text;
            if (!english)
            {
                if (state.translated != null && current == state.translated && state.original != null) label.text = state.original;
                state.original = state.translated = null;
                continue;
            }
            if (current == state.translated) continue;
            state.original = current;
            state.translated = Translate(current);
            if (state.translated != current) label.text = state.translated;
        }
    }

    private static string Translate(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        if (Exact.TryGetValue(text, out var translated)) return translated;
        for (int i=0;i<Fragments.GetLength(0);i++) text=text.Replace(Fragments[i,0],Fragments[i,1]);
        text = System.Text.RegularExpressions.Regex.Replace(text, @"(?<=\d)\s*[Мм](?=$|[\s.,!])", " m");
        return System.Text.RegularExpressions.Regex.Replace(text, @"(?<=\d)\s*с(?=$|[\s.,!])", " s");
    }
}
