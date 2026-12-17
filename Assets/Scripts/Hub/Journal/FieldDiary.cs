// Saved in the profile. Keep the existing values stable.
internal enum DiaryEntryId
{
    EquipRock = 1,
    ArtifactChoices = 2,
    Depth = 3,
    PilotPanels = 4,
    CoinStreak = 5,
    Shield = 6,
    Puddle = 7,
    Rocket = 8,
    Tunnel = 9,
    Rifle = 10,
    Reinforcement = 11,
    SpareRound = 12
}

internal static class FieldDiary
{
    internal readonly struct Entry
    {
        private readonly string chapterRu, chapterEn, titleRu, titleEn, ruleRu, ruleEn, tipRu, tipEn;

        internal Entry(DiaryEntryId id, string chapterRu, string chapterEn, string titleRu, string titleEn,
            string ruleRu, string ruleEn, string tipRu, string tipEn)
        {
            Id = id;
            this.chapterRu = chapterRu; this.chapterEn = chapterEn;
            this.titleRu = titleRu; this.titleEn = titleEn;
            this.ruleRu = ruleRu; this.ruleEn = ruleEn;
            this.tipRu = tipRu; this.tipEn = tipEn;
        }

        internal DiaryEntryId Id { get; }
        internal string Chapter => DrillLanguage.Choose(chapterRu, chapterEn);
        internal string Title => DrillLanguage.Choose(titleRu, titleEn);
        internal string Rule => DrillLanguage.Choose(ruleRu, ruleEn);
        internal string Tip => DrillLanguage.Choose(tipRu, tipEn);
    }

    internal static readonly Entry[] Entries =
    {
        new(DiaryEntryId.EquipRock, "Подготовка", "Preparation", "Изучить и взять", "Research and equip",
            "Изученная порода появится в забеге, только если поставить её в дополнительную ячейку хаба. Базовые породы встречаются всегда.",
            "A researched rock can spawn only after you equip it in an extra hub slot. Base rocks always remain in the pool.",
            "Открой ячейку в разделе «Породы в забеге» и выбери нужный камень.",
            "Open a slot under “Rocks in run” and choose the rock you want."),
        new(DiaryEntryId.ArtifactChoices, "Подготовка", "Preparation", "Артефакты на выбор", "Artifact choices",
            "Открытие артефакта в магазине добавляет его к возможным находкам. Сам артефакт можно получить из предложений уже в забеге.",
            "Unlocking an artifact in the shop adds it to the pool. Pick it when it appears among your choices during a run.",
            "Собирай опыт для новых предложений и выбирай предметы под текущий забег.",
            "Collect XP for more choices and pick items that fit your current run."),
        new(DiaryEntryId.Depth, "Забег", "Descent", "Как считают глубину", "How depth is counted",
            "Счётчик складывает самую глубокую точку забега и пройденное по горизонтали расстояние. Подъём уже набранные метры не отнимает.",
            "The counter adds your deepest point and the distance traveled sideways. Climbing back up keeps the meters you earned.",
            "Боковой обход продвигает счётчик. Рубеж Катка может наступить и на горизонтальном участке.",
            "A detour still advances the counter. You can reach a Roller milestone while moving sideways."),
        new(DiaryEntryId.PilotPanels, "Забег", "Descent", "Панели и пилоты", "Panels and pilots",
            "Инженера панель толкает на три клетки. Электрик копит три заряда и прорывается на пять клеток. У подрывницы панель бьёт по четырём соседним клеткам.",
            "An Engineer panel pushes three cells. The Electrician charges three panels for a five-cell piercing dash. The Demolition pilot hits four neighboring cells.",
            "С электриком заходи на третью панель в направлении, в котором хочешь прорваться.",
            "With the Electrician, enter the third panel in the direction you want to charge."),
        new(DiaryEntryId.CoinStreak, "Породы", "Rocks", "Денежная серия", "Coin streak",
            "Разбивай Зарядники напрямую буром. Каждый новый обновляет шестисекундный таймер. За один, два и три Зарядника дают 1, 3 и 6 монет.",
            "Break Chargers directly with the drill. Each one refreshes the six-second timer. One, two and three Chargers pay 1, 3 and 6 coins.",
            "Монеты начислятся, когда таймер истечёт или забег закончится. Взрыв соседнего камня серию не продлит.",
            "Coins are paid when the timer runs out or the run ends. Splash damage does not extend the streak."),
        new(DiaryEntryId.Shield, "Породы", "Rocks", "Щит на время", "Temporary shield",
            "Защитняк даёт заряд щита на 6 секунд. Без улучшений щит держит один заряд. Новый Защитняк обновляет таймер.",
            "A Shield Stone grants a charge for six seconds. The base shield holds one charge. A new Shield Stone refreshes the timer.",
            "Разбивай Защитняк перед опасным участком. Если задержаться, заряд исчезнет сам.",
            "Break a Shield Stone just before danger. The charge expires if you wait."),
        new(DiaryEntryId.Puddle, "Погоня", "Pursuit", "Лужа на маршруте", "Puddle on the trail",
            "Лужняк оставляет лужу на 10 секунд. Когда Каток впервые въезжает в неё, он останавливается на 3 секунды. Повторно та же лужа не сработает.",
            "A Puddle Stone leaves a puddle for ten seconds. It stops the Roller for three seconds on first contact. The same puddle only works once.",
            "Оставляй лужу там, где Каток пройдёт следом за буром.",
            "Leave the puddle where the Roller will cross your trail."),
        new(DiaryEntryId.Rocket, "Погоня", "Pursuit", "Куда летит ракета", "Where rockets land",
            "Каток может взять упреждение по движению. Когда на земле появился прицел, отмеченная зона попадания больше не следует за буром.",
            "The Roller may aim ahead of your movement. Once the ground marker appears, the landing zone stops following you.",
            "Выйди из отмеченной зоны до приземления. Сам пролёт ракеты над клеткой урона не наносит.",
            "Leave the marked area before impact. A rocket passing overhead is safe."),
        new(DiaryEntryId.Tunnel, "Погоня", "Pursuit", "Погоня в туннеле", "Tunnel chase",
            "В туннеле Каток ускоряется. Если выйти через нижний проход, за буром падают камни, а Каток останавливается на 3 секунды.",
            "The Roller speeds up in a tunnel. If you take the lower exit, rocks collapse behind your rig and the Roller stops for three seconds.",
            "Выход через пробуренную боковую стену завершает погоню в туннеле без завала.",
            "Drilling out through a side wall ends the tunnel chase without triggering a collapse."),
        new(DiaryEntryId.Rifle, "Турели", "Turrets", "Лазер винтовочной турели", "The rifle laser",
            "Камни пропускают пули винтовочной турели и при этом не получают урон. Турель сначала ведёт цель, а в последнюю секунду предупреждения фиксирует линию огня.",
            "Rifle shots pass through rocks without damaging them. The turret tracks you first, then locks its firing line for the final second of the warning.",
            "Когда лазер зафиксируется, уйди поперёк линии выстрела.",
            "Once the laser locks, move across the firing line to escape it."),
        new(DiaryEntryId.Reinforcement, "Турели", "Turrets", "Решётки на камнях", "Reinforced rocks",
            "Решётка добавляет камню один пункт прочности. Она остаётся на месте до разрушения камня или турели, которая её поставила.",
            "A grille adds one point of durability. It stays until the rock or the turret that placed it is destroyed.",
            "Если турель рядом, разбей её первой. Она снимет свои решётки со всех уцелевших камней.",
            "If the turret is close, destroy it first to remove its grilles from all surviving rocks."),
        new(DiaryEntryId.SpareRound, "Турели", "Turrets", "Запасной патрон", "A spare round",
            "Разрушенная игроком винтовочная турель оставляет патрон. При появлении турели или мины в соседней по стороне клетке патрон выстрелит автоматически.",
            "A rifle turret you destroy grants a round. It fires automatically at a turret or mine in an adjacent cell.",
            "Уничтоженная патроном турель оставляет свой камень на месте.",
            "A shot that destroys a turret leaves its host rock intact.")
    };
}
