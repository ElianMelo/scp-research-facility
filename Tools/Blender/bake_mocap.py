"""Cuts seamless loops out of 100STYLE motion capture and bakes them into one FBX for Unity.

The motion is from "The 100STYLE Dataset" by Ian Mason (CC BY 4.0, https://zenodo.org/records/8127870): one performer,
XSens suit, 60 fps, long BVH takes that wander about a hall. A game needs a few steps, on the spot, that join up with
themselves. For each clip this script finds the straightest stretch whose last pose is most like its first, takes out
the travel and the turning (SubjectMotion moves the subject itself), blends the seam and writes it at 30 fps on a rig
with the same bone names as the subjects', so SubjectAnimationBuilder can make a humanoid avatar of it.

    blender -b --factory-startup --python Tools/Blender/bake_mocap.py -- <folder with the .bvh files> <out.fbx>

Without Blender, `python bake_mocap.py -- <folder> --find [style ...]` prints the loops it would cut and saves a
<style>.npz of each beside the takes, to look at.
"""

import os
import re
import sys

import numpy as np

# clip name: (style and motion, shortest and longest loop in seconds, how much of the head's bow to keep). Several
# strides to a loop, so no two steps in a row are the same. A subject that watches the camera cannot study the floor,
# and SCP-049's beak would go through its chest.
CLIPS = {
    # SCP-049: a doctor on his rounds, then with his hands behind his back, then stiff with anger, then reaching out.
    "Monk": ("Monk_FW", 3.0, 7.0, 0.25),
    "MonkStand": ("Monk_ID", 6.0, 12.0, 0.25),
    "ArmsBehindBack": ("ArmsBehindBack_FW", 2.4, 6.0),
    "ArmsBehindBackStand": ("ArmsBehindBack_ID", 6.0, 12.0),
    "Stiff": ("Stiff_FW", 2.0, 6.0),
    "StiffStand": ("Stiff_ID", 6.0, 12.0),
    "InTheDark": ("InTheDark_FW", 2.2, 7.0),
    # SCP-106: an old man's walk, then a dragged leg, then its arms out for whoever is there.
    "Old": ("Old_FW", 3.0, 8.0, 0.4),
    "OldStand": ("Old_ID", 6.0, 12.0, 0.4),
    "DragLeftLeg": ("DragLeftLeg_FW", 3.0, 8.0),
    "DragLeftLegStand": ("DragLeftLeg_ID", 6.0, 12.0),
    "Zombie": ("Zombie_FW", 3.0, 8.0),
    "ZombieStand": ("Zombie_ID", 6.0, 12.0),
    # SCP-049-2: the first of the cured shares the arms-out walk above; the second drags itself along.
    "LimpLeft": ("LimpLeft_FW", 3.0, 8.0),
    "LimpLeftStand": ("LimpLeft_ID", 6.0, 12.0),
}

# game bone: (joint it turns with, joint it sits at, parent). The five joints of the back become two.
BONES = {
    "Hips": ("Hips", "Hips", None),
    "Spine1": ("Chest2", "Chest", "Hips"),
    "Spine2": ("Chest4", "Chest3", "Spine1"),
    "Neck": ("Neck", "Neck", "Spine2"),
    "Head": ("Head", "Head", "Neck"),
}
for _s, _side in (("L", "Left"), ("R", "Right")):
    BONES.update({
        f"Shoulder.{_s}": (f"{_side}Collar", f"{_side}Collar", "Spine2"),
        f"UpArm.{_s}": (f"{_side}Shoulder", f"{_side}Shoulder", f"Shoulder.{_s}"),
        f"DownArm.{_s}": (f"{_side}Elbow", f"{_side}Elbow", f"UpArm.{_s}"),
        f"Hand.{_s}": (f"{_side}Wrist", f"{_side}Wrist", f"DownArm.{_s}"),
        f"Thigh.{_s}": (f"{_side}Hip", f"{_side}Hip", "Hips"),
        f"Shin.{_s}": (f"{_side}Knee", f"{_side}Knee", f"Thigh.{_s}"),
        f"Foot.{_s}": (f"{_side}Ankle", f"{_side}Ankle", f"Shin.{_s}"),
        f"Toe.{_s}": (f"{_side}Toe", f"{_side}Toe", f"Foot.{_s}"),
    })


# -------------------------------------------------------------------- quaternions (w, x, y, z), any leading shape

def qmul(a, b):
    aw, ax, ay, az = np.moveaxis(a, -1, 0)
    bw, bx, by, bz = np.moveaxis(b, -1, 0)
    return np.stack([aw * bw - ax * bx - ay * by - az * bz, aw * bx + ax * bw + ay * bz - az * by,
                     aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw], -1)


def qinv(q):
    return q * np.array([1.0, -1.0, -1.0, -1.0])


def qrot(q, v):
    u = q[..., 1:]
    t = 2.0 * np.cross(u, v)
    return v + q[..., :1] * t + np.cross(u, t)


def qaxis(axis, angle):
    q = np.zeros(np.shape(angle) + (4,))
    q[..., 0] = np.cos(np.asarray(angle) / 2)
    q[..., 1 + axis] = np.sin(np.asarray(angle) / 2)
    return q


def qblend(a, b, w):
    b = np.where(np.sum(a * b, -1, keepdims=True) < 0, -b, b)
    q = a * (1 - w) + b * w
    return q / np.linalg.norm(q, axis=-1, keepdims=True)


# -------------------------------------------------------------------- reading a take

def read_bvh(path):
    """Joint names, parents, rest offsets, and for every frame the root's place and each joint's local rotation."""
    with open(path, encoding="ascii", errors="replace") as f:
        head, _, body = f.read().partition("MOTION")
    names, parents, offsets, channels, stack = [], [], [], [], []
    for line in head.splitlines():
        w = line.split()
        if not w:
            continue
        if w[0] in ("ROOT", "JOINT"):
            names.append(w[1])
            parents.append(stack[-1] if stack else -1)
            offsets.append([0.0, 0.0, 0.0])
            channels.append([])
            current = len(names) - 1
        elif w[0] == "End":
            current = -1
        elif w[0] == "{":
            stack.append(current)
        elif w[0] == "}":
            stack.pop()
        elif w[0] == "OFFSET" and stack[-1] >= 0:
            offsets[stack[-1]] = [float(x) for x in w[1:4]]
        elif w[0] == "CHANNELS":
            channels[stack[-1]] = w[2:]
    lines = body.strip().splitlines()
    step = float(re.search(r"[\d.]+", lines[1].split(":")[1]).group())
    data = np.array([np.array(x.split(), dtype=np.float64) for x in lines[2:] if x.strip()])
    count = len(data)
    root = np.tile(np.array(offsets[0]), (count, 1))
    local = np.zeros((count, len(names), 4))
    local[..., 0] = 1.0
    at = 0
    for j, chans in enumerate(channels):
        for c in chans:
            axis = "XYZ".index(c[0])
            if c.endswith("position"):
                if j == 0:
                    root[:, axis] = data[:, at]
            else:
                local[:, j] = qmul(local[:, j], qaxis(axis, np.radians(data[:, at])))
            at += 1
    return names, parents, np.array(offsets), root, local, step


def world(parents, offsets, root, local):
    """Each joint's rotation and place in the hall."""
    rot, pos = np.empty_like(local), np.empty(local.shape[:2] + (3,))
    for j, p in enumerate(parents):
        if p < 0:
            rot[:, j], pos[:, j] = local[:, j], root
        else:
            rot[:, j] = qmul(rot[:, p], local[:, j])
            pos[:, j] = pos[:, p] + qrot(rot[:, p], np.broadcast_to(offsets[j], (len(root), 3)))
    return rot, pos


# -------------------------------------------------------------------- finding a loop

def smooth(x, width):
    """A running mean along time, the ends held."""
    width = max(1, int(width)) | 1
    pad = np.concatenate([np.repeat(x[:1], width // 2, 0), x, np.repeat(x[-1:], width // 2, 0)])
    total = np.cumsum(np.concatenate([np.zeros_like(pad[:1]), pad]), 0)
    return (total[width:] - total[:-width]) / width


def heading(names, pos):
    """Which way the body faces, from its hips and shoulders, unwrapped, in radians about +Y."""
    i = names.index
    across = pos[:, i("LeftHip")] - pos[:, i("RightHip")] + pos[:, i("LeftShoulder")] - pos[:, i("RightShoulder")]
    forward = np.cross(across, [0.0, 1.0, 0.0])
    return np.unwrap(np.arctan2(forward[:, 0], forward[:, 2]))


def find_loop(names, pos, step, shortest, longest):
    """The stretch (first, last) that joins up with itself best while the body goes straight on, and how well."""
    fps = 1.0 / step
    face = smooth(heading(names, pos)[:, None], fps)[:, 0]
    i = names.index
    hips = pos[:, 0]
    turned = qaxis(1, -face)[:, None]
    feel = [i(n) for n in ("Head", "Chest4", "LeftWrist", "RightWrist", "LeftElbow", "RightElbow", "LeftKnee", "RightKnee",
                           "LeftAnkle", "RightAnkle", "LeftToe", "RightToe")]
    ground = np.stack([hips[:, 0], np.zeros(len(hips)), hips[:, 2]], -1)[:, None]
    shape = qrot(turned, pos[:, feel] - ground)
    # How it is moving counts as well as how it stands: a tenth of a second's travel.
    pace = np.gradient(shape, axis=0) * fps * 0.12
    feature = np.concatenate([shape, pace], 1).reshape(len(pos), -1)
    along = np.gradient(smooth(ground[:, 0], fps), axis=0) * fps
    speed = np.linalg.norm(along, axis=-1)
    usual = np.median(speed)
    best = (1e9, 0, 0)
    edge = int(fps * 1.5)
    hop = max(1, int(round(fps / 30)))
    for first in range(edge, len(pos) - int(shortest * fps) - edge, hop * 2):
        lasts = np.arange(first + int(shortest * fps), min(len(pos) - edge, first + int(longest * fps)), hop)
        if not len(lasts):
            break
        apart = np.sqrt(np.mean((feature[lasts] - feature[first]) ** 2, 1))
        turn = np.abs(face[lasts] - face[first])
        cost = apart + np.degrees(turn) * 0.05
        order = np.argsort(cost)[:4]
        for k in order:
            last = lasts[k]
            if cost[k] >= best[0]:
                break
            # Straight all the way, not there and back; and walking, not slowing for the wall.
            wander = np.degrees(np.ptp(face[first:last + 1]))
            uneven = np.ptp(speed[first:last + 1]) / max(usual, 20.0)
            total = cost[k] + wander * 0.04 + uneven * 2.0
            if total < best[0]:
                best = (total, first, int(last))
    return best


def cut(path, shortest, longest):
    """A loop on the spot, facing +Z, at 30 fps: rotations of the game bones in the world, the hips' place, seconds."""
    names, parents, offsets, root, local, step = read_bvh(path)
    rot, pos = world(parents, offsets, root, local)
    score, first, last = find_loop(names, pos, step, shortest, longest)
    count = last - first
    fps = 1.0 / step
    width = min(int(fps * 0.35), count // 3)

    def straighten(a, b):
        """Frames a..b with the travel and the turning of the whole loop taken out of them."""
        t = np.arange(a, b)[:, None]
        face = heading(names, pos)
        slow = smooth(face[:, None], fps)
        drift = (slow[last] - slow[first]) / count
        mean = slow[first:last].mean() + drift * (t - (first + last - 1) / 2)
        flat = pos[:, 0] * [1.0, 0.0, 1.0]
        travel = (flat[last] - flat[first]) / count
        middle = flat[first:last].mean(0) + travel * (t - (first + last - 1) / 2)
        if np.linalg.norm(travel) * fps > 10:
            # A walk goes along +Z, whichever way the hips are turned: somebody dragging a leg goes half sideways.
            aside = np.arctan2(travel[0], travel[2]) - slow[first:last].mean()
            mean = mean + (aside + np.pi) % (2 * np.pi) - np.pi
        unturn = qaxis(1, -mean[:, 0])
        return qmul(unturn[:, None], rot[a:b]), qrot(unturn, pos[a:b, 0] - middle)

    turned, hips = straighten(first, last)
    # Up to the seam it eases into the frames that led up to the first one.
    before, below = straighten(first - width, first)
    w = np.linspace(0.0, 1.0, width + 2)[1:-1]
    w = w * w * (3 - 2 * w)
    turned[-width:] = qblend(turned[-width:], before, w[:, None, None])
    hips[-width:] = hips[-width:] * (1 - w[:, None]) + below * w[:, None]

    # 30 fps, closing on the first frame again.
    seconds = count * step
    frames = max(2, int(round(seconds * 30)))
    at = np.arange(frames + 1) * count / frames
    lo = np.floor(at + 1e-9).astype(int)
    part = at - lo
    a, b = lo % count, (lo + 1) % count
    turned = qblend(turned[a], turned[b], part[:, None, None])
    hips = hips[a] * (1 - part[:, None]) + hips[b] * part[:, None]
    flat = pos[:, 0] * [1.0, 0.0, 1.0]
    speed = np.linalg.norm(flat[last] - flat[first]) / seconds
    return dict(names=names, parents=parents, offsets=offsets, rot=turned, hips=hips, seconds=seconds, score=score,
                first=first, last=last, speed=speed, total=len(pos) * step)


def lift(loop, keep):
    """Raises a bowed head: the neck and the head keep only part of their turn from the chest."""
    rot = loop["rot"]
    chest, neck, head = (loop["names"].index(n) for n in ("Chest4", "Neck", "Head"))
    still = np.array([1.0, 0.0, 0.0, 0.0])
    bend, nod = qmul(qinv(rot[:, chest]), rot[:, neck]), qmul(qinv(rot[:, neck]), rot[:, head])
    rot[:, neck] = qmul(rot[:, chest], qblend(np.broadcast_to(still, bend.shape), bend, keep))
    rot[:, head] = qmul(rot[:, neck], qblend(np.broadcast_to(still, nod.shape), nod, keep))


# -------------------------------------------------------------------- writing it, in Blender

def bake(folder, out):
    import bpy
    from mathutils import Matrix, Quaternion, Vector

    loops = {}
    for clip, (take, shortest, longest, *bow) in CLIPS.items():
        loops[clip] = cut(os.path.join(folder, take + ".bvh"), shortest, longest)
        c = loops[clip]
        if bow:
            lift(c, bow[0])
        print(f"BAKE {clip}: {take} {c['first']}-{c['last']} {c['seconds']:.2f} s, {c['speed']:.0f} cm/s, seam {c['score']:.2f}")

    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    scene = bpy.context.scene
    scene.render.fps = 30
    # BVH is Y up and faces +Z with its left on +X; the baked rigs face Blender's +Y, which is +Z in Unity.
    to_blender = Matrix(((-1, 0, 0), (0, 0, 1), (0, 1, 0)))
    turn = to_blender.to_quaternion()

    any_loop = next(iter(loops.values()))
    names, parents, offsets = any_loop["names"], any_loop["parents"], any_loop["offsets"]
    rest = np.zeros((len(names), 3))
    for j, p in enumerate(parents):
        rest[j] = offsets[j] + (rest[p] if p >= 0 else -offsets[0])
    # Standing on the floor, in metres.
    rest -= [0.0, rest[:, 1].min(), 0.0]
    place = {b: to_blender @ Vector(rest[names.index(joint)] * 0.01) for b, (_, joint, _) in BONES.items()}

    data = bpy.data.armatures.new("Rig")
    rig = bpy.data.objects.new("Rig", data)
    scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    made = {}
    for name, (_, _, parent) in BONES.items():
        bone = data.edit_bones.new(name)
        # Every bone stands square to the world, so a joint's turn in the hall is the bone's own.
        bone.head = place[name]
        bone.tail = place[name] + Vector((0, 0.06, 0))
        bone.roll = 0.0
        if parent:
            bone.parent = made[parent]
        made[name] = bone
    bpy.ops.object.mode_set(mode="OBJECT")
    square = {n: data.bones[n].matrix_local.to_quaternion() for n in BONES}
    for bone in rig.pose.bones:
        bone.rotation_mode = "QUATERNION"

    rig.animation_data_create()
    baked = []
    for clip, c in loops.items():
        action = bpy.data.actions.new(clip)
        action.use_fake_user = True
        rig.animation_data.action = action
        frames = len(c["hips"])
        spin = {b: [turn @ Quaternion(c["rot"][f, names.index(joint)]) @ turn.inverted() for f in range(frames)]
                for b, (joint, _, _) in BONES.items()}
        for name, (_, _, parent) in BONES.items():
            last, values = None, []
            for f in range(frames):
                own = spin[name][f] if parent is None else spin[parent][f].inverted() @ spin[name][f]
                own = square[name].inverted() @ own @ square[name]
                if last is not None and last.dot(own) < 0:
                    own.negate()
                last = own
                values.append(own)
            write(action, rig, name, "rotation_quaternion", 4, values)
        moved = [square["Hips"].inverted() @ (to_blender @ Vector(c["hips"][f] * 0.01) - Vector((place["Hips"].x, place["Hips"].y, place["Hips"].z)))
                 for f in range(frames)]
        write(action, rig, "Hips", "location", 3, moved)
        baked.append((clip, action))

    # The file's own pose must be the suit's neutral one, upright with the arms out: Unity measures every clip against
    # it, and it reads a skeleton without a mesh as the first take begins. So the first take is that pose.
    neutral = bpy.data.actions.new("Neutral")
    neutral.use_fake_user = True
    rig.animation_data.action = neutral
    for name in BONES:
        write(neutral, rig, name, "rotation_quaternion", 4, [Quaternion()] * 2)
    write(neutral, rig, "Hips", "location", 3, [Vector()] * 2)

    rig.animation_data.action = None
    for clip, action in [("Neutral", neutral)] + baked:
        track = rig.animation_data.nla_tracks.new()
        track.name = clip
        strip = track.strips.new(clip, 0 if action is neutral else 2, action)
        strip.name = clip
        strip.extrapolation = "NOTHING"
        if hasattr(strip, "action_slot") and strip.action_slot is None and action.slots:
            strip.action_slot = action.slots[0]
    scene.frame_set(0)
    bpy.ops.export_scene.fbx(
        filepath=out, use_selection=True, object_types={"ARMATURE"}, apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", add_leaf_bones=False,
        use_armature_deform_only=False, bake_anim=True, bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.1, path_mode="STRIP")
    print("BAKE wrote", out)


def write(action, rig, bone, path, width, values):
    for index in range(width):
        curve = action.fcurve_ensure_for_datablock(rig, f'pose.bones["{bone}"].{path}', index=index, group_name=bone)
        curve.keyframe_points.add(len(values))
        flat = []
        for i, v in enumerate(values):
            flat += (float(i), v[index])
        curve.keyframe_points.foreach_set("co", flat)
        curve.update()


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    folder = args[0]
    if args[1] != "--find":
        bake(folder, args[1])
        return
    wanted = args[2:] or [n[:-4] for n in sorted(os.listdir(folder)) if n.endswith(".bvh")]
    for take in wanted:
        still = take.endswith("_ID")
        c = cut(os.path.join(folder, take + ".bvh"), *((5.0, 9.0) if still else (1.6, 5.0)))
        print(f"{take:24s} {c['total']:5.0f} s take | {c['first']:5d}-{c['last']:5d} {c['seconds']:.2f} s | {c['speed']:4.0f} cm/s | seam {c['score']:.2f}", flush=True)
        # The whole body, on the spot, for a look at it.
        rot, hips = c["rot"], c["hips"]
        pos = np.empty(rot.shape[:2] + (3,))
        for j, p in enumerate(c["parents"]):
            pos[:, j] = hips if p < 0 else pos[:, p] + qrot(rot[:, p], np.broadcast_to(c["offsets"][j], (len(hips), 3)))
        np.savez_compressed(os.path.join(folder, take + ".npz"), pos=pos, parents=np.array(c["parents"]), names=np.array(c["names"]),
                            seconds=c["seconds"], speed=c["speed"])


main()
