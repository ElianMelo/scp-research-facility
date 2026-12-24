"""Builds the operator's arms: a researcher's bare hands in the sleeves of a white lab coat.

The hands, their skin weights and their textures come from SCP_Arms.blend in the SCP Unity asset pack (CC BY-SA 3.0,
Assets/_Project/ASSET_CREDITS.md), brought to the size of a real hand. The sleeves are the project's own: a fine tube of cloth
with the folds of a bent arm laid over it, which becomes a light mesh to skin and the maps for it (folds, weave, hem and
stitching, wear). A shirt cuff shows at the wrist. The rig is a plain one with
real proportions (shoulder, elbow with a bone that bends half way, wrist with four bones that share the turn of the hand, fingers) for OperatorHands to pose.

    blender -b --factory-startup --python Tools/Blender/bake_operator_arms.py -- <project folder> [preview folder]

With a preview folder it also renders the arms there.

Writes Models/Hands/LabCoat/OperatorArms.fbx and its textures. OperatorArmsBuilder makes the prefab from them.
"""

import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:]
PROJECT = ARGS[0]
PREVIEW = ARGS[1] if len(ARGS) > 1 else None
SOURCE = PROJECT + "/Assets/_Project/Models/FPS Arms"
OUT = PROJECT + "/Assets/_Project/Models/Hands/LabCoat"

# Metres. The arm hangs from the middle of the shoulder joint, bent as the source rig has it (about 45 degrees).
HAND_SCALE = 0.68
UPPER, FORE = 0.33, 0.29
SHOULDER = Vector((0.19, 0.0, 0.0))
UPPER_DIR = Vector((0.246, 0.024, -0.282)).normalized()
FORE_DIR = Vector((0.171, 0.262, -0.158)).normalized()
ELBOW = SHOULDER + UPPER_DIR * UPPER
WRIST = ELBOW + FORE_DIR * FORE

HEM = 0.004           # how far short of the wrist joint the coat's sleeve ends
CUFF_OUT = 0.017      # how far the shirt's cuff shows past it
HIGH_SEG, HIGH_RINGS = 320, 760
LOW_SEG, LOW_RINGS = 36, 100
TEX_W, TEX_H = 1024, 2048
SLEEVE_V = 0.90       # the sleeve's part of the sheet, up from the bottom; the shirt cuff and the lining have the rest

rng = np.random.default_rng(49)


# ---------------------------------------------------------------- the arm's line

def arm_line(samples=600):
    """Points down the middle of the sleeve from the shoulder to the hem, the elbow rounded off, evenly spaced."""
    r = 0.075
    a, b = ELBOW - UPPER_DIR * r, ELBOW + FORE_DIR * r
    pts = [SHOULDER.lerp(a, t) for t in np.linspace(0, 1, 200, endpoint=False)]
    for t in np.linspace(0, 1, 200, endpoint=False):
        pts.append(a.lerp(ELBOW, t).lerp(ELBOW.lerp(b, t), t))
    pts += [b.lerp(WRIST - FORE_DIR * HEM, t) for t in np.linspace(0, 1, 200)]
    p = np.array([tuple(x) for x in pts])
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
    even = np.linspace(0, s[-1], samples)
    return np.stack([np.interp(even, s, p[:, i]) for i in range(3)], 1), even


LINE, ALONG = arm_line()
LENGTH = ALONG[-1]
# The bend lies in one plane: its normal is one side axis all the way down, so the tube doesn't twist.
BEND_N = np.array(UPPER_DIR.cross(FORE_DIR).normalized())
ELBOW_S = float(ALONG[np.argmin(np.linalg.norm(LINE - np.array(ELBOW), axis=1))])


def frame(s):
    """The middle of the sleeve at arc length s (beyond either end it carries straight on), its direction and side axes."""
    s = np.atleast_1d(s).astype(float)
    p = np.stack([np.interp(s, ALONG, LINE[:, i]) for i in range(3)], 1)
    e, on = 0.004, np.clip(s, 0, LENGTH)
    q = np.stack([np.interp(np.minimum(on + e, LENGTH), ALONG, LINE[:, i]) for i in range(3)], 1)
    o = np.stack([np.interp(np.maximum(on - e, 0), ALONG, LINE[:, i]) for i in range(3)], 1)
    d = q - o
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    p = p + d * np.where(s > LENGTH, s - LENGTH, np.where(s < 0, s, 0))[:, None]
    n = np.tile(BEND_N, (len(s), 1))
    return p, d, n, np.cross(d, n)


def tube(radius_at, seg, stations, flat=0.0):
    """Rings of points round the arm. radius_at(s) in metres; flat squashes it across the bend."""
    p, d, n, m = frame(stations)
    a = np.linspace(0, 2 * math.pi, seg, endpoint=False)
    r = radius_at(np.asarray(stations))[:, None, None]
    ring = np.cos(a)[None, :, None] * n[:, None, :] * (1 - flat) + np.sin(a)[None, :, None] * m[:, None, :] * (1 + flat)
    return p[:, None, :] + ring * r


def sleeve_radius(s):
    return np.interp(s / LENGTH, [0, 0.12, 0.3, ELBOW_S / LENGTH, 0.75, 1.0], [0.065, 0.066, 0.064, 0.060, 0.053, 0.0465])


def arm_radius(s):
    return np.interp(s / LENGTH, [0, 0.12, 0.3, ELBOW_S / LENGTH, 0.62, 0.9, 1.0], [0.062, 0.056, 0.049, 0.042, 0.043, 0.031, 0.030])


def grid_mesh(name, pts, closed=True):
    rings, seg = pts.shape[:2]
    faces = []
    for i in range(rings - 1):
        for j in range(seg if closed else seg - 1):
            k = (j + 1) % seg
            faces.append((i * seg + j, i * seg + k, (i + 1) * seg + k, (i + 1) * seg + j))
    me = bpy.data.meshes.new(name)
    me.from_pydata(pts.reshape(-1, 3).tolist(), [], faces)
    me.validate()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


# ---------------------------------------------------------------- the cloth

def fold_sleeve(section):
    """
    The sleeve as it lies on a bent arm, on a fine grid of points: a loose tube with folds laid over it one by one. Each
    is a crease with a direction, a length and a roll of cloth beside it. Cloth pushed up from the cuff bunches across
    the arm; the inside of the elbow is pinched into creases that run out and fade round it; above, it hangs in long
    slanting drapes. (A cloth simulation was tried: slower by minutes, and it pleats lengthways like a curtain.)
    """
    st = np.linspace(-0.03, LENGTH, HIGH_RINGS)
    p, d, n, m = frame(st)
    a = np.linspace(0, 2 * math.pi, HIGH_SEG, endpoint=False)
    # Round the wrist at the hem, and hanging a little below the arm everywhere else.
    centre = section[0] - np.array(WRIST)
    at_hem = smooth(LENGTH - 0.16, LENGTH - 0.01, st)[:, None]
    slack = (sleeve_radius(st) - arm_radius(st))[:, None]
    p = p + centre * at_hem + np.array([0, 0, -0.35]) * slack * (1 - at_hem * 0.5)
    ring = np.cos(a)[None, :, None] * n[:, None, :] * 0.96 + np.sin(a)[None, :, None] * m[:, None, :] * 1.04
    base = p[:, None, :] + ring * sleeve_radius(st)[:, None, None]

    # On the cloth, in metres: y down the arm, x round it. The inside of the elbow is where the bend closes.
    inside = float(np.arctan2(np.dot(np.array(FORE_DIR - UPPER_DIR), m[len(st) // 2]), np.dot(np.array(FORE_DIR - UPPER_DIR), n[0])))
    girth = 2 * math.pi * sleeve_radius(st)[:, None]
    y = st[:, None]
    warp_y = (noise(HIGH_RINGS, HIGH_SEG, 5, 3) - 0.5) * 0.030
    warp_x = (noise(HIGH_RINGS, HIGH_SEG, 5, 3) - 0.5) * 0.9
    lift = np.zeros((HIGH_RINGS, HIGH_SEG))

    def crease(cy, ca, tilt, reach, width, height):
        """One fold: its middle (down the arm, angle round it), its slant, half its length, and how wide and high it rolls."""
        x = ((a[None, :] + warp_x - ca + math.pi) % (2 * math.pi) - math.pi) * girth / (2 * math.pi)
        v = y + warp_y - cy
        along = x * math.cos(tilt) + v * math.sin(tilt)
        across = v * math.cos(tilt) - x * math.sin(tilt) + 0.9 * along * along * rng.uniform(-1, 1) / reach * 0.35
        fade = np.exp(-(along / reach) ** 4)
        w = width * (0.75 + 0.25 * fade)
        roll = np.exp(-(across / w) ** 2)
        # The valley beside it is sharper than the roll is.
        valley = np.exp(-np.abs((across - 1.55 * w) / (0.55 * w)) ** 1.5)
        return height * fade * (roll - 0.75 * valley)

    for _ in range(30):     # bunched above the cuff
        k = rng.random() ** 1.5
        cy = LENGTH - 0.040 - k * 0.17
        lift += crease(cy, rng.uniform(0, 6.283), rng.normal(0, 0.30), rng.uniform(0.030, 0.075), rng.uniform(0.0055, 0.0100), rng.uniform(0.0024, 0.0050) * (1 - 0.45 * k))
    for i in range(15):     # pinched inside the elbow
        t = (i - 7) / 7
        lift += crease(ELBOW_S + t * 0.078 + rng.normal(0, 0.004), inside + rng.normal(0, 0.25), t * 0.55 + rng.normal(0, 0.12), rng.uniform(0.045, 0.085), rng.uniform(0.0060, 0.0095),
                       rng.uniform(0.0034, 0.0060) * (1 - 0.45 * abs(t)))
    for _ in range(10):     # pulled tight over the point of it
        lift += crease(ELBOW_S + rng.normal(0, 0.05), inside + math.pi + rng.normal(0, 0.7), rng.choice([-1, 1]) * rng.uniform(0.5, 1.1), rng.uniform(0.03, 0.06), rng.uniform(0.006, 0.011), rng.uniform(0.0010, 0.0022))
    for _ in range(14):     # drapes
        lift += crease(rng.uniform(0.02, ELBOW_S - 0.05), rng.uniform(0, 6.283), rng.choice([-1, 1]) * rng.uniform(0.7, 1.35), rng.uniform(0.05, 0.11), rng.uniform(0.010, 0.018), rng.uniform(0.0020, 0.0042))
    lift += (noise(HIGH_RINGS, HIGH_SEG, 6, 3) - 0.5) * 0.004
    # The hem is stiff, and the cloth can't go into the arm.
    lift *= (0.12 + 0.88 * smooth(0.022, 0.045, LENGTH - y)) * smooth(-0.03, 0.03, y)
    lift = 0.0085 * np.tanh(lift / 0.0085)
    high = base + unit(ring) * lift[..., None]
    return high, st


def blur(a, along, around):
    """Gaussian blur of a grid: open along the arm, closed round it."""
    def kernel(sigma):
        k = max(1, int(sigma * 3))
        x = np.arange(-k, k + 1)
        g = np.exp(-x * x / (2 * sigma * sigma))
        return g / g.sum(), k
    if around > 0:
        g, k = kernel(around)
        a = sum(w * np.roll(a, i - k, axis=1) for i, w in enumerate(g))
    if along > 0:
        g, k = kernel(along)
        pad = np.concatenate([np.repeat(a[:1], k, 0), a, np.repeat(a[-1:], k, 0)])
        a = sum(w * pad[i:i + len(a)] for i, w in enumerate(g))
    return a


def resample(a, rings, seg):
    """Bicubic-ish resize of a grid (open along, closed round)."""
    def cubic(f):
        f2, f3 = f * f, f * f * f
        return np.stack([-0.5 * f3 + f2 - 0.5 * f, 1.5 * f3 - 2.5 * f2 + 1, -1.5 * f3 + 2 * f2 + 0.5 * f, 0.5 * f3 - 0.5 * f2])
    y = np.linspace(0, a.shape[0] - 1, rings)
    i = np.floor(y).astype(int)
    w = cubic(y - i)
    shape = (-1,) + (1,) * (a.ndim - 1)
    a = sum(w[k].reshape(shape) * a[np.clip(i + k - 1, 0, a.shape[0] - 1)] for k in range(4))
    x = np.arange(seg) * a.shape[1] / seg
    j = np.floor(x).astype(int)
    w = cubic(x - j)
    shape = (1, -1) + (1,) * (a.ndim - 2)
    return sum(w[k].reshape(shape) * a[:, (j + k - 1) % a.shape[1]] for k in range(4))


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def grid_normals(p):
    """Outward normals and the two tangents (round, along) of a grid of points."""
    du = np.roll(p, -1, 1) - np.roll(p, 1, 1)
    dv = np.gradient(p, axis=0)
    n = unit(np.cross(dv, du))
    if ((p - p.mean(1, keepdims=True)) * n).sum() < 0:
        n = -n
    return n, unit(du), unit(dv)


# ---------------------------------------------------------------- the maps

def noise(h, w, cells, octaves=4):
    """Soft tiling noise, 0 to 1."""
    out, amp, total = np.zeros((h, w)), 1.0, 0.0
    for _ in range(octaves):
        g = rng.random((max(2, int(cells * h / w)), max(2, cells)))
        out += amp * resample(np.concatenate([g, g[:1]]), h, w)
        total += amp
        amp *= 0.5
        cells *= 2
    out /= total
    return np.clip((out - out.min()) / (out.max() - out.min()), 0, 1)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def paint(high, low_smooth):
    """The sheet: albedo with how shiny it is in the alpha, and the normal map, for the sleeve, its lining and the shirt cuff."""
    h = int(TEX_H * SLEEVE_V)
    fine = resample(high, h, TEX_W)
    base = resample(low_smooth, h, TEX_W)
    n0, tu, tv = grid_normals(base)
    n1, _, _ = grid_normals(fine)
    # How far each point stands out from the light mesh: hollows are darker.
    lift = ((fine - base) * n0).sum(-1)
    wide = blur(lift, 26, 26)
    hollow = np.clip((wide - lift) / 0.0022, -1, 1)
    px = np.stack([(n1 * tu).sum(-1), (n1 * tv).sum(-1), np.maximum((n1 * n0).sum(-1), 0.25)], -1)

    # From here in metres on the cloth: v from the shoulder (0) to the hem, u round it.
    y = np.linspace(0, LENGTH + 0.03, h)[:, None]
    x = np.linspace(0, 1, TEX_W, endpoint=False)[None, :]
    girth = 2 * math.pi * np.interp(y, [0, LENGTH], [0.065, 0.0465])
    from_hem = (LENGTH + 0.03) - y
    relief = np.zeros((h, TEX_W))
    # The hem: folded over twice and stitched, and a flat-felled seam up the underside.
    relief += 0.0011 * smooth(0.0262, 0.0248, from_hem)
    seam = np.abs((x - 0.75 + 0.5) % 1 - 0.5) * girth
    relief += 0.0008 * smooth(0.0062, 0.0052, seam)
    thread = np.zeros((h, TEX_W))
    for at in (0.0222, 0.0045):
        stitch = np.exp(-((from_hem - at) / 0.00045) ** 2) * (np.sin(x * girth * 2 * math.pi / 0.0031) > -0.35)
        thread = np.maximum(thread, stitch)
    for at in (0.0042, -0.0042):
        line = np.abs(((x - 0.75 + 0.5) % 1 - 0.5) * girth - at)
        thread = np.maximum(thread, np.exp(-(line / 0.00045) ** 2) * (np.sin(y * 2 * math.pi / 0.0031) > -0.35))
    relief -= 0.0005 * thread
    # Pulled thread puckers the hem.
    relief += 0.00035 * np.sin(x * 2 * math.pi * 41 + 2 * np.sin(x * 2 * math.pi * 7)) * np.exp(-((from_hem - 0.022) / 0.008) ** 2)
    # Crumpling too fine for the simulation, and the twill of the cloth.
    crumple = noise(h, TEX_W, 9, 5)
    relief += 0.0011 * crumple
    step_x, step_y = girth / TEX_W, (LENGTH + 0.03) / h
    gx = (np.roll(relief, -1, 1) - np.roll(relief, 1, 1)) / (2 * step_x)
    gy = np.gradient(relief, axis=0) / step_y
    weave = np.sin((np.arange(TEX_W)[None, :] + np.arange(h)[:, None]) * 2 * math.pi / 5.0) * 0.035
    px[..., 0] -= gx * 0.9 + weave
    px[..., 1] -= gy * 0.9 + weave
    px = unit(px)

    # White cotton, not new: grey in the folds, yellowed, grimy where it rubs on desks.
    white = np.array([0.845, 0.845, 0.822])
    shade = 1 - 0.30 * np.clip(hollow, 0, 1) - 0.05 * np.clip(-hollow, 0, 1) * 0
    shade *= 0.95 + 0.05 * crumple
    colour = white[None, None] * shade[..., None]
    age = noise(h, TEX_W, 4, 4)
    colour *= 1 - (smooth(0.45, 0.95, age) * 0.10)[..., None] * np.array([0.35, 0.6, 1.3])
    rub = smooth(0.16, 0.0, from_hem) * 0.55 + smooth(0.012, 0.0, from_hem) * 0.5
    under = 0.5 + 0.5 * np.cos((x - 0.75) * 2 * math.pi)
    grime = np.clip(rub * (0.35 + 0.65 * under) * smooth(0.30, 0.85, noise(h, TEX_W, 14, 5)), 0, 1)
    colour = colour * (1 - grime[..., None] * 0.62) + np.array([0.20, 0.17, 0.12]) * grime[..., None] * 0.62
    # A few old splashes that never washed out.
    for _ in range(9):
        cy, cx, r = LENGTH * rng.uniform(0.5, 0.97), rng.random(), rng.uniform(0.0015, 0.008)
        dx = np.abs((x - cx + 0.5) % 1 - 0.5) * girth
        dist = np.sqrt(dx ** 2 + (y - cy) ** 2) + (crumple - 0.5) * r * 0.8
        spot = smooth(r, r * 0.75, dist) * (0.35 + 0.65 * smooth(r * 0.45, r * 0.95, dist)) * rng.uniform(0.15, 0.4)
        tint = np.array([[0.42, 0.29, 0.14], [0.35, 0.33, 0.25], [0.30, 0.16, 0.12]][rng.integers(3)])
        colour = colour * (1 - spot[..., None]) + tint * spot[..., None]
    colour *= (1 - 0.22 * thread)[..., None]
    gloss = 0.16 + 0.06 * crumple - 0.05 * np.clip(hollow, 0, 1)

    # The strip above it: the shirt's cuff (left half) and the coat's lining (right half).
    top = TEX_H - h
    yy, xx = np.mgrid[0:top, 0:TEX_W] / np.array([top, TEX_W])[:, None, None]
    shirt = np.array([0.46, 0.56, 0.68])[None, None] * (0.92 + 0.08 * noise(top, TEX_W, 24, 3))[..., None]
    shirt *= (1 - 0.10 * (np.sin(xx * TEX_W * 2 * math.pi / 8) > 0.55))[..., None]
    lining = np.array([0.40, 0.40, 0.38])[None, None] * (0.8 + 0.2 * noise(top, TEX_W, 12, 3))[..., None]
    left = (xx < 0.5)[..., None]
    strip = np.where(left, shirt, lining)
    edge = np.exp(-((yy - 0.80) / 0.012) ** 2) * (xx < 0.5) * (np.sin(xx * TEX_W * 2 * math.pi / 9) > -0.3)
    strip = strip * (1 - 0.25 * edge)[..., None]
    fibre = np.sin((xx * TEX_W + yy * top) * 2 * math.pi / 4) * 0.05
    strip_n = unit(np.stack([fibre, fibre, np.ones_like(fibre)], -1))

    albedo = np.concatenate([np.concatenate([colour, gloss[..., None]], -1), np.concatenate([strip, np.full((top, TEX_W, 1), 0.2)], -1)])
    normal = np.concatenate([px, strip_n])
    return np.clip(albedo, 0, 1), normal


def save(name, rgb, alpha=None, data=False):
    h, w = rgb.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=alpha is not None, is_data=data)
    img.alpha_mode = "CHANNEL_PACKED"
    px = np.ones((h, w, 4), np.float32)
    px[..., :3] = rgb
    if alpha is not None:
        px[..., 3] = alpha
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = f"{OUT}/{name}.png"
    img.file_format = "PNG"
    img.save()
    print("WROTE", name, w, h)


def save_skin():
    """The pack's hands at a size that suits them, warmer than they came."""
    for source, name, data in (("Animated ArmsGettingUpDone_Hands_AlbedoTransparency.png", "Operator_Skin", False),
                               ("Animated ArmsGettingUpDone_Hands_Normal.png", "Operator_Skin_N", True)):
        img = bpy.data.images.load(f"{SOURCE}/Arm_Textures/{source}")
        if data:
            img.colorspace_settings.name = "Non-Color"
        # Only the top half of the sheet has hands on it; the rest was for other things.
        img.scale(1024, 1024)
        a = np.empty(1024 * 1024 * 4, np.float32)
        img.pixels.foreach_get(a)
        a = a.reshape(1024, 1024, 4)[..., :3]
        if not data:
            # They were a prisoner's hands: take most of the dirt off them.
            soft = blur(a, 22, 22)
            a = np.where(a < soft, soft + (a - soft) * 0.55, a)
            grey = a.mean(-1, keepdims=True)
            a = np.clip((grey + (a - grey) * 1.08) * np.array([1.06, 1.01, 0.95]), 0, 1)
        save(name, a, data=data)


# ---------------------------------------------------------------- the light mesh

class Build:
    """Vertices with everything they carry, for one arm (the right one; the left is its mirror image)."""

    def __init__(self):
        self.co, self.weights, self.pull, self.faces, self.uvs, self.mats = [], [], [], [], [], []

    def add(self, co, weights, pull):
        self.co.append(tuple(co))
        self.weights.append(weights)
        self.pull.append(pull)
        return len(self.co) - 1

    def face(self, ids, uvs, mat):
        self.faces.append(tuple(ids))
        self.uvs.append([tuple(u) for u in uvs])
        self.mats.append(mat)


TWISTS = 4


def twist_weights(k):
    """How far down the forearm's turn a place is (0 to 1), shared out among the bones that turn a little more each."""
    k = float(np.clip(k, 0, 1)) * TWISTS
    i = min(int(k), TWISTS - 1)
    names = ["forearm"] + [f"twist.{n + 1:02d}" for n in range(TWISTS)]
    return {names[i]: 1 - (k - i), names[i + 1]: k - i}


def sleeve_weights(s):
    """Upper arm to forearm across the elbow, by way of a bone that bends half as far; then a little more of the hand's turn all the way down."""
    bend = float(smooth(ELBOW_S - 0.085, ELBOW_S + 0.085, s)) * 2
    if bend < 2:
        return {"upper_arm": max(0.0, 1 - bend), "elbow": 1 - abs(bend - 1), "forearm": max(0.0, bend - 1)}
    return twist_weights((s - ELBOW_S - 0.085) / (LENGTH - 0.02 - ELBOW_S - 0.085))


def add_sleeve(b, low, stations):
    rings, seg = low.shape[:2]
    ids = np.array([[b.add(low[i, j], sleeve_weights(stations[i]), 1.0) for j in range(seg)] for i in range(rings)])
    for i in range(rings - 1):
        v0, v1 = i / (rings - 1) * SLEEVE_V, (i + 1) / (rings - 1) * SLEEVE_V
        for j in range(seg):
            k = (j + 1) % seg
            u0, u1 = j / seg, (j + 1) / seg
            b.face((ids[i, j], ids[i, k], ids[i + 1, k], ids[i + 1, j]), ((u0, v0), (u1, v0), (u1, v1), (u0, v1)), "Coat")
    # Closed over the shoulder, so the sleeve is never seen to be empty.
    p, d, n, m = frame(stations)
    p = low.mean(1)
    ring = ids[0]
    for q, (back, size) in enumerate(((0.030, 0.90), (0.052, 0.68), (0.066, 0.36))):
        new = [b.add(p[0] - d[0] * back + (low[0, j] - p[0]) * size, {"shoulder": 0.5, "upper_arm": 0.5}, 1.0) for j in range(seg)]
        for j in range(seg):
            k = (j + 1) % seg
            u0, u1 = j / seg, (j + 1) / seg
            b.face((new[j], new[k], ring[k], ring[j]), ((u0, 0.02), (u1, 0.02), (u1, 0.0), (u0, 0.0)), "Coat")
        ring = new
    tip = b.add(p[0] - d[0] * 0.072, {"shoulder": 0.5, "upper_arm": 0.5}, 1.0)
    for j in range(seg):
        b.face((tip, ring[(j + 1) % seg], ring[j]), ((0.5, 0.03), (0.5, 0.02), (0.49, 0.02)), "Coat")
    # Turned in at the hem: the thickness of the cloth, then the lining going back up the sleeve.
    ring = ids[-1]
    for out, size, v0, v1 in ((0.0012, 0.975, 0.97, 0.975), (0.0, 0.945, 0.975, 0.98), (-0.025, 0.90, 0.98, 0.99), (-0.055, 0.86, 0.99, 1.0)):
        s = stations[-1] + out
        # Inside the sleeve wherever it goes in, and never out through a fold of it.
        i = int(np.argmin(np.abs(stations - s)))
        near = low[max(0, i - 2):i + 3]
        q = near - p[max(0, i - 2):i + 3][:, None, :]
        inner = q[np.argmin(np.linalg.norm(q, axis=2), axis=0), np.arange(seg)]
        new = [b.add(p[i] + (d[i] * out if out > 0 else 0) + inner[j] * size, sleeve_weights(s), 0.8) for j in range(seg)]
        for j in range(seg):
            k = (j + 1) % seg
            u0, u1 = 0.5 + 0.5 * j / seg, 0.5 + 0.5 * (j + 1) / seg
            b.face((ring[j], ring[k], new[k], new[j]), ((u0, v0), (u1, v0), (u1, v1), (u0, v1)), "Coat")
        ring = new


def add_cuff(b, wrist_axes):
    """The shirt's cuff: closer to the wrist than the coat, a buttoned band with a rounded edge."""
    seg = 28
    centre, wide, thick, d = wrist_axes
    a = np.linspace(0, 2 * math.pi, seg, endpoint=False)
    end = CUFF_OUT - HEM
    rows = [(-0.055, 1.16, 0.0), (-0.020, 1.10, 0.35), (end - 0.0035, 1.04, 0.80), (end - 0.0008, 1.03, 0.9), (end, 0.995, 0.93), (end - 0.001, 0.955, 0.95), (end - 0.03, 0.93, 1.0)]
    ring = None
    for s, size, v in rows:
        # An overlap where it buttons, on the outside of the wrist.
        lap = 1 + 0.035 * np.exp(-((a - 3.6) / 0.35) ** 2)
        new = [b.add(centre + d * s + (wide * 0.0322 * math.cos(t) + thick * 0.0268 * math.sin(t)) * size * lap[j],
                     {f"twist.{TWISTS:02d}": 0.8 if s > 0 else 1.0, "hand": 0.2 if s > 0 else 0.0}, 0.55) for j, t in enumerate(a)]
        if ring is not None:
            for j in range(seg):
                k = (j + 1) % seg
                u0, u1 = 0.5 * j / seg, 0.5 * (j + 1) / seg
                q0, q1 = SLEEVE_V + (1 - SLEEVE_V) * (0.04 + 0.92 * last_v), SLEEVE_V + (1 - SLEEVE_V) * (0.04 + 0.92 * v)
                b.face((ring[j], ring[k], new[k], new[j]), ((u0, q0), (u1, q0), (u1, q1), (u0, q1)), "Coat")
        ring, last_v = new, v


def add_hand(b):
    """The pack's right hand, turned to face the game's way and brought to size about its wrist."""
    o, rig = bpy.data.objects["Arms"], bpy.data.objects["Arms_Rig"]
    me = o.data
    wrist = rig.matrix_world @ rig.data.bones["hand.R"].head_local
    turn = Matrix.Rotation(math.pi, 4, "Z")
    to_arm = Matrix.Translation(WRIST) @ Matrix.Scale(HAND_SCALE, 4) @ turn @ Matrix.Translation(-wrist)
    names = {g.index: g.name for g in o.vertex_groups}
    uv = me.uv_layers["UVMap"].data
    ids = {}
    for p in me.polygons:
        if p.material_index != 0 or (o.matrix_world @ me.vertices[p.vertices[0]].co).x > 0:
            continue
        for i in p.vertices:
            if i in ids:
                continue
            v = me.vertices[i]
            w = {}
            for g in v.groups:
                n = names[g.group]
                if g.weight < 0.004 or not n.endswith(".R"):
                    continue
                n = n[:-2]
                n = f"twist.{TWISTS:02d}" if n in ("forearm", "upper_arm") else "hand" if n.startswith("palm") or n == "hand.R" else n
                w[n] = w.get(n, 0) + g.weight
            total = sum(w.values()) or 1
            at = to_arm @ (o.matrix_world @ v.co)
            near = (at - WRIST).dot(FORE_DIR)
            ids[i] = b.add(at, {k: x / total for k, x in w.items()} or {"hand": 1.0}, float(smooth(0.05, -0.01, near)) * 0.5)
        b.face([ids[i] for i in p.vertices], [uv[l].uv for l in p.loop_indices], "Skin")
    joints = {}
    for finger, first in (("index", "f_index"), ("middle", "f_middle"), ("ring", "f_ring"), ("pinky", "f_pinky"), ("thumb", "thumb")):
        chain = [rig.data.bones[f"{first}.0{k}.R"] for k in (1, 2, 3)]
        joints[first] = [to_arm @ (rig.matrix_world @ c.head_local) for c in chain] + [to_arm @ (rig.matrix_world @ chain[-1].tail_local)]
    # The bones stop a little short of the skin at the tips: find the real ends.
    pts = np.array([b.co[i] for i in ids.values()])
    for first, j in joints.items():
        end, before = np.array(j[3]), np.array(j[2])
        way = unit(end - before)
        near = pts[np.linalg.norm(pts - end, axis=1) < 0.016]
        j[3] = Vector(end + way * max(0.0, ((near - end) @ way).max() - 0.002)) if len(near) else j[3]
    return joints


def wrist_section(b):
    """The middle and the two half-axes of the wrist where the cuffs sit, from the hand's own skin."""
    pts = np.array([c for c, w in zip(b.co, b.weights)])
    d = np.array(FORE_DIR)
    t = (pts - np.array(WRIST)) @ d
    near = pts[(t > -0.034) & (t < -0.004)]
    q = near - np.array(WRIST)
    q = q - np.outer(q @ d, d)
    # Wound by angle: a ring of the skin, not of how many points it has.
    centre = (q.max(0) + q.min(0)) / 2
    axes = np.linalg.svd(q - q.mean(0), full_matrices=False)[2]
    wide = unit(axes[0] - d * (axes[0] @ d))
    thick = np.cross(d, wide)
    ext = [np.ptp(q @ x) / 2 for x in (wide, thick)]
    mid = wide * ((q @ wide).max() + (q @ wide).min()) / 2 + thick * ((q @ thick).max() + (q @ thick).min()) / 2
    print("WRIST half axes %.4f %.4f, middle off the bone %.4f" % (ext[0], ext[1], np.linalg.norm(mid)), centre.round(4))
    return np.array(WRIST) + mid, wide, thick, d


# ---------------------------------------------------------------- the rig

def make_rig(joints):
    data = bpy.data.armatures.new("OperatorRig")
    rig = bpy.data.objects.new("OperatorRig", data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    e = data.edit_bones
    root = e.new("root")
    root.head, root.tail = (0, 0, 0), (0, 0, 0.1)

    for side, x in (("R", 1), ("L", -1)):
        def flip(v):
            return Vector((v[0] * x, v[1], v[2]))

        def bone(name, head, tail, parent):
            n = e.new(f"{name}.{side}")
            n.head, n.tail = flip(head), flip(tail)
            n.parent = parent
            return n
        shoulder = bone("shoulder", Vector((0.03, 0, 0.01)), SHOULDER, root)
        upper = bone("upper_arm", SHOULDER, ELBOW, shoulder)
        fore = bone("forearm", ELBOW, WRIST, upper)
        bone("elbow", ELBOW, ELBOW + (UPPER_DIR + FORE_DIR).normalized() * 0.06, root)
        for k in range(TWISTS):
            at = ELBOW + FORE_DIR * FORE * (0.30 + 0.70 * k / TWISTS)
            bone(f"twist.{k + 1:02d}", at, at + FORE_DIR * 0.04, fore)
        hand = bone("hand", WRIST, WRIST + FORE_DIR * 0.06, fore)
        for first, j in joints.items():
            parent = hand
            for k in range(3):
                parent = bone(f"{first}.0{k + 1}", j[k], j[k + 1], parent)
            # An empty at the fingertip, which is where a button is pressed.
            bone(f"{first}.tip", j[3], Vector(j[3]) + (Vector(j[3]) - Vector(j[2])).normalized() * 0.01, parent)
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def make_mesh(b, rig):
    n = len(b.co)
    me = bpy.data.meshes.new("OperatorArms")
    co = np.array(b.co)
    left = co * np.array([-1, 1, 1])
    faces = [f for f in b.faces] + [tuple(i + n for i in reversed(f)) for f in b.faces]
    me.from_pydata(np.concatenate([co, left]).tolist(), [], faces)
    order = {"Coat": 0, "Skin": 1}
    for name in order:
        me.materials.append(bpy.data.materials.new("Operator_" + name))
    me.polygons.foreach_set("material_index", [order[m] for m in b.mats] * 2)
    me.polygons.foreach_set("use_smooth", [True] * len(faces))
    uv = me.uv_layers.new(name="UVMap")
    flat = [c for f in b.uvs for c in f] + [c for f in b.uvs for c in reversed(f)]
    uv.data.foreach_set("uv", np.array(flat).ravel())
    paint_layer = me.color_attributes.new("Pull", "BYTE_COLOR", "POINT")
    pull = np.array(b.pull + b.pull)
    paint_layer.data.foreach_set("color", np.stack([pull, pull, pull, np.ones_like(pull)], 1).ravel())
    o = bpy.data.objects.new("OperatorArms", me)
    bpy.context.scene.collection.objects.link(o)
    groups = {}
    for off, side in ((0, "R"), (n, "L")):
        for i, w in enumerate(b.weights):
            for name, x in w.items():
                if x <= 0.001:
                    continue
                full = f"{name}.{side}"
                if full not in groups:
                    groups[full] = o.vertex_groups.new(name=full)
                groups[full].add([i + off], x, "REPLACE")
    missing = [g for g in groups if g not in rig.data.bones]
    if missing:
        raise SystemExit("no bone for " + ", ".join(missing))
    # Every face outwards, whichever way it was wound.
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    o.parent = rig
    mod = o.modifiers.new("Rig", "ARMATURE")
    mod.object = rig
    print("MESH", len(me.vertices), "vertices", len(me.polygons), "faces")
    return o


def check_winding(o):
    """The sleeve's outside has to face out; reports the share of its faces that do."""
    me = o.data
    good = total = 0
    for p in me.polygons:
        if p.material_index != 0 or p.center.x < 0 or me.uv_layers[0].data[p.loop_start].uv.y > SLEEVE_V - 0.01:
            continue
        c = np.array(p.center)
        i = np.argmin(np.linalg.norm(LINE - c, axis=1))
        total += 1
        good += np.dot(np.array(p.normal), c - LINE[i]) > 0
    print("WINDING outward %d of %d" % (good, total))
    return good > total / 2


def preview(o):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.image_settings.media_type = "IMAGE"
    scene.render.image_settings.file_format = "PNG"
    for m, base, nrm in ((o.data.materials[0], "Operator_Coat", "Operator_Coat_N"), (o.data.materials[1], "Operator_Skin", "Operator_Skin_N")):
        m.use_nodes = True
        t = m.node_tree
        bsdf = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
        a = t.nodes.new("ShaderNodeTexImage")
        a.image = bpy.data.images[base]
        t.links.new(a.outputs[0], bsdf.inputs["Base Color"])
        k = t.nodes.new("ShaderNodeTexImage")
        k.image = bpy.data.images[nrm]
        k.image.colorspace_settings.name = "Non-Color"
        q = t.nodes.new("ShaderNodeNormalMap")
        t.links.new(k.outputs[0], q.inputs["Color"])
        t.links.new(q.outputs[0], bsdf.inputs["Normal"])
        bsdf.inputs["Roughness"].default_value = 0.8
        m.use_backface_culling = True
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.12, 0.13, 0.14, 1)
    scene.world = world
    for turn, energy in (((0.7, 0.5, 0.2), 3.2), ((1.2, -0.9, 0), 1.0)):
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
    scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = 1100, 800, 100
    for name, at, frm, lens in (("arm", ELBOW, ELBOW + Vector((0.45, 0.25, 0.75)), 50), ("wrist", WRIST + FORE_DIR * 0.03, WRIST + Vector((0.10, -0.10, 0.36)), 50),
                                ("under", WRIST, WRIST + Vector((0.05, 0.42, -0.05)), 45), ("eye", WRIST, Vector((0, -0.02, 0.26)), 30)):
        co.location = frm
        co.rotation_euler = (Vector(at) - Vector(frm)).to_track_quat("-Z", "Y").to_euler()
        cam.lens = lens
        scene.render.filepath = f"{PREVIEW}/arms_{name}.png"
        bpy.ops.render.render(write_still=True)


def main():
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=SOURCE + "/SCP_Arms.blend")
    bpy.data.objects["Arms_Rig"].data.pose_position = "REST"
    bpy.context.scene.unit_settings.scale_length = 1.0

    b = Build()
    joints = add_hand(b)
    section = wrist_section(b)
    high, stations = fold_sleeve(section)
    # The light mesh takes the big folds; the maps have the rest.
    soft = blur(high, 3.2, 3.5)
    soft[-14:] = high[-14:]
    low = resample(soft, LOW_RINGS, LOW_SEG)
    low_stations = np.linspace(stations[0], stations[-1], LOW_RINGS)
    albedo, normal = paint(high, resample(low, HIGH_RINGS, HIGH_SEG))
    save("Operator_Coat", albedo[..., :3], albedo[..., 3])
    save("Operator_Coat_N", normal * 0.5 + 0.5, data=True)
    save_skin()
    add_sleeve(b, low, low_stations)
    add_cuff(b, section)

    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    rig = make_rig(joints)
    arms = make_mesh(b, rig)
    if not check_winding(arms):
        cloth = [p.index for p in arms.data.polygons if p.material_index == 0]
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(arms.data)
        bm.faces.ensure_lookup_table()
        bmesh.ops.reverse_faces(bm, faces=[bm.faces[i] for i in cloth])
        bm.to_mesh(arms.data)
        bm.free()
        check_winding(arms)

    if PREVIEW:
        preview(arms)
    bpy.ops.object.select_all(action="DESELECT")
    arms.select_set(True)
    rig.select_set(True)
    # Modelled facing +Y, but Unity brings Blender's -Y in as forward, whatever axes the file names: turned round first.
    half = Matrix.Rotation(math.pi, 4, "Z")
    arms.data.transform(half)
    rig.data.transform(half)
    bpy.ops.export_scene.fbx(filepath=OUT + "/OperatorArms.fbx", use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
                             bake_anim=False, mesh_smooth_type="OFF", use_tspace=False, colors_type="LINEAR", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=False, apply_scale_options="FBX_SCALE_UNITS")
    print("DONE", OUT)


if __name__ == "__main__":
    main()
