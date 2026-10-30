# Спрайт закрытой дробилки

Режим: встроенный imagegen, редактирование утверждённого концепта, transparent_background=true. Исходный лист DigAssets не изменён.

Референс: второй утверждённый эскиз окна, `exec-b6081ed6-335a-45c6-b6ac-d8d45a5cd49b.png`. Результат генерации: `exec-18ab3af9-7d05-49b0-97f4-99b40e4d3578.png`, скопирован без изменения растра в `Assets/Art/Economy/Crusher.png`.

Промпт:

> Use case: precise-object-edit / background-extraction. Production game sprite derived from the reference. Extract and redraw ONLY the approved central orange crusher machine from this UI concept as one clean isolated sprite on genuinely transparent background. Preserve its recognizable exact silhouette: closed slanted orange lid with narrow centered dark horizontal intake slit and gray metal lips at top; orange rectangular chassis with gray bolted square access door; left dark vertical vent; small green status lamp; feet; protruding gray/orange downward covered outlet hood on lower RIGHT. Entire opaque closed machine with no visible internal gears or rollers. Output machine ALONE centered with a snug small transparent margin. Remove absolutely ALL rocks, fragments, coins, coin collection tray, UI, frame, lettering, background, ground shadow. No coins in or below the outlet; leave the mouth a solid dark purple opaque recess. CRITICAL match a simple low-resolution pixel mining sprite pack: draw on a consistent COARSE square pixel grid around 128 logical pixels wide and 96 logical pixels tall, enlarge with nearest neighbor for the delivered image, solid 2-3 flat shade regions per material, dark purple outlines #181425, orange #f77622, orange shadows #b8561a, gold highlights #feae34, steel #5a6988 and #c0cbdc, dark steel #262b44. Clean stepped pixel edges and simple blocky bolts. No gradients, no antialiasing, no soft lighting, no painterly grain, no thin subpixel edges, no tiny texture. The machine should remain faithful to the approved reference but cleaner and sprite-ready. Maintain the three-quarter front view and closed lid, do not add elements.

Unity importer: Sprite/Single, max size 256, PPU 128, Point, no mipmaps, no compression, alpha transparency, NPOT None. Оригинальный PNG остаётся исходником; уменьшенный вариант хранится в импортном артефакте Unity. Во время игры текстура не создаётся и не перерабатывается.

UI не запечён в изображение: рамки и лоток рисуются `CrusherPixelPanel`, текст использует статический bitmap-атлас уже существующего в проекте PixeloidSans-Bold. Это позволяет изменять числа и масштабировать раскладку.
