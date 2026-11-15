# Редактирование заданий забега

Префабы находятся в `Assets/Prefabs/DrillGame/Encounters/`:

- `Reward Fork.prefab` — выбор монет или опыта.
- `Cargo Rescue.prefab` — груз и три крепления.
- `Unstable Deposit.prefab` — нестабильная порода с отсчётом.
- `Relay Challenge.prefab` — три реле на время.

Откройте префаб двойным щелчком в Unity. Дочерние `SpriteRenderer` и TMP-надписи можно менять прямо в Prefab Mode: спрайт, материал, цвет, положение, размер, шрифт, сортировку, а также добавлять декор. Игра создаёт экземпляр префаба, а не пересобирает эти элементы кодом.

Одна клетка соответствует 3 локальным единицам. Группы целей и их порядок связаны с игровой логикой: состав и координаты клеток задания задаются в `RunEncounterDirector`. Перемещение графики меняет только её отображение. Не удаляйте группы целей и ссылки `Objectives`, `Status Label`, `Warning`, `Cracks`, если их использует задание.

`Pulsing` задаёт объекты с лёгкой пульсацией. Уберите объект из массива, чтобы его масштаб оставался неподвижным. Цвет предупреждения и стадии трещин берутся из префаба. У динамических счётчиков код обновляет текст, сохраняя оформление и положение.

В сцене `DrillGame` ссылки на четыре префаба находятся у `RunEncounterDirector` на объекте сетки камней. Команда `Drill/Setup editable encounter prefabs` создаёт отсутствующие префабы и привязывает их, сохраняя существующие правки.

# Батарейка

`Assets/Art/Powerups/Energy-Battery-v2.png` — игровой спрайт 32×48, Point, без сжатия. Он используется для подбора и иллюстрации обучения. Исходник генерации сохранён рядом как `Energy-Battery-v2-Source.png`, предыдущая версия сохранена.

Создано встроенным инструментом imagegen; затем выполнено уменьшение методом nearest neighbour для игрового размера.

Промпт:

Use case: style-transfer. Asset type: a single collectible battery sprite for the existing pixel-art mining game. Image 1 is the old battery to REDESIGN; image 2 is the game's sprite sheet and is the authoritative STYLE REFERENCE. Redraw image 1 to fit image 2's very simple low-resolution pixel art, with the same chunky pixel scale and limited flat color palette as the small orange drill machines and blue-grey rocks. One compact upright battery, silver terminal, dark navy outline, steel blue-grey casing, small orange industrial corner guards, a cyan energy window with ONE bold pale cyan lightning bolt. Much simpler than image 1: target the detail density of a 24x32 pixel sprite, uniform coarse pixel grid, hard square pixels, stepped corners, 2-3 flat shades per material, no tiny detail, no antialiasing, no gradients, no bloom, no sparkles, no soft glow, no texture noise, no text, no ground or drop shadow. Centered front-facing single object with small transparent margin; entire background truly transparent. Keep recognizably a battery, silhouette readable when displayed 32px high. Do not include the reference sheet, duplicates, borders, labels, or any other object.
