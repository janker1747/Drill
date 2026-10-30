# Полный корпус HubCarrier-Pixel-v2

Режим: встроенный imagegen, редактирование существующего спрайта с настоящим прозрачным фоном. Референсы: прежний HubCarrier-Pixel-v2 и DigAssets_Sheet-export (стиль и палитра).

Итоговый исходник заменён по прежнему пути Assets/Art/Hub/HubCarrier-Pixel-v2.png с сохранением GUID. Генерация: exec-d5758f70-1558-4889-ac4a-772e5c39a67e.png. Прежняя обрезанная версия сохранена в Tests/HubCarrier/Before/HubCarrier-Pixel-v2-cropped.png.

Полностью видны задняя броня, гусеницы, рампа и наконечник правого бура. Холст 1774×887; на всех четырёх границах alpha=0, центральный проём прозрачный. Плотный силуэт alpha>200 занимает (18,59)—(1758,841), то есть не касается границ.

Unity: Sprite Single / FullRect, Point, без mipmaps, исходный лимит 2048 сохранён. PPU 40, custom pivot (797/1774,448.44/887). Регистрация по рампе сохраняет её выход относительно сетки. Локальные transform корпуса, шлюзы, положение игрока и меню не пересобирались. Верхний край отдельного плиточного пола укорочен на 1.5 мировой единицы, чтобы не выступать над новым корпусом; нижняя граница и привязка плиток к сетке сохранены. Обновлён общий prefab HubCarrier, основная сцена сохранена. HubSetup использует новые размеры и pivot при будущей пересборке.

Проверка в Play Mode: 15/15 проверок HubDeparturePreview прошли с полным корпусом, включая выход машинки по сетке, цельное движение, отсутствие затухания и полный уход хаба за экран после изменения ширины viewport. Отчёт Tests/HubDeparture/PlayMode-results.txt; кадры Tests/HubDeparture/Previews/.

## Финальный промпт

Use case: precise-object-edit.
Asset type: complete transparent top-down pixel art carrier sprite for Unity.
Input image 1 is the EDIT TARGET, HubCarrier-Pixel-v2. Image 2 is STYLE reference only, the DigAssets sprite sheet.
Primary request: UNCROP and COMPLETE this exact orange horizontal drill carrier. Show the ENTIRE machine, fully contained in the canvas: close the rear end on the LEFT with a finished orange armored rear bumper, complete ALL track ends, and extend the large silver boring drill on the RIGHT into its complete tapering pointed drill bit. Every contour must terminate naturally inside the image, with clear transparent padding on ALL four sides. Absolutely no machinery cut off by the canvas. Use a wide approximately 2:1 canvas to accommodate the added ends rather than squeezing the central chamber.
Preserve design and orientation: strict orthographic TOP DOWN, orange armor, charcoal blue outlines, steel pipes, cyan lamps, two lower track runs, big rectangular central empty chamber, central downward exit ramp with yellow black hazard stripes. Keep the same proportions of the existing chamber and ramp, do not shorten or narrow the ramp. No redesign of the central carrier section.
Style: deliberately chunky clean game PIXEL ART matching the orange player drill in the sprite sheet, consistent coarse logical pixel grid, hard stair step edges, dark 1-2 logical pixel outlines, 3-4 flat shades per material, no smooth gradients or glossy airbrush. Large readable pixel clusters.
Transparency: central chamber opening must be genuinely FULLY TRANSPARENT alpha zero so a separate tile floor can show through. Exterior background must also be fully transparent alpha zero, without black or colored background, without shadow, glow, or checkerboard artwork. Only machine structure and ramp are solid.
Deliver one complete isolated reusable carrier sprite. No player vehicle, pilot, labels, UI, text or props. Full left rear and full right drill point comfortably inside the canvas.
