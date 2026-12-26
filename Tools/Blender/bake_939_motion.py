"""Makes SCP-939's motion: a stalk retargeted from a dog's walk, three acts of its ending and five for the chamber and the halls, posed here.

    blender -b --factory-startup "<SCP_939.blend>" --python Tools/Blender/bake_939_motion.py -- <SCP_939_Rigged.fbx> [<dog walk .fbx> <SCP_939_Stalk.fbx>]

The first file has the rig and skin of bake_subjects.py ("939") with the subject's own takes and the acts:

    Loom     from low behind a chair up on to its hind legs, its hands on the back of it, its head coming over
    Strike   the neck draws back and goes in, jaws open, then shut
    Ambush   flat against the ceiling, belly to it, its limbs spread; then it creeps on, one limb at a time, and lets its head down
    Scent    its nose to the floor, from side to side, in short breaths
    Listen   up, a hand off the floor, its head to one side and then to the other
    Call     a voice that isn't its own pressed out of its neck
    Huddle   drawn together in the cold, shaking in fits
    Pant     wide and low in the heat, its mouth open and its ribs going

Its file says what they are made of: 2.2 m and 250 kg, claws with three fingers and an opposable one that can take hold
of things, limbs covered in setae that let it climb, no eyes but heat pits round the jaws, a single bite to the head or
neck. It says nothing of how it walks. It is as heavy as a bear and hunts like a cat, so it walks as those do when they
stalk: four beats to a stride, three feet down, the body slung low between the shoulder blades and the head level.

The second file has only the walk, "Stalk". Its limb and trunk curves are measured from the walk of an Asset Store dog
(RetroStyle Games, German Shepherd 3D Model), so it stays in Assets/_Licensed, which git ignores. Each limb is played
in its own time of the stride, its feet are laid down anew so that they pass under the body at one speed, and hands and
feet are put there by inverse kinematics. Without it the game uses the subject's own walk.
"""

import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bake_subjects as bake  # noqa: E402

FPS = 30
AXIS = ["Hips", "Spine1", "Spine2", "Spine3", "Neck1", "Neck2", "Head"]
SIDES = {"L": -1.0, "R": 1.0}          # the game rig faces +Y, its left hand towards -X


def rx(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])


def ry(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


def rz(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])


def turn(pitch=0.0, yaw=0.0, roll=0.0):
    """Nose up, to its left, rolled over: from the way it was bound."""
    return rz(yaw) @ rx(pitch) @ ry(roll)


def unit(v):
    return v / max(1e-9, np.linalg.norm(v))


def frame(along, normal):
    a = unit(along)
    n = unit(normal - a * np.dot(normal, a))
    return np.column_stack([a, np.cross(n, a), n])


class Beast:
    """The rig, posed by where its spine points and where its hands and feet are."""

    def __init__(self, ordered, parents, rest):
        self.ordered, self.parents, self.rest = ordered, parents, rest
        self.p0 = {n: np.array(rest[n].to_translation()) for n in ordered}
        self.r0 = {n: np.array(rest[n].to_3x3()) for n in ordered}
        self.children = {n: [c for c in ordered if parents[c] == n] for n in ordered}

    def reach(self, a0, b0, c0, at, goal, pole):
        """Two bones from a point to a goal, the joint between them towards the pole: how each is turned."""
        la, lb = np.linalg.norm(b0 - a0), np.linalg.norm(c0 - b0)
        to = goal - at
        d = min(max(np.linalg.norm(to), abs(la - lb) + 0.02), (la + lb) * 0.992)
        line = unit(to)
        x = (la * la + d * d - lb * lb) / (2 * d)
        side = unit(pole - line * np.dot(pole, line))
        joint = at + line * x + side * math.sqrt(max(0.0, la * la - x * x))
        end = at + line * d
        n0, n1 = np.cross(b0 - a0, c0 - b0), np.cross(joint - at, end - joint)
        up = frame(joint - at, n1) @ frame(b0 - a0, n0).T
        low = frame(end - joint, n1) @ frame(c0 - b0, n0).T
        return up, low, joint, end

    def pose(self, s):
        """The world matrix of every bone for a state (see `stand`)."""
        turned, at = {}, {}
        p0 = self.p0
        # The back and the neck.
        at["Hips"] = p0["Hips"] + np.array([s["x"], s["y"], s["z"]])
        for i, n in enumerate(AXIS):
            turned[n] = turn(s[n + ".pitch"], s[n + ".yaw"], s[n + ".roll"])
            if i:
                up = AXIS[i - 1]
                at[n] = at[up] + turned[up] @ (p0[n] - p0[up])
        for side, out in SIDES.items():
            # The shoulder blade slides over the ribs; the arm hangs from it.
            blade, arm, fore, hand = (b + side for b in ("Shoulder.", "UpArm.", "DownArm.", "Hand."))
            chest = turned["Spine3"]
            slide = chest @ np.array([out * s["blade.out"], s[f"blade.{side}.y"], s[f"blade.{side}.z"]])
            at[blade] = at["Spine3"] + chest @ (p0[blade] - p0["Spine3"]) + slide * 0.35
            turned[blade] = chest
            shoulder = at[blade] + chest @ (p0[arm] - p0[blade]) + slide * 0.65
            turned[hand] = turn(s[f"hand.{side}.pitch"], s[f"hand.{side}.yaw"], s[f"hand.{side}.roll"])
            # It is put down by its knuckles, so that the palm peels off the floor over them.
            knuckle = p0["Middle1." + side]
            goal = np.array([s[f"hand.{side}.x"], s[f"hand.{side}.y"], s[f"hand.{side}.z"]]) - turned[hand] @ (knuckle - p0[hand])
            pole = np.array([out * s["elbow.out"], s["elbow.y"], s["elbow.z"]])
            turned[arm], turned[fore], at[fore], at[hand] = self.reach(p0[arm], p0[fore], p0[hand], shoulder, goal, pole)
            at[arm] = shoulder
            # The leg: thigh and shin to the hock, which stands over the pad.
            thigh, shin, foot, pad = (b + side for b in ("Thigh.", "Shin.", "Foot.", "FootPad."))
            at[thigh] = at["Hips"] + turned["Hips"] @ (p0[thigh] - p0["Hips"])
            turned[pad] = turn(s[f"pad.{side}.pitch"], s[f"pad.{side}.yaw"], s[f"pad.{side}.roll"])
            turned[foot] = turn(s[f"hock.{side}.pitch"], s[f"pad.{side}.yaw"], s[f"pad.{side}.roll"])
            toe = p0["Toe2_2." + side]
            sole = np.array([s[f"pad.{side}.x"], s[f"pad.{side}.y"], s[f"pad.{side}.z"]]) - turned[pad] @ (toe - p0[pad])
            hock = sole - turned[foot] @ (p0[pad] - p0[foot])
            pole = np.array([out * s["knee.out"], s["knee.y"], s["knee.z"]])
            turned[thigh], turned[shin], at[shin], at[foot] = self.reach(p0[thigh], p0[shin], p0[foot], at[thigh], hock, pole)
            at[pad] = at[foot] + turned[foot] @ (p0[pad] - p0[foot])

        def finish(n):
            """Everything else follows what it hangs from, but for the fingers, the toes and the jaw."""
            for c in self.children[n]:
                if c not in turned:
                    bend = np.eye(3)
                    if c[:-3] in ("Index", "Middle", "Ring", "Thumb"):
                        side = c[-1]
                        curl = s[f"curl.{side}"] * (0.5 if c.startswith("Thumb") else 1.0)
                        bend = rx(-curl * (0.5 if "1" in c else 1.0))
                        if "1" in c:
                            fan = {"Index": -1.0, "Middle": 0.0, "Ring": 1.0, "Thumb": -1.4}[c[:-3]]
                            bend = rz(-fan * SIDES[side] * s[f"splay.{side}"]) @ bend
                    elif c.startswith("Toe") and "_" in c:
                        if "_1" not in c:
                            bend = rx(-s[f"claw.{c[-1]}"])
                    elif c == "Jaw":
                        bend = rx(-s["jaw"])
                    turned[c] = turned[n] @ bend
                    at[c] = at[n] + turned[n] @ (p0[c] - p0[n])
                finish(c)

        finish("Hips")
        out = {}
        for n in self.ordered:
            m = np.eye(4)
            m[:3, :3] = turned[n] @ self.r0[n]
            m[:3, 3] = at[n]
            out[n] = Matrix(m.tolist())
        return out

    def stand(self):
        """How it stands before anything is asked of it: as bound, slung low."""
        s = {k: 0.0 for k in ("x", "y", "z", "jaw", "blade.out")}
        for n in AXIS:
            s.update({n + ".pitch": 0.0, n + ".yaw": 0.0, n + ".roll": 0.0})
        for side, out in SIDES.items():
            s.update({f"blade.{side}.y": 0.0, f"blade.{side}.z": 0.0, f"curl.{side}": 0.0, f"splay.{side}": 0.0, f"claw.{side}": 0.0})
            for part, bone, wide in (("hand", "Middle1.", 0.20), ("pad", "Toe2_2.", 0.19)):
                p = self.p0[bone + side]
                s.update({f"{part}.{side}.x": out * wide, f"{part}.{side}.y": float(p[1]), f"{part}.{side}.z": float(p[2]),
                          f"{part}.{side}.pitch": 0.0, f"{part}.{side}.yaw": 0.0, f"{part}.{side}.roll": 0.0})
            s[f"hock.{side}.pitch"] = 0.0
        s.update({"elbow.out": 0.42, "elbow.y": -0.9, "elbow.z": 0.12, "knee.out": 0.34, "knee.y": 0.95, "knee.z": 0.1})
        return s

    def stalking(self):
        """Low between its shoulder blades, its neck stretched out and its head level, a hand's breadth off the floor."""
        s = self.stand()
        s.update({"z": -0.15, "Hips.pitch": -3.0, "Spine1.pitch": -4.0, "Spine2.pitch": -4.0, "Spine3.pitch": -3.0,
                  "Neck1.pitch": -6.0, "Neck2.pitch": 2.0, "Head.pitch": 16.0, "jaw": -14.0})
        return s

    def keys(self, states):
        """The takes' keys (bake_subjects.write_take) of a list of states, one a frame."""
        rest, parents = self.rest, self.parents
        offsets = {n: ((rest[parents[n]].inverted() @ rest[n]) if parents[n] else rest[n]).inverted() for n in self.ordered}
        keys = {n: ([], [], []) for n in self.ordered}
        previous = {}
        for s in states:
            now = self.pose(s)
            for n in self.ordered:
                parent = parents[n]
                loc, rot, size = (offsets[n] @ (now[parent].inverted() @ now[n] if parent else now[n])).decompose()
                if n in previous and previous[n].dot(rot) < 0:
                    rot.negate()
                previous[n] = rot
                keys[n][0].append(loc)
                keys[n][1].append(rot)
                keys[n][2].append(size)
        return keys


# ---------------------------------------------------------------- the walk, from the dog's

class Dog:
    """What the dog's walk does, as smooth curves over a stride. Phase 0 is when that foot comes down."""

    def __init__(self, path):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=path)
        new = [o for o in bpy.data.objects if o not in before]
        rig = next(o for o in new if o.type == "ARMATURE")
        first, last = map(int, rig.animation_data.action.frame_range)
        heads, tails = [], []
        for f in range(first, last):
            bpy.context.scene.frame_set(f)
            heads.append([list(rig.matrix_world @ b.head) for b in rig.pose.bones])
            tails.append([list(rig.matrix_world @ b.tail) for b in rig.pose.bones])
        # Turned round to face +Y, as the game rig does.
        self.h, self.t = (np.array(a) * np.array([-1, -1, 1]) for a in (heads, tails))
        self.index = {b.name: i for i, b in enumerate(rig.pose.bones)}
        self.n = len(heads)
        for o in new:
            bpy.data.objects.remove(o, do_unlink=True)
        self.tall = self.head("DEF-thigh.L")[:, 2].mean()
        self.down = {}
        for part, bone in (("hand", "DEF-front_toe."), ("pad", "DEF-toe.")):
            for side in "LR":
                self.down[part, side] = int(np.argmax(self.middle(bone + side)[:, 1])) / self.n
        # Where in the stride each lets go of the floor.
        self.duty = {p: ((int(np.argmin(self.middle(b + "L")[:, 1])) / self.n - self.down[p, "L"]) % 1.0) for p, b in (("hand", "DEF-front_toe."), ("pad", "DEF-toe."))}

    def head(self, bone):
        return self.h[:, self.index[bone]]

    def middle(self, bone):
        i = self.index[bone]
        return (self.h[:, i] + self.t[:, i]) / 2

    def pitch(self, bone):
        i = self.index[bone]
        d = self.t[:, i] - self.h[:, i]
        return np.degrees(np.unwrap(np.arctan2(d[:, 2], d[:, 1])))

    def at(self, values, phase, harmonics=5):
        """A curve of the stride at any phase of it."""
        f = np.fft.rfft(values) / self.n
        v = f[0].real
        for k in range(1, min(harmonics, self.n // 2) + 1):
            v += 2 * (f[k] * np.exp(2j * np.pi * k * phase)).real
        return v


# When each foot comes down, as a part of the stride: left hind, left fore, right hind, right fore.
BEATS = {("pad", "L"): 0.0, ("hand", "L"): 0.23, ("pad", "R"): 0.5, ("hand", "R"): 0.73}
DUTY = 0.69
STRIDE_FRAMES = 52
REACH = 0.60        # metres that a foot passes under the body while it is down


def smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * x * (x * (6 * x - 15) + 10)


def stalk(beast, dog):
    size = (beast.p0["Thigh.L"][2] - 0.15) / dog.tall
    base = beast.stalking()
    low = {("hand", s): dog.middle("DEF-front_toe." + s)[:, 2].min() for s in "LR"}
    low.update({("pad", s): dog.middle("DEF-toe." + s)[:, 2].min() for s in "LR"})
    lowest = {}
    states = []
    for f in range(STRIDE_FRAMES + 1):
        t = f / STRIDE_FRAMES
        s = dict(base)
        for (part, side), beat in BEATS.items():
            phase = (t - beat) % 1.0
            down = phase < DUTY
            duty = dog.duty[part]
            # The same moment of the dog's own step, which is shorter on the ground.
            u = phase / DUTY if down else (phase - DUTY) / (1 - DUTY)
            theirs = u * duty if down else duty + u * (1 - duty)
            own = (theirs + dog.down[part, side]) % 1.0
            toe = ("DEF-front_toe." if part == "hand" else "DEF-toe.") + side
            path = dog.middle(toe)
            if down:
                along = 0.5 - u
                lift = 0.0
            else:
                # Off slowly, over quickly, and held for a moment above where it is going to be put.
                along = -0.5 + (0.80 * smooth(u / 0.72) + 0.20 * smooth((u - 0.45) / 0.55))
                lift = max(0.0, dog.at(path[:, 2], own) - low[part, side]) * size * (1.55 if part == "hand" else 1.25)
                lift *= smooth(u / 0.18) * smooth((1 - u) / 0.22)
                lift += (0.035 if part == "hand" else 0.02) * math.sin(math.pi * u) ** 2
            home = base[f"{part}.{side}.y"] + (-0.10 if part == "hand" else 0.16)
            s[f"{part}.{side}.y"] = home + REACH * along
            s[f"{part}.{side}.z"] = base[f"{part}.{side}.z"] + lift
            # Set down in front of the body and drawn in under it: a heavy animal walks on a narrow track.
            s[f"{part}.{side}.x"] = SIDES[side] * (abs(base[f"{part}.{side}.x"]) + (0.0 if down else 0.03 * math.sin(math.pi * u)))
            peel = smooth((u - 0.80) / 0.20) if down else 1 - smooth(u / 0.62)
            if part == "hand":
                s[f"hand.{side}.pitch"] = -48 * peel + (0 if down else 14 * smooth((u - 0.55) / 0.25) * smooth((1 - u) / 0.2))
                s[f"hand.{side}.z"] += 0.012 * peel
                s[f"hand.{side}.yaw"] = -SIDES[side] * (4 + 6 * peel)
                s[f"curl.{side}"] = 0 if down else 34 * smooth(u / 0.3) * smooth((0.88 - u) / 0.4) - 9 * smooth((u - 0.7) / 0.25) * smooth((1 - u) / 0.12)
                s[f"splay.{side}"] = (9 * smooth(u / 0.12) * (1 - peel)) if down else 9 * smooth((u - 0.75) / 0.25)
                # The blade rides up as the weight comes on it and goes forward with the hand.
                blade = dog.head("DEF-front_thigh." + side)
                s[f"blade.{side}.z"] = 0.052 * (math.sin(math.pi * u) ** 1.4 if down else -0.35 * math.sin(math.pi * u))
                s[f"blade.{side}.y"] = (dog.at(blade[:, 1], own) - blade[:, 1].mean()) * size * 0.75
            else:
                s[f"pad.{side}.pitch"] = -52 * peel + (0 if down else 10 * smooth((u - 0.6) / 0.3) * smooth((1 - u) / 0.15))
                shank = dog.pitch("DEF-foot." + side)
                lean = dog.at(shank, own) - shank[: dog.n].mean()
                s[f"hock.{side}.pitch"] = max(-55.0, min(28.0, lean * 0.55)) - 4
                s[f"pad.{side}.yaw"] = -SIDES[side] * 5
                s[f"claw.{side}"] = 0 if down else 22 * math.sin(math.pi * u)
        # The hindquarters go by the hind feet, the chest by the hands, as in the dog.
        hind = (t - BEATS["pad", "L"] + dog.down["pad", "L"]) % 1.0
        fore = (t - BEATS["hand", "L"] + dog.down["hand", "L"]) % 1.0
        rump, ribs = dog.head("DEF-spine.004"), dog.head("DEF-spine.008")
        s["z"] += (dog.at(rump[:, 2], hind, 2) - rump[:, 2].mean()) * size * 0.42
        s["x"] += (dog.at(rump[:, 0], hind, 1) - rump[:, 0].mean()) * size * 1.6
        l, r = dog.head("DEF-thigh.L"), dog.head("DEF-thigh.R")
        apart = abs((l - r)[:, 0].mean())
        s["Hips.roll"] = math.degrees(math.atan2(dog.at((l - r)[:, 2], hind, 2), apart)) * 0.45
        s["Hips.yaw"] = -math.degrees(math.atan2(dog.at((l - r)[:, 1], hind, 2), apart)) * 0.9 + 5.0 * math.cos(2 * math.pi * (hind - 0.5))
        bob = (dog.at(ribs[:, 2], fore, 2) - ribs[:, 2].mean()) * size
        s["Spine2.pitch"] += math.degrees(bob * 0.9 / 0.45)
        wave = 2 * math.pi * (fore - 0.5)
        s["Spine1.yaw"], s["Spine1.roll"] = s["Hips.yaw"] * 0.35, s["Hips.roll"] * 0.5
        s["Spine2.yaw"] = -3.0 * math.cos(wave + 0.5)
        s["Spine3.yaw"] = -5.0 * math.cos(wave)
        s["Spine2.roll"], s["Spine3.roll"] = 2.0 * math.sin(wave), 4.5 * math.sin(wave)
        # The head is carried level and straight through all of it.
        s["Neck1.yaw"], s["Neck2.yaw"], s["Head.yaw"] = 2.4 * math.cos(wave - 0.5), 3.2 * math.cos(wave - 0.8), 1.2 * math.cos(wave - 1.2)
        s["Neck1.pitch"] += -math.degrees(bob * 0.8 / 0.5) + 1.2 * math.sin(2 * wave)
        s["Head.pitch"] += 1.6 * math.sin(2 * wave + 1.0)
        s["jaw"] = -13 + 2.0 * math.sin(2 * math.pi * t)
        states.append(s)
    return states


# ---------------------------------------------------------------- the acts

def played(poses, seconds, lag=None):
    """Between key poses [(second, changes)], each part easing in its own time: what is further from the hips comes later."""
    whole = []
    state = dict(poses[0][1])
    for at, change in poses:
        state = {**state, **change}
        whole.append((at, state))
    frames = []
    for f in range(int(round(seconds * FPS)) + 1):
        t = f / FPS
        s = {}
        for k in whole[0][1]:
            late = lag(k) if lag else 0.0
            v = whole[0][1][k]
            for (t0, a), (t1, b) in zip(whole, whole[1:]):
                v = a[k] + (b[k] - a[k]) * smooth((t - late - t0) / max(1e-3, t1 - t0))
                if t - late < t1:
                    break
            s[k] = v
        frames.append(s)
    return frames


def breathing(states, every, amount=1.0, loop=False):
    """Slow breaths on top: the ribs rise, the neck gives, the jaw follows. every: seconds to a breath."""
    span = (len(states) - 1) / FPS
    beat = span / max(1, round(span / every)) if loop else every
    for f, s in enumerate(states):
        b = 2 * math.pi * f / FPS / beat
        s["Spine2.pitch"] += 1.1 * amount * math.sin(b)
        s["Spine3.pitch"] += 0.8 * amount * math.sin(b - 0.3)
        s["Neck1.pitch"] -= 1.6 * amount * math.sin(b - 0.5)
        s["jaw"] += 1.8 * amount * math.sin(b - 0.9)
        for side in "LR":
            s[f"blade.{side}.z"] += 0.006 * amount * math.sin(b)
    return states


def loom(beast):
    s = beast.stalking()
    low = dict(s)
    low.update({"y": -0.10, "z": -0.30, "Hips.pitch": 6.0, "Spine1.pitch": 2.0, "Spine2.pitch": -4.0, "Spine3.pitch": -8.0, "Neck1.pitch": -4.0, "Neck2.pitch": 6.0,
                "Head.pitch": 18.0, "pad.L.y": s["pad.L.y"] + 0.24, "pad.R.y": s["pad.R.y"] + 0.12, "pad.L.x": -0.24, "pad.R.x": 0.24, "hock.L.pitch": -8.0, "hock.R.pitch": -6.0})
    # The weight goes back over the hind feet before anything goes up.
    gather = {"y": -0.20, "z": -0.33, "Hips.pitch": 16.0, "Spine1.pitch": 10.0, "blade.L.z": 0.04, "blade.R.z": 0.04, "Head.pitch": 14.0}
    first = {"y": -0.06, "z": -0.10, "Hips.pitch": 46.0, "Spine1.pitch": 44.0, "Spine2.pitch": 34.0, "Spine3.pitch": 22.0, "Neck1.pitch": 6.0, "Neck2.pitch": 2.0, "Head.pitch": 4.0,
             "hand.R.x": 0.23, "hand.R.y": 0.30, "hand.R.z": 1.03, "hand.R.pitch": -8.0, "curl.R": 26.0, "splay.R": 12.0,
             "hand.L.x": -0.22, "hand.L.y": 0.16, "hand.L.z": 0.42, "hand.L.pitch": -40.0, "curl.L": 30.0}
    up = {"y": 0.02, "z": 0.02, "Hips.pitch": 58.0, "Spine1.pitch": 55.0, "Spine2.pitch": 44.0, "Spine3.pitch": 26.0, "Neck1.pitch": 2.0, "Neck2.pitch": -10.0, "Head.pitch": -8.0,
          "hand.L.x": -0.24, "hand.L.y": 0.33, "hand.L.z": 1.03, "hand.L.pitch": -8.0, "curl.L": 26.0, "splay.L": 12.0, "blade.L.z": 0.05, "blade.R.z": 0.03}
    over = {"y": 0.07, "z": 0.0, "Hips.pitch": 54.0, "Spine1.pitch": 50.0, "Spine2.pitch": 36.0, "Spine3.pitch": 14.0, "Neck1.pitch": -10.0, "Neck2.pitch": -16.0, "Head.pitch": -4.0,
            "jaw": -4.0, "Head.roll": 9.0, "blade.L.z": 0.07, "blade.R.z": 0.06}
    order = {"Hips": 0.0, "Spine1": 0.04, "Spine2": 0.08, "Spine3": 0.12, "Neck1": 0.17, "Neck2": 0.22, "Head": 0.27, "jaw": 0.3, "curl": 0.1}
    states = played([(0.0, low), (0.35, gather), (1.05, first), (1.75, up), (2.9, over)], 5.0, lambda k: order.get(k.split(".")[0], 0.0))
    return breathing(states, 1.9, 1.2)


def strike(beast, from_state):
    back = {"y": from_state["y"] - 0.05, "Neck1.pitch": from_state["Neck1.pitch"] + 26, "Neck2.pitch": from_state["Neck2.pitch"] + 12, "Head.pitch": from_state["Head.pitch"] - 6, "jaw": 14.0,
            "Spine3.pitch": from_state["Spine3.pitch"] + 8}
    into = {"y": from_state["y"] + 0.14, "Neck1.pitch": from_state["Neck1.pitch"] - 10, "Neck2.pitch": from_state["Neck2.pitch"] + 4, "Head.pitch": from_state["Head.pitch"] + 6, "jaw": 52.0,
            "Spine3.pitch": from_state["Spine3.pitch"] - 10, "Head.roll": 24.0}
    shut = {"jaw": -16.0, "Head.roll": 34.0, "y": from_state["y"] + 0.16}
    return played([(0.0, from_state), (0.16, back), (0.33, into), (0.42, shut), (0.7, {"Head.pitch": from_state["Head.pitch"] - 4})], 0.7)


# ---------------------------------------------------------------- what it does in the chamber and in the halls

def poised(beast):
    """As it stands in its own idle (939_Idle), so that a foot hardly has to move to go over into one of these."""
    s = beast.stand()
    s.update({"Spine3.pitch": -3.0, "Neck1.pitch": -8.0, "Head.pitch": 4.0, "jaw": -26.0})
    for side, hand, toe in (("L", (0.38, 0.22), (0.19, -0.72)), ("R", (0.30, 0.61), (0.20, -0.33))):
        s[f"hand.{side}.x"], s[f"hand.{side}.y"] = SIDES[side] * hand[0], hand[1]
        s[f"pad.{side}.x"] = SIDES[side] * toe[0]
        s[f"pad.{side}.y"] += toe[1] - float(beast.p0["Toe2_1." + side][1])
        s[f"hand.{side}.yaw"] = -SIDES[side] * 6
    return s


# What is nearer to the hips goes first.
AFTER = {"Hips": 0.0, "z": 0.0, "Spine1": 0.03, "Spine2": 0.06, "Spine3": 0.09, "Neck1": 0.13, "Neck2": 0.18, "Head": 0.23, "jaw": 0.26, "curl": 0.06}


def acted(poses, seconds):
    return played(poses + [(seconds, poses[0][1])], seconds, lambda k: AFTER.get(k.split(".")[0], 0.0) if seconds > 1 else 0.0)


def during(states, start, end, ease=0.35):
    """(state, second, how much) for the part of an act between two moments."""
    for f, s in enumerate(states):
        t = f / FPS
        yield s, t, smooth((t - start) / ease) * smooth((end - t) / ease)


def scent(beast):
    """Its nose to the floor, from side to side, in short breaths. What it finds it lifts its head to."""
    s = poised(beast)
    low = {"z": -0.10, "Hips.pitch": -5.0, "Spine1.pitch": -4.0, "Spine2.pitch": -4.0, "Spine3.pitch": -12.0, "Neck1.pitch": -40.0, "Neck2.pitch": -30.0, "Head.pitch": -10.0,
           "Neck1.yaw": 12.0, "Neck2.yaw": 12.0, "Head.yaw": 10.0, "x": 0.02, "jaw": -29.0}
    other = {"Neck1.yaw": -14.0, "Neck2.yaw": -14.0, "Head.yaw": -12.0, "Spine3.yaw": -5.0, "x": -0.03, "Neck1.pitch": -36.0}
    back = {"Neck1.yaw": 4.0, "Neck2.yaw": 6.0, "Head.yaw": 4.0, "Spine3.yaw": 0.0, "x": 0.0, "Neck1.pitch": -41.0}
    found = {"z": -0.02, "Hips.pitch": 0.0, "Spine1.pitch": 0.0, "Spine2.pitch": 0.0, "Spine3.pitch": -2.0, "Neck1.pitch": 10.0, "Neck2.pitch": 12.0, "Head.pitch": 8.0, "jaw": -14.0}
    states = acted([(0.0, s), (0.85, low), (1.9, other), (2.7, back), (3.5, found), (3.9, {})], 4.7)
    for now, t, much in during(states, 0.7, 2.9):
        sniff = max(0.0, math.sin(2 * math.pi * 2.7 * t)) ** 2 * much
        now["Head.pitch"] += 3.5 * sniff
        now["Neck2.pitch"] -= 1.6 * sniff
        now["jaw"] += 6.0 * sniff
        now["Spine3.pitch"] += 1.0 * sniff
    return breathing(states, 2.3, 0.6)


def listen(beast):
    """A hand comes off the floor and stays there while it works out where that was, one ear at a time."""
    s = poised(beast)
    up = {"z": 0.01, "Hips.pitch": 3.0, "Spine3.pitch": 5.0, "Neck1.pitch": 34.0, "Neck2.pitch": 24.0, "Head.pitch": 2.0, "Neck1.yaw": 10.0, "Neck2.yaw": 12.0, "Head.yaw": 8.0, "Head.roll": 6.0,
          "jaw": -31.0, "hand.R.y": 0.50, "hand.R.z": s["hand.R.z"] + 0.17, "hand.R.pitch": -34.0, "curl.R": 26.0, "x": 0.03, "blade.R.z": 0.03}
    round_ = {"Neck1.yaw": -9.0, "Neck2.yaw": -14.0, "Head.yaw": -13.0, "Head.roll": -11.0, "Neck1.pitch": 29.0}
    down = {"hand.R.y": s["hand.R.y"], "hand.R.z": s["hand.R.z"], "hand.R.pitch": 0.0, "curl.R": 0.0, "x": 0.0, "blade.R.z": 0.0}
    states = acted([(0.0, s), (0.65, up), (2.1, {}), (2.5, round_), (3.6, {}), (4.1, down)], 4.9)
    return breathing(states, 2.6, 0.45)


def call(beast):
    """The voice is not its own: it is pressed out from far down, and the neck gives with it."""
    s = poised(beast)
    gather = {"z": -0.05, "y": -0.03, "Spine3.pitch": 2.0, "Neck1.pitch": 8.0, "Neck2.pitch": -8.0, "Head.pitch": -4.0, "jaw": -28.0, "blade.L.z": 0.03, "blade.R.z": 0.03}
    out = {"z": -0.02, "y": 0.05, "Spine3.pitch": 4.0, "Neck1.pitch": 12.0, "Neck2.pitch": 24.0, "Head.pitch": 14.0, "jaw": -13.0, "Head.roll": 5.0}
    states = acted([(0.0, s), (0.55, gather), (1.0, out), (2.9, {"Head.roll": -5.0})], 3.9)
    for now, t, much in during(states, 0.9, 3.0, 0.2):
        beat = math.sin(2 * math.pi * 2.9 * t) * (0.6 + 0.4 * math.sin(2 * math.pi * 0.77 * t))
        now["Neck1.pitch"] += 2.0 * beat * much
        now["Neck2.pitch"] -= 3.0 * beat * much
        now["Head.pitch"] += 2.5 * beat * much
        now["jaw"] += 9.0 * beat * much
        now["Spine3.pitch"] += 0.8 * beat * much
    return states


def huddle(beast):
    """Cold: it draws itself together over what is left of its warmth, and shakes."""
    s = poised(beast)
    small = {"z": -0.30, "y": -0.02, "Hips.pitch": 7.0, "Spine1.pitch": 4.0, "Spine2.pitch": -8.0, "Spine3.pitch": -18.0, "Neck1.pitch": -42.0, "Neck2.pitch": -30.0, "Head.pitch": -14.0,
             "Neck1.yaw": 8.0, "Neck2.yaw": 14.0, "Head.yaw": 12.0, "jaw": -30.0, "hand.L.x": -0.24 if s["hand.L.x"] < 0 else 0.24, "hand.L.y": 0.20, "hand.R.x": 0.22 if s["hand.R.x"] > 0 else -0.22, "hand.R.y": 0.38,
             "curl.L": 14.0, "curl.R": 14.0, "pad.L.y": s["pad.L.y"] + 0.22, "blade.L.z": 0.05, "blade.R.z": 0.05}
    states = acted([(0.0, s), (1.0, small), (4.3, {"Neck2.yaw": 9.0})], 5.4)
    for now, t, much in during(states, 0.5, 4.6, 0.6):
        # It comes in fits.
        fit = much * (0.45 + 0.55 * max(0.0, math.sin(2 * math.pi * 0.55 * t)))
        for k, size, rate, late in (("Spine2.roll", 0.9, 9.2, 0.0), ("Spine3.roll", 1.5, 9.2, 0.7), ("Neck1.roll", 1.8, 10.1, 1.3), ("Head.roll", 2.6, 10.1, 2.0), ("Hips.roll", 0.6, 9.2, 0.4)):
            now[k] += size * fit * math.sin(2 * math.pi * rate * t + late)
    return breathing(states, 1.5, 0.7)


def pant(beast):
    """Heat: it stands wide and low, its mouth hangs open and its ribs go."""
    s = poised(beast)
    wide = {"z": -0.13, "Hips.pitch": -2.0, "Spine3.pitch": -8.0, "Neck1.pitch": -24.0, "Neck2.pitch": -18.0, "Head.pitch": -8.0, "jaw": -7.0,
            "hand.L.x": s["hand.L.x"] * 1.16, "hand.R.x": s["hand.R.x"] * 1.24, "Neck1.yaw": 4.0, "Head.roll": 6.0}
    states = acted([(0.0, s), (0.8, wide), (2.4, {"Head.roll": -6.0, "Neck1.yaw": -5.0, "Neck1.pitch": -28.0}), (4.0, {"Head.roll": 2.0, "Neck1.yaw": 0.0})], 5.0)
    for now, t, much in during(states, 0.6, 4.3):
        b = 2 * math.pi * 2.3 * t
        now["Spine2.pitch"] += 1.5 * much * math.sin(b)
        now["Spine3.pitch"] += 1.6 * much * math.sin(b - 0.4)
        now["Neck1.pitch"] -= 2.6 * much * math.sin(b - 0.7)
        now["Head.pitch"] += 2.2 * much * math.sin(b - 1.1)
        now["jaw"] += 5.0 * much * math.sin(b - 1.0)
        now["z"] += 0.006 * much * math.sin(b)
    return states


# The ceiling of a control room. Nothing else is taken for granted: the game looks for a piece of it that is free.
CEILING = 2.60


def ambush(beast):
    """Flat against the ceiling with its limbs spread, as a gecko holds on: whoever sees it has to see what it hangs by."""
    s = beast.stand()
    for n in AXIS:
        s[n + ".roll"] = 180.0
    hips = beast.p0["Hips"]
    s.update({"y": -0.52 - hips[1], "z": CEILING - 0.37 - hips[2], "jaw": -30.0,
              "Hips.pitch": 3.0, "Spine1.pitch": 3.0, "Spine2.pitch": -2.0, "Spine3.pitch": -8.0, "Neck1.pitch": -24.0, "Neck2.pitch": -44.0, "Head.pitch": -36.0,
              # Its elbows and knees stand off from the ceiling, as a lizard's do from the ground.
              "elbow.out": -1.0, "elbow.y": -0.55, "elbow.z": -0.75, "knee.out": -1.0, "knee.y": 0.30, "knee.z": -0.70, "blade.out": 0.02})
    thick = 0.03
    # It lies on its back in the air: its left is where the right was. No two of its limbs are held alike.
    for side, out, foot, hand in (("L", 1.0, (0.56, -0.98), (0.60, 0.46)), ("R", -1.0, (0.60, -0.66), (0.54, 0.22))):
        s.update({f"pad.{side}.x": out * foot[0], f"pad.{side}.y": foot[1], f"pad.{side}.z": CEILING - thick, f"pad.{side}.roll": 180.0, f"pad.{side}.yaw": out * -52.0,
                  f"hock.{side}.pitch": 10.0, f"claw.{side}": -6.0, f"splay.{side}": 16.0,
                  f"hand.{side}.x": out * hand[0], f"hand.{side}.y": hand[1], f"hand.{side}.z": CEILING - thick, f"hand.{side}.roll": 180.0, f"hand.{side}.yaw": out * -34.0, f"curl.{side}": -4.0})
    # It has been there for a long time, and listens now to this side and now to that. Then somebody is coming.
    turned = {"Neck1.yaw": 8.0, "Neck2.yaw": 16.0, "Head.yaw": 22.0, "Head.roll": 166.0}
    heard = {"Neck1.yaw": -3.0, "Neck2.yaw": -5.0, "Head.yaw": -6.0, "Head.roll": 186.0, "Neck1.pitch": -12.0, "Neck2.pitch": -22.0, "Head.pitch": -22.0}
    lower = {"Spine3.pitch": -16.0, "Neck1.pitch": -40.0, "Neck2.pitch": -50.0, "Head.pitch": -20.0, "Head.yaw": 0.0, "Head.roll": 180.0, "Neck1.yaw": 0.0, "Neck2.yaw": 0.0, "blade.L.z": 0.04, "blade.R.z": 0.04}
    order = {"Neck1": 0.05, "Neck2": 0.12, "Head": 0.2, "jaw": 0.3}
    states = played([(0.0, s), (1.6, {}), (3.2, turned), (5.0, {}), (5.6, heard), (7.7, {}), (9.0, lower)], 9.6, lambda k: order.get(k.split(".")[0], 0.0))
    # It goes to meet them: one limb at a time lets go, reaches on and takes hold again, and the body is drawn after them.
    for part, side, begins in CREEPS:
        for f, now in enumerate(states):
            u = (f / FPS - begins) / CREEP
            on, up = smooth(u), math.sin(math.pi * min(max(u, 0.0), 1.0))
            now[f"{part}.{side}.y"] += 0.24 * on
            now[f"{part}.{side}.z"] -= (0.10 if part == "hand" else 0.07) * up
            # Its palm peels off, and the claws are hooked while it is in the air.
            now[f"{part}.{side}.pitch"] -= 34.0 * up * (1 - on)
            now[f"{'curl' if part == 'hand' else 'claw'}.{side}"] += 26.0 * up
    for f, now in enumerate(states):
        t = f / FPS
        now["y"] += sum(0.06 * smooth((t - begins - 0.12) / 0.55) for _, _, begins in CREEPS)
        sway = sum((1.0 if side == "L" else -1.0) * math.sin(math.pi * min(max((t - begins) / 0.8, 0.0), 1.0)) for _, side, begins in CREEPS)
        now["x"] += -0.025 * sway
        now["Spine2.yaw"] += 4.0 * sway
        now["Hips.yaw"] -= 3.0 * sway
    return breathing(states, 3.1, 0.9)


# Which limb lets go when, and how long it is in the air (Ending939.Creeps has the same moments, for their sound).
CREEPS = (("hand", "R", 5.95), ("pad", "L", 6.45), ("hand", "L", 7.00), ("pad", "R", 7.50))
CREEP = 0.42


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    rig, skin, baked, ordered, parents, rest = bake.build("939")
    beast = Beast(ordered, parents, rest)
    seat = loom(beast)
    for name, states in (("Loom", seat), ("Strike", strike(beast, seat[-1])), ("Ambush", ambush(beast)),
                         ("Scent", scent(beast)), ("Listen", listen(beast)), ("Call", call(beast)), ("Huddle", huddle(beast)), ("Pant", pant(beast))):
        baked.append((name, bake.write_take(rig, name, ordered, beast.keys(states), len(states)), len(states)))
        print(f"BAKE act {name}: {len(states)} frames")
    if len(args) > 2:
        states = stalk(beast, Dog(args[1]))
        walk = [("Stalk", bake.write_take(rig, "Stalk", ordered, beast.keys(states), len(states)), len(states))]
        print(f"BAKE walk Stalk: {len(states)} frames, {REACH / DUTY / (STRIDE_FRAMES / FPS):.3f} m/s")
        bake.export(rig, None, walk, args[2])
        for track in list(rig.animation_data.nla_tracks):
            rig.animation_data.nla_tracks.remove(track)
    bake.export(rig, skin, baked, args[0])


main()
