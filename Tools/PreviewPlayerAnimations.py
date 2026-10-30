"""Preview original animation frames using the player's current sprite layout."""
from pathlib import Path
import re
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
folder = ROOT / "Assets/Scenes/DigAssets_VerySmallSquares/DigAssets"
sheet = Image.open(folder / "DigAssets_Sheet-export.png").convert("RGBA")
metadata = (folder / "DigAssets_Sheet-export.png.meta").read_text()
rects = {}
for _, x, y, w, h, sprite_id in re.findall(
    r"      name: ([^\n]+)\n      rect:\n        serializedVersion: 2\n        x: (\d+)\n        y: (\d+)\n        width: (\d+)\n        height: (\d+).*?      internalID: (-?\d+)", metadata, re.S
):
    x, y, w, h = map(int, (x, y, w, h))
    rects[int(sprite_id)] = (x, sheet.height - y - h, x + w, sheet.height - y)
blocks = re.split(r"(?=^--- !u!)", (ROOT / "Assets/Scenes/DrillGame.unity").read_text(), flags=re.M)
objects, transforms, renderers = {}, {}, {}
for block in blocks:
    header = re.match(r"--- !u!(\d+) &(-?\d+)", block)
    if not header:
        continue
    kind, file_id = map(int, header.groups())
    if kind == 1:
        objects[re.search(r"  m_Name: ([^\n]+)", block).group(1)] = file_id
    elif kind in (4, 212):
        gameobject = int(re.search(r"  m_GameObject: \{fileID: (-?\d+)\}", block).group(1))
        (transforms if kind == 4 else renderers)[gameobject] = block


def frames(path):
    text = (ROOT / "Assets/Prefabs/Animation" / path).read_text()
    curve = text.split("  m_PPtrCurves:", 1)[1].split("    attribute:", 1)[0]
    return [int(v) for v in re.findall(r"      value: \{fileID: (-?\d+)", curve)][:-1]


cycles = {
    "LeftWheel": frames("WheelAnimation/LeftWheelRide.anim"),
    "RightWheel": frames("WheelAnimation/RightWheelRide.anim"),
    "Drill": frames("DrillAnimation/Drilling.anim"),
}
parts = []
for name in ("body", "Face", "LeftWheel", "RightWheel", "Drill"):
    file_id = objects[name]
    x, y = map(float, re.search(r"m_LocalPosition: \{x: ([\d.-]+), y: ([\d.-]+)", transforms[file_id]).groups())
    renderer = renderers[file_id]
    sprite_id = int(re.search(r"  m_Sprite: \{fileID: (-?\d+)", renderer).group(1))
    order = int(re.search(r"  m_SortingOrder: (-?\d+)", renderer).group(1))
    parts.append((order, name, sprite_id, x, y))
images = []
for frame in range(12):
    image = Image.new("RGBA", (64, 64), (38, 43, 68, 255))
    for _, name, sprite_id, x, y in sorted(parts):
        if name in cycles:
            sprite_id = cycles[name][frame % len(cycles[name])]
        part = sheet.crop(rects[sprite_id])
        image.alpha_composite(part, (round(32 + x * 16 - part.width / 2), round(32 - y * 16 - part.height / 2)))
    images.append(image.resize((256, 256), Image.Resampling.NEAREST))
output = ROOT / "Tests/AnimationCamera"
images[0].save(output / "Player-animation-preview.png")
images[0].save(output / "Player-animation.gif", save_all=True, append_images=images[1:], duration=42, loop=0, disposal=2)
print("Rendered original sprite animation preview")
