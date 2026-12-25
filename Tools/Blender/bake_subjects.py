"""Bakes the subjects' authoring rigs into clean game rigs with their animation clips.

The .blend files of the SCP Unity asset pack (credits: Assets/_Project/Models/ANIMATION_CREDITS.md) drive their bones with
IK, stretch and roll constraints, and hang the feet from the foot controls instead of from the shins. None of that
survives an export, and Unity cannot build a humanoid avatar from it. This script keeps only the bones that deform the
mesh, hangs each from the bone it should follow, evaluates every constraint frame by frame and writes the result as
plain keys, one take per clip, in metres, standing on the origin and facing +Z in Unity.

    blender -b --factory-startup "<subject>.blend" --python Tools/Blender/bake_subjects.py -- <049|106|650|939> <out.fbx>

SCP-939's rig is for its ending (BeastBuilder in the Unity project): its hands and feet hang from its limbs here, so that
they can be planted by inverse kinematics, and each of the spines on its back has a bone of its own (Spine_01 at the
head to the last at the hips), so that they can lie flat and rise. bake_939_motion.py makes new motion on the same rig.

The import settings (humanoid avatar, loops, clip masks) are set by SubjectAnimationBuilder in the Unity project.
"""

import math
import sys

import bpy
from mathutils import Matrix, Vector

# clip name: (source action, first frame, last frame, step). Frames default to the whole action.
SUBJECTS = {
    "049": {
        "armature": "Armature",
        "mesh": "SCP049_pants",
        "height": 1.95,
        "clips": {
            "TPose": ("049_TPose",),
            "Idle": ("049_Idle2",),
            "Walking": ("049_Walking",),
            "Examine": ("049_Test", 48, 236),
            "Beckon": ("049_Test", 240, 344),
            "BackTurned": ("049_Reveal", 1, 238),
            "Reveal": ("049_Reveal", 238, 470),
            "TouchBeak": ("049_Reveal", 440, 838),
        },
    },
    "106": {
        "armature": "106_Rig",
        "mesh": "SCP106_body",
        "height": 1.85,
        "clips": {
            "TPose": ("106_TPose",),
            "Idle": ("106_Idle",),
            "IdleOld": ("106_IdleOld",),
            "Walking": ("106_Walking",),
            "Shamble": ("106_TestWalk1",),
            "Creep": ("106_TestWalk2",),
            "Attack": ("106_Attack",),
            "Spit": ("106_Projectile",),
            "SpitLong": ("106_Projectile2",),
            "FloorDespawn": ("106_FloorDespawn",),
            "FloorEmerge": ("106_FloorEmerge",),
            "FloorEmergeSlow": ("106_FloorEmerge2",),
            "WallEmerge": ("106_WallEmerge",),
            "ShockDespawn": ("106_ShockDespawn",),
            "LookLeft": ("106_LookL",),
            "LookRight": ("106_LookR",),
            "LookUp": ("106_LookU",),
            "LookDown": ("106_LookD",),
        },
    },
    "650": {
        "armature": "Armature",
        "mesh": "650",
        "height": 1.67,
        "clips": {"Default": ("Default",), **{f"Pose{i:02}": (f"Pose {i}",) for i in range(1, 15)}},
    },
    "939": {
        "armature": "939_Rig",
        "mesh": "939Ob",
        # As large as it stands in its chamber, spines and all.
        "scale": 0.9,
        "spines": "scp939_spikes",
        "clips": {
            "TPose": ("939_TPose",),
            "Idle": ("939_Idle",),
            "Walking": ("939_Walking",),
            "Listen": ("939_HearSound",),
            "Call": ("939_Vocalize",),
            "Attack1": ("939_Attack1",),
        },
    },
}


def evaluated_pose(armature):
    """Every bone's matrix in world space, with constraints applied."""
    graph = bpy.context.evaluated_depsgraph_get()
    rig = armature.evaluated_get(graph)
    return {b.name: rig.matrix_world @ b.matrix for b in rig.pose.bones}


def play(armature, action):
    armature.animation_data_create()
    armature.animation_data.action = action
    slots = getattr(action, "slots", None)
    if slots:
        wanted = [s for s in slots if s.target_id_type in ("OBJECT", "UNSPECIFIED")]
        armature.animation_data.action_slot = (wanted or list(slots))[0]


def weighted_bones(mesh):
    names = {g.index: g.name for g in mesh.vertex_groups}
    used = set()
    for v in mesh.data.vertices:
        used.update(names[g.group] for g in v.groups if g.weight > 1e-4 and g.group in names)
    return used


def game_parent(bone, kept):
    """The kept bone this one should follow: its nearest kept ancestor, except feet and hands, which follow the limb."""
    for end, limb in (("Foot.", "Shin."), ("FootPad.", "Foot."), ("Hand.", "DownArm.")):
        if bone.name.startswith(end) and limb + bone.name.split(".")[1] in kept:
            return limb + bone.name.split(".")[1]
    parent = bone.parent
    while parent and parent.name not in kept:
        parent = parent.parent
    return parent.name if parent else None


def spines(body, material):
    """The loose spikes along the middle of the back, from the head to the hips: (its vertices, root, tip, bone)."""
    mesh = body.data
    wanted = [i for i, m in enumerate(mesh.materials) if m and m.name == material]
    leader = list(range(len(mesh.vertices)))

    def lead(i):
        while leader[i] != i:
            leader[i] = leader[leader[i]]
            i = leader[i]
        return i

    for polygon in mesh.polygons:
        for v in polygon.vertices[1:]:
            leader[lead(v)] = lead(polygon.vertices[0])
    pieces = {}
    for polygon in mesh.polygons:
        if polygon.material_index in wanted:
            pieces.setdefault(lead(polygon.vertices[0]), set()).update(polygon.vertices)
    names = {g.index: g.name for g in body.vertex_groups}
    found = []
    for piece in pieces.values():
        at = {i: body.matrix_world @ mesh.vertices[i].co for i in piece}
        weights = {}
        for i in piece:
            for g in mesh.vertices[i].groups:
                weights[names.get(g.group)] = weights.get(names.get(g.group), 0) + g.weight
        bone = max(weights, key=weights.get)
        if max(abs(p.x) for p in at.values()) > 0.02 or "Teeth" in bone:
            continue
        # A spike narrows: its root is the end with the wide rings, which is the one nearer to the body.
        tip = max(at.values(), key=lambda p: p.z + p.y * 0.2)
        root = max(at.values(), key=lambda p: (p - tip).length)
        found.append((sorted(piece), root, tip, bone))
    return sorted(found, key=lambda f: f[1].y)


def build(subject):
    """Makes the game rig and its takes in the open .blend. Returns the rig, its skin, and what its bones are."""
    spec = SUBJECTS[subject]
    source = bpy.data.objects[spec["armature"]]
    body = bpy.data.objects[spec["mesh"]]
    scene = bpy.context.scene

    # The rest pose: nothing playing, bones where the mesh was bound.
    used = weighted_bones(body)
    bones = source.data.bones
    kept = [b.name for b in bones if b.name in used and b.name in {x.name for x in bones}]
    if subject != "650":
        kept = [n for n in kept if n not in ("EyeTargetController",)]
        for extra in ("Hips", "Spine1", "Spine2", "Neck", "Head", "Jaw"):
            if extra not in kept and extra in bones:
                kept.append(extra)
    order = [b.name for b in bones if b.name in kept]
    parents = {n: game_parent(bones[n], set(kept)) for n in order}
    # A parent must be written before its children (feet come before nothing they need, but shins may come later).
    ordered, left = [], list(order)
    while left:
        for name in list(left):
            if parents[name] is None or parents[name] in ordered:
                ordered.append(name)
                left.remove(name)

    world = [body.matrix_world @ v.co for v in body.data.vertices]
    floor = min(v.z for v in world)
    tall = max(v.z for v in world) - floor
    scale = spec["scale"] if "scale" in spec else spec["height"] / tall
    print(f"BAKE {subject}: {len(ordered)} bones, {tall:.3f} tall, scale {scale:.4f}, floor {floor:.4f}")
    # The rigs face Blender's -Y. Turned round, they face +Z in Unity, as a humanoid avatar has to.
    to_game = Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Scale(scale, 4) @ Matrix.Translation((0, 0, -floor))

    def game_matrix(m):
        """A world matrix in metres on the floor, without the uniform scale leaking into the bone's own scale."""
        m = to_game @ m
        rot = m.to_3x3() * (1 / scale)
        out4 = rot.to_4x4()
        out4.translation = m.to_translation()
        return out4

    rest = {n: game_matrix(source.matrix_world @ bones[n].matrix_local) for n in ordered}
    lengths = {n: max(0.01, bones[n].length * scale) for n in ordered}
    # A bone for each spine: along it, and turning about its X axis lays it flat.
    spikes = spines(body, spec["spines"]) if "spines" in spec else []
    for i, (_, root, tip, bone) in enumerate(spikes):
        name = f"Spine_{i + 1:02}"
        y = (tip - root).normalized()
        x = Vector((1, 0, 0))
        z = x.cross(y).normalized()
        m = Matrix((y.cross(z), y, z)).transposed().to_4x4()
        m.translation = root
        rest[name] = game_matrix(m)
        lengths[name] = (tip - root).length * scale
        parents[name] = bone
        ordered.append(name)
    fixed = {f"Spine_{i + 1:02}" for i in range(len(spikes))}
    print("BAKE spines:", [(n, parents[n], round(lengths[n], 3)) for n in ordered if n in fixed])

    # The game rig.
    data = bpy.data.armatures.new("Rig")
    rig = bpy.data.objects.new("Rig", data)
    scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    for o in bpy.context.selected_objects:
        o.select_set(False)
    rig.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    made = {}
    for name in ordered:
        bone = data.edit_bones.new(name)
        bone.head = (0, 0, 0)
        bone.tail = (0, lengths[name], 0)
        bone.matrix = rest[name]
        if parents[name]:
            bone.parent = made[parents[name]]
        made[name] = bone
    bpy.ops.object.mode_set(mode="OBJECT")
    # What Blender actually stored (roll is rounded), so the poses below are exact.
    rest = {n: data.bones[n].matrix_local.copy() for n in ordered}

    # The mesh, in metres on the floor, bound to the game rig.
    mesh = body.data.copy()
    mesh.transform(to_game @ body.matrix_world)
    if mesh.shape_keys:
        body_copy = bpy.data.objects.new("tmp", mesh)
        body_copy.shape_key_clear()
    skin = bpy.data.objects.new("Body", mesh)
    scene.collection.objects.link(skin)
    for g in body.vertex_groups:
        skin.vertex_groups.new(name=g.name)
    for i, (piece, *_) in enumerate(spikes):
        for g in skin.vertex_groups:
            g.remove(piece)
        skin.vertex_groups.new(name=f"Spine_{i + 1:02}").add(piece, 1.0, "REPLACE")
    skin.parent = rig
    modifier = skin.modifiers.new("Armature", "ARMATURE")
    modifier.object = rig
    for polygon in mesh.polygons:
        polygon.use_smooth = True

    # Clips.
    offsets = {n: ((rest[parents[n]].inverted() @ rest[n]) if parents[n] else rest[n]).inverted() for n in ordered}
    baked = []
    for clip, cut in spec["clips"].items():
        action = bpy.data.actions.get(cut[0])
        if action is None:
            print("BAKE missing action", cut[0])
            continue
        play(source, action)
        first, last = (cut[1], cut[2]) if len(cut) > 2 else (int(action.frame_range[0]), int(round(action.frame_range[1])))
        keys = {n: ([], [], []) for n in ordered}
        previous = {}
        for frame in range(first, last + 1):
            scene.frame_set(frame)
            pose = evaluated_pose(source)
            now = {n: game_matrix(pose[n]) for n in ordered if n not in fixed}
            for n in fixed:
                now[n] = now[parents[n]] @ rest[parents[n]].inverted() @ rest[n]
            for n in ordered:
                parent = parents[n]
                local = offsets[n] @ (now[parent].inverted() @ now[n] if parent else now[n])
                loc, rot, size = local.decompose()
                if n in previous and previous[n].dot(rot) < 0:
                    rot.negate()
                previous[n] = rot
                keys[n][0].append(loc)
                keys[n][1].append(rot)
                keys[n][2].append(size)

        count = last - first + 1
        out_action = write_take(rig, clip, ordered, keys, count)
        baked.append((clip, out_action, count))
        print(f"BAKE clip {clip}: {cut[0]} {first}-{last}")

    return rig, skin, baked, ordered, parents, rest


def write_take(rig, clip, ordered, keys, count):
    """An action of the rig: for each bone its locations, rotations and sizes, a key a frame."""
    out_action = bpy.data.actions.new(clip)
    out_action.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = out_action
    for n in ordered:
        for path, values, width in (("location", keys[n][0], 3), ("rotation_quaternion", keys[n][1], 4), ("scale", keys[n][2], 3)):
            for index in range(width):
                curve = out_action.fcurve_ensure_for_datablock(rig, f'pose.bones["{n}"].{path}', index=index, group_name=n)
                curve.keyframe_points.add(count)
                flat = []
                for i in range(count):
                    flat += (float(i), values[i][index])
                curve.keyframe_points.foreach_set("co", flat)
                curve.update()
    return out_action


def export(rig, skin, baked, out):
    """Writes the rig, its skin (if any) and the takes to an FBX."""
    scene = bpy.context.scene
    # One NLA strip per clip, so each becomes its own take.
    for bone in rig.pose.bones:
        bone.rotation_mode = "QUATERNION"
    rig.animation_data.action = None
    for clip, action, count in baked:
        track = rig.animation_data.nla_tracks.new()
        track.name = clip
        strip = track.strips.new(clip, 0, action)
        strip.name = clip
        if hasattr(strip, "action_slot") and strip.action_slot is None and action.slots:
            strip.action_slot = action.slots[0]
        track.mute = True

    for o in list(bpy.data.objects):
        o.select_set(False) if o.name in bpy.context.view_layer.objects else None
    rig.select_set(True)
    if skin:
        skin.select_set(True)
    bpy.context.view_layer.objects.active = rig
    scene.frame_set(0)
    for track in rig.animation_data.nla_tracks:
        track.mute = False
        track.is_solo = False
    bpy.ops.export_scene.fbx(
        filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", add_leaf_bones=False,
        use_armature_deform_only=False, mesh_smooth_type="OFF", bake_anim=True, bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.25, path_mode="STRIP")
    print("BAKE wrote", out)


if __name__ == "__main__":
    which, target = sys.argv[sys.argv.index("--") + 1:][:2]
    made_rig, made_skin, takes, *_ = build(which)
    export(made_rig, made_skin, takes, target)
