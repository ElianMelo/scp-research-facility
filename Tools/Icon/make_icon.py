"""The game's icon: the SCP Foundation's emblem, pale on a dark monitor.

The emblem is drawn from its geometry, after "SCP Foundation (emblem).svg" (Aelanna, SCP Wiki,
CC BY-SA 3.0), so the icon is under the same licence. Each size is drawn for itself: the small
ones have thicker strokes and no detail. Tools > Experiments > Set Game Icon puts them in the
player settings. Needs numpy and Pillow.
"""
import math
import os

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Project", "Textures", "Icon")
SIZES = [1024, 512, 256, 128, 64, 48, 32, 16]


def emblem(x, y, bold):
    """Distance to the mark (below 0 inside); the lugs reach 234 units from the middle."""
    r = np.hypot(x, y)
    outline = r - 196.5
    arrows = np.full_like(r, 999.0)
    for k in range(3):
        a = math.radians(120 * k)
        u, v = np.abs(x * math.cos(a) + y * math.sin(a)), -x * math.sin(a) + y * math.cos(a)
        lug = np.maximum(((u - 59.5) * 43.5 - (v + 226.5) * 11.5) / 45, np.maximum(-(v + 226.5), v))
        outline = np.minimum(outline, lug)
        shaft = np.maximum(u - 11.3 - bold * 0.6, np.maximum(-155 - v, v + 60))
        # The head: 30.5 to each side at its base, down to a point near the middle.
        head = np.maximum(-64 - bold - v, ((u - 30.5) * 52 + (v + 64) * 30.5) / 60.3 - bold * 0.6)
        arrows = np.minimum(arrows, np.minimum(shaft, head))
    outline = np.abs(outline) - 7.5 - bold
    ring = np.abs(r - 125) - 11.5 - bold * 0.5
    return np.minimum(np.minimum(outline, ring), arrows)


def icon(size):
    n = size * (4 if size >= 512 else 8 if size >= 128 else 16)
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    px, py = (xx + 0.5) / n * 2 - 1, (yy + 0.5) / n * 2 - 1
    small = size <= 64
    bold = {64: 2.5, 48: 4, 32: 6, 16: 9}.get(size, 0)
    scale = 262 if small else 292
    # The lugs reach further up than the ring does down, so the mark sits a little low.
    mark = emblem(px * scale, py * scale - 14, bold) < 0

    corner = 0.2
    q = np.maximum(np.abs(np.stack([px, py])) - (1 - corner), 0)
    edge = np.hypot(q[0], q[1]) - corner

    def down(a):
        return np.asarray(Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8)).resize((size, size), Image.BOX), np.float32) / 255

    mark, tile, rim = down(mark), down(edge < 0), down((edge < 0) & (edge > -0.022))
    y, x = np.mgrid[0:size, 0:size] / size * 2 - 1
    glow = np.exp(-(x * x + (y + 0.1) ** 2) * 1.5)
    back = np.array([0.018, 0.030, 0.024]) + glow[..., None] * np.array([0.035, 0.105, 0.070])
    pale = np.array([0.90, 0.95, 0.90])
    ink = pale * (1 - 0.13 * (y + 1) / 2)[..., None]
    if not small:
        soft = Image.fromarray((mark * 255).astype(np.uint8))
        for radius, much in ((0.012, 0.16), (0.05, 0.22)):
            halo = np.asarray(soft.filter(ImageFilter.GaussianBlur(size * radius)), np.float32) / 255
            back = back + halo[..., None] * np.array([0.25, 0.85, 0.52]) * much
        lines = 0.5 + 0.5 * np.cos(np.arange(size) / size * 2 * math.pi * 64)
        if size >= 256:
            back = back * (0.80 + 0.20 * lines)[:, None, None]
            ink = ink * (0.94 + 0.06 * lines)[:, None, None]
        back = back + rim[..., None] * np.array([0.10, 0.17, 0.13]) * (0.6 - 0.4 * y)[..., None]
    colour = back * (1 - mark[..., None]) + ink * mark[..., None]
    out = np.dstack([np.clip(colour, 0, 1), tile])
    return Image.fromarray((out * 255 + 0.5).astype(np.uint8), "RGBA")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for size in SIZES:
        icon(size).save(os.path.join(OUT, f"Icon_{size}.png"))
    print("made", SIZES)
