# Корпус буровой установки: пиксельная версия 2

Актуализация: обрезанное изображение заменено полным силуэтом. Текущие параметры и промпт находятся в [HubCarrier-complete-prompt.md](HubCarrier-complete-prompt.md). Описание ниже сохранено как история первой версии.

Режим: встроенный imagegen, редактирование с двумя референсами, прозрачный фон. Первый референс — прежний корпус `Assets/Art/Hub/HubCarrier-v1.png`, второй — `Assets/Scenes/DigAssets_VerySmallSquares/DigAssets/DigAssets_Sheet-export.png` как образец палитры и плотности деталей.

Генерация: `exec-606b5001-be0e-4399-9e57-989c856a9e90.png`. Игровой исходник: `Assets/Art/Hub/HubCarrier-Pixel-v2.png`. Старый исходник сохранён. В основной сцене заменена только ссылка Sprite у `Hub World/Carrier shell`; ручные смещение и масштаб корпуса сохранены. Проём и наружный фон содержат настоящую прозрачность.

Импорт: Point, без mipmaps, без сжатия текстуры, максимум 512 (фактически 512×341). После компенсации округления импорта плотность — 16 пикселей на мировую единицу, как у машинки игрока. Ширина корпуса в мире сохранена; сетка пола, положение игрока, шлюз, UI и портрет не пересобираются. `HubSetup` использует этот же спрайт при последующей настройке.

## Финальный промпт

Проверка в Unity Editor: ширина корпуса и его локальные transform сохранены, Sprite имеет 16 PPU и текстуру 512×341 с Point. Портретный кадр 540×960 и горизонтальный 1280×720 проверены визуально; 16/16 проверок расположения меню прошли. Кадры: `Tests/MenuLayout/Previews/carrier-pixel-portrait.png` и `carrier-pixel-landscape.png`, отчёт: `Tests/HubCarrier/Visual-results.txt`.

Use case: style-transfer / production 2D game sprite edit.
Image 1 is the EDIT TARGET: the existing horizontal orange drill-carrier frame. Image 2 is a STYLE AND PALETTE REFERENCE ONLY: DigAssets_Sheet-export, especially the orange player vehicle and steel machinery; do not copy the sprite sheet layout or add its objects.
Primary request: redraw the carrier shell in the SAME deliberately chunky, low-resolution hand-placed PIXEL ART language as the player's orange drill. The old high-resolution softly shaded rendering is the part to replace. Use a consistent coarse pixel grid equivalent to a 512 by 341 logical sprite, displayed at three-times nearest-neighbour scale in the 1536 by 1024 output. Make actual square colour clusters and stair-stepped contours; all pixels the same size. Bold dark navy outlines about 1-2 logical pixels, flat orange armour with only 3-4 discrete orange shades, steel with 3-4 flat blue-grey shades. Small cyan lamps, pale metal highlights, simple repeatable track segments. Remove soft reflections, glow, gradients, ambient-occlusion haze, airbrushing and subpixel bevels. This must look like a clean sprite from the existing DigAssets game atlas, not a detailed painting with a pixel filter.
Composition invariants: strict orthographic TOP DOWN, huge HORIZONTAL carrier cropped at left and right image edges, partial large silver boring drill on the RIGHT. Preserve the entire current layout and occupied silhouette: upper orange crossbeam, side walls and pipes, lower tracks, central bottom airlock and long downward ramp. Preserve the lower exit center at approximately x=715 of 1536 pixels (46.55% width), with its floor opening at the same y positions as Image 1. Preserve the central large opening footprint so the existing separate Unity floor will still fit. No perspective or isometric angle.
Alpha invariants: the large central interior opening is FULLY TRANSPARENT, exactly as in Image 1. Do NOT paint a floor, a dark gradient, a black panel or a checkerboard there. The exterior outside the machine is also fully transparent, no shadow or glow halo. Only the carrier frame, tracks, machinery and ramp are opaque. Use hard opaque-or-transparent edges suitable for a pixel sprite.
No small player vehicle, no pilot, no UI, no labels, no text, no new props. Keep the orange/charcoal/silver palette. Deliver ONLY the reusable transparent sprite with the same framing and 1536x1024 canvas.

