"""Bakes the subjects' authoring rigs into clean game rigs with their animation clips.

The .blend files of the SCP Unity asset pack (credits: Assets/_Project/Models/ANIMATION_CREDITS.md) drive their bones with
IK, stretch and roll constraints, and hang the feet from the foot controls instead of from the shins. None of that
survives an export, and Unity cannot build a humanoid avatar from it. This script keeps only the bones that deform the
mesh, hangs each from the bone it should follow, evaluates every constraint frame by frame and writes the result as
plain keys, one take per clip, in metres, standing on the origin and facing +Z in Unity.

    blender -b --factory-startup "<subject>.blend" --python Tools/Blender/bake_subjects.py -- <049|106|650> <out.fbx>

The import settings (humanoid avatar, loops, clip masks) are set by SubjectAnimationBuilder in the Unity project.
"""

import math
import sys

import bpy
from mathutils import Matrix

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
    """The kept bone this one should follow: its nearest kept ancestor, except feet, which follow the shin."""
    if bone.name.startswith("Foot."):
        return "Shin." + bone.name.split(".")[1]
    parent = bone.parent
    while parent and parent.name not in kept:
        parent = parent.parent
    return parent.name if parent else None


def main():
    subject, out = sys.argv[sys.argv.index("--") + 1:][:2]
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
            if extra not in kept:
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
    scale = spec["height"] / tall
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
        bone.tail = (0, max(0.01, bones[name].length * scale), 0)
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
            now = {n: game_matrix(pose[n]) for n in ordered}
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

        out_action = bpy.data.actions.new(clip)
        out_action.use_fake_user = True
        rig.animation_data_create()
        rig.animation_data.action = out_action
        count = last - first + 1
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
        baked.append((clip, out_action, count))
        print(f"BAKE clip {clip}: {cut[0]} {first}-{last}")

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


main()
