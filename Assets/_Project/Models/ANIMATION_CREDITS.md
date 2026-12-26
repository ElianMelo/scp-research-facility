# Animation credits

Where the motion of the four subjects comes from, who made it and what its licence asks for. Add a row here whenever a clip from a new source goes in.

| Source | Used for | Licence |
|---|---|---|
| "The 100STYLE Dataset", Ian Mason | Motion capture: the walks and stances of SCP-049, SCP-106 and SCP-049-2 | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| SCP Unity asset pack | Rigs and hand-made animation of SCP-939, SCP-049 and SCP-106 | [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/) |
| "Human Animations", Kevin Iglesias | SCP-049's conversation and some of its reactions | Unity Asset Store EULA |
| "Idle MoCap", Morro Motion | Motion capture: SCP-049 looks about, greets, nods, feels the cold and coughs | Unity Asset Store EULA |
| "Zombie Monster Animations FREE", Kevin Iglesias | SCP-049-2's blow and flinch | Unity Asset Store EULA |
| "German Shepherd 3D Model", RetroStyle Games | A dog's walk, measured for SCP-939's stalk in its ending | Unity Asset Store EULA |
| Not confirmed (see below) | Model, rig and 14 poses of SCP-650 | Not confirmed |

## The 100STYLE Dataset

- Source: https://zenodo.org/records/8127870
- Files: `Mocap/Mocap_100STYLE.fbx`. The takes used are listed in `Mocap/README_100STYLE.txt`.
- Changes: cut into loops, travel and turning removed, seams blended, two of the styles with the head raised, resampled to 30 fps, reduced to a Unity humanoid (`Tools/Blender/bake_mocap.py`).
- The licence asks for credit, a link to the licence and a note of the changes.

## SCP Unity asset pack

Credits as given in the pack's own `README_SCP_Unity_Assets_LICENSE.txt`:

- **SCP-939:** Apocryphos (model), Shadowscale (textures), Shakles (rig and animation)
- **SCP-049:** Aruspice (model, textures), Shakles (rig, animation), PixelPuffin (concept art)
- **SCP-106:** the pack lists three versions and our files don't say which one this is, so credit all of them: Aruspice (model, textures), Apocryphos (model, rig, animation), Shadowscale (textures), Shakles (rig, animation), PixelPuffin (concept art)

`SCP_049_Rigged.fbx`, `SCP_106_Rigged.fbx` and `SCP_939_Rigged.fbx` are adapted from the pack's `.blend` files (`Tools/Blender/bake_subjects.py`; for SCP-939 also `bake_939_motion.py`, which poses Loom, Strike and Ambush). They stay under CC BY-SA 3.0, and so does anything else made from these models.

## Human Animations

The clips may ship inside the game but may not be shared as files. This repository is public, so they are in `Assets/_Licensed/KevinIglesias/`, which git ignores. Without them SCP-049 uses its own takes.

Clips used: Talk01, Talk02, Talk03, Question01, Question02, Reverence01, HeadShake01, Angry01, Angry02, Fear01, Pain01, SkinningTable01_R - Loop.

## Idle MoCap

https://assetstore.unity.com/packages/package/28345. Kept in `Assets/_Licensed/AssetStore/IdleMocap/`, which git ignores. Without it SCP-049 uses its own takes.

Clips used: Looking_Around_Idle_01, Greet_Straight, Nod_Straight, Cold_Idle_01, Cold_Idle_02, Coughing_Idle (the cough only).

## Zombie Monster Animations FREE

https://assetstore.unity.com/packages/package/259680. Kept in `Assets/_Licensed/AssetStore/ZombieAnimations/`, which git ignores.

Clips used: Attack01 and Damage01, on the upper body only. SCP-049-2 walks and stands with 100STYLE's Zombie and LimpLeft takes. Its body is in a pack too (see `../ASSET_CREDITS.md`).

## German Shepherd 3D Model

By RetroStyle Games, Unity Asset Store. Only the walk (`A_Walk`) is used: `Tools/Blender/bake_939_motion.py` measures its limbs and trunk and builds SCP-939's stalk from them. The result, `SCP_939_Stalk.fbx`, is kept in `Assets/_Licensed/Beast/`, which git ignores. Without it SCP-939 uses its own walk in the ending.

## FImpossible Creations

Not clips, but what moves the subjects on top of them: Spine Animator and Look Animator (SCP-939's neck and head in its ending, and its neck in the chamber and the halls) and Legs Animator (the feet of SCP-049, SCP-106 and SCP-049-2), Unity Asset Store EULA (paid; the project's owner has a seat). Kept in `Assets/_Licensed/FImpossible/`, which git ignores. Without them the neck in the ending is moved by simpler code, and the feet by their clips alone. Its limbs, its spines and the line that it walks on are the project's own (`BeastLimb`, `EndingBeast`, `Rail`).

## SCP-650: to confirm

SCP-650 came into the project together with the SCP Unity asset pack, but the pack's credits don't list it. Confirm its author and licence before a release. `SCP_650_Rigged.fbx` is adapted from its `.blend` file.

## For the game's credits screen

> Motion capture: "The 100STYLE Dataset" by Ian Mason, CC BY 4.0, adapted.
> SCP-939, SCP-049 and SCP-106 models, rigs and animation: Apocryphos, Aruspice, Shadowscale, Shakles and PixelPuffin (SCP Unity), CC BY-SA 3.0, adapted.
> Additional animation: Human Animations and Zombie Monster Animations by Kevin Iglesias, Idle MoCap by Morro Motion, German Shepherd by RetroStyle Games.
> Procedural animation: FImpossible Creations.
