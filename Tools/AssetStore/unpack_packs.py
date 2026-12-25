"""
Unpacks the free Asset Store packs the control rooms use into Assets/_Licensed/AssetStore.

    python -I Tools/AssetStore/unpack_packs.py [pack ...]

The packs are under the Asset Store EULA: they may ship inside the game, but their files may not be shared, so
Assets/_Licensed is ignored by git and every copy of the project has to fetch them itself:
  1. Unity > Window > Package Manager > My Assets: download (do not import) the packs listed in PACKS.
     They have to be in your account first; all of them are free on assetstore.unity.com/packages/package/<id>.
  2. Run this script, then Tools > Experiments > Build All in Unity.
Without the packs the generators fall back to the project's own models.

Only models, textures, materials and prefabs are taken: no scripts, shaders or demo scenes. The .meta files come
along, so references inside a pack hold. Textures are scaled down to MAX_TEXTURE (needs Pillow; without it they
are copied as they are and Unity limits them on import).
"""
import io
import os
import re
import sys
import tarfile

try:
    from PIL import Image
except ImportError:
    Image = None

MAX_TEXTURE = 1024
KEEP = {".fbx", ".obj", ".mesh", ".png", ".tga", ".jpg", ".jpeg", ".tif", ".mat", ".prefab", ".wav", ".ogg"}

# folder name: (Asset Store id, package file, the folder inside the package that is dropped, what to skip)
PACKS = {
    "VintageControls": (190538, "MegapolyArt Vintage Control Room", "Megapoly.Art/Vintage Controls", r"/Scenes?/"),
    "RetroElectro": (138631, "Retro Electro Free", "Ex Lumina/Retro Electro Free", r"/Demos/|/Colliders/"),
    "ControlPanel": (309054, "Stylized Control Panel", "ControlPanel", r"panel room|/room|/wall|/floor|Room|Wall|Floor|Ceiling"),
    "ElectricalShield": (118266, "Electrical shield", "", r"Brick|/Scene/|rust_[34]|rust [34]|Rust [34]|Steel"),
    "Keypad": (262151, "Keypad FREE", "Keypad", r"exampleScene|Standard|Fonts|Animations"),
    "Pipes": (215079, "Pipes FREE Collection", "Pipes", r"Overview"),
    "ControlPanels": (122253, "Control Panels Pack", "AssetsStore/Control Panel", r"/Demo/"),
    "OldOffice": (53735, "Old Office Props Free", "", r"example"),
    "SurveillanceCamera": (264577, "Surveillance Camera", "AK Studio Art/Surveillance Camera", r"/Settings/|Indoor"),
    "IndustryProps": (217923, "Industry Props", "PretoriusLab/IndustrialProps", r"/Scenes/|_Height|Pickaxe|Crowbar|Palette|WoodenBox"),
    "RustyProps": (200267, "Sci-Fi Old Rusty Props PBR", "Data/Sci-fi_assets/Sci-Fi Old rusty props PBR", r"/Scenes?/"),
    "Morgue": (65817, "Morgue Room PBR", "Morgue Room PBR", r"/wall/|/floor/|/ceiling/|/Scenes?/|[Ll]ightmap|ReflectionProbe"),
    "Hospital": (80117, "PBR - Hospital Horror Pack Free", "Dnk_Dev/HospitalHorrorPack", r"/Scenes?/|Wall|Floor|Ceiling|Module|Column"),
    "ColdNine": (422962, "Cold Nine FREE Morgue Starter Kit with Surgical Chair and Autopsy Tools",
                 "RetroStyleGames/MorgueHorrorPack", r"/HDRP/|/BRP/|/Scenes?/|tile"),
    "Cured": (336744, "FREE Zombie Male AAB", "ZombieMale_AAB", r"/HDRP/|/Scenes?/|/Shaders/|Terrain|BodyParts|MaskMap|/Prefabs/|/Materials/Zombie"),
    "ZombieAnimations": (259680, "Zombie Monster Animations FREE", "Kevin Iglesias/Zombie Animations", r"/Materials/|/Prefabs/"),
    "IdleMocap": (28345, "Idle MoCap", "Idle MoCap", r"/Materials/|/DemoScene/|\.prefab$"),
}

# Packs seen from close to: SCP-049-2 stands against the glass.
FINE = {"Cured": 2048}


# The clips that Tools/Blender/cut_sounds.py works from: Gamemaster Audio's Pro Sound Collection and Magic and Spell
# Sounds (paid packs), SoundBits' two free ones (64088, 31837), and InspectorJ's free mechanical interface sounds. They
# go to folders Unity does not import; without them the game plays the CC0 recordings in Resources/Sounds.
PRO_SOUND = (r"/(switch_button_push|lever_turn_push_crank_handle|lever_small_winding|metal_small_gear_lever_winding|door_lock_(slide|open|close|turn)"
          r"|metal_door_hatch_close_slam|door_hatch_squeak|metal_low_creaking_ship_structure|metal_scrape_deep_grind_squeak|light_fluorescent_hum_flicker"
          r"|movie_camera_vintage_lever|small_object_close_lid|hum_electric|background_(room_interior_hum|steam_boiler)|wind_cold_howling_haunted"
          r"|voice_monster_roar_growl_groan_distant|cinematic_deep_boom_impact|radio_tv_electronic_static|water_drop_drip_single|metal_hit_small"
          r"|background_(fan_air_vent|hum_air_fan_device|air_vent_vacumm_hum_motor|gas_air_vent_hiss)|electric_sparks_lightning|cooking_sizzle|taser_stun_gun"
          r"|gas_leak|hydraulic_strut|car_window_open_close_whir|troll_monster_breath|zombie_voice_(breathing|eating)|bone_break_neck|comedy_bite_creature"
          r"|voice_male_[bc]_breath|bullet_impact_body_thump|impact_deep_thud|metal_drum_impact|metal_impact_light|footstep_(concrete|mud)_(walk|land)"
          r"|engine_dying|sci-fi_(power_down_object|sub_bass_rumble)|cinematic_(LowDrone|deep_bass_rumble)|typing_keystroke_single_hard|ui_(stamp|menu_button_error)"
          r"|printer_scanner|bell_(med|large|small)_ringing|glass_(break|smash|shatter|impact)[a-z_]*small|ghost_witch_voice_hiss|heart_?beat|knock)[^/]*\.wav$")
SOUNDS = {
    "ProSound": ("Pro Sound Collection", PRO_SOUND),
    "Magic": ("Magic and Spell Sounds", r"/(boiling_bubbling_water_gurgle|cinematic_deep_low_whoosh_impact|magic_spell_book_page_turn)_[^/]*\.wav$"),
    "Screams": ("Mangled Screams Free", r"_(mangled_scream|voxpat)_[^/]*\.wav$"),
    "SoundBits": ("SoundBits Free Sound FX Collection", r"/(scsh_|ss2-[hm]_|sotd_2013-10-(22|30|31)|cs-d_glass|jmg_|jg_|ucns_|oc_door|ji-e2_|dark_scifi_drone|cht2_cinematic_hit|etw_)[^/]*\.wav$"),
    "Mechanical": ("UI - Mechanical Free Sample Pack", r"/UI_Mechanical_[^/]*\.wav$"),
}


def unpack_sounds(name, project):
    file_name, wanted = SOUNDS[name]
    package = find_package(file_name)
    if package is None:
        print(f"{name}: not downloaded; the game does without it")
        return
    target = os.path.join(project, "Assets", "_Licensed", name + "~")
    os.makedirs(target, exist_ok=True)
    paths, waiting, count = {}, {}, 0
    with tarfile.open(package, "r:gz") as tar:
        for member in tar:
            parts = member.name.lstrip("./").split("/")
            if len(parts) != 2 or not member.isfile() or parts[1] not in ("asset", "pathname"):
                continue
            data = tar.extractfile(member).read()
            if parts[1] == "pathname":
                paths[parts[0]] = data.decode("utf-8").split("\n")[0]
            else:
                waiting[parts[0]] = data
            if parts[0] in paths and parts[0] in waiting:
                clip, path = waiting.pop(parts[0]), paths[parts[0]]
                if re.search(wanted, path):
                    with open(safe_path(target, os.path.basename(path)), "wb") as f:
                        f.write(clip)
                    count += 1
    print(f"{name}: {count} clips; now run Tools/Blender/cut_sounds.py with the key pro")


def cache_roots():
    if os.name == "nt":
        yield os.path.join(os.environ.get("APPDATA", ""), "Unity", "Asset Store-5.x")
    yield os.path.expanduser("~/Library/Unity/Asset Store-5.x")
    yield os.path.expanduser("~/.local/share/unity3d/Asset Store-5.x")


def find_package(file_name):
    for root in cache_roots():
        for folder, _, files in os.walk(root):
            if file_name + ".unitypackage" in files:
                return os.path.join(folder, file_name + ".unitypackage")
    return None


def safe_path(root, relative):
    """The package names its own paths: keep them inside the pack's folder."""
    parts = [re.sub(r'[<>:"|?*\x00-\x1f]', "_", p).strip() for p in relative.replace("\\", "/").split("/")]
    parts = [p for p in parts if p not in ("", ".", "..")]
    path = os.path.abspath(os.path.join(root, *parts))
    if not path.startswith(os.path.abspath(root) + os.sep):
        raise ValueError("path leaves the pack folder: " + relative)
    return path


def shrink(data, extension, largest=MAX_TEXTURE):
    """Returns the picture as (bytes, extension), no larger than largest."""
    if Image is None or extension not in (".png", ".tga", ".jpg", ".jpeg", ".tif"):
        return data, extension
    picture = Image.open(io.BytesIO(data))
    if picture.mode not in ("L", "RGB", "RGBA"):
        picture = picture.convert("RGBA" if "A" in picture.getbands() or "transparency" in picture.info else "RGB")
    if max(picture.size) <= largest and extension == ".png":
        return data, extension
    picture.thumbnail((largest, largest), Image.LANCZOS)
    out = io.BytesIO()
    picture.save(out, "PNG")
    return out.getvalue(), ".png"


def unpack(name, project):
    store_id, file_name, inner, skip = PACKS[name]
    package = find_package(file_name)
    if package is None:
        print(f"{name}: not downloaded. Get it from assetstore.unity.com/packages/package/{store_id}")
        return
    entries = {}
    with tarfile.open(package, "r:gz") as tar:
        for member in tar:
            parts = member.name.lstrip("./").split("/")
            if len(parts) == 2 and member.isfile() and parts[1] in ("asset", "asset.meta", "pathname"):
                entries.setdefault(parts[0], {})[parts[1]] = tar.extractfile(member).read()

    target = os.path.join(project, "Assets", "_Licensed", "AssetStore", name)
    count = 0
    for entry in entries.values():
        if "asset" not in entry or "pathname" not in entry or "asset.meta" not in entry:
            continue
        path = entry["pathname"].decode("utf-8").split("\n")[0]
        stem, extension = os.path.splitext(path)
        extension = extension.lower()
        if extension not in KEEP or (skip and re.search(skip, path)):
            continue
        relative = re.sub("^Assets/", "", stem)
        if inner and relative.startswith(inner + "/"):
            relative = relative[len(inner) + 1:]
        largest = FINE.get(name, MAX_TEXTURE)
        data, extension = shrink(entry["asset"], extension, largest)
        meta = re.sub(rb"maxTextureSize: (2048|4096|8192)", b"maxTextureSize: %d" % largest, entry["asset.meta"])
        out = safe_path(target, relative + extension)
        os.makedirs(os.path.dirname(out), exist_ok=True)
        with open(out, "wb") as f:
            f.write(data)
        with open(out + ".meta", "wb") as f:
            f.write(meta)
        count += 1
    print(f"{name}: {count} files")


if __name__ == "__main__":
    project_root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    for pack in sys.argv[1:] or [*PACKS, *SOUNDS]:
        if pack in SOUNDS:
            unpack_sounds(pack, project_root)
        else:
            unpack(pack, project_root)
