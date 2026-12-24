"""Builds the operator's body, as it is seen from their own eyes: a researcher in a buttoned lab coat with a shirt and tie in
its opening, a badge and pens at the breast pocket, dark trousers and leather shoes. It has no head (the eyes are where that
would be) and no arms: those are OperatorArms.fbx, whose sleeves end inside this coat's shoulders.

All of it is the project's own, modelled here in code with the cloth tools of bake_operator_arms.py.

    blender -b --factory-startup --python Tools/Blender/bake_operator_body.py -- <project folder> [preview folder]

Writes Models/Hands/LabCoat/OperatorBody.fbx and its textures. OperatorArmsBuilder puts it in the arms' prefab and
OperatorBody poses it. The numbers below (where the shoulders, hips, knees and ankles are) are the bones': the game reads
them off the model.
"""

import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import bake_operator_arms as cloth  # noqa: E402
from bake_operator_arms import OUT, PREVIEW, blur, noise, resample, save, smooth, unit  # noqa: E402

# Metres, standing on the floor at the origin and facing +Y; right is +X. The eyes would be at (0, 0.125, 1.52).
JOINT = np.array([0.18, 0.03, 1.21])            # the middle of the right shoulder
WAIST = np.array([0, -0.01, 0.97])
HIP = np.array([0.088, -0.01, 0.82])
KNEE = np.array([0.093, 0.022, 0.45])
ANKLE = np.array([0.098, 0.005, 0.08])
CAP = 0.076                                     # the coat's shoulder, round the sleeve's end

SHEET = int(os.environ.get("BODY_SHEET", 2048))   # 512 for a quick look at the shapes
COAT_V = 0.62                                   # how much of the sheet the coat has, up from the bottom
HIGH_R, HIGH_C = int(SHEET * COAT_V), SHEET
LOW_R, LOW_C = 92, 88

rng = np.random.default_rng(19)
cloth.rng = np.random.default_rng(1919)

# Height, half width, how deep to the front and to the back. Up to the shoulders, then over them to the neck.
PROFILE = np.array([
    (0.500, 0.222, 0.168, 0.172), (0.620, 0.214, 0.156, 0.168), (0.740, 0.204, 0.142, 0.164), (0.830, 0.194, 0.132, 0.154),
    (0.930, 0.176, 0.122, 0.130), (1.000, 0.172, 0.121, 0.122), (1.080, 0.180, 0.124, 0.126), (1.150, 0.184, 0.120, 0.132),
    (1.200, 0.184, 0.110, 0.130), (1.240, 0.171, 0.097, 0.122), (1.262, 0.143, 0.085, 0.112), (1.279, 0.112, 0.074, 0.098),
    (1.293, 0.082, 0.066, 0.084), (1.306, 0.069, 0.061, 0.072),
])


def pulled(d):
    """How much of the coat at a distance from the shoulder's middle goes with the arm: all that lies over the sleeve's end, and evenly less from there."""
    k = np.clip((d - 0.088) / 0.125, 0, 1)
    return 1 - (0.55 * k + 0.45 * smooth(0.0, 1.0, k))


def taut(p):
    """Where the coat is drawn out when a shoulder comes forward: 1 there, and nothing where it hangs."""
    d = np.linalg.norm(p * np.array([1, 1, 1]) * np.where(p[..., :1] < 0, [-1, 1, 1], [1, 1, 1]) - JOINT, axis=-1)
    return smooth(0.055, 0.080, d) * smooth(0.290, 0.215, d)


# ---------------------------------------------------------------- the coat's surface

def stations(rows):
    """Heights evenly spaced along the coat's side, over the shoulder and up to the neck."""
    s = np.concatenate([[0], np.cumsum(np.hypot(np.diff(PROFILE[:, 0]), np.diff(PROFILE[:, 1])))])
    even = np.linspace(0, s[-1], rows)
    return np.interp(even, s, PROFILE[:, 0]), s[-1]


def coat_shape(rows, cols):
    """The coat without its folds: slices of a body, run together with the round of each shoulder."""
    h, _ = stations(rows)
    a, bf, bb = (blur(np.interp(h, PROFILE[:, 0], PROFILE[:, k])[:, None], rows * 0.012, 0) for k in (1, 2, 3))
    t = np.arange(cols) / cols * 2 * math.pi
    sx, sy = np.sin(t)[None, :], np.cos(t)[None, :]
    b = bb + (bf - bb) * smooth(-0.35, 0.35, sy)
    n = 2.35
    torso = (np.abs(sx / a) ** n + np.abs(sy / b) ** n) ** (-1 / n)
    # Out along each ray to the last place that is in either of them, run together over 4 cm.
    r = np.zeros((rows, cols))
    k = 0.040
    for d in np.linspace(0.05, 0.31, 260):
        x, y = d * sx, d * sy
        inside = (d - torso) * 0.85
        ball = np.sqrt((np.abs(x) - JOINT[0]) ** 2 + (y - JOINT[1] + 0.008) ** 2 + (h[:, None] - JOINT[2]) ** 2) - CAP
        mix = np.clip(0.5 + 0.5 * (ball - inside) / k, 0, 1)
        both = ball * (1 - mix) + inside * mix - k * mix * (1 - mix)
        r = np.where(both < 0, d, r)
    r = blur(r, 1.6, 1.6)
    return np.stack([r * sx, r * sy, np.broadcast_to(h[:, None], r.shape)], -1)


class Coat:
    """The coat's surface, and where things are on it: across from the middle of the front (metres, to the right) and up."""

    def __init__(self):
        self.base = resample(coat_shape(230, 288), HIGH_R, HIGH_C)
        # Resampling a closed round starts it at the same column.
        self.h = self.base[:, 0, 2]
        self.girth = np.linalg.norm(np.diff(np.concatenate([self.base, self.base[:, :1]], 1), axis=1), axis=2).sum(1)
        u = np.arange(HIGH_C) / HIGH_C
        self.u = u
        self.across = ((u + 0.5) % 1 - 0.5)[None, :] * self.girth[:, None]
        self.up = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(self.base[:, HIGH_C // 4], axis=0), axis=1))])
        self.normal = outward(self.base)

    def at(self, x, h):
        """The surface (and its outward direction) at a place across and up."""
        i = np.clip(np.interp(h, self.h, np.arange(HIGH_R)), 0, HIGH_R - 1.001)
        j = (x / np.interp(i, np.arange(HIGH_R), self.girth) % 1) * HIGH_C
        i0, j0 = int(i), int(j)
        fi, fj = i - i0, j - j0
        def pick(a):
            return ((a[i0, j0 % HIGH_C] * (1 - fj) + a[i0, (j0 + 1) % HIGH_C] * fj) * (1 - fi) + (a[i0 + 1, j0 % HIGH_C] * (1 - fj) + a[i0 + 1, (j0 + 1) % HIGH_C] * fj) * fi)
        return pick(self.now), unit(pick(self.normal))


def outward(p):
    du = np.roll(p, -1, 1) - np.roll(p, 1, 1)
    n = unit(np.cross(du, np.gradient(p, axis=0)))
    level = p * np.array([1, 1, 0])
    return -n if (n * level).sum() < 0 else n


OPEN_LOW, OPEN_TOP = 1.045, 1.300       # the coat's opening: where it closes, and the neck


def opening(h):
    """Half the width of the shirt that shows at a height."""
    k = np.clip((h - OPEN_LOW) / (OPEN_TOP - OPEN_LOW), 0, 1)
    return 0.060 * k ** 0.85


def creases(coat):
    """Folds laid over the coat one by one, as on its sleeves: drapes off the shoulders, pulls to the buttons, long falls below the waist."""
    lift = np.zeros((HIGH_R, HIGH_C))
    warp_y = (noise(HIGH_R, HIGH_C, 6, 3) - 0.5) * 0.034
    warp_x = (noise(HIGH_R, HIGH_C, 6, 3) - 0.5) * 0.050
    y = coat.up[:, None]
    half = coat.girth[:, None] / 2

    def crease(x0, h0, tilt, reach, width, height):
        y0 = np.interp(h0, coat.h, coat.up)
        x = (coat.across + warp_x - x0 + half) % (2 * half) - half
        v = y + warp_y - y0
        along = x * math.cos(tilt) + v * math.sin(tilt)
        across = v * math.cos(tilt) - x * math.sin(tilt) + 0.35 * along * along * rng.uniform(-1, 1) / reach
        fade = np.exp(-(along / reach) ** 4)
        w = width * (0.75 + 0.25 * fade)
        return height * fade * (np.exp(-(across / w) ** 2) - 0.7 * np.exp(-np.abs((across - 1.55 * w) / (0.6 * w)) ** 1.5))

    up = math.pi / 2
    for s in (-1, 1):
        for _ in range(11):     # from the armhole, across the chest and the back
            front = rng.random() < 0.5
            x = s * (rng.uniform(0.11, 0.19) if front else rng.uniform(0.36, 0.45))
            lift += crease(x, rng.uniform(1.06, 1.20), up + s * (1 if front else -1) * rng.uniform(0.35, 0.95), rng.uniform(0.05, 0.10), rng.uniform(0.010, 0.017), rng.uniform(0.0026, 0.0052))
        for _ in range(6):      # over the top of the shoulder
            lift += crease(s * rng.uniform(0.15, 0.32), rng.uniform(1.23, 1.27), rng.normal(0, 0.5), rng.uniform(0.04, 0.08), rng.uniform(0.008, 0.013), rng.uniform(0.0014, 0.0030))
        for h in (0.80, 0.91, 1.02):    # pulled to each button
            for _ in range(3):
                lift += crease(s * rng.uniform(0.05, 0.09), h + rng.normal(0, 0.012), s * rng.normal(0.25, 0.25), rng.uniform(0.04, 0.08), rng.uniform(0.007, 0.012), rng.uniform(0.0016, 0.0032))
    for _ in range(16):         # slack at the waist
        lift += crease(rng.uniform(-0.55, 0.55), rng.normal(0.95, 0.04), rng.normal(0, 0.35), rng.uniform(0.05, 0.12), rng.uniform(0.011, 0.018), rng.uniform(0.0022, 0.0042))
    for _ in range(26):         # and falling from there to the hem
        lift += crease(rng.uniform(-0.6, 0.6), rng.uniform(0.52, 0.80), up + rng.normal(0, 0.10), rng.uniform(0.12, 0.24), rng.uniform(0.014, 0.026), rng.uniform(0.0030, 0.0070))
    lift += (noise(HIGH_R, HIGH_C, 7, 4) - 0.5) * 0.007
    lift = 0.011 * np.tanh(lift / 0.011)
    # Nearly smooth where it gets drawn out: a crease that is pulled apart turns to rags.
    lift *= 1 - 0.80 * taut(coat.base)
    # Stiff at the hem and down the front edge, and smooth where the shirt is.
    lift *= 0.25 + 0.75 * smooth(0.0, 0.05, y)
    lift *= 0.35 + 0.65 * smooth(0.015, 0.05, np.abs(coat.across))
    lift *= smooth(0.0, 0.02, np.abs(coat.across) - opening(coat.h)[:, None] + 0.012)
    return lift


# ---------------------------------------------------------------- the sheet

COATED = np.array([0.845, 0.845, 0.822])
SHIRT = np.array([0.46, 0.56, 0.68])
TIE = np.array([0.20, 0.045, 0.05])
WOOL = np.array([0.060, 0.063, 0.072])
LEATHER = np.array([0.028, 0.022, 0.019])

GLYPHS = {
    "A": "01110 10001 10001 11111 10001 10001 10001", "C": "01110 10001 10000 10000 10000 10001 01110", "D": "11110 10001 10001 10001 10001 10001 11110",
    "E": "11111 10000 10000 11110 10000 10000 11111", "F": "11111 10000 10000 11110 10000 10000 10000", "H": "10001 10001 10001 11111 10001 10001 10001",
    "I": "01110 00100 00100 00100 00100 00100 01110", "L": "10000 10000 10000 10000 10000 10000 11111", "N": "10001 11001 10101 10011 10001 10001 10001",
    "O": "01110 10001 10001 10001 10001 10001 01110", "P": "11110 10001 10001 11110 10000 10000 10000", "R": "11110 10001 10001 11110 10100 10010 10001",
    "S": "01111 10000 10000 01110 00001 00001 11110", "T": "11111 00100 00100 00100 00100 00100 00100", "U": "10001 10001 10001 10001 10001 10001 01110",
    "V": "10001 10001 10001 10001 10001 01010 00100", "1": "00100 01100 00100 00100 00100 00100 01110", "2": "01110 10001 00001 00110 01000 10000 11111",
    "9": "01110 10001 10001 01111 00001 00001 01110", "-": "00000 00000 00000 11111 00000 00000 00000", " ": "00000 00000 00000 00000 00000 00000 00000",
}


def write(sheet, text, x, top, size, ink):
    """A line of small type on a picture whose first row is its foot."""
    for c in text:
        for r, row in enumerate(GLYPHS[c].split()):
            for q, bit in enumerate(row):
                if bit == "1":
                    y = top - (r + 1) * size
                    sheet[y:y + size, x + q * size:x + (q + 1) * size] = ink
        x += 6 * size


def badge_face(h, w):
    face = np.ones((h, w, 3)) * np.array([0.78, 0.78, 0.74])
    face[int(h * 0.80):] = (0.16, 0.025, 0.025)
    write(face, "SCP", int(w * 0.10), int(h * 0.96), 3, (0.85, 0.83, 0.78))
    # The Foundation's ring, near enough at this size.
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.hypot(xx - w * 0.80, yy - h * 0.895)
    face[(d < 11) & (d > 8)] = (0.85, 0.83, 0.78)
    face[d < 3.4] = (0.85, 0.83, 0.78)
    # A photograph: somebody in a white coat.
    x0, x1, y0, y1 = int(w * 0.10), int(w * 0.50), int(h * 0.36), int(h * 0.74)
    face[y0:y1, x0:x1] = (0.30, 0.34, 0.38)
    px, py = (xx - (x0 + x1) / 2) / (x1 - x0), (yy - y0) / (y1 - y0)
    inside = (xx >= x0) & (xx < x1) & (yy >= y0) & (yy < y1)
    face[inside & (px ** 2 / 0.16 + (py - 0.0) ** 2 / 0.10 < 1)] = (0.70, 0.70, 0.68)
    face[inside & (px ** 2 / 0.030 + (py - 0.56) ** 2 / 0.050 < 1)] = (0.50, 0.36, 0.28)
    face[inside & (px ** 2 / 0.034 + (py - 0.68) ** 2 / 0.024 < 1) & (py > 0.62)] = (0.09, 0.06, 0.04)
    write(face, "SITE-19", int(w * 0.555), int(h * 0.72), 1, (0.08, 0.08, 0.09))
    write(face, "LEVEL 2", int(w * 0.555), int(h * 0.62), 1, (0.45, 0.05, 0.05))
    write(face, "RESEARCH", int(w * 0.10), int(h * 0.30), 1, (0.08, 0.08, 0.09))
    for i, long in enumerate((0.72, 0.55)):
        y = int(h * (0.17 - i * 0.06))
        face[y:y + 2, int(w * 0.10):int(w * long)] = (0.30, 0.30, 0.31)
    return face


# Where on the sheet each other thing is: u from, u to, v from, v to.
REGION = {
    "lapel": (0.0, 0.5, 0.625, 0.715), "shirt": (0.505, 0.745, 0.625, 0.715), "tie": (0.755, 0.845, 0.625, 0.715), "skin": (0.855, 0.895, 0.625, 0.715),
    "steel": (0.905, 0.925, 0.625, 0.715), "blue": (0.930, 0.950, 0.625, 0.715), "black": (0.955, 0.975, 0.625, 0.715), "button": (0.98, 0.998, 0.625, 0.715),
    "wool": (0.0, 0.998, 0.722, 0.912), "leather": (0.0, 0.45, 0.92, 0.998), "sole": (0.46, 0.55, 0.92, 0.998), "badge": (0.56, 0.612, 0.92, 0.998), "back": (0.62, 0.66, 0.92, 0.998),
}


def on_sheet(name, u, v):
    a, b, c, d = REGION[name]
    e = 1.5 / SHEET
    return a + e + (b - a - 2 * e) * u, c + e + (d - c - 2 * e) * v


def paint(coat, high, low):
    """The whole sheet: albedo with the gloss in its alpha, and the normal map."""
    albedo = np.zeros((SHEET, SHEET, 4))
    normal = np.zeros((SHEET, SHEET, 3))
    normal[..., 2] = 1

    def outs(p):
        du, dv = unit(np.roll(p, -1, 1) - np.roll(p, 1, 1)), unit(np.gradient(p, axis=0))
        return outward(p), du, dv
    n0, tu, tv = outs(low)
    n1, _, _ = outs(high)
    lift = ((high - low) * n0).sum(-1)
    hollow = np.clip((blur(lift, 22, 22) - lift) / 0.0026, -1, 1)
    px = np.stack([(n1 * tu).sum(-1), (n1 * tv).sum(-1), np.maximum((n1 * n0).sum(-1), 0.25)], -1)

    x, h, y = coat.across, coat.h[:, None], coat.up[:, None]
    wide = np.broadcast_to
    crumple = noise(HIGH_R, HIGH_C, 14, 5)
    relief = 0.0013 * crumple
    thread = np.zeros((HIGH_R, HIGH_C))
    shade = np.ones((HIGH_R, HIGH_C))

    def stitch(distance, run):
        return np.exp(-(distance / 0.0006) ** 2) * (np.sin(run * 2 * math.pi / 0.0034) > -0.35)

    # The left front laps over the right one, stitched along its edge, and hangs open below the last button.
    closed = h < OPEN_LOW
    lap = x - 0.026
    relief += np.where(closed, 0.0022 * smooth(0.0012, -0.0012, lap), 0)
    shade -= np.where(closed & (lap > 0), 0.55 * np.exp(-np.maximum(lap, 0) / 0.0045), 0)
    thread = np.maximum(thread, np.where(closed, stitch(lap + 0.008, wide(y, x.shape)), 0))
    gap = 0.030 * smooth(0.74, 0.50, h)
    shade *= 1 - 0.94 * smooth(0.0, 0.004, gap - np.abs(lap - gap * 0.6)) * (gap > 0.001)
    # Seams: one down each side, one down the back.
    for at in (0.25, 0.5, 0.75):
        d = ((coat.u[None, :] - at + 0.5) % 1 - 0.5) * coat.girth[:, None]
        below = smooth(1.16, 1.12, h) if at != 0.5 else 1.0
        relief += 0.0009 * smooth(0.0065, 0.0055, np.abs(d)) * below
        for s in (0.0045, -0.0045):
            thread = np.maximum(thread, stitch(d - s, wide(y, x.shape)) * below)
    # The hem.
    relief += 0.0012 * smooth(0.0262, 0.0248, y)
    thread = np.maximum(thread, stitch(y - 0.022, x))
    # Pockets: sewn on along three sides, their mouths hemmed.
    for cx, half, low_h, top_h in ((0.125, 0.074, 0.655, 0.815), (-0.125, 0.074, 0.655, 0.815), (-0.098, 0.050, 1.040, 1.150)):
        ex, eh = np.abs(x - cx) - half, np.maximum(low_h - h, h - top_h)
        edge = np.maximum(ex, eh)
        relief += 0.0020 * smooth(0.0008, -0.0010, edge)
        shade -= 0.42 * np.exp(-np.maximum(edge, 0) / 0.0035) * (edge > 0)
        mouth = (np.abs(x - cx) < half) & (h > top_h - 0.02)
        relief += np.where(mouth, 0.0007, 0)
        shade -= 0.45 * np.exp(-np.maximum(h - top_h, 0) / 0.007) * ((h > top_h) & (ex < 0))
        thread = np.maximum(thread, np.where((edge < 0) & (h < top_h - 0.002), stitch(edge + 0.004, x + wide(h, x.shape)), 0))
        thread = np.maximum(thread, np.where(mouth, stitch(wide(h, x.shape) - top_h + 0.018, x), 0))
    # Under the lapels it is dark, and the armholes are sewn in: only a soft line, since the cloth there is drawn out.
    outer = opening(coat.h)[:, None] + lapel_width(h) + 0.002
    shade -= np.where(h > OPEN_LOW, 0.40 * np.exp(-np.abs(np.abs(x) - outer) / 0.006), 0)
    ball = np.linalg.norm(np.abs(low * np.array([1, 0, 0])) + low * np.array([0, 1, 1]) - JOINT, axis=2)
    shade -= 0.13 * np.exp(-((ball - CAP * 1.28) / 0.012) ** 2)
    relief -= 0.0005 * thread

    step_x, step_y = coat.girth[:, None] / HIGH_C, np.gradient(coat.up)[:, None]
    gx = (np.roll(relief, -1, 1) - np.roll(relief, 1, 1)) / (2 * step_x)
    gy = np.gradient(relief, axis=0) / step_y
    weave = np.sin((np.arange(HIGH_C)[None, :] + np.arange(HIGH_R)[:, None]) * 2 * math.pi / 5) * 0.035 * (1 - taut(low))
    px[..., 0] -= gx * 0.9 + weave
    px[..., 1] -= gy * 0.9 + weave
    px[..., :2] *= 1 - 0.75 * taut(low)[..., None]
    normal[:HIGH_R] = unit(px)

    colour = COATED * ((1 - 0.32 * np.clip(hollow, 0, 1)) * (0.95 + 0.05 * crumple) * np.clip(shade, 0.03, 1))[..., None]
    colour *= 1 - (smooth(0.45, 0.95, noise(HIGH_R, HIGH_C, 6, 4)) * 0.10)[..., None] * np.array([0.35, 0.6, 1.3])
    # Grimy where it leans on desks, at the pockets' mouths and along the hem.
    rub = 0.55 * np.exp(-((h - 0.80) / 0.05) ** 2) * smooth(-0.1, 0.1, 0.24 - np.abs(x)) + 0.5 * smooth(0.06, 0.0, y)
    for cx in (0.125, -0.125):
        rub = rub + 0.6 * np.exp(-((np.abs(x - cx) / 0.075) ** 4)) * np.exp(-((h - 0.812) / 0.014) ** 2)
    grime = np.clip(rub * smooth(0.35, 0.85, noise(HIGH_R, HIGH_C, 18, 5)), 0, 1)[..., None] * 0.6
    colour = colour * (1 - grime) + np.array([0.20, 0.17, 0.12]) * grime
    for _ in range(15):
        cx, ch, r = rng.uniform(-0.30, 0.30), rng.uniform(0.55, 1.18), rng.uniform(0.0015, 0.010) ** 1.0
        dist = np.sqrt((x - cx) ** 2 + (h - ch) ** 2) + (crumple - 0.5) * r * 0.9
        spot = (smooth(r, r * 0.75, dist) * (0.35 + 0.65 * smooth(r * 0.45, r * 0.95, dist)) * rng.uniform(0.12, 0.38))[..., None]
        colour = colour * (1 - spot) + np.array([[0.42, 0.29, 0.14], [0.35, 0.33, 0.25], [0.30, 0.16, 0.12]][rng.integers(3)]) * spot
    colour *= (1 - 0.22 * thread)[..., None]
    # The shirt, in the opening.
    inside = smooth(0.0, 0.0015, opening(coat.h)[:, None] - np.abs(x))[..., None] * (h > OPEN_LOW)[..., None]
    under = SHIRT * (0.90 + 0.10 * crumple)[..., None] * (1 - 0.10 * (np.sin(x * 2 * math.pi / 0.0045) > 0.55))[..., None]
    under = under * (1 - 0.55 * np.exp(-np.maximum(opening(coat.h)[:, None] - np.abs(x), 0) / 0.007))[..., None]
    colour = colour * (1 - inside) + under * inside
    albedo[:HIGH_R, :, :3] = colour
    albedo[:HIGH_R, :, 3] = 0.16 + 0.06 * crumple - 0.05 * np.clip(hollow, 0, 1)

    def fill(name, rgb, gloss, nrm=None):
        a, b, c, d = (int(round(k * SHEET)) for k in REGION[name])
        albedo[c:d, a:b, :3] = resample_to(rgb, d - c, b - a)
        albedo[c:d, a:b, 3] = gloss if np.isscalar(gloss) else resample_to(gloss[..., None], d - c, b - a)[..., 0]
        if nrm is not None:
            normal[c:d, a:b] = resample_to(nrm, d - c, b - a)

    def size(name):
        a, b, c, d = (int(round(k * SHEET)) for k in REGION[name])
        return d - c, b - a

    def from_relief(z, strength):
        return unit(np.stack([-np.gradient(z, axis=1) * strength, -np.gradient(z, axis=0) * strength, np.ones_like(z)], -1))

    # The lapels' cloth, stitched round the edge (v: across them).
    a, b = size("lapel")
    v = np.linspace(0, 1, a)[:, None]
    soft = noise(a, b, 10, 4)
    line = np.exp(-((v - 0.90) / 0.008) ** 2) * (np.sin(np.arange(b) * 2 * math.pi / 7)[None, :] > -0.35)
    fill("lapel", COATED * ((0.93 + 0.07 * soft) * (1 - 0.25 * line) * (1 - 0.30 * smooth(0.10, 0.0, v)))[..., None], 0.17, from_relief(soft * 7 - line * 0.8, 1.0))
    a, b = size("shirt")
    soft = noise(a, b, 8, 4)
    fill("shirt", SHIRT * (0.90 + 0.10 * soft)[..., None] * (1 - 0.10 * (np.sin(np.arange(b) * 2 * math.pi / 8) > 0.55))[None, :, None], 0.2, from_relief(soft * 6, 1.0))
    a, b = size("tie")
    d = (np.arange(b)[None, :] + np.arange(a)[:, None]) / 26.0
    stripe = (np.mod(d, 1) < 0.16)[..., None]
    rib = 0.5 + 0.5 * np.sin((np.arange(b)[None, :] - np.arange(a)[:, None]) * 2 * math.pi / 4)
    fill("tie", np.where(stripe, np.array([0.36, 0.30, 0.18]), TIE) * (0.85 + 0.15 * rib)[..., None], 0.36, from_relief(rib, 0.15))
    fill("skin", np.ones(size("skin") + (3,)) * np.array([0.50, 0.33, 0.25]), 0.3)
    fill("steel", np.ones(size("steel") + (3,)) * np.array([0.48, 0.49, 0.50]), 0.72)
    fill("blue", np.ones(size("blue") + (3,)) * np.array([0.03, 0.09, 0.30]), 0.6)
    fill("black", np.ones(size("black") + (3,)) * 0.025, 0.6)
    fill("button", np.ones(size("button") + (3,)) * np.array([0.62, 0.60, 0.54]), 0.5)

    # Trousers: u round the leg from its front, v up it. A pressed crease, breaks at the knee and over the shoe.
    a, b = size("wool")
    u, v = np.arange(b)[None, :] / b, np.linspace(0, 1, a)[:, None]
    z = noise(a, b, 9, 4) * 5.0
    for _ in range(24):
        cv, cu, w = rng.choice([rng.uniform(0.02, 0.16), rng.normal(0.49, 0.05)]), rng.random(), rng.uniform(0.010, 0.022)
        du = (u - cu + 0.5) % 1 - 0.5
        z += 7 * w / 0.02 * np.exp(-((v - cv - du * rng.uniform(-0.25, 0.25)) / w) ** 2) * np.exp(-(du / rng.uniform(0.08, 0.2)) ** 4)
    press = np.minimum(np.abs((u + 0.5) % 1 - 0.5), np.abs(u - 0.5))
    z += 3.0 * np.exp(-press / 0.012)
    fibre = noise(a, b, 220, 2)
    fill("wool", WOOL * (0.72 + 0.55 * fibre)[..., None] * (1 + 0.25 * np.exp(-press / 0.006))[..., None], 0.10, from_relief(z, 0.35))
    a, b = size("leather")
    u, v = np.linspace(0, 1, b)[None, :], np.linspace(0, 1, a)[:, None]
    worn, z = noise(a, b, 12, 5), noise(a, b, 40, 3) * 0.6
    # Across where the toes bend, and a cap sewn over them (v: from the heel to the toe).
    for k in range(6):
        z += 1.6 * np.exp(-((v - 0.63 - 0.016 * k - 0.02 * np.sin(u * 9 + k)) / 0.004) ** 2)
    cap_ = np.exp(-((v - 0.80) / 0.006) ** 2)
    fill("leather", LEATHER * (0.8 + 0.5 * worn)[..., None] + smooth(0.62, 0.95, worn)[..., None] * smooth(0.75, 1.0, v)[..., None] * 0.05, np.clip(0.62 - 0.35 * smooth(0.5, 0.9, worn), 0, 1), from_relief(z - 2.2 * cap_, 0.5))
    fill("sole", np.ones(size("sole") + (3,)) * 0.018, 0.25)
    a, b = size("badge")
    fill("badge", badge_face(a, b), 0.74)
    fill("back", np.ones(size("back") + (3,)) * 0.35, 0.5)
    return np.clip(albedo, 0, 1), normal


def resample_to(img, h, w):
    if img.shape[:2] == (h, w):
        return img
    i = np.clip((np.arange(h) + 0.5) * img.shape[0] / h, 0, img.shape[0] - 1).astype(int)
    j = np.clip((np.arange(w) + 0.5) * img.shape[1] / w, 0, img.shape[1] - 1).astype(int)
    return img[i][:, j]


# ---------------------------------------------------------------- the mesh

class Build:
    def __init__(self):
        self.co, self.weights, self.faces, self.uvs, self.mats = [], [], [], [], []

    def add(self, p, w):
        self.co.append(tuple(float(k) for k in p))
        self.weights.append(w)
        return len(self.co) - 1

    def face(self, ids, uvs, mat):
        self.faces.append(tuple(ids))
        self.uvs.append(list(uvs))
        self.mats.append(mat)

    def grid(self, pts, uv, weigh, mat, closed=False, about="axis"):
        """
        A sheet of points, rows by columns, with uv(row, column) from 0 to 1 each. Its outside is turned away from the
        body's own axis ("axis"), from the middle of its rows ("tube"), from where it begins ("base") or from a point;
        "inside": towards the axis.
        """
        rows, cols = len(pts), len(pts[0])
        a = np.array(pts, float)
        near = np.concatenate([a, a[:, :1]], 1) if closed else a
        mid = (near[:-1, :-1] + near[1:, 1:]) / 2
        facing = np.cross(near[:-1, 1:] - near[:-1, :-1], near[1:, :-1] - near[:-1, :-1])
        if about in ("axis", "inside"):
            origin = mid * np.array([0, 0, 1])
        elif about == "tube":
            origin = ((a[:-1].mean(1) + a[1:].mean(1)) / 2)[:, None]
        elif about == "base":
            origin = a[0].mean(0)
        else:
            origin = np.array(about, float)
        flip = ((mid - origin) * facing).sum() < 0
        if about == "inside":
            flip = not flip
        ids = [[self.add(p, weigh(p)) for p in row] for row in pts]
        for i in range(rows - 1):
            for j in range(cols if closed else cols - 1):
                k = (j + 1) % cols
                quad = ((i, j, j), (i, k, j + 1), (i + 1, k, j + 1), (i + 1, j, j))
                if flip:
                    quad = quad[::-1]
                self.face([ids[r][c] for r, c, _ in quad], [uv(r, q) for r, _, q in quad], mat)
        return ids


def side_share(x):
    return float(smooth(-0.075, 0.075, x))


def coat_weights(p):
    """The skirt hangs from the hips and goes some of the way with each thigh; the shoulders go with the arms."""
    x, y, h = p
    top = float(smooth(0.86, 1.08, h))
    skirt = 0.78 * float(smooth(0.80, 0.52, h))
    w = {"pelvis": (1 - top) * (1 - skirt), "chest": top}
    r = side_share(x)
    w["thigh.R"], w["thigh.L"] = (1 - top) * skirt * r, (1 - top) * skirt * (1 - r)
    for side, s in (("R", 1), ("L", -1)):
        d = float(np.linalg.norm(np.array([x * s, y, h]) - JOINT))
        pull = float(pulled(d))
        # Not the collar: it stays round the neck, and the cloth between it and the shoulder gives.
        pull *= 1 - float((1 - smooth(0.10, 0.155, math.hypot(x, y))) * smooth(1.225, 1.265, h))
        if pull > 0:
            w = {k: v * (1 - pull) for k, v in w.items()}
            w["joint." + side] = pull
    return w


def lapel_width(h):
    """How wide the lapel lies from the edge of the opening at a height: to a point, a notch, and then the collar."""
    h = np.asarray(h, float)
    up = np.clip((h - OPEN_LOW) / (1.205 - OPEN_LOW), 0, 1)
    lapel = 0.070 * up ** 0.75
    collar = np.interp(h, [1.205, 1.222, 1.235, 1.30], [0.030, 0.060, 0.056, 0.040])
    return np.where(h < 1.205, lapel, collar)


def add_coat(b, low):
    rows, cols = low.shape[:2]
    b.grid(low.tolist(), lambda i, j: (j / cols, i / (rows - 1) * COAT_V), coat_weights, "Coat", closed=True)
    # Turned in at the hem, so that it has an inside.
    ring = low[0]
    inner = [ring * np.array([0.985, 0.985, 1]) + np.array([0, 0, 0.002]), ring * np.array([0.95, 0.95, 1]) + np.array([0, 0, 0.10])]
    b.grid([p.tolist() for p in [ring, *inner]], lambda i, j: on_sheet("lapel", j / cols, 0.02 + 0.1 * i), coat_weights, "Coat", closed=True, about="inside")


def close_neck(b, low):
    """What is seen between the collars: the inside of the shirt, not the inside of the coat."""
    ring = low[-1]
    rows = [ring * np.array([k, k, 1]) - np.array([0, 0, d]) for k, d in ((1.0, 0.004), (0.7, 0.014), (0.02, 0.016))]
    b.grid([r.tolist() for r in rows], lambda i, j: on_sheet("shirt", 0.02, 0.5), coat_weights, "Cloth", closed=True, about=(0, 0, 0.5))


def add_lapels(b, coat):
    rows = np.concatenate([np.linspace(OPEN_LOW - 0.004, 1.2045, 22), [1.2055, 1.212, 1.222], np.linspace(1.230, 1.300, 9)])
    across = ((0.0, -0.001), (0.0, 0.0045), (0.12, 0.0085), (0.45, 0.0080), (0.80, 0.0062), (0.97, 0.0048), (1.0, 0.0030), (1.0, -0.003))
    for s in (1, -1):
        sheet = []
        for h in rows:
            inner, wide = float(opening(h)), float(lapel_width(h))
            line = []
            for q, off in across:
                p, n = coat.at(s * (inner - 0.004 + (wide + 0.004) * q), h)
                line.append(p + n * off * min(1.0, 0.35 + wide / 0.03))
            sheet.append(line)
        count = len(rows) - 1
        cut = [0, 0.03, 0.12, 0.45, 0.80, 0.95, 0.985, 1.0]
        b.grid(sheet, lambda i, j: on_sheet("lapel", i / count * (0.5 if s > 0 else 0.48) + (0 if s > 0 else 0.5), cut[j]), coat_weights, "Coat")
    # Round the back of the neck it is a collar, folded over.
    turns = np.linspace(0.115, 0.885, 30)
    bands = ((1.301, -0.004), (1.322, -0.001), (1.328, 0.006), (1.322, 0.015), (1.306, 0.026), (1.292, 0.036), (1.284, 0.038))
    top = coat.h[-1] - 0.0005
    sheet = []
    for h, off in bands:
        line = []
        for t in turns:
            p, n = coat.at(((t + 0.5) % 1 - 0.5) * coat.girth[-1], top)
            q = p + unit(p * np.array([1, 1, 0])) * off
            # It lies on what is under it, and its ends hang to the lapels.
            q[2] = h - 0.012 * abs(math.cos(t * 2 * math.pi)) * float(smooth(0.010, 0.036, off))
            line.append(q)
        sheet.append(line)
    b.grid(sheet, lambda i, j: on_sheet("lapel", j / (len(turns) - 1), (0.0, 0.05, 0.12, 0.3, 0.7, 0.95, 1.0)[i]), coat_weights, "Coat")


def add_shirt(b, coat):
    # Its collar: a stand round the neck, and two points folded down over the tie.
    turns = np.linspace(0.02, 0.98, 34)
    sheet = []
    for h, r in ((1.280, 0.054), (1.318, 0.053), (1.326, 0.056), (1.320, 0.060), (1.292, 0.064)):
        sheet.append([np.array([math.sin(t * 2 * math.pi) * r * 1.02, math.cos(t * 2 * math.pi) * r - 0.004, h - 0.016 * max(0.0, math.cos(t * 2 * math.pi)) ** 2]) for t in turns])
    b.grid(sheet, lambda i, j: on_sheet("shirt", j / (len(turns) - 1), i / 4), coat_weights, "Cloth")
    for s in (1, -1):
        rows = []
        for k in np.linspace(0, 1, 7):
            h = 1.306 - 0.058 * k
            a, c = 0.010 + 0.016 * k, 0.044 - 0.010 * k
            line = []
            for q, off in ((0, 0.001), (0.05, 0.010), (0.5, 0.012), (0.95, 0.009), (1, 0.0)):
                p, n = coat.at(s * (a + (c - a) * q), min(h, 1.3055))
                line.append(p + n * off)
            rows.append(line)
        b.grid(rows, lambda i, j: on_sheet("shirt", j / 4 * 0.3, i / 6), coat_weights, "Cloth")

    # The tie: its knot, and the blade down into the coat.
    rows = []
    for k in np.linspace(0, 1, 26):
        h = 1.296 - 0.262 * k
        half = np.interp(k, [0, 0.06, 0.12, 0.16, 1], [0.012, 0.016, 0.0125, 0.0115, 0.025])
        thick = np.interp(k, [0, 0.05, 0.12, 0.17, 1], [0.010, 0.019, 0.014, 0.010, 0.0075])
        line = []
        for q in np.linspace(-1, 1, 9):
            p, n = coat.at(q * half, min(h, 1.3055))
            line.append(p + n * (thick * (1 - 0.55 * abs(q) ** 3) - (0.012 if abs(q) == 1 else 0)))
        rows.append(line)
    b.grid(rows, lambda i, j: on_sheet("tie", j / 8, 1 - i / 25), coat_weights, "Cloth")

    # What there is of a neck.
    rows = [[np.array([math.sin(t) * r, math.cos(t) * r - 0.006 - back, h]) for t in np.linspace(0, 2 * math.pi, 20, endpoint=False)]
            for h, r, back in ((1.275, 0.050, 0), (1.306, 0.049, 0.004), (1.320, 0.044, 0.014), (1.323, 0.028, 0.020), (1.324, 0.002, 0.024))]
    b.grid(rows, lambda i, j: on_sheet("skin", (j % 20) / 20, i / 4), coat_weights, "Cloth", closed=True, about="tube")


def frame_at(coat, x, h, tip=0.0):
    p, n = coat.at(x, h)
    up = unit(np.array([0, 0, 1.0]) - n * n[2])
    right = np.cross(n, up) * -1
    if tip:
        c, s = math.cos(tip), math.sin(tip)
        right, up = right * c + up * s, up * c - right * s
    return p, right, up, n


def rod(b, p, axis, r, long, name, weigh, seg=10, dome=True):
    axis = unit(np.array(axis, float))
    a = unit(np.cross(axis, [0.3, 0.9, 0.2]))
    c = np.cross(axis, a)
    ends = [(0, r)] + ([(long - r * 0.5, r), (long - r * 0.1, r * 0.7), (long, 0.0004)] if dome else [(long, r), (long, 0.0004)])
    rows = [[p + axis * z + (a * math.cos(t) + c * math.sin(t)) * k for t in np.linspace(0, 2 * math.pi, seg, endpoint=False)] for z, k in ends]
    b.grid(rows, lambda i, j: on_sheet(name, (j % seg) / seg, i / (len(rows) - 1)), weigh, "Cloth", closed=True, about="base")


def slab(b, p, right, up, out, w, h, d, name, weigh, back="back"):
    """A flat box: its face has the picture, the rest is plain."""
    def at(x, y, z):
        return p + right * x * w / 2 + up * y * h / 2 + out * z * d
    if np.dot(np.cross(right, up), out) < 0:
        raise SystemExit("a slab the wrong way round")
    w0 = weigh(p)
    c = [b.add(at(x, y, z), w0) for z in (1, 0) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    b.face((c[0], c[1], c[2], c[3]), [on_sheet(name, *q) for q in ((0, 0), (1, 0), (1, 1), (0, 1))], "Cloth")
    edge = [on_sheet(back, 0.5, 0.5)] * 4
    for i in range(4):
        k = (i + 1) % 4
        b.face((c[i + 4], c[k + 4], c[k], c[i]), edge, "Cloth")


def add_small_things(b, coat):
    # Buttons, sunk in their thread.
    for h in (0.80, 0.91, 1.02):
        p, right, up, n = frame_at(coat, 0.012, h)
        rows = [[p + n * z + (right * math.cos(t) + up * math.sin(t)) * r for t in np.linspace(0, 2 * math.pi, 16, endpoint=False)]
                for z, r in ((0.0, 0.0080), (0.0042, 0.0082), (0.0052, 0.0072), (0.0044, 0.0058), (0.0040, 0.0003))]
        b.grid(rows, lambda i, j: on_sheet("button", (j % 16) / 16, i / 4), coat_weights, "Cloth", closed=True, about="base")
        for t in range(4):
            q = p + n * 0.0040 + (right * math.cos(t * math.pi / 2 + 0.8) + up * math.sin(t * math.pi / 2 + 0.8)) * 0.0021
            rod(b, q, n, 0.0008, 0.0012, "black", coat_weights, 6, False)
    # Pens in the breast pocket, and the badge clipped to its mouth.
    for x, name, tip, out in ((-0.122, "blue", 0.05, 0.006), (-0.108, "black", -0.04, 0.0065)):
        p, right, up, n = frame_at(coat, x, 1.135, tip)
        rod(b, p + n * out, up, 0.0044, 0.050, name, coat_weights)
        p2 = p + n * (out + 0.0058)
        slab(b, p2 + up * 0.026, right, up, n, 0.0026, 0.036, 0.0014, "steel", coat_weights, "steel")
        rod(b, p + n * out + up * 0.049, up, 0.0030, 0.005, "steel", coat_weights, 8)
    p, right, up, n = frame_at(coat, -0.078, 1.152, -0.06)
    slab(b, p + n * 0.003 - up * 0.004, right, up, n, 0.013, 0.026, 0.0045, "steel", coat_weights, "steel")
    slab(b, p + n * 0.0065 - up * 0.062, right, up, unit(n + up * 0.05), 0.054, 0.086, 0.0016, "badge", coat_weights)


# Thin above the hem, where only the coat is ever seen: a full thigh comes out through it when the body turns over its feet.
LEG = ((0.850, 0.042), (0.780, 0.042), (0.700, 0.044), (0.620, 0.052), (0.550, 0.068), (0.500, 0.071), (0.450, 0.069), (0.380, 0.066), (0.280, 0.063), (0.180, 0.062), (0.110, 0.064), (0.062, 0.067))


def add_leg(b, s):
    side = "R" if s > 0 else "L"

    def middle(h):
        pts = np.array([HIP + (HIP - KNEE) * 0.1, HIP, KNEE, ANKLE, ANKLE])
        z = np.array([0.90, HIP[2], KNEE[2], ANKLE[2], 0.0])
        order = np.argsort(z)
        return np.array([np.interp(h, z[order], pts[order, k]) for k in (0, 1)])

    def weigh(p):
        h = p[2]
        hip, shin, foot = float(smooth(0.74, 0.88, h)), float(smooth(0.51, 0.39, h)), float(smooth(0.12, 0.055, h)) * 0.55
        return {"pelvis": hip, "thigh." + side: (1 - hip) * (1 - shin), "shin." + side: shin * (1 - foot), "foot." + side: shin * foot}
    hs = np.linspace(LEG[0][0], LEG[-1][0], 46)
    seg = 28
    rows = []
    table = np.array(LEG)[::-1]
    for h in hs:
        r = np.interp(h, table[:, 0], table[:, 1])
        c = middle(h)
        line = []
        for t in np.linspace(0, 2 * math.pi, seg, endpoint=False):
            # Pressed to an edge before and behind; pushed up in soft rolls where it meets the shoe.
            k = r * (1 + 0.07 * abs(math.cos(t)) ** 8) * (0.93 + 0.07 * abs(math.cos(t)))
            k += 0.0034 * math.sin(h * 2 * math.pi / 0.043 + 1.3 * math.sin(t + s)) * float(smooth(0.24, 0.09, h))
            k += 0.0030 * math.sin(h * 2 * math.pi / 0.05 + 2 * math.sin(t)) * math.exp(-((h - 0.45) / 0.05) ** 2)
            line.append((s * c[0] + math.sin(t) * k, c[1] + math.cos(t) * k, h + (0.018 * max(0.0, -math.cos(t)) - 0.018) * -1 * float(smooth(0.10, 0.06, h))))
        rows.append(line)
    end = [((x - s * middle(0.06)[0]) * 0.90 + s * middle(0.06)[0], (y - middle(0.06)[1]) * 0.90 + middle(0.06)[1], z + 0.02) for x, y, z in rows[-1]]
    rows.append(end)
    n = len(rows) - 1
    b.grid(rows, lambda i, j: on_sheet("wool", j / seg, 1 - i / n), weigh, "Cloth", closed=True, about="tube")


def add_shoe(b, s):
    side = "R" if s > 0 else "L"
    weigh = lambda p: {"foot." + side: 1.0}  # noqa: E731
    cx, cy = ANKLE[0], ANKLE[1]
    # From the heel to the toe: how far along, how far the middle is out, half the width, the height of the upper.
    rows_at = np.array([(-0.0745, 0.000, 0.0004, 0.030), (-0.074, 0.000, 0.010, 0.046), (-0.070, 0.000, 0.024, 0.066), (-0.055, 0.000, 0.032, 0.086), (-0.020, 0.001, 0.035, 0.094), (0.020, 0.003, 0.036, 0.090), (0.060, 0.005, 0.039, 0.074),
                        (0.095, 0.006, 0.044, 0.060), (0.130, 0.005, 0.0465, 0.050), (0.160, 0.002, 0.043, 0.044), (0.182, -0.002, 0.034, 0.038), (0.194, -0.004, 0.021, 0.031), (0.199, -0.005, 0.010, 0.026), (0.2005, -0.005, 0.0004, 0.020)])
    ys = np.interp(np.linspace(0, 1, 40), np.linspace(0, 1, len(rows_at)), rows_at[:, 0])
    seg = 17
    upper, foot, under = [], [], []
    for y in ys:
        off, w, h = (np.interp(y, rows_at[:, 0], rows_at[:, k]) for k in (1, 2, 3))
        mid = s * (cx + off)
        line = []
        for a in np.linspace(0, math.pi, seg):
            c, z = math.cos(a), math.sin(a)
            line.append((mid + math.copysign(abs(c) ** 0.80, c) * w, cy + y, 0.016 + (h - 0.016) * z ** 0.72))
        upper.append(line)
        lift = 0.010 * float(smooth(0.13, 0.20, y))
        # A welt round the upper, run together at the heel and the toe.
        k = min(1.0, w / 0.012)
        ring = [(w * 0.97, 0.0175), (w + 0.0035 * k, 0.018), (w + 0.0045 * k, 0.014 + lift * 0.4), (w + 0.002 * k, 0.0 + lift)]
        foot.append([(mid + k, cy + y, z) for k, z in ring])
        under.append([(mid - k, cy + y, z) for k, z in ring])
    n = len(ys) - 1
    b.grid(upper, lambda i, j: on_sheet("leather", j / (seg - 1), i / n), weigh, "Cloth", about=(s * cx, cy + 0.06, 0.02))
    b.grid(foot, lambda i, j: on_sheet("sole", j / 3, i / n), weigh, "Cloth", about=(s * cx, cy + 0.06, 0.02))
    b.grid(under, lambda i, j: on_sheet("sole", j / 3, i / n), weigh, "Cloth", about=(s * cx, cy + 0.06, 0.02))
    # Laces.
    for y in (0.030, 0.046, 0.062, 0.077):
        h = np.interp(y, rows_at[:, 0], rows_at[:, 3])
        mid = s * (cx + np.interp(y, rows_at[:, 0], rows_at[:, 1]))
        for d in (-1, 1):
            rod(b, np.array([mid - d * 0.017, cy + y - 0.004, h - 0.0045]), (d * 0.034, 0.009, 0.0035), 0.0019, 0.034, "black", weigh, 7, False)


# ---------------------------------------------------------------- the rig

def make_rig():
    data = bpy.data.armatures.new("OperatorBodyRig")
    rig = bpy.data.objects.new("OperatorBodyRig", data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    e = data.edit_bones

    def bone(name, head, tail, parent=None):
        n = e.new(name)
        n.head, n.tail = Vector(head), Vector(tail)
        n.parent = parent
        return n
    root = bone("body_root", (0, 0, 0), (0, 0, 0.1))
    pelvis = bone("pelvis", (0, HIP[1], HIP[2]), (0, HIP[1], HIP[2] + 0.12), root)
    chest = bone("chest", WAIST, (0, -0.006, 1.30), pelvis)
    for side, s in (("R", 1), ("L", -1)):
        def flip(v):
            return (v[0] * s, v[1], v[2])
        bone("joint." + side, flip(JOINT), flip(JOINT + np.array([0.06, 0, 0])), chest)
        thigh = bone("thigh." + side, flip(HIP), flip(KNEE), pelvis)
        shin = bone("shin." + side, flip(KNEE), flip(ANKLE), thigh)
        bone("foot." + side, flip(ANKLE), flip(ANKLE + np.array([0, 0.12, -0.04])), shin)
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def make_mesh(b, rig):
    me = bpy.data.meshes.new("OperatorBody")
    me.from_pydata(b.co, [], b.faces)
    for name in ("Coat", "Cloth"):
        me.materials.append(bpy.data.materials.new("Operator_Body" + name))
    me.polygons.foreach_set("material_index", [0 if m == "Coat" else 1 for m in b.mats])
    me.polygons.foreach_set("use_smooth", [True] * len(b.faces))
    uv = me.uv_layers.new(name="UVMap")
    uv.data.foreach_set("uv", np.array([c for f in b.uvs for c in f]).ravel())
    layer = me.color_attributes.new("Pull", "BYTE_COLOR", "POINT")
    layer.data.foreach_set("color", np.ones(len(b.co) * 4))
    o = bpy.data.objects.new("OperatorBody", me)
    bpy.context.scene.collection.objects.link(o)
    groups = {}
    for i, w in enumerate(b.weights):
        for name, x in w.items():
            if x > 0.002:
                groups.setdefault(name, o.vertex_groups.new(name=name) if name not in groups else groups.get(name)).add([i], x, "REPLACE")
    missing = [g for g in groups if g not in rig.data.bones]
    if missing:
        raise SystemExit("no bone for " + ", ".join(missing))
    o.parent = rig
    o.modifiers.new("Rig", "ARMATURE").object = rig
    print("MESH", len(me.vertices), "vertices", len(me.polygons), "faces")
    return o


def preview(o):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.image_settings.media_type = "IMAGE"
    scene.render.image_settings.file_format = "PNG"
    for m in o.data.materials:
        m.use_nodes = True
        t = m.node_tree
        bsdf = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
        a, k, q = t.nodes.new("ShaderNodeTexImage"), t.nodes.new("ShaderNodeTexImage"), t.nodes.new("ShaderNodeNormalMap")
        a.image, k.image = bpy.data.images["Operator_Body"], bpy.data.images["Operator_Body_N"]
        k.image.colorspace_settings.name = "Non-Color"
        t.links.new(a.outputs[0], bsdf.inputs["Base Color"])
        t.links.new(k.outputs[0], q.inputs["Color"])
        t.links.new(q.outputs[0], bsdf.inputs["Normal"])
        bsdf.inputs["Roughness"].default_value = 0.75
        m.use_backface_culling = True
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.44, 0.47, 1)
    scene.world = world
    for turn, energy in (((-0.7, 0.35, 0.2), 3.2), ((0.9, -0.5, 0.0), 1.4), ((0.1, 0.0, 0.0), 0.8)):
        l = bpy.data.lights.new("S", "SUN")
        l.energy = energy
        lo = bpy.data.objects.new("S", l)
        lo.rotation_euler = turn
        scene.collection.objects.link(lo)
    cam = bpy.data.cameras.new("C")
    co = bpy.data.objects.new("C", cam)
    scene.collection.objects.link(co)
    scene.camera = co
    cam.clip_start = 0.01
    scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = 900, 900, 100
    eye = Vector((0, 0.125, 1.52))
    views = [("front", (0, 0, 0.72), (0.5, 2.3, 1.25), 50), ("chest", (0, 0.05, 1.12), (0.15, 0.85, 1.45), 50), ("back", (0, 0, 0.75), (-0.8, -2.1, 1.4), 50), ("side", (0.1, 0, 1.1), (1.1, 0.35, 1.45), 50),
             ("shoe", (0.1, 0.05, 0.06), (0.45, 0.55, 0.45), 50)]
    for name, down in (("down65", 65), ("down78", 78)):
        r = math.radians(down)
        views.append((name, tuple(eye + Vector((0, math.cos(r), -math.sin(r)))), tuple(eye), 0))
    for name, at, frm, lens in views:
        co.location = frm
        co.rotation_euler = (Vector(at) - Vector(frm)).to_track_quat("-Z", "Y").to_euler()
        if lens:
            cam.lens = lens
        else:
            cam.angle = math.radians(62.5)
        scene.render.filepath = f"{PREVIEW}/body_{name}.png"
        bpy.ops.render.render(write_still=True)


def main():
    os.makedirs(OUT, exist_ok=True)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    coat = Coat()
    lift = creases(coat)
    # Set back a little where the shirt is, under the lapels.
    lift -= 0.004 * smooth(0.0, 0.006, opening(coat.h)[:, None] - np.abs(coat.across)) * (coat.h > OPEN_LOW)[:, None]
    high = coat.base + coat.normal * lift[..., None]
    low = resample(blur(high, 5, 6), LOW_R, LOW_C)
    low[0], low[-1] = resample(high, LOW_R, LOW_C)[0], resample(high, LOW_R, LOW_C)[-1]
    # What lies on the coat lies on the light mesh, which is what is drawn.
    coat.now = resample(low, HIGH_R, HIGH_C)
    coat.normal = outward(blur(coat.now, 6, 6))
    albedo, normal = paint(coat, high, coat.now)
    save("Operator_Body", albedo[..., :3], albedo[..., 3])
    save("Operator_Body_N", normal * 0.5 + 0.5, data=True)

    b = Build()
    add_coat(b, low)
    close_neck(b, low)
    add_lapels(b, coat)
    add_shirt(b, coat)
    add_small_things(b, coat)
    for s in (1, -1):
        add_leg(b, s)
        add_shoe(b, s)
    rig = make_rig()
    body = make_mesh(b, rig)
    if PREVIEW:
        preview(body)
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    rig.select_set(True)
    # Turned round first, as the arms are: Unity brings Blender's -Y in as forward.
    half = Matrix.Rotation(math.pi, 4, "Z")
    body.data.transform(half)
    rig.data.transform(half)
    bpy.ops.export_scene.fbx(filepath=OUT + "/OperatorBody.fbx", use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
                             bake_anim=False, mesh_smooth_type="OFF", use_tspace=False, colors_type="LINEAR", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=False, apply_scale_options="FBX_SCALE_UNITS")
    print("DONE", OUT)


if __name__ == "__main__":
    main()
