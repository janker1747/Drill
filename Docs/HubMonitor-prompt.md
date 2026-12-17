# Монитор подготовки к спуску

Справка: этот сгенерированный дизайн позднее заменён ручной компоновкой пользователя в сцене. Её нужно сохранять; актуальная адаптация описана в [Hub-authored-layout.md](Hub-authored-layout.md). Промпты ниже оставлены как история.

Режим: встроенный imagegen. Итоговый игровой исходник Assets/Art/Hub/HubMonitor-v1.png. Генерация exec-c79ab62d-1c16-41c0-b074-bbd8dd72042e.png. Референсы: Pixel UI pack 3/00.png и полный HubCarrier-Pixel-v2.png.

Исходник 1420×1108. Unity импортирует 512×400, Point, без mipmaps, Sprite Single / FullRect, Clamp. 9-slice border в координатах исходника: (420,360,420,360). Image.Type.Sliced, fillCenter=true, pixelsPerUnitMultiplier=4. Угловые механизмы зафиксированы; растягиваются средние секции. Отдельная непрозрачная подложка Opaque grid cover скрывает камни даже под прозрачными наружными углами. Рамка — дочерний Monitor bezel, под контентом меню. HubView ограничивает рамку safe area и добавляет внутренние отступы.

У сценового GridLayoutGroup пород сохранена структура; HubView размещает всю группу и задаёт квадратные ячейки для портретной и горизонтальной компоновок, не конкурируя с группой за позиции её детей.

Финальная проверка в Unity Play Mode: 108/108 проверок компоновки прошли на 7 разрешениях от 320×568 и 640×360 до 2560×1080, плюс 2 варианта safe area с вырезами. Проверены рамка с фигурным верхом, отсутствие наложений, квадратные иконки, размещение текста и перекрытие сетки. Отчёт Tests/HubMonitor/Layout-results.txt; реальные кадры Tests/MenuLayout/Previews/monitor-*.png. Выезд с монитором отдельно прошёл 15/15 проверок до добавления фигурной накладки.

Настройка без полной пересборки хаба: Tools/Drill/Apply Hub Monitor. Общий HubSetup также подключает монитор. Резервная сцена: Tests/HubMonitor/Before/DrillGame-before-monitor.unity.

Дополнение по замечанию о прямом верхнем крае: отдельный HubMonitor-Top-v1.png с прозрачным ступенчатым силуэтом, высокими боковыми плечами и низкой центральной перемычкой. Генерация exec-bcb57739-ed10-44af-93c0-255e1349ee14.png. Unity-спрайт Assets/Art/Hub/UiAssets/Monitor top.asset обрезает только пустые поля через Sprite.rect; исходный PNG 2172×724 сохранён целиком. В 9-slice зафиксированы плечи и вся высота; растягивается по горизонтали только ровная перемычка. Contoured top находится над рамкой и выступает в игровую часть; alpha вне силуэта показывает мир. Кнопки остаются в непрозрачном экране ниже.

Основной корпус использует Sprite Assets/Art/Hub/UiAssets/Monitor body.asset без прежних верхних углов и прямой перекладины (из текстуры взяты нижние 708/1108 высоты). Это исключает двойной верхний кант и растягивание деталей прежних верхних углов. Оба исходных PNG сохраняются без программного редактирования пикселей; обрезка задаётся только Unity-метаданными спрайтов.

## Промпт фигурного верха

Use case: stylized-concept.
Asset type: a single modular UPPER BEZEL STRIP sprite for the monitor in reference image 1, to sit over its top edge in Unity. Reference image 2 provides the chunky pixel-art orange/steel machinery palette.
Primary request: design a beautiful CONTOURED upper silhouette, not a straight rectangle. Deliver ONLY the upper horizontal strip of the industrial monitor, approximately 3:1 canvas, transparent outside the strip. This is an attachment rail, NOT a whole monitor or screen.
The upper OUTLINE must have large readable geometric steps, diagonal clipped shoulders, two raised armored shoulder housings at left and right, orange corner guards, small cyan status lamps, with the bridge in the MIDDLE LOWER than the shoulders. A shallow U-shaped top profile leaves the centre view clear. Several bold upward and downward contour steps make it read as manufactured machinery.
Production layout: mirror the broad structure left/right. Keep all distinctive shoulder changes and lamps in the outer left 35% and outer right 35% of the strip. The centre 30% is a completely straight constant-cross-section horizontal steel bridge near the BOTTOM quarter of the strip, with transparent empty space above it, suitable for horizontal nine-slice stretching. The strip bottom edge is flat so it joins the existing monitor body cleanly. Entire outer silhouette self-contained inside the canvas; no clipped parts. No downward hanging props, no central raised crest, no middle buttons, no labels.
Make the dark steel casing and its interior fill fully opaque, but every area above the STEPPED top silhouette completely transparent; the contour must be visible against the game world. Bevels and panel seams should follow the shaped outline. Do not place the graphic on a rectangular plate or black rectangle.
Style: the same coarse clean PIXEL ART as the attached monitor and drill. Hard square clusters and stair-stepped diagonals, bold navy outline, 3-4 discrete steel shades, a little orange corner armor and tiny cyan lights. No smooth gradients, blur, glow, perspective, text, symbols, screen contents, cables, shadows or watermark.
Transparent background. One reusable contoured monitor top rail only.

## Финальный промпт

Use case: stylized-concept.
Asset type: Unity uGUI nine-slice industrial monitor panel sprite for a pixel art digging game.
Input image 1 is a STYLE reference only: Pixel UI Pack 3, especially its restrained blue-grey beveled panels. Input image 2 is a PALETTE and INDUSTRIAL MATERIAL reference only: the orange drill carrier. Do not reproduce either reference layout.
Create ONE clean front-facing FLAT ORTHOGRAPHIC monitor bezel with a large completely blank solid dark navy screen (#0d121c). A square reusable UI panel on a 1024x1024 canvas, designed to be 9-sliced and resized into portrait AND wide landscape rectangles.
The screen occupies the central 78% and is one absolutely uniform flat opaque colour, NO text, NO icons, NO reflections, NO patterns, NO scan lines. Slim layered charcoal/blue-grey steel bezel with stepped clipped pixel corners; modest burnt-orange corner clamps, a single tiny cyan indicator and screws integrated ONLY inside the four corner squares. Each corner square is 128x128 source pixels. Keep the middle sections of the top, bottom, left and right bezel completely straight and constant in cross-section for nine-slice stretching. No central buttons, logos or controls along the middle of edges, no decorations crossing the 128px corner boundaries. The full front casing must be self-contained with all four corners visible. Frame reaches within 8px of the outer canvas edges, only the outer clipped corners can be transparent. The screen and bezel are opaque, not a hollow transparent frame.
Style: low-resolution manually placed PIXEL ART, coarse consistent 4x4 source-pixel colour clusters (logical 256x256), hard stair-step edges, dark 1-2 logical-pixel outlines, 3-4 flat steel shades, restrained copper/orange accents. Match the simple chunky Pixel UI Pack 3 panels. NO antialiasing, NO painterly detail, NO gradients, NO glow, NO photorealism, NO perspective, NO stand, NO cable, NO drop shadow, NO watermark, NO typography.
Deliver only this one isolated reusable blank monitor panel on actual transparent exterior background, ready for nine-slice use.
