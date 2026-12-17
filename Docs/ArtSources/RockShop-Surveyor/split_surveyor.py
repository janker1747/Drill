"""Split the approved character into registered, overlapping rig layers."""
import numpy as np
from PIL import Image, ImageDraw

# Polygon coordinates refer to the 944 x 472 neutral pose, from the top left.
# Front layers take ownership of shared visible landmarks.
OUTLINES = {
    "Ponytail": [(0,0),(240,0),(241,38),(217,38),(207,45),(185,39),(158,39),
                 (139,43),(119,53),(106,65),(99,78),(92,101),(76,120),(96,151),
                 (113,195),(120,304),(0,304)],
    "Far arm": [(293,128),(375,96),(410,98),(413,175),(366,256),(335,251),
                (302,239),(282,235),(309,219),(333,170),(308,167)],
    "Torso": [(145,223),(189,232),(211,233),(206,199),(249,197),(259,230),
              (275,232),(295,223),(346,247),(379,270),(384,329),(370,342),
              (337,356),(310,368),(272,383),(245,395),(213,379),(177,338),(149,270)],
    "Head": [(78,114),(93,102),(100,77),(108,64),(122,52),(139,43),(158,39),
             (185,39),(207,45),(217,38),(236,41),(242,33),(287,16),(330,47),
             (329,106),(313,129),(318,144),(315,159),(309,164),(314,181),
             (311,198),(302,212),(297,213),(299,204),(289,199),(283,215),
             (277,225),(264,228),(276,214),(278,195),(260,206),(247,213),
             (219,214),(203,211),(198,220),(190,229),(179,233),(185,224),
             (184,210),(171,230),(161,235),(167,221),(167,207),(156,214),
             (140,210),(127,201),(107,177),(99,155),(82,135)],
    "Near arm": [(39,177),(57,163),(79,162),(104,168),(122,187),(133,203),
                 (154,222),(163,237),(182,239),(197,248),(209,257),(215,271),
                 (218,287),(215,303),(205,315),(191,323),(182,321),(170,305),
                 (147,297),(105,273),(73,239),(49,209)],
}


def split(actor):
    """Return each cropped RGBA layer and its registered neutral-pose origin."""
    pixels = np.array(actor)
    alpha = pixels[..., 3]
    solid = alpha >= 250
    names = ["Legs and seat", *OUTLINES]
    owner = np.zeros(alpha.shape, dtype=np.uint8)
    for index, name in enumerate(names[1:], 1):
        mask = Image.new("1", actor.size)
        ImageDraw.Draw(mask).polygon(OUTLINES[name], fill=1)
        owner[np.asarray(mask)] = index

    # Fill hidden seams with colors carried from the adjoining edge of each
    # part. Visible pixels retain the colors and original alpha of the sprite.
    overlap = 15
    shifts = sorted((dx*dx+dy*dy, dx, dy)
                    for dx in range(-overlap, overlap+1)
                    for dy in range(-overlap, overlap+1)
                    if 0 < dx*dx+dy*dy <= overlap*overlap)
    yy, xx = np.indices(owner.shape)
    missed = (owner == 0) & (alpha > 0) & (yy < 343) & (xx < 377)
    traced = owner.copy()
    full_height, full_width = owner.shape
    for _, dx, dy in shifts:
        src = np.s_[max(0,-dy):min(full_height,full_height-dy), max(0,-dx):min(full_width,full_width-dx)]
        dst = np.s_[max(0,dy):min(full_height,full_height+dy), max(0,dx):min(full_width,full_width+dx)]
        fill = (traced[src] != 0) & (alpha[src] > 0) & missed[dst]
        owner[dst][fill] = traced[src][fill]
        missed[dst][fill] = False
    owner[missed & (xx < 115)] = names.index("Ponytail")
    owner[missed & (xx >= 115)] = names.index("Torso")
    for index, name in enumerate(names):
        visible = owner == index
        ys, xs = np.nonzero(visible & (alpha > 0))
        x0, x1 = max(0,xs.min()-overlap), min(actor.width,xs.max()+overlap+1)
        y0, y1 = max(0,ys.min()-overlap), min(actor.height,ys.max()+overlap+1)
        rect = np.s_[y0:y1, x0:x1]
        original = pixels[rect]
        layer = original.copy()
        mask = visible[rect]
        layer[..., 3] *= mask
        covered = (owner[rect] > index) & solid[rect]
        seed = mask & solid[rect]
        height, width = seed.shape
        for _, dx, dy in shifts:
            src = np.s_[max(0,-dy):min(height,height-dy), max(0,-dx):min(width,width-dx)]
            dst = np.s_[max(0,dy):min(height,height+dy), max(0,dx):min(width,width+dx)]
            copy = seed[src] & covered[dst]
            layer[dst][copy] = original[src][copy]
            covered[dst][copy] = False
        image = Image.fromarray(layer)
        bounds = image.getbbox()
        yield name, image.crop(bounds), (int(x0)+bounds[0],int(y0)+bounds[1])
