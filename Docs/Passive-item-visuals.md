# Визуальные прототипы предметов

Префабы: `Assets/Prefabs/DrillGame/PassiveItems`. На игроке остаётся корень `Player/PassiveItem` с экземплярами этих префабов. Исходная расстановка сохранена в `Reference/Original PassiveItem.prefab`.

Модули подключены к существующим предметам `RunItemController`: общий инвентарь на 6 мест, 3 ранга. Получение предмета включает соответствующий обвес; улучшение меняет ранг без второго экземпляра. Завершение забега очищает обвес. Редакторская расстановка используется для просмотра, а в игре видимость определяется инвентарём.

В меню **Drill → Passive items → Preview** доступны Exploration, Heavy machinery, Support и диагностическая сборка всех десяти предметов. Команды переключают только активность экземпляров в открытой сцене, поддерживают Undo. В сцене выбран Exploration. Десять одновременно — проверка перегруженности, а не рекомендуемая сборка. **Connect gameplay and shop** восстанавливает подключение каталога и компонента `PassiveItemLoadout`.

Каждый префаб имеет отдельные опору, шарнир и корпус. Вращать нужно узел hinge / swivel / cradle, а не весь Player. `PassiveItemVisual` сохраняет выставленную в Inspector позу как исходную и добавляет небольшую анимацию во время Play. Амплитуды, скорость, движение подвески, цвет индикаторов редактируются на компоненте. Вентилятор вращается дискретными шагами; скорость меняется без скачка фазы. Свет фонаря — отдельные Mesh/Material; выхлоп двигателя использует кадры из игрового атласа. Скрипт не работает в Edit Mode и не перезаписывает авторскую позу.

Суперулучшения сохраняют свои места. Сканер вынесен на короткий правый кронштейн, фонарь стоит на левом шарнире, вентилятор — на наружной кромке левой гусеницы. Кассеты и подвеска ориентированы по краям брони; лицо и сверло остаются открытыми. Для некоторых предметов разрешён небольшой выступ за корпус; ограничение на размер самих суперулучшений сохранено.

Просмотр: `Tests/PassiveItems/items.png` — базовый бур, десять отдельных предметов по порядку префабов, затем диагностическая общая сборка. `combined.png` и `combined-active.png` — три сборки с суперулучшениями в покое и движении. Обновить через `PassiveItemVisualPreview.Capture()` из Editor.

## Новый фонарь

Генерация выполнена встроенным imagegen, по стилевому референсу `DigAssets_Sheet-export.png`. Исходник: `Docs/ArtSources/Searchlight-Source.png`. Игровая версия: `Assets/Art/PassiveItems/Searchlight.png` — 12×26 с прозрачными полями, Point, без компрессии и mipmaps; уменьшение ближайшим пикселем для игрового размера. Монтажная пластина — простая нативная пиксельная деталь из редакторского генератора.

Финальный промпт:

> Use case: stylized-concept. Create ONE tiny pixel-art equipment sprite for a 2D mining game, isolated on genuine transparency. References are STYLE ONLY: match the supplied spritesheet's simple large square pixels, flat limited navy/slate steel palette, small orange accent, near-black 1-pixel outline. Subject: compact industrial articulated searchlight to bolt onto the shoulder of the orange drill vehicle. Upright short dark steel stalk, visible round hinge at bottom, square pale warm ivory 2x2 reflector at top inside chunky slate casing, small orange mounting clamp at base. Front/top-down view exactly like the machinery in the reference sheet; no isometric perspective. Logical resolution 16 pixels wide by 24 pixels high, rendered as uniform enlarged square pixels, each material only 2-3 flat shades. Centered whole object with transparent padding, no other objects. No beam, no glow, no gradients, no antialiasing, no text, no shadows on background, no vehicle, no display panel or presentation scene. It must look like one of the tiny utilitarian sprites in the supplied DigAssets sheet, not detailed modern pixel illustration.

Команда создания префабов сохраняет уже существующие префабы и не перетирает дальнейшие ручные изменения. Резервная расстановка также создаётся только один раз.
