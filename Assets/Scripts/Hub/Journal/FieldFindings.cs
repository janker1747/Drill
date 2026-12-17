using System;
using UnityEngine;

// These values are stored in the profile. Append entries without renumbering them.
internal enum FindingId
{
    Lava = 1, PowderLava, HeatRecovery, Steam, ColdStart, ShieldStone,
    HotAuger, CrossBlast, DoubleShield, ShieldStudy, GoldReserve, BorrowedShield,
    ShieldCircuit, LongSprint, ServiceCycle
}

[Serializable] internal struct FindingRock
{
    public int x, y, type, variant, before, after;
}

[Serializable] internal sealed class FindingMoment
{
    public Vector2Int direction;
    public FindingRock[] rocks;
    public float depth;
    public int result;
}

[Serializable] internal sealed class FindingRecord
{
    public FindingId id;
    public FindingMoment first;
    public long hintDay, hintRun, discoveryDay, discoveryRun;
    public bool unlocked, seen, returnedDaySeven;

    internal bool Discover(FindingMoment moment, long day, long run)
    {
        if (unlocked || moment == null) return false;
        first = moment;
        unlocked = true;
        discoveryDay = day;
        discoveryRun = run;
        return true;
    }

    internal bool View(bool hint, long day, long run)
    {
        if (hint)
        {
            if (unlocked || hintDay != 0) return false;
            hintDay = day;
            hintRun = run;
        }
        else
        {
            if (!unlocked || seen) return false;
            seen = true;
        }
        return true;
    }

    internal bool NoteReturn(long day, long run)
    {
        if (returnedDaySeven || hintDay == 0 || day - hintDay != 7 || run <= hintRun) return false;
        returnedDaySeven = true;
        return true;
    }
}

internal sealed class FieldFinding
{
    internal readonly FindingId Id;
    internal readonly int Item, Partner;
    internal readonly FindingId Requires;
    private readonly string titleRu,titleEn,hintRu,hintEn,effectRu,effectEn;
    internal string Title => DrillLanguage.Choose(titleRu,titleEn);
    internal string Hint => DrillLanguage.Choose(hintRu,hintEn);
    internal string Effect => DrillLanguage.Choose(effectRu,effectEn);

    // Positive ingredients are equipment IDs. Negative ingredients reference the rock catalog.
    private FieldFinding(FindingId id,int item,int partner,FindingId requires,string ru,string en,
        string hint,string englishHint,string effect,string englishEffect)
    {
        Id=id;Item=item;Partner=partner;Requires=requires;titleRu=ru;titleEn=en;
        hintRu=hint;hintEn=englishHint;effectRu=effect;effectEn=englishEffect;
    }
    internal static readonly FieldFinding[] All={
        new(FindingId.Lava,35,0,0,"Лавовая жила","Lava vein",
            "Разбивай камни буром с Жарослитком, пока из породы не потечёт лава.","Break rocks with the Heat Ingot until lava flows.",
            "Жарослиток выпустил лаву на три клетки по направлению удара.","The Heat Ingot poured lava through three cells ahead."),
        new(FindingId.PowderLava,35,31,FindingId.Lava,"Пороховой расплав","Powder melt",
            "Что произойдёт, если усилить струю Пороховым сердцем? Попади лавой по камню.","What if Powder Heart powered the stream? Hit a rock with both items equipped.",
            "Пороховое сердце добавило свой урон к попаданию лавы.","Powder Heart added its area damage to the lava hit."),
        new(FindingId.HeatRecovery,35,10,FindingId.Lava,"Теплообменник","Heat exchanger",
            "Потрать ход и расплавь два камня одной струёй с установленной Системой охлаждения.","Spend a move, then melt two rocks in one pour with the Cooling System fitted.",
            "Охлаждение вернуло один ход за два или три камня, расплавленных одной струёй.","Cooling recovered one move for melting two or more rocks in one pour."),
        new(FindingId.Steam,35,-8,FindingId.Lava,"Паровой удар","Steam burst",
            "Направь лаву на Лужняк, рядом с которым сбоку лежит другой камень.","Aim lava at a Puddle Stone with a rock beside it.",
            "Лужняк выпустил пар по двум сторонам поперёк струи. Боковые камни получили по одному урону.","The Puddle Stone vented steam across the stream, dealing one damage to each side rock."),
        new(FindingId.ColdStart,5,10,0,"Холодный запуск","Cold start",
            "Установи Топливную капсулу и Систему охлаждения. Израсходуй ходы и дождись восстановления.","Fit the Fuel Capsule and Cooling System. Empty the move reserve and let it recharge.",
            "Первая естественная подзарядка пустого резерва восстановила сразу два хода.","The first natural recharge from empty restored two moves at once."),
        new(FindingId.ShieldStone,36,-12,0,"Долгий щит","Long shield",
            "Разбей Защитняк буром с установленной Платой стабилизации.","Break a Shield Stone with the Stabilization Board fitted.",
            "Плата продлила действие щита, полученного от Защитняка.","The board extended the shield granted by the stone."),
        new(FindingId.HotAuger,7,6,0,"Раскалённый шнек","Red-hot auger",
            "Поставь Терморезак и пробей шнеком целый камень. Найди за ним камень, который выдержит попадание.","Fit the Thermal Cutter and punch through a fresh rock with the Auger. Find a tougher rock behind it.",
            "Маленький бур задел второй камень. Через мгновение Терморезак ударил в ту же точку.","The auger bit struck the next rock. A moment later the cutter hit the same spot."),
        new(FindingId.CrossBlast,21,32,0,"Восемь направлений","Eight directions",
            "Вызови импульс Кристалла-детонатора рядом с камнем по диагонали. Возьми Фугасные осколки.","Trigger the Detonator Crystal with a rock diagonally adjacent and Blast Shards equipped.",
            "Фугасные осколки достали камни по диагонали от центра импульса.","Blast Shards struck the diagonal cells around the crystal pulse."),
        new(FindingId.DoubleShield,29,-12,0,"Второй слой","Second layer",
            "С Буфером защиты разбей второй Защитняк, пока держится первый заряд щита.","Fit the Shield Buffer and break a second Shield Stone while the first charge holds.",
            "Буфер сохранил оба заряда. Щит может поглотить два удара.","The buffer held both charges. The shield can absorb two hits."),
        new(FindingId.ShieldStudy,39,-12,FindingId.DoubleShield,"Полевая проба","Field sample",
            "Что дадут Стабилизирующие осколки, если разбить Защитняк при полном щите?","Break a Shield Stone with Stabilizer Shards while the shield is full.",
            "Осколки превратили избыток защиты в дополнительный опыт.","The shards converted excess protection into bonus experience."),
        new(FindingId.GoldReserve,37,-17,0,"Золотой запас","Gold reserve",
            "Разбей Наживняк с Реактивными осколками, когда золотые заряды на исходе.","Break a Rich Rock with Reactive Shards when your gold charges are low.",
            "Наживняк запас дополнительные заряды. Каждый приносит монету при разрушении камня.","The stone stored extra gold charges. Each pays a coin when a rock breaks."),
        new(FindingId.BorrowedShield,40,-1,FindingId.DoubleShield,"Серая оболочка","Borrowed shield",
            "Подготовь Катализатор-слиток, запомни эффект Защитняка и перенеси щит на серый камень.","Prime the Catalyst Ingot, store a Shield Stone effect, then transfer it to a grey rock.",
            "Серый камень повторил эффект Защитняка и включил или обновил щит.","The grey rock copied the Shield Stone, granting or refreshing the shield."),
        new(FindingId.ShieldCircuit,-12,-7,0,"Замкнутая цепь","Closed circuit",
            "Потрать два хода. Разбей Защитняк, а следующим камнем — Ходолит, пока щит работает.","Spend two moves. Break a Shield Stone, then a Move Stone before the shield expires.",
            "Ходолит вернул обычный ход и ещё один через действующий щит.","The Move Stone restored its usual move and returned one more through the active shield."),
        new(FindingId.LongSprint,36,-13,FindingId.ShieldStone,"Долгий разгон","Long sprint",
            "А если с Платой стабилизации разбить Гранитро?","What happens if you break Nitro Granite with the Stabilization Board fitted?",
            "Плата продлила ускорение от Гранитро.","The board extended the speed boost from the stone."),
        new(FindingId.ServiceCycle,28,10,FindingId.ColdStart,"Сервисный цикл","Service cycle",
            "Дай Ремонтной кассете починить корпус с установленным охлаждением и неполным запасом ходов.","Let the Repair Cassette mend the hull with Cooling fitted and room in the move reserve.",
            "Кассета восстановила здоровье. Система охлаждения вернула один ход в тот же момент.","The cassette repaired the hull. Cooling returned one move at the same time.")
    };
}
