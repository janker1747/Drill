"""Generate small shared gameplay sprites without duplicating terrain textures."""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1] / "Assets/Art/Terrain"
ROOT.mkdir(parents=True, exist_ok=True)
SCALE = 3


def sprite():
    return Image.new("RGBA", (128 * SCALE, 128 * SCALE))


def path(draw, points, fill, width):
    draw.line([(x * SCALE, y * SCALE) for x, y in points], fill=fill,
              width=width * SCALE, joint="curve")


branches = [
    [(58, 17), (68, 39), (57, 58), (69, 74), (60, 111)],
    [(57, 58), (34, 66), (17, 53)],
    [(68, 39), (91, 32), (109, 42)],
    [(69, 74), (94, 86), (106, 109)],
    [(34, 66), (29, 92), (16, 104)],
    [(91, 32), (97, 13)],
    [(94, 86), (113, 78)],
]
for stage in range(4):
    image = sprite()
    draw = ImageDraw.Draw(image)
    for points in branches[:1 + stage * 2]:
        path(draw, [(x + 1, y + 1) for x, y in points], (244, 195, 169, 210), 3)
        path(draw, points, (38, 14, 19, 255), 2)
    image.resize((128, 128), Image.Resampling.LANCZOS).save(ROOT / f"RockCrack{stage + 1}.png")

# The source sheet uses 16x16 terrain cells at 16 PPU. Draw directly on that
# pixel grid with its exact palette; never supersample or smooth this tile.
image = Image.new("RGBA", (16, 16))
draw = ImageDraw.Draw(image)
outline = (24, 20, 37, 255)
dark = (38, 43, 68, 255)
steel = (90, 105, 136, 255)
highlight = (192, 203, 220, 255)
orange = (247, 118, 34, 255)
orange_shadow = (184, 86, 26, 255)
gold = (254, 174, 52, 255)
yellow = (254, 231, 97, 255)
draw.polygon([(3, 0), (12, 0), (15, 3), (15, 12), (12, 15), (3, 15), (0, 12), (0, 3)], fill=outline)
draw.polygon([(3, 1), (12, 1), (14, 3), (14, 12), (12, 14), (3, 14), (1, 12), (1, 3)], fill=orange_shadow)
draw.line([(2, 11), (2, 3), (3, 2), (12, 2)], fill=orange, width=1)
draw.line([(4, 1), (11, 1)], fill=gold, width=1)
draw.rectangle((3, 3, 12, 12), fill=dark, outline=steel)
for x in (3, 12):
    for y in (3, 12):
        draw.point((x, y), fill=highlight)
for y in (4, 8):
    draw.line([(4, y + 1), (7, y + 4), (8, y + 4), (11, y + 1)], fill=gold, width=1)
    draw.line([(4, y), (7, y + 3), (8, y + 3), (11, y)], fill=yellow, width=1)
image.save(ROOT / "DashPanel.png")
print(f"Generated five shared sprites in {ROOT}")
