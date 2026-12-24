"""Models and photographs the six theatre masks of the SCP file, one for each emotion.

    blender -b -t 4 --factory-startup --python Tools/Blender/bake_emotion_masks.py -- <out folder> [--sheet] [name ...]

Every mask is the same shell with another face pushed into it: brows, sockets, nose, cheeks, folds
and rolled lips, all from the numbers in FACES, with the eyes and the mouth cut right through.
--sheet makes one small picture of all of them, to judge them side by side.

Two pictures of each: <name>.png in plain light, and <name>_light.png with nothing but one lamp held
close to the left of the chin, on bare clay. The second is the guide for the emotion's colour, which
Tools/ScpFile/make_file.py paints onto the first when it tones the prints.
"""
import math
import os
import sys

import bpy
import numpy as np

ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
SHEET = "--sheet" in ARGS
WANTED = [a for a in ARGS[1:] if not a.startswith("--")]

# x is measured from the middle outwards (its sign only matters where "lean" is), y upwards; the
# shell is about 0.95 to each side, 1.15 up and 1.42 down. Eyes: middle, half width, how high the
# lid stands above it, how far the lower one lies below it, and how much the outer corner is lifted.
FACES = {
    "Happiness": dict(
        brow=(0.52, 0.66, 0.66, 0.44), ridge=0.050, eye=(0.41, 0.17, 0.215, 0.150, -0.055, 0.00), eye_round=(2.0, 1.9),
        mouth=(-0.62, 0.50, 0.29, 0.020, 0.43), mouth_round=(2.4, 1.9, 2.7, 2.0), cheek=(0.15, -0.10), fold=0.050, sneer=0.0, chin=0.05, lip=0.045),
    "Sadness": dict(
        brow=(0.66, 0.58, 0.42, 0.24), ridge=0.055, eye=(0.42, 0.13, 0.205, 0.075, 0.065, -0.085), eye_round=(2.2, 2.2),
        mouth=(-0.74, 0.35, -0.23, 0.085, 0.045), mouth_round=(2.2, 2.0, 2.0, 1.6), cheek=(0.03, -0.30), fold=0.050, sneer=0.0, chin=0.13, lip=0.050, brow_wrinkle=0.020),
    "Fear": dict(
        brow=(0.70, 0.68, 0.56, 0.40), ridge=0.050, eye=(0.41, 0.20, 0.195, 0.175, 0.145, -0.030), eye_round=(2.1, 2.0),
        mouth=(-0.80, 0.33, -0.10, 0.27, 0.27), mouth_round=(3.2, 2.6, 3.0, 2.4), cheek=(-0.05, -0.38), fold=0.060, sneer=0.0, chin=0.04, lip=0.040, brow_wrinkle=0.030, longer=0.07),
    "Anger": dict(
        brow=(0.22, 0.36, 0.56, 0.52), ridge=0.105, eye=(0.42, 0.13, 0.215, 0.085, 0.070, 0.085), eye_round=(2.6, 2.0),
        mouth=(-0.70, 0.45, -0.17, 0.155, 0.165), mouth_round=(3.6, 2.6, 3.4, 2.4), cheek=(0.07, -0.18), fold=0.080, sneer=0.05, chin=0.11, lip=0.052, furrow=0.055),
    "Surprise": dict(
        brow=(0.66, 0.78, 0.74, 0.52), ridge=0.045, eye=(0.41, 0.21, 0.190, 0.190, 0.170, 0.000), eye_round=(2.0, 2.0),
        mouth=(-0.84, 0.205, 0.0, 0.25, 0.27), mouth_round=(2.0, 2.0, 2.0, 2.0), cheek=(-0.02, -0.34), fold=0.020, sneer=0.0, chin=0.03, lip=0.050, brow_wrinkle=0.022, longer=0.10),
    "Disgust": dict(
        brow=(0.24, 0.40, 0.50, 0.38), ridge=0.090, eye=(0.42, 0.14, 0.205, 0.050, 0.050, 0.015), eye_round=(2.4, 2.2),
        mouth=(-0.72, 0.36, -0.15, 0.115, 0.010), mouth_round=(2.2, 2.0, 2.0, 1.8), cheek=(0.10, -0.10), fold=0.070, sneer=0.075, chin=0.12, lip=0.060, furrow=0.030, nose_wrinkle=0.026, lean=0.36),
}


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def bell(x, w):
    return np.exp(-(x / w) ** 2)


def through(points, x):
    """A soft curve through points."""
    px, py = np.array(points, float).T
    slope = np.gradient(py, px)
    i = np.clip(np.searchsorted(px, x) - 1, 0, len(px) - 2)
    h = px[i + 1] - px[i]
    t = np.clip((x - px[i]) / h, 0, 1)
    return ((1 + 2 * t) * (1 - t) ** 2 * py[i] + t * (1 - t) ** 2 * h * slope[i]
            + t * t * (3 - 2 * t) * py[i + 1] + t * t * (t - 1) * h * slope[i + 1])


def opening(x, y, cx, half, middle, up, down, rounds):
    """How far each point is from an opening's edge; less than nothing inside it. `middle` is its line, by t from -1 to 1."""
    t = np.sin(np.linspace(-1, 1, 170) * math.pi / 2)
    a, b, c, d = rounds
    top = middle(t) + up(t) * np.maximum(1 - np.abs(t) ** a, 0) ** (1 / b)
    low = middle(t) - down(t) * np.maximum(1 - np.abs(t) ** c, 0) ** (1 / d)
    cxs = np.concatenate([cx + half * t, (cx + half * t)[::-1]])
    cys = np.concatenate([top, low[::-1]])
    far = np.full(x.shape, 9.0)
    near = (np.abs(x - cx) < half + 0.32) & (y > cys.min() - 0.32) & (y < cys.max() + 0.32)
    px, py = x[near], y[near]
    best = np.full(px.shape, 9.0)
    ax, ay = cxs, cys
    bx, by = np.roll(cxs, -1), np.roll(cys, -1)
    for i in range(len(cxs)):
        ex, ey = bx[i] - ax[i], by[i] - ay[i]
        k = np.clip(((px - ax[i]) * ex + (py - ay[i]) * ey) / max(ex * ex + ey * ey, 1e-12), 0, 1)
        np.minimum(best, (px - ax[i] - k * ex) ** 2 + (py - ay[i] - k * ey) ** 2, out=best)
    best = np.sqrt(best)
    u = (px - cx) / half
    within = (np.abs(u) < 1) & (py < np.interp(u, t, top)) & (py > np.interp(u, t, low))
    far[near] = np.where(within, -best, best)
    return far


def shell(face, nx=560, ny=760):
    f = dict(furrow=0.0, brow_wrinkle=0.0, nose_wrinkle=0.0, lean=0.0, longer=0.0)
    f.update(face)
    bottom = -1.42 - f["longer"]
    v = np.linspace(0, 1, ny)[:, None] * np.ones((1, nx))
    u = np.linspace(-1, 1, nx)[None] * np.ones((ny, 1))
    y = bottom + (1.17 - bottom) * (v + 0.10 * np.sin(v * math.pi * 2) / (2 * math.pi))
    # The outline: wide at the temples, narrow at the chin, cut off flat above.
    down = np.clip(-y / -bottom, 0, 1)
    wide = np.where(y < 0, 0.95 * np.maximum(1 - down ** 2.35, 0) ** 0.62, 0.95 - 0.035 * np.clip(y, 0, 2) ** 2)
    a = u * math.pi / 2 * 0.985
    x = wide * np.sin(a)
    y = y + 0.075 * smooth(0.5, 1.17, y) * (1 - (x / 0.95) ** 2) + 0.03
    depth = 0.74 - 0.16 * smooth(0.25, 1.25, y) ** 1.5 - 0.20 * smooth(-0.75, bottom, y) ** 1.6
    z = depth * np.maximum(np.cos(a), 0) ** 0.85 * np.where(y < 0, np.maximum(1 - down ** 9, 0) ** 0.5, 1)
    ax = np.abs(x)
    side = np.tanh(x * 5) * f["lean"]          # one half of the face does more than the other
    more = 1 + side

    # ---- the openings
    ey, ey0, half, up, low, lift = f["eye"][0], f["eye"][1], f["eye"][2], f["eye"][3], f["eye"][4], f["eye"][5]
    squeeze = 1 - 0.35 * np.clip(side, 0, 1).mean() if f["lean"] else 1
    p, q = f["eye_round"]
    arch = 0.0 if low > 0 else -low
    eye = opening(ax, y, ey, half,
                  lambda t: ey0 + lift * (t * 0.5 + 0.5 * t * np.abs(t)) + arch * (1 - t * t),
                  lambda t: np.full_like(t, (up - arch) * squeeze), lambda t: np.full_like(t, max(low, 0.0)), (p, q, p, q))
    my, mw, corner, mu, ml = f["mouth"]
    mouth = opening(x, y, 0.0, mw,
                    lambda t: my + corner * np.abs(t) ** 1.7 + f["lean"] * 0.10 * t,
                    lambda t: mu * (1 + 0.75 * f["lean"] * np.tanh(t * 2.5)), lambda t: np.full_like(t, ml), f["mouth_round"])

    # ---- the brow and the sockets under it
    b0, b1, b2, b3 = f["brow"]
    brow = through([(0.0, b0 - 0.05), (0.13, b0), (0.34, b1), (0.60, b2), (0.86, b3)], ax) + side * 0.05 * smooth(0.1, 0.4, ax)
    along = smooth(0.0, 0.16, ax) * (1 - smooth(0.74, 0.95, ax))
    over = y - brow
    z += f["ridge"] * np.where(over > 0, bell(over, 0.15), bell(over, 0.075)) * (0.35 + 0.65 * along)
    socket = bell((ax - ey) / 0.30, 1) * smooth(-0.24, 0.0, y - ey0 + 0.12) * smooth(0.02, -0.16, over)
    z -= 0.115 * socket
    z -= 0.050 * bell((ax - 0.17) / 0.085, 1) * bell((y - ey0 - 0.05) / 0.16, 1)      # beside the bridge
    z -= 0.030 * bell((ax - ey) / 0.24, 1) * bell((y - ey0 + 0.27) / 0.055, 1)        # under the eye
    z -= 0.035 * bell((ax - 0.86) / 0.14, 1) * bell((y - 0.42) / 0.25, 1)             # temples

    # ---- the nose
    tip = -0.30
    line = np.clip((y - tip) / (b0 - 0.02 - tip), 0, 1)
    run = smooth(tip - 0.13, tip + 0.02, y) * (1 - smooth(b0 - 0.18, b0 + 0.16, y))
    width = 0.070 + 0.035 * (1 - line) ** 2 + 0.03 * smooth(0.75, 1.0, line)
    z += run * (0.085 + 0.205 * (1 - line) ** 1.25) * (1 / (1 + (ax / (width * 1.35)) ** 3.4))
    z += 0.075 * bell(np.hypot(ax / 0.105, (y - tip) / 0.095), 1)
    flare = 1 + 0.35 * (f["sneer"] * more > 0.02) + 1.2 * f["sneer"] * more
    wing = np.hypot((ax - 0.150 * flare) / 0.066, (y - tip + 0.02 - f["sneer"] * 0.7 * more) / 0.070)
    z += 0.105 * bell(wing, 1)
    z -= 0.030 * bell(np.hypot((ax - 0.225 * flare) / 0.035, (y - tip - 0.015) / 0.09), 1)
    z -= 0.120 * bell(np.hypot((ax - 0.085) / 0.042, (y - tip + 0.105) / 0.026), 1)     # nostrils
    if f["nose_wrinkle"]:
        for k in range(3):
            z -= f["nose_wrinkle"] * bell((y - 0.02 - 0.085 * k + 0.5 * ax) / 0.020, 1) * smooth(0.21, 0.05, ax)

    # ---- cheeks, folds and the skin round the mouth
    size, cy = f["cheek"]
    z += size * more * bell(np.hypot((ax - 0.52) / 0.25, (y - cy) / 0.20), 1)
    z += 0.055 * bell(np.hypot((ax - 0.62) / 0.28, (y + 0.06) / 0.17), 1)               # the bone
    end = abs(mw) + 0.13
    if corner > 0:      # a smile pushes the fold up and out, over its own corner
        points = [(-1.30, end - 0.16), (my + corner - 0.26, end - 0.03), (my + corner - 0.02, end - 0.07), (tip + 0.05, 0.31), (tip + 0.22, 0.19)]
    else:
        points = [(-1.30, end - 0.10), (my + corner - 0.10, end + 0.02), (my + corner + 0.16, end - 0.015), (tip + 0.02, 0.225 * flare.mean()), (tip + 0.20, 0.17)]
    path = through(points, y)
    reach = smooth(my + corner - 0.42, my + corner - 0.02, y) * (1 - smooth(tip + 0.06, tip + 0.16, y))
    # Measured to the nearest point of the fold, whichever way it runs.
    ly = np.linspace(-1.30, tip + 0.20, 1500)
    lx = through(points, ly)
    far = np.concatenate([[0], np.cumsum(np.hypot(np.diff(lx), np.diff(ly)))])      # evenly along it
    even = np.linspace(0, far[-1], 200)
    lx, ly = np.interp(even, far, lx), np.interp(even, far, ly)
    off = np.full(ax.shape, 9.0)
    for px, py in zip(lx, ly):
        np.minimum(off, (ax - px) ** 2 + (y - py) ** 2, out=off)
    off = np.sqrt(off) * np.clip((ax - path) / 0.012, -1, 1)
    crease = np.where(off < 0, bell(off, 0.075), bell(off, 0.028))
    z -= f["fold"] * more * reach * crease
    z += f["fold"] * 0.75 * more * reach * np.where(off > 0, bell(off - 0.075, 0.085), 0)
    if f["sneer"]:
        z += 0.6 * f["sneer"] * more * bell(np.hypot((ax - 0.24) / 0.10, (y + 0.40) / 0.13), 1)
    z += 0.030 * bell(np.hypot(ax / 0.45, (y - my) / 0.40), 1)
    z -= 0.020 * bell(ax / 0.030, 1) * smooth(my + mu + 0.03, my + mu + 0.10, y) * smooth(tip - 0.08, tip - 0.14, y)
    bottom_lip = my - ml + min(corner, 0) * 0.15
    z -= 0.055 * bell(np.hypot(ax / 0.34, (y - bottom_lip + 0.155) / 0.055), 1)
    z += f["chin"] * bell(np.hypot(ax / 0.26, (y - bottom_lip + 0.33) / 0.15), 1)

    # ---- the forehead
    if f["brow_wrinkle"]:
        for k in range(3):
            wave = y - brow - 0.17 - 0.115 * k + 0.10 * smooth(0.2, 0.7, ax) * k * 0.4
            there = (1 - smooth(0.30, 0.62, ax)) * (1 - smooth(0.93, 1.05, y))
            z -= f["brow_wrinkle"] * bell(wave, 0.022) * there
            z += f["brow_wrinkle"] * 0.6 * bell(wave - 0.052, 0.035) * there
    if f["furrow"]:
        z -= f["furrow"] * bell((ax - 0.062 - 0.05 * (y - b0)) / 0.021, 1) * bell((y - b0 - 0.12) / 0.16, 1)
        z += f["furrow"] * 0.8 * bell(ax / 0.032, 1) * bell((y - b0 - 0.10) / 0.15, 1)
        z += f["furrow"] * 0.9 * bell((ax - 0.135) / 0.05, 1) * bell((y - b0 - 0.05) / 0.12, 1)

    # ---- the edges of what is cut out: a lid round the eyes, lips round the mouth, both rolled in
    def edge(s, roll, lip, broad):
        nonlocal z
        z += lip * bell(s - broad * 0.62, broad * 0.55) * (s > -0.06)
        k = np.clip(1 - s / roll, 0, 1)
        z -= roll * 0.9 * (1 - np.sqrt(np.maximum(1 - k * k, 0)))
        z -= np.clip(-s, 0, 0.05) * 5.5
    edge(eye, 0.026, 0.030, 0.060)
    edge(mouth, 0.034, f["lip"], 0.090)
    z -= 0.5 * f["lip"] * bell(mouth - 0.175, 0.040)

    # Cut along the opening itself, not along the grid: its last points are drawn onto the line.
    cut = -0.032
    d = np.minimum(eye, mouth)
    keep = d > cut
    beside = np.zeros_like(keep)
    beside[1:] |= keep[:-1]
    beside[:-1] |= keep[1:]
    beside[:, 1:] |= keep[:, :-1]
    beside[:, :-1] |= keep[:, 1:]
    beside[1:, 1:] |= keep[:-1, :-1]
    beside[:-1, :-1] |= keep[1:, 1:]
    beside[1:, :-1] |= keep[:-1, 1:]
    beside[:-1, 1:] |= keep[1:, :-1]
    beside &= ~keep
    gx, gy = np.gradient(d, axis=1) / np.gradient(x, axis=1), np.gradient(d, axis=0) / np.gradient(y, axis=0)
    size = np.maximum(gx * gx + gy * gy, 0.25)
    x = np.where(beside, x + (cut - d) * gx / size, x)
    y = np.where(beside, y + (cut - d) * gy / size, y)
    z = np.where(beside, z + (d - cut) * -5.5 * 0.5, z)
    return x, y, z, keep | beside


def mesh(name, face):
    x, y, z, keep = shell(face)
    ny, nx = x.shape
    index = np.arange(nx * ny).reshape(ny, nx)
    whole = keep[:-1, :-1] & keep[1:, :-1] & keep[:-1, 1:] & keep[1:, 1:]
    quads = np.stack([index[:-1, :-1], index[:-1, 1:], index[1:, 1:], index[1:, :-1]], -1)[whole]
    data = bpy.data.meshes.new(name)
    # Blender's -Y looks at the camera.
    data.vertices.add(nx * ny)
    data.vertices.foreach_set("co", np.stack([x, -z, y], -1).astype(np.float32).ravel())
    data.loops.add(quads.size)
    data.loops.foreach_set("vertex_index", quads.astype(np.int32).ravel())
    data.polygons.add(len(quads))
    data.polygons.foreach_set("loop_start", np.arange(0, quads.size, 4, dtype=np.int32))
    data.polygons.foreach_set("use_smooth", np.ones(len(quads), bool))
    data.update(calc_edges=True)
    data.validate()
    thing = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(thing)
    solid = thing.modifiers.new("Thickness", "SOLIDIFY")
    solid.thickness = 0.045
    solid.offset = -1
    return thing


def plaster():
    """Old glazed plaster: ivory, a little uneven, dirt where hands don't reach."""
    m = bpy.data.materials.new("Plaster")
    m.use_nodes = True
    n, link = m.node_tree.nodes, m.node_tree.links
    skin = n["Principled BSDF"]
    skin.inputs["Roughness"].default_value = 0.42
    skin.inputs["Subsurface Weight"].default_value = 0.12
    skin.inputs["Subsurface Radius"].default_value = (0.06, 0.035, 0.02)
    skin.inputs["Specular IOR Level"].default_value = 0.35
    where = n.new("ShaderNodeTexCoord")
    patch = n.new("ShaderNodeTexNoise")
    patch.inputs["Scale"].default_value = 3.2
    patch.inputs["Detail"].default_value = 8
    link.new(where.outputs["Object"], patch.inputs["Vector"])
    hollow = n.new("ShaderNodeAmbientOcclusion")
    hollow.inputs["Distance"].default_value = 0.16
    hollow.samples = 4
    tone = n.new("ShaderNodeValToRGB")
    tone.color_ramp.elements[0].position, tone.color_ramp.elements[0].color = 0.32, (0.60, 0.50, 0.37, 1)
    tone.color_ramp.elements[1].position, tone.color_ramp.elements[1].color = 0.62, (0.80, 0.72, 0.58, 1)
    link.new(patch.outputs["Fac"], tone.inputs["Fac"])
    dirt = n.new("ShaderNodeValToRGB")
    dirt.color_ramp.elements[0].position, dirt.color_ramp.elements[0].color = 0.30, (0.20, 0.13, 0.08, 1)
    dirt.color_ramp.elements[1].position, dirt.color_ramp.elements[1].color = 0.85, (1, 1, 1, 1)
    link.new(hollow.outputs["AO"], dirt.inputs["Fac"])
    mix = n.new("ShaderNodeMix")
    mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
    mix.inputs["Factor"].default_value = 0.85
    link.new(tone.outputs["Color"], mix.inputs[6])
    link.new(dirt.outputs["Color"], mix.inputs[7])
    # Hairs of cracks in the glaze, only here and there.
    bent = n.new("ShaderNodeVectorMath")
    bent.operation = "MULTIPLY_ADD"
    bent.inputs[1].default_value = (0.30, 0.30, 0.30)
    link.new(patch.outputs["Color"], bent.inputs[0])
    link.new(where.outputs["Object"], bent.inputs[2])
    cracks = n.new("ShaderNodeTexVoronoi")
    cracks.feature = "DISTANCE_TO_EDGE"
    cracks.inputs["Scale"].default_value = 2.6
    link.new(bent.outputs[0], cracks.inputs["Vector"])
    hair = n.new("ShaderNodeMapRange")
    hair.inputs["From Max"].default_value = 0.012
    hair.inputs["To Min"].default_value = 0.30
    link.new(cracks.outputs["Distance"], hair.inputs["Value"])
    some = n.new("ShaderNodeMapRange")
    some.inputs["From Min"].default_value, some.inputs["From Max"].default_value = 0.50, 0.60
    link.new(patch.outputs["Fac"], some.inputs["Value"])
    crazed = n.new("ShaderNodeMix")
    crazed.data_type, crazed.blend_type = "RGBA", "MULTIPLY"
    link.new(some.outputs["Result"], crazed.inputs["Factor"])
    link.new(mix.outputs[2], crazed.inputs[6])
    link.new(hair.outputs["Result"], crazed.inputs[7])
    link.new(crazed.outputs[2], skin.inputs["Base Color"])
    grain = n.new("ShaderNodeTexNoise")
    grain.inputs["Scale"].default_value = 26
    grain.inputs["Detail"].default_value = 6
    link.new(where.outputs["Object"], grain.inputs["Vector"])
    bump = n.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.10
    bump.inputs["Distance"].default_value = 0.02
    link.new(grain.outputs["Fac"], bump.inputs["Height"])
    link.new(bump.outputs["Normal"], skin.inputs["Normal"])
    return m


def lamp(name, at, to, size, power, colour=(1, 1, 1)):
    data = bpy.data.lights.new(name, "AREA")
    data.size, data.energy, data.color = size, power, colour
    thing = bpy.data.objects.new(name, data)
    from mathutils import Vector
    thing.location = at
    thing.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(thing)
    return thing


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    names = WANTED or list(FACES)
    stuff = plaster()
    masks = []
    for i, name in enumerate(names):
        m = mesh(name, FACES[name])
        m.data.materials.append(stuff)
        m.location.x = i * 2.5
        masks.append(m)
    world = bpy.data.worlds.new("Dark")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.030, 0.024, 0.022, 1)
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.data.lens = 85
    camera.data.sensor_width = 36
    camera.data.sensor_fit = "HORIZONTAL"
    camera.rotation_euler = (math.radians(90), 0, 0)
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 24 if SHEET else 40
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 4
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"
    scene.render.image_settings.file_format = "PNG"
    if SHEET:
        middle = (len(names) - 1) * 1.25
        wide = len(names) * 2.5
        camera.location = (middle, -wide * 85 / 36, -0.10)
        scene.render.resolution_x, scene.render.resolution_y = 300 * len(names), 380
        for i in range(len(names)):
            light(i * 2.5)
        scene.render.filepath = os.path.join(OUT, "sheet.png")
        bpy.ops.render.render(write_still=True)
        return
    scene.render.resolution_x, scene.render.resolution_y = 480, 600
    lights = light(0)
    clay = bpy.data.materials.new("Clay")
    clay.use_nodes = True
    clay.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.75, 0.75, 0.75, 1)
    clay.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.45
    # Close and small, so that it falls off across the face and the nose and the brows throw a shadow.
    near = lamp("Colour", (-1.35, -1.75, -0.95), (0.05, -0.55, -0.22), 0.30, 34)
    layer = bpy.context.view_layer
    background = world.node_tree.nodes["Background"].inputs[1]
    for i, name in enumerate(names):
        for other in masks:
            other.hide_render = other is not masks[i]
        masks[i].location.x = 0
        camera.location = (0, -2.62 * 85 / 36, -0.10)
        for alone in (False, True):
            for l in lights:
                l.hide_render = alone
            near.hide_render = not alone
            layer.material_override = clay if alone else None
            background.default_value = 0 if alone else 1
            scene.view_settings.view_transform = "Standard" if alone else "Filmic"
            scene.view_settings.look = "None" if alone else "Medium High Contrast"
            scene.render.filepath = os.path.join(OUT, name + ("_light" if alone else "") + ".png")
            bpy.ops.render.render(write_still=True)


def light(x):
    """A soft lamp high in front, a weak one low on the left, and one behind each shoulder for the edges."""
    return [lamp("Key", (x + 0.55, -2.6, 2.7), (x, -0.4, -0.1), 0.7, 120, (1.0, 0.95, 0.87)),
            lamp("Fill", (x - 1.9, -3.0, -0.6), (x, -0.4, -0.2), 1.6, 9, (0.85, 0.90, 1.0)),
            lamp("Rim", (x - 1.7, 0.7, 0.9), (x, -0.2, 0.0), 0.7, 26, (0.80, 0.88, 1.0))]


main()
