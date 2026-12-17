# Арт хаба

Актуальный корпус от 20 октября 2026 — `Assets/Art/Hub/HubCarrier-Pixel-v2.png`. Его точный промпт и параметры импорта описаны в `Docs/HubCarrier-pixel-v2-prompt.md`. Ниже сохранены спецификации предыдущего корпуса и действующего пилота.

Режим: встроенная imagegen с референсами, прозрачный фон. Корпус и пилот — отдельные генерации. UI собирается в Unity из Pixel UI Pack 3.

## Корпус: финальная спецификация промпта

> Create a production game sprite of a huge horizontal orange mining drill carrier, strict top-down orthographic view, matching the supplied pixel-art carrier reference and the existing small orange player drill. The carrier is cropped at the left and right edges, with a partial large silver drill on the right, orange armour, dark steel machinery, pipes, vents and lower tracks. The large central floor opening must be transparent, with no painted floor tiles, no character and no small player vehicle. Leave a lower central exit/airlock and a long downward metal ramp aligned to the dock. Transparent exterior as well. Crisp deliberate pixel art, nearest-neighbour edges, restrained orange/charcoal/silver palette, no perspective, no UI, no labels or text. Separate reusable carrier frame asset, wide 1536 × 1024 composition.

Референсы: пользовательский корпус `codex-clipboard-816978e1-1a64-4a96-93b0-3b51a1a74e2e.png`, игровой скриншот и согласованный макет. Результат `exec-e57d5ab3-4c0f-4e4a-b2b7-544d3072b221.png` скопирован в `Assets/Art/Hub/HubCarrier-v1.png`. Пол под прозрачным проёмом — отдельная кодовая текстура 32 × 32 из `HubSetup.CreateFloor`, с шагом сетки игрока.

## Пилот: финальная спецификация промпта

> Create an original adult female mining-drill engineer, explicitly 24 years old, full body including boots, standing confidently with one hand on her hip and facing toward the left. Smooth detailed anime character illustration, NOT pixel art. Long blonde hair, green eyes, a mature confident expression. Curvy adult proportions with a fuller bust, a fitted dark sleeveless low-neck top with opaque fabric, an olive engineering skirt slightly above the knees, utility belt and tools, fingerless work gloves, sturdy lace-up boots. Engineering goggles sit snugly around her neck. A hot industrial cabin outfit, practical mechanic details. Warm lighting matching the orange drill palette. This is a separate screen-overlay portrait, not a person physically inside the hub. Fully transparent background, no environment, no UI, no text, no frame. Entire silhouette and hair contained within the canvas, vertical 1024 × 1536 composition.

Результат `exec-71347901-3a18-41c0-95f8-f6648993ed00.png` скопирован в `Assets/Art/Hub/PilotEngineer-v1.png`. Прозрачные поля обрезаются прямоугольником Sprite в Unity; исходный PNG сохранён. `Assets/Art/Hub/UiAssets/Engineer Pilot.asset` содержит ссылку на портрет для будущей смены пилотов.
