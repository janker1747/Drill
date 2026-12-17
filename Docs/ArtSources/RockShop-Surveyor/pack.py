"""Pack the surveyor, room and moving desk props in a single deferred UI texture."""
from pathlib import Path
import json
from PIL import Image, ImageDraw, ImageFilter
from split_surveyor import split

root = Path(__file__).resolve().parents[3]
sources = Path(__file__).resolve().parent
output = root / "Assets/Art/Workstation/RockShop-Surveyor"
output.mkdir(exist_ok=True)
room = Image.open(sources / "Room.png").convert("RGBA")
clean = Image.open(sources / "Empty-desk.png").convert("RGBA")
assert room.size == clean.size == (941, 1672)
actor = Image.open(root / "Docs/Previews/CharacterRedraw-v4/Surveyor.png").convert("RGBA")
atlas = Image.new("RGBA", (2048, 2048))
entries = []
actor_parts = []

def add(name, image, dest, placement, manifest=entries):
    x, y = dest
    w, h = image.size
    atlas.paste(image, dest)
    manifest.append(dict(name=name, uv=dict(serializedVersion="2", x=x/2048, y=(2048-y-h)/2048, width=w/2048, height=h/2048),
                        placement=dict(serializedVersion="2", **dict(zip(("x", "y", "width", "height"), placement)))))

# Coordinates use the approved room image, measured from its top left.
shapes = {
    "Lamp": [(733,1228),(739,1201),(756,1183),(785,1175),(790,1154),(813,1153),(819,1173),(876,1228),(898,1226),(906,1245),(881,1317),(898,1322),(902,1348),(817,1352),(815,1324),(843,1313),(866,1254),(809,1201),(832,1245),(796,1251)],
    "Clipboard": [(579,1418),(630,1368),(661,1359),(680,1355),(698,1363),(729,1369),(724,1381),(676,1435),(582,1426)],
    "Hand lens": [(545,1366),(557,1350),(581,1347),(597,1356),(604,1366),(620,1372),(621,1383),(591,1388),(557,1400),(546,1390),(555,1378)],
    "Desk Rock 1": [(676,1345),(689,1321),(713,1304),(729,1307),(744,1326),(756,1344),(753,1362),(702,1369),(675,1358)],
    "Desk Rock 2": [(759,1354),(786,1320),(805,1317),(825,1335),(832,1354),(826,1375),(786,1380),(756,1369)],
    "Desk Rock 3": [(727,1395),(746,1379),(769,1373),(790,1385),(798,1404),(783,1412),(732,1410)]
}
original = room.copy()
# Trace the two displayed stones independently of the wider repair masks.
# Outline points are measured on the 3x detail crop starting at (665,1290).
rock_outlines = {
    "Desk Rock 1": [(54,161),(76,135),(88,119),(117,97),(133,81),(159,62),(171,63),(192,74),(206,93),(217,111),(229,120),(233,136),(247,151),(257,169),(256,179),(244,195),(229,202),(198,210),(150,212),(104,208),(79,202),(62,192),(54,177)],
    "Desk Rock 2": [(302,197),(316,180),(330,160),(341,140),(360,125),(392,100),(401,102),(425,119),(438,139),(451,153),(469,179),(478,198),(473,222),(462,232),(437,241),(403,247),(377,244),(340,239),(322,231),(308,215)]
}
rock_offsets = {"Desk Rock 1": (45,14), "Desk Rock 2": (42,28)}
x = 960
for name, vertices in shapes.items():
    mask = Image.new("L", room.size)
    ImageDraw.Draw(mask).polygon(vertices, fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(1.2))
    room.paste(clean, (0, 0), mask)
    if name in rock_outlines:
        detail = Image.new("L", (570,390))
        ImageDraw.Draw(detail).polygon(rock_outlines[name], fill=255)
        mask = Image.new("L", room.size)
        mask.paste(detail.resize((190,130),Image.Resampling.LANCZOS),(665,1290))
    bounds = mask.getbbox()
    patch = original.crop(bounds)
    patch.putalpha(mask.crop(bounds))
    dx,dy = rock_offsets.get(name,(0,0))
    add(name, patch, (x, 530), (bounds[0]+dx, bounds[1]+dy, *patch.size))
    x += patch.width + 8
assert x < atlas.width
# Place the unmodified character silhouette at her chair. Downsample only in the atlas.
actor = actor.resize((944,472),Image.Resampling.LANCZOS)
add("Geologist", actor, (960,4), (54,1058,720,360))
x, y, row_height = 960, 800, 0
for name, image, (left, top) in split(actor):
    if x + image.width + 8 > 2048:
        x, y, row_height = 960, y+row_height+8, 0
    assert y + image.height + 8 <= 2048
    add(name, image, (x,y), (left,472-top-image.height,*image.size), actor_parts)
    x += image.width + 8
    row_height = max(row_height,image.height)
add("Room", room, (4,4), (0,0,*room.size))
atlas.save(output / "Shop-Atlas.png")
(output / "Shop-Atlas.json").write_text(json.dumps({"layers":entries,"actorParts":actor_parts}, indent=2)+"\n", encoding="utf-8")
