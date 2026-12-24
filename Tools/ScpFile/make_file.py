"""Makes the SCP file's pictures (Assets/_Project/Textures/ScpFile) from real photographs and scans.

    python Tools/ScpFile/make_file.py <folder with the sources> [name ...]

The sources aren't in the repo. Each one goes in a folder of its own name (folder/folder.jpg,
Tape005/Tape005.zip, masks/Fear.png...). All of them may be used commercially, for free:

  masks           The six emotions: modelled by the project, Tools/Blender/bake_emotion_masks.py
  paper_sandra    "Vintage paper texture", pinkorchid_too (Sandra), Flickr, Wikimedia Commons. CC BY 2.0
  paper_puckett   "Vintage Paper Texture" (9789792113), James Puckett, Wikimedia Commons. CC BY 2.0
  paper_oga       "Old paper sheet texture", Yael Atletl Bueno Rojas (810), OpenGameArt. CC0
  folder          "Manila folder", allispossible.org.uk, Wikimedia Commons. CC BY 2.0
  stamp           "'Restricted Data' stamp" (6322624283), RestrictedData, Wikimedia Commons. CC BY 2.0
  Marble016, Tape005, Tape001, SurfaceImperfections006
      ambientCG.com, the 2K-JPG zips. CC0

Only the emblem, the barcode and the soft shadow are drawn here. Needs numpy and Pillow. After
running it, Tools > Experiments > Build SCP File in Unity sets the import settings and the theme.
The subjects' photographs aren't made here: that menu item takes them of their models.
"""
import io
import math
import os
import sys
import zipfile

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Project", "Textures", "ScpFile")
SOURCES = sys.argv[1] if len(sys.argv) > 1 else "."


# ---------------------------------------------------------------- helpers

def source(name, part=None):
    """A source as an image: a jpg, or one map out of an ambientCG zip."""
    path = os.path.join(SOURCES, name, name)
    if part is None:
        return Image.open(path + ".jpg").convert("RGB")
    with zipfile.ZipFile(path + ".zip") as pack:
        return Image.open(io.BytesIO(pack.read(f"{name}_2K-JPG_{part}.jpg"))).convert("RGB")


def array(img):
    return np.asarray(img).astype(np.float32) / 255


def image(a):
    return Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8))


def grey(a):
    return a @ np.array([0.299, 0.587, 0.114], np.float32)


def blur(a, r):
    return array(image(a).filter(ImageFilter.GaussianBlur(r)))


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def grid(w, h):
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    return x, y


def cover(img, w, h, at=(0.5, 0.5)):
    """The biggest part of a picture with these proportions, at this size."""
    k = min(img.width / w, img.height / h)
    cw, ch = w * k, h * k
    x, y = (img.width - cw) * at[0], (img.height - ch) * at[1]
    return img.resize((w, h), Image.LANCZOS, (x, y, x + cw, y + ch))


def flatten(img, w, h, quad):
    """What lies in four corners (top left, top right, bottom right, bottom left), seen square on."""
    a, b = [], []
    for (x, y), (u, v) in zip([(0, 0), (w, 0), (w, h), (0, h)], quad):
        a += [[x, y, 1, 0, 0, 0, -u * x, -u * y], [0, 0, 0, x, y, 1, -v * x, -v * y]]
        b += [u, v]
    return img.transform((w, h), Image.PERSPECTIVE, np.linalg.solve(np.array(a, float), np.array(b, float)), Image.BICUBIC)


def save(name, rgb, alpha=None):
    a = rgb if alpha is None else np.dstack([rgb, alpha])
    os.makedirs(OUT, exist_ok=True)
    image(a).save(os.path.join(OUT, name + ".png"), optimize=True)


def white(name, alpha):
    """A shape in white, for the screen to colour."""
    save(name, np.ones(alpha.shape + (3,), np.float32), alpha)


def draw(w, h, paint, over=4):
    img = Image.new("L", (w * over, h * over), 0)
    paint(ImageDraw.Draw(img), over)
    return array(img.resize((w, h), Image.LANCZOS))


def rounded(w, h, r, corners=(True, True, True, True)):
    return draw(w, h, lambda d, k: d.rounded_rectangle((0, 0, w * k - 1, h * k - 1), r * k, fill=255, corners=corners))


def creases(w, h, at=(0.5, 0.5), r=24):
    """The folds and grain of old paper on their own, about 1 where it is even."""
    g = grey(array(cover(source("paper_puckett"), w, h, at)))
    return g / np.maximum(blur(g, r), 0.05)


# ---------------------------------------------------------------- paper

def ring(w, h, cx, cy, r, turn):
    """One of the cup's rings, where it is wanted."""
    rings = source("SurfaceImperfections006", "Opacity").convert("L")
    # Two that stand alone in the scan: middle and radius.
    x, y, size = [(1650, 330, 268), (1880, 1370, 262)][turn % 2]
    one = Image.new("L", (size * 2, size * 2))
    one.paste(rings.crop((x - size, y - size, min(2048, x + size), y + size)))
    one = one.rotate(turn * 77).resize((r * 2, r * 2), Image.LANCZOS)
    out = Image.new("L", (w, h))
    out.paste(one, (cx - r, cy - r))
    return array(out)


def paper(name, scan, tint, old, at, rings=(), darkest=0.25):
    w, h = 1050, 1485
    rgb = array(cover(scan, w, h, at))
    mean = rgb.reshape(-1, 3).mean(0)
    # What time did to the sheet, taken out of its scan and laid on one colour of paper.
    age = rgb / mean
    age = 1 + (age - 1) * old
    age *= (1 + (creases(w, h, (at[1], at[0])) - 1) * 0.34)[..., None]
    out = np.array(tint, np.float32) * np.clip(age, darkest, 1.12)
    x, y = grid(w, h)
    edge = np.minimum(np.minimum(x, w - 1 - x), np.minimum(y, h - 1 - y))
    # Handled at the edges.
    out *= 1 - (0.16 * np.exp(-edge / 26) + 0.05 * np.exp(-edge / 120))[..., None] * np.array([0.75, 1.0, 1.35], np.float32)
    for cx, cy, r, turn in rings:
        stain = np.clip(ring(w, h, cx, cy, r, turn) * 1.5, 0, 1)[..., None]
        out *= 1 - stain * np.array([0.26, 0.42, 0.62], np.float32)
    # The edge follows the scan's own grain, so that it is nowhere quite straight.
    rough = blur(np.clip((creases(w, h, r=9) - 1) * 6 + 0.5, 0, 1), 3) * 4.5
    save(name, out, np.clip(edge - rough + 1.5, 0, 1))


def papers():
    sandra, scan = source("paper_sandra"), source("paper_oga")
    paper("Paper_0", sandra, (0.905, 0.860, 0.745), 0.85, (0.0, 0.5), [(840, 1235, 150, 0)])
    paper("Paper_1", scan, (0.885, 0.850, 0.750), 1.4, (0.5, 0.0), darkest=0.66)
    paper("Paper_2", sandra.transpose(Image.ROTATE_180), (0.915, 0.875, 0.770), 0.85, (0.0, 0.5), [(190, 1290, 140, 1)])


def folder():
    """The right half of the open folder is the photograph, its own edge and its second leaf with it; the left is its reflection."""
    photo = source("folder")
    w, h = 724, 1020
    half = flatten(photo, w, h, [(1600, 262), (2561, 250), (2636, 1700), (1600, 1700)])
    a = array(half)
    # The bottom of the folder is not in the photograph: it is the top again, upside down.
    k = smooth(0.42, 0.58, np.linspace(0, 1, h, dtype=np.float32))[:, None, None]
    a = a * (1 - k) + a[::-1] * k
    a = np.concatenate([a[:, ::-1], a], 1)
    alpha = 1 - smooth(0.80, 0.93, a.min(2))
    shape = blur(alpha, 1.0)
    tone = a / np.array([0.80, 0.745, 0.555], np.float32)
    tone = np.clip(1 + (tone - 1) * 1.15, 0, 1.15)
    tone *= (1 + (creases(w * 2, h, r=30) - 1) * 0.7)[..., None]
    x, _ = grid(w * 2, h)
    tone *= (1 - 0.35 * np.exp(-np.abs(x - w) / 14))[..., None]
    save("Folder", tone * np.array([0.735, 0.600, 0.395], np.float32), smooth(0.35, 0.75, shape))


def tab():
    w, h = 352, 416
    rgb = array(cover(source("paper_puckett"), w, h, (0.85, 0.1)))
    rgb = rgb / rgb.reshape(-1, 3).mean(0)
    rgb = 1 + (rgb - 1) * 1.5
    alpha = rounded(w, h, 34, (False, True, True, False))
    rim = np.clip(alpha - blur(alpha, 5), 0, 1)
    x, _ = grid(w, h)
    light = (1 - 1.1 * rim) * (1 - 0.30 * np.exp(-x / 26))
    save("Tab", rgb * light[..., None] * np.array([0.80, 0.665, 0.455], np.float32), alpha)


def desk():
    """Polished black stone, with the desk lamp's light on it from above."""
    w, h = 1920, 1080
    rgb = array(cover(source("Marble016", "Color"), w, h))
    x, y = grid(w, h)
    lamp = np.exp(-(((x - w * 0.5) / (w * 0.52)) ** 2 + ((y - h * 0.18) / (h * 0.80)) ** 2))
    rgb = rgb ** 1.35 * (0.34 + 0.90 * lamp)[..., None] * np.array([0.98, 0.95, 0.86], np.float32)
    save("Desk", rgb)


# ---------------------------------------------------------------- the stamps

def upright(ink):
    """The camera stood to one side: lean the line until its stems are the sharpest."""
    h, w = ink.shape

    def leant(by):
        return array(image(ink).transform((w, h), Image.AFFINE, (1, by, -by * h / 2, 0, 1, 0), Image.BICUBIC))
    return leant(max(np.arange(-0.30, 0.31, 0.02), key=lambda by: float((np.diff(leant(by).sum(0)) ** 2).sum())))


def letters():
    """The letters of the line RESTRICTED DATA, as the pad printed them: how much ink there is at each point."""
    w, h = 2240, 220
    # Eleven degrees askew in the photograph, and a little in perspective.
    a = array(flatten(source("stamp"), w, h, [(1022, 864), (2132, 1096), (2124, 1218), (1008, 984)]).filter(ImageFilter.GaussianBlur(1.6)))
    red = a[..., 0] - (a[..., 1] + a[..., 2]) / 2
    ink = upright(smooth(0.14, 0.50, red))
    columns = np.where(ink[30:-30].max(0) > 0.45)[0]
    found, start = [], columns[0]
    for p, q in zip(columns, np.append(columns[1:], 10 ** 6)):
        if q - p > 6:
            if p - start > 12:
                found.append((start, p + 1))
            start = q
    assert len(found) == 14, f"{len(found)} letters instead of 14"
    box = {}
    for c, (x0, x1) in zip("RESTRICTEDDATA", found):
        rows = np.where(ink[:, x0:x1].max(1) > 0.45)[0]
        glyph = image(ink[rows[0]:rows[-1] + 1, x0:x1]).resize((x1 - x0, 170), Image.BICUBIC)
        box.setdefault(c, []).append(array(glyph))
    # An E without its lower arm is an F, and without the upper two an L.
    for e in box["E"]:
        n, m = e.shape
        stem = int(m * 0.42)
        f, l = e.copy(), e.copy()
        f[int(n * 0.76):, stem:] = 0
        l[:int(n * 0.74), stem:] = 0
        box.setdefault("F", []).append(f)
        box.setdefault("L", []).append(l)
    joined(box)
    return box


# How far an accent stands over its letter, in the letter's own height.
RISE = 0.27


def joined(box):
    """The letters that RESTRICTED DATA hasn't, for the other languages' stamps, put together from pieces of those it has."""
    def on(w, *parts, h=170):
        out = np.zeros((h, w), np.float32)
        for g, x, y in parts:
            x, y = round(x), round(y)
            g = g[max(0, -y):, max(0, -x):]
            part = out[max(0, y):, max(0, x):][:g.shape[0], :g.shape[1]]
            np.maximum(part, g[:part.shape[0], :part.shape[1]], out=part)
        return out

    def sized(g, w, h):
        return array(image(g).resize((round(w), round(h)), Image.BICUBIC))

    def slanted(g, by):
        """Leans a stem over: its foot ends up so far to the right of its head."""
        h, w = g.shape
        a = abs(by)
        wide = np.pad(g, ((0, 0), (0, a)))
        out = array(image(wide).transform((w + a, h), Image.AFFINE, (1, -a / h, 0, 0, 1, 0), Image.BICUBIC))
        return out if by > 0 else out[:, ::-1]

    def bit(turn):
        """A short stroke, out of the middle of a stem with its two ends drawn in."""
        stem = np.concatenate([I[:24], I[-24:]])
        return array(image(np.pad(sized(stem, 24, 54), 20)).rotate(turn, Image.BICUBIC))

    I, C, S = box["I"][0], box["C"][0], box["S"][0]
    R, E, T, D = box["R"], box["E"], box["T"], box["D"]
    J = I[::-1, ::-1]
    iw = I.shape[1]
    half = C[:, :50]
    O = on(100, (half, 0, 0), (half[::-1, ::-1], 50, 0))
    box["O"] = [O, O[::-1]]
    box["N"] = [on(108, (I, 0, 0), (slanted(sized(I, iw * 0.96, 170), 72), 1, 0), (J, 108 - iw, 0))]
    down = sized(I, iw * 0.86, 128)
    box["M"] = [on(134, (I, 0, 0), (slanted(down, 50), 2, 0), (slanted(down[:, ::-1], -50), 132 - down.shape[1] - 50, 0), (J, 134 - iw, 0))]
    bar = T[2][:27, 6:-6]
    box["H"] = [on(106, (I, 0, 0), (sized(bar, 70, 27), 18, 70), (J, 106 - iw, 0))]
    box["G"] = [on(97, (C, 0, 0), (sized(bar, 46, 25), 50, 86), (sized(I[70:], 30, 66), 66, 88))]
    box["U"] = [on(102, (sized(O[84:], 102, 86), 0, 84), (sized(I[:120], 32, 112), 0, 0), (sized(J[:120], 32, 112), 70, 0))]
    top = sized(T[0][:29], 98, 28)
    box["Z"] = [on(98, (top, 0, 0), (slanted(sized(I, iw, 158), -(96 - iw)), 1, 6), (top[::-1, ::-1], 0, 142))]
    box["P"] = [r.copy() for r in R]
    for p in box["P"]:
        p[96:, iw + 1:] = 0
    box["B"] = [on(R[0].shape[1], (R[i][:98], 0, 0), (R[j][:98][::-1], 0, 72)) for i, j in ((0, 0), (1, 1))]
    rise = round(170 * RISE)
    for c, over in (("\u00c9", [(-48, 0)]), ("\u00c8", [(48, 0)]), ("\u00c4", [(None, -22), (None, 22)])):
        box[c] = []
        for g in box["A" if c == "\u00c4" else "E"]:
            parts = [(g, 0, rise)]
            for turn, dx in over:
                b = sized(np.concatenate([I[:20], I[-20:]]), 30, 30) if turn is None else bit(turn)
                parts.append((b, g.shape[1] / 2 + dx - b.shape[1] / 2, rise * 0.40 - b.shape[0] / 2))
            box[c].append(on(g.shape[1], *parts, h=170 + rise))


# How a letter can be turned over and still be itself, so that no two prints of it are alike.
TURNS = {"A": "x", "T": "x", "I": "r", "S": "r", "C": "y", "D": "y", "E": "y", "O": "x", "N": "r", "H": "x"}


def stamp(name, lines, w, h, box, double=True, tight=1.0):
    k = 2
    out = np.zeros((h * k, w * k), np.float32)
    used = {}
    pad = 26 * k if double else 17 * k
    room = (h * k - 2 * pad) / (len(lines) + 0.22 * (len(lines) - 1))
    for i, line in enumerate(lines):
        glyphs = []
        for c in line:
            if c == " ":
                glyphs.append(None)
                continue
            n = used[c] = used.get(c, -1) + 1
            g = box[c][n % len(box[c])]
            turns = TURNS.get(c, "")
            t = turns[(n // len(box[c]) - 1) % len(turns)] if turns and n >= len(box[c]) else ""
            glyphs.append(g[::-1] if t == "y" else g[:, ::-1] if t == "x" else g[::-1, ::-1] if t == "r" else g)
        rise = RISE if any(g is not None and g.shape[0] > 170 for g in glyphs) else 0
        size = room / (1 + rise)
        while True:
            z = size / 170
            gap = size * 0.17 * tight
            widths = [size * 0.42 if g is None else g.shape[1] * z for g in glyphs]
            total = sum(widths) + gap * (len(glyphs) - 1)
            if total <= w * k - 2 * pad:
                break
            size *= 0.98
        px = (w * k - total) / 2
        py = pad + i * room * 1.22 + (room - size * (1 + rise)) / 2 + size * rise
        for g, wide in zip(glyphs, widths):
            if g is not None:
                tall = round(size) if g.shape[0] == 170 else round(size * g.shape[0] / 170)
                small = array(image(g).resize((max(1, round(wide)), tall), Image.LANCZOS))
                y0, x0 = round(py) + round(size) - tall, round(px)
                part = out[y0:y0 + small.shape[0], x0:x0 + small.shape[1]]
                np.maximum(part, small[:part.shape[0], :part.shape[1]], out=part)
            px += wide + gap

    def frame(d, z):
        d.rounded_rectangle((5 * z, 5 * z, (w * k - 6) * z, (h * k - 6) * z), 16 * z, outline=255, width=11 * z)
        if double:
            d.rounded_rectangle((24 * z, 24 * z, (w * k - 25) * z, (h * k - 25) * z), 8 * z, outline=255, width=3 * z)
    # The frame is pressed onto the same sort of paper: it fails in the creases.
    grain = creases(w * k, h * k, (0.1 * len(name) % 1, 0.4), 6)
    press = smooth(0.955, 1.01, blur(np.clip(grain / 2, 0, 1), 1) * 2)
    patch = blur(np.clip((creases(w * k, h * k, (0.6, 0.07 * len(name) % 1), 40) - 0.9) * 5, 0, 1), 12)
    out = np.maximum(out, draw(w * k, h * k, frame, 2) * press * (0.55 + 0.45 * patch))
    out *= 0.80 + 0.20 * press
    white(name, array(image(out).resize((w, h), Image.LANCZOS)))


# What the stamps say in each language: a secret file, an emotion that is certain, a file that is wholly open, one that is shut.
# Tools > Localization > Make Missing Tables puts them in the "SCP File Art" table. A new letter goes in joined().
WORDS = {
    "": ("CLASSIFIED", "CERTIFIED", "DECLASSIFIED", "ACCESS RESTRICTED"),
    "_pt-BR": ("CLASSIFICADO", "CERTIFICADO", "DESCLASSIFICADO", "ACESSO RESTRITO"),
    "_es": ("CLASIFICADO", "CERTIFICADO", "DESCLASIFICADO", "ACCESO RESTRINGIDO"),
    "_fr": ("CLASSIFI\u00c9", "CERTIFI\u00c9", "D\u00c9CLASSIFI\u00c9", "ACC\u00c8S RESTREINT"),
    "_de": ("GEHEIM", "BEST\u00c4TIGT", "FREIGEGEBEN", "ZUGRIFF GESPERRT"),
    "_it": ("CLASSIFICATO", "CERTIFICATO", "DECLASSIFICATO", "ACCESSO NEGATO"),
}


def stamps():
    box = letters()
    for language, (secret, certain, opened, shut) in WORDS.items():
        stamp("Stamp_Classified" + language, [secret], 560, 148, box)
        stamp("Stamp_Confirmed" + language, [certain], 300, 84, box, False, 0.8)
        stamp("Stamp_Researched" + language, [opened], 640, 150, box)
        stamp("Stamp_Restricted" + language, shut.split(), 560, 236, box)


# ---------------------------------------------------------------- things on the pages

def paperclip():
    """Cut from the photograph of the folder: the part of a clip that is seen in front of what it holds."""
    x0, y0, x1, y1 = 1200, 170, 1540, 630
    a = array(source("folder").crop((x0, y0, x1, y1)))
    h, w = a.shape[:2]
    # Along the middle of the wire, measured in an enlargement of 1.698 that began at (1180, 150).
    wire = [(452, 322), (265, 645), (222, 715), (196, 748), (160, 770), (124, 762), (92, 735), (78, 695), (92, 645), (125, 585),
            (250, 385), (330, 255), (420, 118), (450, 92), (490, 84), (532, 100), (562, 132), (570, 165), (561, 200), (543, 232)]
    points = [(p / 1.698 + 1180 - x0, q / 1.698 + 150 - y0) for p, q in wire]
    near = draw(w, h, lambda d, k: d.line([(p * k, q * k) for p, q in points], fill=255, width=19 * k, joint="curve"))
    core = draw(w, h, lambda d, k: d.line([(p * k, q * k) for p, q in points], fill=255, width=8 * k, joint="curve"))
    g = grey(a)
    colour = a.max(2) - a.min(2)
    # On the folder the wire is what has no colour or is dark; on white it is what is dark.
    metal = np.maximum(1 - smooth(0.10, 0.20, colour), 1 - smooth(0.40, 0.58, g)) * (1 - smooth(0.80, 0.93, a.min(2)))
    alpha = np.maximum(blur(metal, 0.7) * smooth(0.2, 0.8, near), core)
    steel = g + (a - g[..., None]).mean(2)
    steel = np.clip((steel - 0.10) * 1.12, 0.03, 1)
    rgb = steel[..., None] * np.array([0.98, 1.0, 1.0], np.float32)
    # Its shadow lies on what it holds only, which begins where the folder began.
    edge = 288 - y0
    dark = np.roll(np.roll(blur(alpha, 3.5), 5, 0), 6, 1) * 0.55
    dark *= smooth(edge - 1, edge + 3, grid(w, h)[1])
    full = alpha + dark * (1 - alpha)
    save("Paperclip", rgb * (alpha / np.maximum(full, 1e-3))[..., None], full)


def tape():
    """A strip of paper tape, torn at both ends."""
    box = (826, 98, 1130, 968)
    rgb = array(source("Tape005", "Color").crop(box).rotate(90, expand=True))
    alpha = grey(array(source("Tape005", "Opacity").crop(box).rotate(90, expand=True)))
    mean = rgb[alpha > 0.9].mean(0)
    tone = 1 + (rgb / mean - 1) * 1.6
    a = np.dstack([tone * np.array([0.86, 0.785, 0.60], np.float32), alpha * 0.88])
    a = array(image(a).resize((435, 152), Image.LANCZOS))
    save("Tape", a[..., :3], a[..., 3])


def hazard():
    """Warning tape lying down; it repeats along its length."""
    strip = source("Tape001", "Color").rotate(90, expand=True)
    solid = np.where(grey(array(source("Tape001", "Opacity").rotate(90, expand=True))).min(1) > 0.9)[0]
    a = array(strip.crop((0, int(solid[0]) + 2, strip.width, int(solid[-1]) - 1)).resize((1024, 92), Image.LANCZOS))
    worn = creases(1024, 92, (0.5, 0.75), 16)
    # The end has to meet the beginning.
    k = smooth(0, 90, np.arange(1024, dtype=np.float32))[None]
    worn = worn * k + np.roll(worn, 90, 1) * (1 - k)
    a = (0.05 + 0.86 * a) * np.array([0.93, 0.90, 1.0], np.float32)
    save("Hazard", a * np.clip(1 + (worn - 1) * 1.8, 0.4, 1.2)[..., None])


def wear():
    """Where the sheet was folded and rubbed, the print has come off with it."""
    w, h = 1024, 1448
    c = creases(w, h, r=10)
    fold = smooth(1.035, 1.12, c)
    specks = creases(w, h, (0.2, 0.8), 3)
    # The game blends in linear light, where a pale speck on black counts for much more: hence the square.
    white("Wear", np.clip(fold * 0.9 + smooth(1.06, 1.13, specks) * 0.16, 0, 1) ** 2)


# The colour of the light that falls on each mask: in the open, and where it is strongest.
LIGHT = {
    "Happiness": ((1.00, 0.60, 0.04), (1.00, 0.88, 0.45)),
    "Sadness": ((0.06, 0.27, 0.92), (0.50, 0.72, 1.00)),
    "Fear": ((0.45, 0.10, 0.86), (0.80, 0.58, 1.00)),
    "Anger": ((0.93, 0.035, 0.03), (1.00, 0.50, 0.40)),
    "Surprise": ((0.00, 0.66, 0.66), (0.60, 1.00, 0.94)),
    "Disgust": ((0.30, 0.62, 0.03), (0.78, 0.98, 0.45)),
}


def emotions():
    """The six theatre masks, printed alike, with the light of their emotion painted on from one side."""
    w, h = 384, 480
    for name, (colour, hot) in LIGHT.items():
        def shot(kind):
            return grey(array(cover(Image.open(os.path.join(SOURCES, "masks", name + kind + ".png")).convert("RGB"), w, h)))
        g = np.clip((shot("") - 0.13) / 0.66, 0, 1)
        g = g * 0.7 + smooth(0, 1, g) * 0.3
        g = np.clip(g + (g - blur(g, 2.0)) * 0.5, 0, 1)
        px, py = grid(w, h)
        corner = (1 - 0.35 * np.clip(((px / w - 0.5) ** 2 + (py / h - 0.5) ** 2) * 2, 0, 1))[..., None]
        dark, white_ = np.array([0.050, 0.042, 0.040], np.float32), np.array([0.955, 0.910, 0.800], np.float32)
        print_ = dark + (white_ - dark) * g[..., None] * 0.92
        # What the lamp alone did, as the guide for the brush: where, how strongly, and what is in its shadow.
        lamp = shot("_light")
        lamp = np.clip(lamp / np.percentile(lamp, 99.3), 0, 1)
        soft = blur(lamp, 5)
        brush = np.clip(lamp * 0.8 + soft * 0.35, 0, 1) ** 0.85
        c, top = np.array(colour, np.float32), np.array(hot, np.float32)
        cover_ = np.clip(brush * 1.25, 0, 0.94)[..., None]
        paint = c * (0.10 + 0.98 * brush[..., None]) * (0.60 + 0.40 * g[..., None])
        paint *= np.clip(g / np.maximum(blur(g, 5), 0.05), 0.45, 1.12)[..., None]      # the cracks go on under it
        paint += (top - c) * (smooth(0.62, 1.0, lamp) * 0.55)[..., None]
        out = print_ * (1 - cover_) + paint * cover_
        # It glows a little in the air beside the mask too.
        out += c * (blur(lamp, 26) * 0.16)[..., None]
        save("Emotion_" + name, out * corner)


# ---------------------------------------------------------------- drawn

def emblem():
    """The Foundation's mark: a ring with three lugs, and three arrows that point inwards through it."""
    n = 512
    x, y = grid(n, n)
    px, py = (x - n / 2) / (n / 2), (y - n / 2) / (n / 2)
    r = np.hypot(px, py)
    soft = 1.6 / (n / 2)
    body = np.minimum(np.abs(r - 0.80) - 0.052, np.full_like(r, 9))
    inner = np.abs(r - 0.50) - 0.040
    arrows = np.full_like(r, 9)
    around = np.full_like(r, 9)
    for k in range(3):
        a = math.radians(-90 + 120 * k)
        # u runs outwards along the arrow, v across it.
        u, v = px * math.cos(a) + py * math.sin(a), -px * math.sin(a) + py * math.cos(a)
        body = np.minimum(body, np.maximum(np.abs(v) - 0.205, np.abs(u - 0.86) - 0.112))
        shaft = np.maximum(np.abs(v) - 0.045, np.maximum(u - 0.86, 0.30 - u))
        head = np.maximum(np.abs(v) - (u - 0.13) * 0.78, np.maximum(u - 0.34, 0.13 - u))
        arrows = np.minimum(arrows, np.minimum(shaft, head))
        around = np.minimum(around, np.maximum(np.abs(v) - 0.098, np.maximum(u - 0.905, 0.30 - u)))
        inner = np.maximum(inner, -np.maximum(np.abs(v) - 0.225, -u))
    body = np.minimum(np.maximum(body, -around), inner)
    white("Emblem", np.clip(0.5 - np.minimum(body, arrows) / (2 * soft), 0, 1))


def barcode():
    rng = np.random.default_rng(3)
    w, h = 260, 64

    def paint(d, k):
        px = 4
        while px < w - 6:
            bar = int(rng.choice([1, 1, 2, 2, 3, 4]))
            d.rectangle((px * k, 0, (px + bar) * k - 1, h * k), fill=255)
            px += bar + int(rng.choice([1, 2, 2, 3]))
    # Printed on the same paper as the rest.
    white("Barcode", draw(w, h, paint) * (0.72 + 0.28 * smooth(0.96, 1.01, creases(w, h, (0.3, 0.3), 6))))


def shadow():
    n = 128
    x, y = grid(n, n)
    qx, qy = np.maximum(np.abs(x - n / 2 + 0.5) - 20, 0), np.maximum(np.abs(y - n / 2 + 0.5) - 20, 0)
    d = np.hypot(qx, qy) / 42
    white("Shadow", np.clip(1 - d, 0, 1) ** 1.8)


if __name__ == "__main__":
    everything = [papers, folder, tab, desk, stamps, paperclip, tape, hazard, wear, emotions, emblem, barcode, shadow]
    for make in everything:
        if len(sys.argv) < 3 or make.__name__ in sys.argv[2:]:
            make()
            print("made", make.__name__)
