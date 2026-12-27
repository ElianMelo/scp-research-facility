"""
Cuts the game's recorded sounds out of CC0 packs and writes them to Resources/Sounds.

    blender -b --factory-startup -P Tools/Blender/cut_sounds.py -- <packs folder> <output folder> [only,these,keys]

With the key "pro" it cuts the licensed set instead, from Gamemaster Audio's Pro Sound Collection (an Asset Store
pack: Tools/AssetStore/unpack_packs.py ProSound takes out the clips used here). Those are not free to share, so
they go in the ignored Assets/_Licensed, where they take the place of the CC0 ones:

    blender -b --factory-startup -P Tools/Blender/cut_sounds.py -- Assets/_Licensed/ProSound~ Assets/_Licensed/Resources/SoundsLicensed pro

The screams, moans and hurt cries come from SoundBits' free packs, unpacked beside it in Screams~ and SoundBits~
(keys "Screams" and "SoundBits" of unpack_packs.py), a few magic and mechanical sounds from Magic~ and Mechanical~. A clip whose pack is missing is left out, and the game makes do.

The packs are not in the repo: each comes from OpenGameArt (see Assets/_Project/ASSET_CREDITS.md) and is
unpacked into its own folder, named as in the recipes below. Blender is used because its audio library
reads and writes every format here and it carries numpy.

A clip is a list of layers, L(file, ...), mixed and then finished: reverb for things out in the halls,
a crossfade for loops, fades and a peak level. Several clips under one key are variants of one sound.
"""
import os
import sys

import aud
import numpy as np

SR = 44100
args = sys.argv[sys.argv.index("--") + 1:]
PACKS, OUT = args[0], args[1]
ONLY = set(args[2].split(",")) if len(args) > 2 else None
PRO = ONLY is not None and "pro" in ONLY
if PRO:
    ONLY = ONLY - {"pro"} or None

_cache = {}


def load(path):
    if path not in _cache:
        s = aud.Sound(os.path.join(PACKS, path)).rechannel(1).resample(SR, 0)
        d = np.array(s.data()[:, 0], dtype=np.float64)
        _cache[path] = d / max(1e-6, np.abs(d).max())
    return _cache[path]


def band(d, hp, lp):
    """Soft-edged filter in the frequency domain."""
    if not hp and not lp:
        return d
    n = len(d)
    f = np.fft.rfftfreq(n, 1 / SR)
    g = np.ones_like(f)
    if hp:
        g *= 1 / np.sqrt(1 + (hp / np.maximum(f, 1e-3)) ** 6)
    if lp:
        g *= 1 / np.sqrt(1 + (f / lp) ** 6)
    return np.fft.irfft(np.fft.rfft(d) * g, n)


def L(path, at=0.0, start=0.0, length=None, speed=1.0, gain=1.0, hp=0, lp=0, punch=False, fade=0.012, tail=None):
    """One layer: a stretch of a recording, played at a speed, filtered, placed at a time."""
    d = load(path)
    if punch:  # start just before the loudest moment
        e = np.sqrt(np.convolve(d ** 2, np.ones(441) / 441, "same"))
        start = max(0.0, e.argmax() / SR - 0.03)
    a = int(start * SR)
    b = len(d) if length is None else min(len(d), a + int(length * SR))
    d = d[a:b]
    if speed != 1.0:
        n = int(len(d) / speed)
        if speed > 1:
            d = band(d, 0, SR / 2 / speed * 0.9)
        d = np.interp(np.arange(n) * speed, np.arange(len(d)), d)
    d = band(d, hp, lp)
    d = d / max(1e-6, np.abs(d).max()) * gain
    f = min(int(fade * SR), len(d) // 2)
    if f and start > 0:
        d[:f] *= np.linspace(0, 1, f)
    t = min(int((tail if tail is not None else max(fade, 0.03)) * SR), len(d) // 2)
    if t:
        d[-t:] *= np.linspace(1, 0, t) ** 1.5
    return int(at * SR), d


def trim(path, **kw):
    """A layer with the silence before its first sound cut off."""
    d = load(path)
    e = np.abs(d) > 0.06
    return L(path, start=max(0.0, e.argmax() / SR - 0.004), **kw)


def mix(*layers):
    n = max(at + len(d) for at, d in layers)
    o = np.zeros(n)
    for at, d in layers:
        o[at:at + len(d)] += d
    return o


def hall(d, seconds=1.6, wet=0.35, lp=2600, seed=5):
    """The concrete halls: an exponentially dying, darkening tail."""
    r = np.random.default_rng(seed)
    n = int(seconds * SR)
    t = np.arange(n) / SR
    ir = r.standard_normal(n) * np.exp(-t * 6.0 / seconds)
    ir[: int(0.012 * SR)] = 0
    for k, at in enumerate((0.013, 0.021, 0.034, 0.047)):
        ir[int(at * SR)] += 9 * 0.7 ** k
    ir = band(ir, 90, lp)
    ir /= np.sqrt((ir ** 2).sum())
    m = len(d) + n
    w = np.fft.irfft(np.fft.rfft(d, m) * np.fft.rfft(ir, m), m)
    o = np.zeros(m)
    o[: len(d)] = d
    peak = np.abs(d).max()
    return o + w / max(1e-6, np.abs(w).max()) * peak * wet


def loop(d, fade=0.6):
    """Seamless: the end is blended into the beginning (equal power) and cut."""
    n = min(len(d) // 3, int(fade * SR))
    o = d[: len(d) - n].copy()
    w = np.linspace(0, np.pi / 2, n)
    o[:n] = d[:n] * np.sin(w) + d[-n:] * np.cos(w)
    return o


def loudness_of(d, seconds):
    """How loud it is round each moment (a running average, as np.convolve with "same" would give, but quick)."""
    k = max(1, min(len(d), int(seconds * SR)))
    c = np.concatenate([[0.0], np.cumsum(d ** 2)])
    i = np.arange(len(d)) + (k - 1) // 2 + 1
    return np.sqrt(np.maximum(0, c[np.minimum(i, len(d))] - c[np.clip(i - k, 0, len(d))]) / k)


def steady(d, seconds=0.8, amount=0.8):
    """Evens out the slow swells of a recording meant as a bed."""
    e = loudness_of(d, seconds) + 1e-4
    return d * (e.mean() / e) ** amount


def drive(d, k=1.8):
    return np.tanh(d / max(1e-6, np.abs(d).max()) * k)


def wind_down(path, seconds, to=0.12, **kw):
    """A machine losing its power: a running recording slowed to a stop."""
    d = L(path, fade=0, tail=0, **kw)[1]
    n = int(seconds * SR)
    speed = to + (1 - to) * np.linspace(1, 0, n) ** 1.7
    at = np.cumsum(speed)
    d = np.tile(d, int(at[-1] / len(d)) + 1)
    return np.interp(at, np.arange(len(d)), d) * np.linspace(1, 0, n) ** 0.7


def level(d, peak, loud=None):
    """To a peak; or to a loudness (of its loudest 40 ms), with the peaks that stick out rounded off."""
    d = d - d.mean()
    d = d / max(1e-6, np.abs(d).max())
    if not loud:
        return d * peak
    d = d * loud / max(1e-6, loudness_of(d, 0.04).max())
    over = np.abs(d) > peak * 0.7
    d[over] = np.sign(d[over]) * peak * (0.7 + 0.3 * np.tanh((np.abs(d[over]) / peak - 0.7) / 0.3))
    return d


def bed(path, seconds=None, speed=1.0, gain=1.0, hp=0, lp=0, start=0.0):
    """A recording as a plain array, looped on itself until it is long enough."""
    d = L(path, start=start, speed=speed, hp=hp, lp=lp, fade=0, tail=0)[1]
    d = steady(d)
    d = loop(d, 0.4)
    if seconds:
        while len(d) < seconds * SR:
            d = np.concatenate([d, d])
        d = d[: int(seconds * SR)]
    return d / max(1e-6, np.abs(d).max()) * gain


def sum_beds(*beds):
    n = min(len(b) for b in beds)
    return sum(b[:n] for b in beds)


# ---------------------------------------------------------------- voices: words out of readings

def say(name, a, b, speed=1.0, low=70, exact=False):
    """
    Words out of a reading: from the quietest moment near a to the quietest near b, and as loud as those of any other.
    exact: just there, where one word runs into the next and there is no quiet moment between them.
    """
    d = load(f"readings/{name}.mp3")
    e = loudness_of(d, 0.015)

    def quiet(t, before, after):
        i = max(0, int((t - before) * SR))
        return i + int(e[i:int((t + after) * SR)].argmin())
    d = band(d[int(a * SR):int(b * SR)] if exact else d[quiet(a, 0.07, 0.03):quiet(b, 0.03, 0.12)], low, 0)
    d[:300] *= np.linspace(0, 1, 300)
    d[-900:] *= np.linspace(1, 0, 900)
    e = loudness_of(d, 0.03)
    d = d / np.sqrt((d[e > e.max() * 0.15] ** 2).mean()) * 0.1
    return d if speed == 1.0 else faster(d, speed)


def faster(d, speed):
    if speed > 1:
        d = band(d, 0, SR / 2 / speed * 0.9)
    return np.interp(np.arange(int(len(d) / speed)) * speed, np.arange(len(d)), d)


def line(*parts):
    """Words one after the other; a number is a silence of so many seconds."""
    return np.concatenate([np.zeros(int(p * SR)) if isinstance(p, float) else p for p in parts])


def stretch(d, k):
    """k times as long at the same pitch: overlapping pieces, each laid where it fits the one before it."""
    w, s = int(0.04 * SR), int(0.012 * SR)
    h = w // 2
    n = int(len(d) * k)
    o, win = np.zeros(n + w), np.hanning(w)
    d = np.pad(d, (s, w + h + 2 * s + SR // 10))
    at = s
    for i in range(0, n, h):
        want = d[at + h:at + h + w]
        at = int(i / k) + s
        if i:
            at += int(np.correlate(d[at - s:at + s + w], want, "valid").argmax()) - s
        o[i:i + w] += d[at:at + w] * win
    return o[:n]


def under(d, amount, late=0.0):
    """A second throat an octave below, never quite together with the first."""
    deep = stretch(faster(d, 0.5), 0.5)
    n = int(late * SR)
    o = np.concatenate([d, np.zeros(n + 200)])
    m = min(len(deep), len(o) - n)
    o[n:n + m] += deep[:m] * amount
    return o


def mask(d):
    """Behind SCP-049's beak: hollow, with the edge off."""
    late = np.concatenate([np.zeros(int(0.0013 * SR)), d])[: len(d)]
    return band(under(d, 0.2), 60, 5200)[: len(d)] + band(d, 240, 640) * 0.45 + band(late, 300, 3000) * 0.3


def wire(d, k=2.0):
    """Through a cheap microphone and the loudspeaker at the other end."""
    return drive(band(d, 420, 3100), k)


def whisper(d, seed):
    """Speech with the voice taken out of it: the shape of its sound, a moment at a time, filled with breath."""
    r = np.random.default_rng(seed)
    w, h = 1024, 256
    win = np.hanning(w)
    d = np.pad(d, w)
    o = np.zeros(len(d))
    for i in range(0, len(d) - w, h):
        shape = np.convolve(np.abs(np.fft.rfft(d[i:i + w] * win)), np.ones(9) / 9, "same")
        o[i:i + w] += np.fft.irfft(shape * np.exp(2j * np.pi * r.random(len(shape))), w) * win
    return band(o, 350, 9000)


# ---------------------------------------------------------------- the packs

A, B, MW, BR, SL = "rd100a/x/", "rd100b/x/sfx100v2_", "metalwood/x/", "breaking/x/bfh1_", "slime/x/"
C87, C10, MI, WS, WN = "clicks87/x/", "clicks10/x/", "metalint/x/", "workshop/x/", "winch/x/"
HH, C1, C2, ST = "horrorhit/x/", "creature1/x/", "creature2/x/", "metalsteps/x/"


def find(name):
    """A pack may nest its files in folders of its own."""
    if "~/" in name:  # a clip of one of the licensed packs beside the main one
        return os.path.join("..", name + ".wav")
    if "/" not in name:  # a clip of the licensed pack
        return name + ".wav"
    pack, _, leaf = name.partition("/x/")
    base = os.path.join(PACKS, pack)
    if os.path.exists(os.path.join(PACKS, name)):
        return name
    for dp, _, fs in os.walk(base):
        for f in fs:
            if f == leaf and not f.startswith("._"):
                return os.path.relpath(os.path.join(dp, f), PACKS)
    raise FileNotFoundError(name)


_load = load
load = lambda p: _load(find(p))  # noqa: E731

DRAG = WS + "workshop - dragging metal.wav"


def knock(path, gap, speed, seed):
    r = np.random.default_rng(seed)
    return mix(*[trim(path, at=k * gap + r.uniform(0, 0.02), speed=speed * r.uniform(0.96, 1.04), gain=(1, 0.86, 0.94)[k]) for k in range(3)])


def pipe(path, times, speed, seed):
    r = np.random.default_rng(seed)
    return hall(mix(*[trim(path, at=t, speed=speed * r.uniform(0.985, 1.015), gain=1 - 0.22 * k) for k, t in enumerate(times)]), 2.2, 0.5, 3200, seed)


def claws(seed):
    r = np.random.default_rng(seed)
    pads = [trim(ST + f"metal_steps_{r.integers(1, 26):02d}.wav", at=0.013 * k + r.uniform(0, 0.006), speed=r.uniform(1.3, 1.9), gain=r.uniform(0.5, 1)) for k in range(4)]
    return mix(trim(B + "footstep_wood_01.ogg", speed=0.8, gain=0.55, lp=300), *pads)


# key: (clips, peak, loop?)
RECIPES = {
    # ---- the operator's hands
    "Press": (lambda: [
        mix(trim(MI + "metal_button_press1.wav"), trim(A + "switch_01.ogg", gain=0.6)),
        mix(trim(MI + "metal_button_press2.wav"), trim(A + "switch_01.ogg", gain=0.5, speed=1.1)),
        mix(trim(MI + "metal_button_press1.wav", speed=0.9), trim(A + "switch_02.ogg", gain=0.7)),
    ], 0.8),
    "Release": (lambda: [
        trim(C10 + "click.4.ogg", speed=0.85), trim(C10 + "click.7.ogg", speed=0.9), trim(A + "switch_02.ogg", speed=1.15),
    ], 0.5),
    "Tap": (lambda: [
        trim(A + "switch_01.ogg", speed=1.25), trim(A + "switch_02.ogg", speed=1.2), trim(C10 + "click.1.ogg", speed=0.9),
    ], 0.6),
    "Toggle": (lambda: [
        mix(trim("breaker/x/switch on.wav"), trim(A + "switch_01.ogg", gain=0.5)),
        mix(trim("breaker/x/switch off.wav"), trim(A + "switch_02.ogg", gain=0.5)),
    ], 0.8),
    "Knob": (lambda: [
        trim(C10 + "click.5.ogg"), trim(C10 + "click.4.ogg", speed=1.1), trim(C10 + "click.1.ogg", speed=0.95), trim(C10 + "click.5.ogg", speed=1.08),
    ], 0.55),
    "Slide": (lambda: [
        mix(trim(C10 + "click.4.ogg", gain=0.7), trim("scrapes/x/scrape-1.wav", length=0.1, gain=0.35, tail=0.06)),
        mix(trim(C10 + "click.5.ogg", gain=0.7, speed=0.9), trim("scrapes/x/scrape-2.wav", length=0.1, gain=0.35, tail=0.06)),
    ], 0.5),
    "Lever": (lambda: [
        mix(trim("mech/lightclunk1.wav"), trim(A + "switch_01.ogg", at=0.02, gain=0.5, speed=0.8)),
        mix(trim("mech/lightclunk2.wav"), trim("breaker/x/switch on.wav", at=0.06, gain=0.55, speed=0.8)),
        mix(trim("mech/clank1.wav", gain=0.8), trim("mech/lightclunk1.wav", gain=0.6, speed=0.85)),
    ], 0.8),
    "LeverStop": (lambda: [
        mix(trim(B + "door_01.ogg", speed=1.15), trim("mech/clank1.wav", gain=0.6)),
        mix(trim(MW + "metal_slam_01.ogg", speed=1.35), trim("breaker/x/switch off.wav", gain=0.6, speed=0.8)),
    ], 0.85),
    "Key": (lambda: [
        trim(A + "key_open_01.ogg"), trim(MW + "lock_open_01.ogg", length=0.6), trim(A + "key_open_02.ogg"),
    ], 0.55),
    "Wheel": (lambda: [
        trim("mech/squeakyclick1.wav", speed=0.75), trim("mech/squeakyclick2.wav", speed=0.7), trim("mech/squeakyclick1.wav", speed=0.62),
    ], 0.6),
    "Cartridge": (lambda: [
        trim("tapeclose/tape_recorder_closing.wav"), trim("tapeopen/tape_recorder_opening.wav"),
    ], 0.65),
    "Breaker": (lambda: [
        hall(mix(trim("breaker/x/switch on.wav", speed=0.6), trim(B + "door_01.ogg", gain=0.9), trim("mech/clank1.wav", at=0.01, gain=0.7, speed=0.8),
                 trim("spark2/spark.wav", at=0.02, gain=0.4)), 0.9, 0.25),
    ], 0.95),
    "Relay": (lambda: [
        trim("breaker/x/switch on.wav", speed=1.2), trim("breaker/x/switch off.wav", speed=1.1),
    ], 0.5),

    # ---- the control room
    "RoomTone": (lambda: [loop(sum_beds(bed("boiler/generator_loop.wav", 20, lp=700, gain=0.8), bed(B + "loop_machine_01.ogg", 20, lp=900, gain=0.45),
                                        bed("buzz/buzz_0.ogg", 20, lp=2400, hp=90, gain=0.05)), 1.0)], 0.5),
    "HallWind": (lambda: [loop(sum_beds(bed("whoosh/wind_woosh_loop.ogg", 24, speed=0.62, gain=0.9), bed("ghostly/x/atmoseerie03.mp3.flac", 24, gain=0.4, lp=1500)), 1.5)], 0.6),
    "ShutterMotor": (lambda: [loop(sum_beds(bed(WN + "winch - Marker #7.wav", 3.2, speed=0.9, gain=1.0), bed("generator/loop_generator_1.mp3", 3.2, speed=1.7, gain=0.5)), 0.2)], 0.7),
    "ShutterSlam": (lambda: [
        hall(mix(trim(MW + "metal_slam_01.ogg", speed=0.72), trim(A + "slam_06.ogg", gain=0.8, speed=0.8), trim(BR + "metal_falling_01.ogg", at=0.03, gain=0.45, speed=0.8),
                 trim(MW + "metal_sheet_03.ogg", at=0.05, gain=0.5, speed=0.7)), 1.5, 0.4),
    ], 0.97),
    "Latch": (lambda: [mix(trim(MW + "metal_close_01.ogg"), trim(B + "door_05.ogg", at=0.04, gain=0.5))], 0.75),
    "Switch": (lambda: [trim(C10 + "click.5.ogg", speed=0.9), trim(C10 + "click.7.ogg")], 0.6),
    "LampPop": (lambda: [mix(trim("spark2/spark.wav"), trim(BR + "glass_hit_02.ogg", at=0.01, gain=0.35, speed=0.9), trim(A + "switch_01.ogg", gain=0.5))], 0.8),
    "LampStrike": (lambda: [mix(trim("spark1/continuousspark.wav", gain=0.7), trim(C10 + "click.1.ogg", at=0.19, gain=0.7), trim(C10 + "click.4.ogg", at=0.31, gain=0.6),
                                L("buzz/buzz_0.ogg", at=0.42, length=0.75, gain=0.3, lp=3500, tail=0.4), trim("spark2/spark.wav", at=0.42, gain=0.4))], 0.65),
    "Heartbeat": (lambda: [trim("heart2/heartbeat.mp3_.flac", length=0.9, lp=260)], 0.95),
    "Breathing": (lambda: [loop(L("breathing/x/horrorbreathing.wav", hp=140, lp=5200, fade=0, tail=0)[1], 0.25)], 0.7),

    # ---- the halls
    "StepBoot": (lambda: [
        hall(trim(B + "footstep_01.ogg", speed=0.82)[1], 0.8, 0.22, seed=1), hall(trim(B + "footstep_02.ogg", speed=0.8)[1], 0.8, 0.22, seed=2),
        hall(trim(B + "footstep_01.ogg", speed=0.74)[1], 0.8, 0.22, seed=3), hall(trim(B + "footstep_02.ogg", speed=0.72)[1], 0.8, 0.22, seed=4),
    ], 0.8),
    "StepClaw": (lambda: [hall(claws(k), 0.7, 0.18, seed=k) for k in range(5)], 0.8),
    "StepWet": (lambda: [
        hall(mix(trim(B + "footstep_wet_01.ogg", speed=0.8), trim(SL + "slime_09.ogg", at=0.08, gain=0.5, speed=0.8)), 0.8, 0.2, seed=1),
        hall(mix(trim(B + "footstep_wet_02.ogg", speed=0.78), trim(SL + "slime_15.ogg", at=0.1, gain=0.45, speed=0.75)), 0.8, 0.2, seed=2),
        hall(mix(trim(B + "footstep_wet_03.ogg", speed=0.8), trim(SL + "slime_06.ogg", at=0.09, gain=0.5, speed=0.8)), 0.8, 0.2, seed=3),
        hall(mix(trim(B + "footstep_wet_02.ogg", speed=0.7), trim(SL + "slime_13.ogg", at=0.08, gain=0.4, speed=0.7)), 0.8, 0.2, seed=4),
    ], 0.8),
    "Knock": (lambda: [
        hall(knock(BR + "hit_08.ogg", 0.40, 0.95, 1), 0.9, 0.2), hall(knock(BR + "wood_hit_03.ogg", 0.46, 1.0, 2), 0.9, 0.2), hall(knock(BR + "hit_08.ogg", 0.52, 0.86, 3), 0.9, 0.2),
    ], 0.8),
    "Groan": (lambda: [
        hall(L(DRAG, start=2.6, length=2.4, speed=0.42, lp=1400, fade=0.5, tail=1.5)[1], 2.4, 0.6, 1800, 1),
        hall(L("creak/tree_creak.flac", start=1.2, length=2.6, speed=0.45, lp=1600, fade=0.4, tail=1.2)[1], 2.4, 0.6, 1800, 2),
        hall(L("elevator/old_elevator_door.mp3", speed=0.55, lp=1500, fade=0.5, tail=1.4)[1], 2.4, 0.5, 1800, 3),
        hall(L(A + "door_02.ogg", speed=0.36, lp=1500, fade=0.4, tail=1.4)[1], 2.4, 0.55, 1800, 4),
        hall(L(DRAG, start=7.0, length=2.2, speed=0.36, lp=1200, fade=0.5, tail=1.5)[1], 2.4, 0.6, 1800, 5),
    ], 0.75),
    "Pipe": (lambda: [
        pipe(A + "metal_05.ogg", (0,), 0.8, 1), pipe(A + "metal_10.ogg", (0, 0.34), 0.9, 2), pipe(A + "metal_09.ogg", (0, 0.42, 0.79), 0.8, 3),
        pipe(A + "metal_07.ogg", (0,), 0.75, 4), pipe(A + "gong_02.ogg", (0, 0.31), 0.7, 5), pipe(A + "metal_04.ogg", (0, 0.45, 0.92), 0.85, 6),
    ], 0.7),
    "Drip": (lambda: [
        hall(trim(A + "plop_01.ogg", gain=1)[1], 1.2, 0.45, seed=1), hall(trim(A + "plop_02.ogg", gain=1)[1], 1.2, 0.45, seed=2),
        hall(trim(A + "plop_01.ogg", speed=1.25)[1], 1.2, 0.45, seed=3), hall(trim(SL + "bubble_01.ogg", length=0.35)[1], 1.2, 0.45, seed=4),
    ], 0.55),
    "Scrape": (lambda: [
        L("scrapes/x/scrape-1.wav", speed=0.8)[1], L("scrapes/x/scrape-2.wav", speed=0.75)[1], L(WS + "workshop - scrape3.wav", speed=0.6, lp=4500)[1],
    ], 0.7),
    "Thud": (lambda: [
        hall(trim(A + "slam_02.ogg", speed=0.8)[1], 1.0, 0.25, seed=1), hall(trim(MW + "misc_06.ogg", speed=0.75)[1], 1.0, 0.25, seed=2),
        hall(trim(B + "door_03.ogg", speed=0.75)[1], 1.0, 0.25, seed=3), hall(mix(trim(BR + "hit_07.ogg", speed=0.85), trim(A + "slam_04.ogg", gain=0.6, speed=0.8)), 1.0, 0.25, seed=4),
        hall(mix(trim(A + "metal_09.ogg", speed=0.65), trim("yd/x/landing.ogg", gain=0.8)), 1.0, 0.25, seed=5),
    ], 0.9),
    "Bang": (lambda: [
        hall(mix(trim(A + "slam_06.ogg", speed=0.85), trim(MW + "metal_sheet_05.ogg", gain=0.5, speed=0.7)), 1.3, 0.35, seed=1),
        hall(mix(trim(MW + "metal_slam_01.ogg", speed=0.85), trim(MW + "metal_sheet_06.ogg", at=0.02, gain=0.4, speed=0.75)), 1.3, 0.35, seed=2),
        hall(mix(trim(A + "metal_08.ogg", speed=0.8), trim(B + "metal_hit_01.ogg", gain=0.6, speed=0.75)), 1.3, 0.35, seed=3),
        hall(mix(trim(BR + "metal_hit_05.ogg", speed=0.7), trim(A + "slam_07.ogg", gain=0.8, speed=0.8), trim(BR + "metal_falling_02.ogg", at=0.06, gain=0.3, speed=0.8)), 1.3, 0.35, seed=4),
    ], 0.95),
    "Screech": (lambda: [
        L("scrapes/x/scrape-6.wav", speed=1.25, hp=900)[1], L("scrapes/x/scrape-3.wav", speed=1.15, hp=900)[1], L(WS + "workshop - scrape4.wav", speed=1.2, length=1.8, hp=900)[1],
    ], 0.5),

    # ---- interferences
    "Rumble": (lambda: [loop(sum_beds(bed("ghostly/x/atmoseerie02.mp3.flac", 18, gain=0.9), bed("boiler/generator_loop.wav", 18, speed=0.7, lp=300, gain=0.6)), 1.5)], 0.8),
    "Drone": (lambda: [loop(sum_beds(bed("ghostly/x/atmoseerie01.mp3.flac", 18, gain=0.9), bed("ghostly/x/atmoseerie04.mp3.flac", 18, gain=0.45)), 1.5)], 0.8),
    "Hiss": (lambda: [loop(sum_beds(bed("gasleak/x/Compressed Gas Leak.ogg", 7, lp=4200, gain=0.8), bed("gasleak/x/Compressed Gas Leak.ogg", 7, speed=0.6, lp=2200, gain=0.5)), 0.8)], 0.5),
    "Hum": (lambda: [loop(sum_beds(bed("buzz/buzz_0.ogg", 5, lp=2600, gain=0.7), bed("generator/loop_generator_1.mp3", 5, gain=0.7)), 0.5)], 0.6),
    "Clunk": (lambda: [mix(trim(MW + "metal_close_01.ogg", speed=0.8), trim(B + "door_01.ogg", gain=0.8), trim("breaker/x/switch on.wav", gain=0.5, speed=0.7))], 0.85),
    "Snarl": (lambda: [
        hall(L("snarl1/monster-snarls_0.ogg", start=9.0, length=2.2, speed=0.9, fade=0.08, tail=0.4)[1], 1.2, 0.3, seed=1),
        hall(L("snarl2/monster-snarls-2_0.ogg", start=2.4, length=1.9, speed=0.88, fade=0.08, tail=0.4)[1], 1.2, 0.3, seed=2),
        hall(L("snarl3/monsters-snarls-3_0.ogg", start=2.4, length=2.0, speed=0.88, fade=0.08, tail=0.4)[1], 1.2, 0.3, seed=3),
    ], 0.8),

    # ---- frights
    "Sting": (lambda: [
        mix(L(HH + "High 16.wav", punch=True, length=2.4, tail=1.2), L(HH + "Very Bassy 1.wav", punch=True, length=2.2, gain=0.8, tail=1.0)),
        mix(L(HH + "Mid 5.wav", punch=True, length=2.4, tail=1.4, gain=0.9), L(HH + "Mid 8.wav", punch=True, length=2.0, gain=0.6, tail=1.0)),
    ], 0.9),
    "Stinger": (lambda: [
        drive(mix(L(HH + "High 13.wav", punch=True, length=2.2, tail=1.0, gain=0.8), L(HH + "Mid 15.wav", punch=True, length=2.4, tail=1.2), L(HH + "Bassy 4.wav", punch=True, length=2.4, tail=1.2, gain=0.8)), 1.5),
        drive(mix(L(HH + "High 20.wav", punch=True, length=2.4, tail=1.2), L(HH + "Mid 3.wav", punch=True, length=2.4, tail=1.2), L(HH + "Very Bassy 4.wav", punch=True, length=2.4, tail=1.2, gain=0.8)), 1.5),
    ], 0.92),
    "Dread": (lambda: [
        mix(L("darkamb/x/ambience-5.wav", tail=1.2), L(HH + "Bassy 5.wav", gain=0.7, length=4.0, tail=1.5)),
        mix(L("darkamb/x/ambience-1.wav", tail=1.2), L(HH + "Mid 7.wav", gain=0.7, length=4.0, tail=1.5)),
    ], 0.9),
}


def variants(name, *numbers, **kw):
    return [trim(f"{name}_{n:02d}", **kw) for n in numbers]


SHIP, HATCH, CRANK, PUSH = "metal_low_creaking_ship_structure", "metal_door_hatch_close_slam", "lever_turn_push_crank_handle", "switch_button_push"

PRO_RECIPES = {
    "Press": (lambda: variants(PUSH + "_on_off", 1, 2, 3, 17), 0.85),
    "Release": (lambda: variants(PUSH + "_on_off", 18, 15, 12), 0.5),
    "Tap": (lambda: variants(PUSH + "_small", 1, 5, 6, 7) + variants(PUSH + "_on_off", 19), 0.65),
    "Toggle": (lambda: variants(PUSH + "_on_off", 7, 8, 10, 13), 0.85),
    "Knob": (lambda: variants("movie_camera_vintage_lever", 5, 9, 4, 6, lp=7000), 0.6),
    "Slide": (lambda: variants("lever_small_winding", 5, 1, 4, lp=7000, speed=0.9) + variants(CRANK + "_small", 14), 0.5),
    "Lever": (lambda: variants(CRANK + "_med", 2, 5) + variants(CRANK + "_small", 3, 12), 0.8),
    "LeverStop": (lambda: [
        mix(trim(CRANK + "_med_01"), trim("metal_hit_small_09", at=0.02, gain=0.35, speed=0.8)),
        mix(trim(CRANK + "_med_02", speed=0.85), trim(CRANK + "_med_01", at=0.03, gain=0.7, speed=1.1)),
    ], 0.9),
    "Key": (lambda: variants("door_lock_turn", 1, 2) + variants("door_lock_open", 2), 0.65),
    "Wheel": (lambda: variants("metal_small_gear_lever_winding", 1, 2, 4, 10, speed=0.85), 0.65),
    "Cartridge": (lambda: [
        mix(trim("small_object_close_lid_01"), trim("door_lock_close_02", at=0.09, gain=0.5, lp=5000)),
        mix(trim("small_object_close_lid_01", speed=0.9), trim("movie_camera_vintage_lever_14", at=0.11, gain=0.6, lp=6000)),
    ], 0.7),
    "Breaker": (lambda: [
        hall(mix(trim(CRANK + "_med_01", speed=0.8), trim(HATCH + "_04", at=0.02, gain=0.75, speed=0.85),
                 L("hum_electric_neon_light_01", at=0.12, length=1.1, gain=0.35, tail=0.7)), 1.0, 0.25),
    ], 0.95),
    "Latch": (lambda: variants("door_lock_slide", 1, 3, speed=0.8), 0.75),
    "Switch": (lambda: variants(PUSH + "_on_off", 12, 24), 0.55),
    "LampStrike": (lambda: [L("light_fluorescent_hum_flicker_01", tail=0.5), L("light_fluorescent_hum_flicker_03", tail=0.3), L("light_fluorescent_hum_flicker_06", tail=0.3)], 0.6),
    "ShutterSlam": (lambda: [
        hall(mix(trim(HATCH + "_05", speed=0.72), trim(HATCH + "_04", gain=0.7, speed=0.8), trim("cinematic_deep_boom_impact_01", gain=0.6)), 1.6, 0.4),
    ], 0.97),
    "RoomTone": (lambda: [loop(sum_beds(bed("background_room_interior_hum_loop_03", 28, gain=0.9), bed("background_steam_boiler_room_machine_loop_01", 28, lp=1200, gain=0.3),
                                        bed("hum_electric_light_neon_loop_01", 28, lp=5000, gain=0.05)), 1.2)], 0.5),
    "HallWind": (lambda: [loop(sum_beds(bed("wind_cold_howling_haunted_loop_01", 40, gain=0.9), bed(SHIP + "_loop", 40, speed=0.8, gain=0.22)), 1.5)], 0.6),
    "Hum": (lambda: [loop(bed("hum_electric_neon_light_loop_01", 6), 0.4)], 0.6),
    "Static": (lambda: [L(f"radio_tv_electronic_static_{n:02d}", hp=250, tail=0.05) for n in (1, 2, 4, 8, 11)], 0.6),
    "Groan": (lambda: [hall(L(f"{SHIP}_{n:02d}", fade=0.1, tail=0.6)[1], 2.2, 0.4, 1800, n) for n in (1, 3, 5, 9, 11, 12)], 0.8),
    "Scrape": (lambda: [L(f"metal_scrape_deep_grind_squeak_{n:02d}", speed=0.85, tail=0.2) for n in (2, 3, 6)], 0.7),
    "Screech": (lambda: [L("metal_scrape_deep_grind_squeak_04", speed=1.2, hp=800, tail=0.2), L("door_hatch_squeak_open_02", speed=0.9, hp=800, tail=0.1)], 0.5),
    "Bang": (lambda: [hall(trim(f"{HATCH}_{n:02d}", speed=0.85)[1], 1.3, 0.35, seed=n) for n in (1, 3, 4, 5)], 0.95),
    "Drip": (lambda: [hall(trim(f"water_drop_drip_single_{n:02d}", speed=0.85)[1], 1.3, 0.5, seed=n) for n in (9, 15, 16, 20, 24)], 0.55),
    "Snarl": (lambda: [hall(L(f"voice_monster_roar_growl_groan_distant_{n:02d}", length=3.6, tail=0.8)[1], 1.2, 0.2, seed=n) for n in (1, 2, 3)], 0.85),
}

# ---------------------------------------------------------------- voices (SoundBits)

MS, SB = "Screams~/", "SoundBits~/"


def lunge(throat, body, speed=1.0, more=()):
    """The scream into the lens: it hits at once, shakes the room, and is cut dead (HijackFeed)."""
    d = drive(mix(trim(throat, speed=speed, hp=90), trim(body, gain=0.55, speed=0.9), trim("cinematic_deep_boom_impact_01", gain=0.8),
                  *[trim(m, gain=g, at=at, speed=s) for m, g, at, s in more]), 2.6)
    n = int(1.55 * SR)
    d = np.pad(d, (0, max(0, n - len(d))))[:n]
    d[-int(0.015 * SR):] *= np.linspace(1, 0, int(0.015 * SR))
    return d


def cry(name, speed=1.0, wet=0.25, seconds=1.4, **kw):
    return hall(trim(name, speed=speed, tail=0.15, **kw)[1], seconds, wet, 3000, len(name))


PRO_RECIPES.update({
    # Each subject comes at the lens in its own voice: 939 in many at once, 049 with a man's behind the mask, 106
    # from a rotten throat. 650 has none: what screams is stone on steel.
    "Shriek939": (lambda: [
        lunge(MS + "sb_mangled_scream_06", MS + "sb_voxpat_fierce animal", 1.0, [(SB + "ss2-h_female_scream_070", 0.5, 0.02, 0.95), (SB + "ss2-h_male_scream_032", 0.45, 0.05, 0.9)]),
        lunge(MS + "ms_mangled_scream_04", MS + "sb_voxpat_monster screech", 0.95, [(SB + "sotd_2013-10-30_female_scream", 0.5, 0.0, 0.92), (MS + "sb_voxpat_voices", 0.6, 0.0, 1.0)]),
    ], 0.98),
    "Shriek049": (lambda: [
        lunge(SB + "ss2-h_male_scream_032", MS + "sb_voxpat_demonoid hate", 0.72, [(MS + "ms_mangled_scream_10", 0.6, 0.03, 0.9)]),
        lunge(MS + "ms_mangled_scream_01", MS + "sb_voxpat_berzerk", 0.85, [(SB + "ss2-h_male_scream_032", 0.5, 0.04, 0.62)]),
    ], 0.98),
    "Shriek106": (lambda: [
        lunge(MS + "sb_voxpat_corroded thorat", MS + "sb_voxpat_from the abyss", 0.95, [(MS + "ms_mangled_scream_08", 0.6, 0.02, 0.8)]),
        lunge(MS + "ms_mangled_scream_11", MS + "sb_voxpat_devils vomit", 0.78, [(MS + "sb_voxpat_hate breath", 0.6, 0.0, 1.2)]),
    ], 0.98),
    "Shriek650": (lambda: [
        lunge("metal_scrape_deep_grind_squeak_04", "metal_door_hatch_close_slam_05", 1.15, [("metal_scrape_deep_grind_squeak_02", 0.7, 0.0, 1.6)]),
        lunge("door_hatch_squeak_open_02", "metal_door_hatch_close_slam_04", 1.3, [("metal_scrape_deep_grind_squeak_06", 0.8, 0.02, 1.5)]),
    ], 0.98),
    # Driven off by a light in its face.
    "Hurt939": (lambda: [cry(MS + "sb_mangled_scream_07", 1.0), cry(MS + "ms_mangled_scream_03", 1.1), cry(MS + "sb_voxpat_lucifers pet", 1.05)], 0.85),
    "Hurt106": (lambda: [cry(SB + "ss2-m_monster_pain_death_201", 0.85), cry(MS + "sb_voxpat_mutant gorilla", 0.8), cry(SB + "sotd_2013-10-22_monster", 0.8)], 0.85),
    # SCP-049-2, close and dry; and the flat of his hand on the glass.
    "CuredMoan": (lambda: [cry(SB + "sotd_2013-10-31_zombie_moan", 0.86, 0.2), cry(SB + "scsh_zombie_voice_015", 0.8, 0.2), cry(MS + "sb_voxpat_angry zombie", 0.85, 0.2),
                           cry(SB + "sotd_2013-10-31_zombie_moan", 0.7, 0.3, lp=2600), cry(MS + "sb_voxpat_whispering fear", 0.7, 0.2), cry(MS + "ms_mangled_scream_06", 0.62, 0.3, lp=2200)], 0.8),
    "GlassBlow": (lambda: [mix(trim("metal_hit_small_%02d" % n, speed=0.55, lp=900), trim(SB + "jg_splat_splatter_33", at=0.004, gain=0.4, lp=2800, length=0.35),
                               L(SB + "cs-d_glass_crash_designed_037", start=0.45, length=0.5, at=0.02, gain=0.12, hp=1500, tail=0.4)) for n in (2, 5, 9)], 0.9),
    # Far down the halls, and only sometimes. Nobody is working there tonight.
    "FarScream": (lambda: [hall(trim(n, speed=s, lp=1500, tail=0.3)[1], 3.4, 1.3, 1300, i) for i, (n, s) in enumerate(((SB + "ss2-h_female_scream_070", 0.9),
                           (SB + "ss2-h_male_scream_032", 0.9), (MS + "ms_mangled_scream_12", 0.8), (MS + "sb_mangled_scream_03", 0.85)))], 0.7),
})

# ---------------------------------------------------------------- what the code used to make by itself

MG, UI, TW = "Magic~/", "Mechanical~/UI_Mechanical_", SB + "etw_3006_hammer-mechanism_random-strokes_01"


def strokes(*times):
    """Single strokes out of a recording of an electric typewriter."""
    return [L(TW, start=a, length=b - a, hp=120, tail=0.05) for a, b in times]


# (clips, peak, how loud its loudest moment is)
PRO_RECIPES.update({
    "Fan": (lambda: [loop(sum_beds(bed("background_fan_air_vent_loop_01", 13, gain=0.9), bed("background_hum_air_fan_device_loop_01", 13, gain=0.6, hp=70)), 0.6)], 0.6, 0.13),
    "BadContact": (lambda: [loop(sum_beds(bed("hum_electric_sparks_interference_loop_01", 6, gain=0.9), bed("electric_sparks_lightning_loop1", 6, gain=0.35)), 0.3)], 0.7, 0.18),
    "Sizzle": (lambda: [loop(sum_beds(bed("cooking_sizzle_fry_burn_02_loop", 14, hp=250, lp=9000, gain=0.8), bed("cooking_sizzle_fry_burn_03_loop", 14, speed=0.6, lp=4500, gain=0.5),
                                      bed(MG + "boiling_bubbling_water_gurgle_02", 14, speed=0.8, gain=0.45)), 0.8)], 0.75, 0.15),
    "Click": (lambda: [trim(f"typing_keystroke_single_hard_{n:02d}", hp=250, length=0.11, tail=0.05) for n in (1, 5, 7, 13)], 0.7),

    # ---- the endings
    "BreathIn": (lambda: [
        L("voice_male_c_breath_single_02", speed=0.72, hp=120, fade=0.06, tail=0.08),
        L("voice_male_b_breathing_08_sequence_short_02", start=0.37, length=0.29, speed=0.55, hp=120, fade=0.05, tail=0.08),
        L("voice_male_c_breath_gasp_02", speed=0.8, hp=120, lp=8000, tail=0.08),
    ], 0.8, 0.22),
    # Somebody who breathes what they shouldn't, and the door of a chamber.
    "Choke": (lambda: [trim(f"voice_male_b_breath_wheeze_{n:02d}", speed=1.04, tail=0.2) for n in (1, 2, 3, 4)] + [trim(f"voice_male_c_breath_gasp_{n:02d}", tail=0.2) for n in (1, 2)], 0.7, 0.24),
    "Hatch": (lambda: [hall(mix(trim("metal_door_hatch_close_slam_02", speed=0.8), trim("impact_deep_thud_bounce_05", speed=0.7, gain=0.5)), 1.6, 0.4, 2600), hall(trim("door_hatch_squeak_open_01", speed=0.78)[1], 1.6, 0.4, 2600)], 0.85, 0.24),
    "BreathOut": (lambda: [
        L("voice_male_b_breath_sigh_06", hp=120, tail=0.25), L("voice_male_c_breath_single_01", speed=0.7, hp=120, tail=0.15), L("voice_male_b_breath_wheeze_02", length=0.62, speed=0.8, hp=120, tail=0.2),
    ], 0.8, 0.2),
    "Bite": (lambda: [
        hall(mix(trim("bone_break_neck_snap_crack_03"), trim("bone_break_neck_snap_crack_01", at=0.05, gain=0.6, speed=0.8), trim(SB + "jmg_crunch_rip_014", at=0.02, gain=0.6, length=0.7, tail=0.3),
                 trim("impact_deep_thud_bounce_05", gain=0.7), trim("zombie_voice_eating_chewing_02", at=0.26, gain=0.28, speed=0.8, tail=0.3)), 0.7, 0.1),
    ], 0.97, 0.36),
    "Crack": (lambda: [mix(trim("bone_break_neck_snap_crack_02", speed=0.9), trim("impact_deep_thud_bounce_01", gain=0.25)), trim("bone_break_neck_snap_crack_04", speed=0.85),
                       mix(trim(SB + "jmg_bone-break_snap_027", length=0.8, tail=0.2), trim("bone_break_neck_snap_crack_02", at=0.03, gain=0.5, speed=0.7))], 0.9, 0.2),
    "Wet": (lambda: [L(SB + "jmg_blood-squeeze_drip_058", start=0.03, length=0.88, speed=0.85, tail=0.2), mix(trim(SB + "jg_squeeze_spurt_13", speed=0.8, length=0.9, tail=0.3), trim("zombie_voice_eating_chewing_05", gain=0.3, speed=0.6, lp=3000, tail=0.3)),
                     mix(L("zombie_voice_eating_slurping_blood_01", start=1.2, length=1.1, speed=0.7, lp=5000, fade=0.15, tail=0.5), trim(SB + "jg_splat_splatter_33", at=0.35, gain=0.4, speed=0.7, length=0.6, tail=0.3))], 0.8, 0.17),
    "Ring": (lambda: [band(loop(sum_beds(bed("bell_small_ringing_04", 9, start=0.8, hp=2200, gain=0.8), bed("bell_small_ringing_01", 9, start=0.7, speed=1.6, hp=3000, gain=0.4)), 1.0), 2400, 0)], 0.45, 0.17),
    "PowerDown": (lambda: [
        mix((0, wind_down("background_air_vent_vacumm_hum_motor_loop_01", 2.9) * 0.9), (0, wind_down("background_steam_boiler_room_machine_loop_01", 2.4, 0.2, lp=2500) * 0.5),
            trim(CRANK + "_med_01", gain=0.5, speed=0.8), trim(UI + "Turning-Off_02_Raw", at=0.02, gain=0.35, lp=5000)),
    ], 0.85, 0.27),
    "Fall": (lambda: [hall(mix(trim("bullet_impact_body_thump_05", speed=0.62), trim("impact_deep_thud_bounce_05", speed=0.9, gain=0.9), trim("bullet_impact_body_thump_01", at=0.17, speed=0.7, gain=0.45),
                               trim("impact_deep_thud_bounce_01", at=0.18, gain=0.35)), 0.8, 0.15)], 0.97, 0.38),
    "Swallow": (lambda: [mix(trim("footstep_mud_land_04", speed=0.42, lp=1800, tail=0.5), L(MG + "boiling_bubbling_water_gurgle_02", start=2.0, length=1.3, speed=0.55, at=0.25, lp=1400, gain=0.7, fade=0.3, tail=0.8),
                             trim("impact_deep_thud_bounce_06", speed=0.5, gain=0.6))], 0.92, 0.32),

    # ---- menus, the grid and the papers
    "UiTick": (lambda: [trim(UI + "Move_02"), trim(UI + "Move_03")], 0.22),
    "UiChime": (lambda: [trim(UI + "Confirm_01_FX", length=2.4, tail=1.2)], 0.5, 0.11),
    "UiPack": (lambda: [trim(UI + "Notification_01_FX", length=2.6, tail=1.2)], 0.5, 0.11),
    "UiBuzz": (lambda: [trim(UI + "Error_01_FX", length=1.2, tail=0.5)], 0.5, 0.13),
    "UiClunk": (lambda: [trim(UI + "Cancel_01_FX", tail=0.3)], 0.45, 0.11),
    "UiOpen": (lambda: [trim(UI + "Select_01_FX", length=1.4, tail=0.7)], 0.4, 0.08),
    "UiStamp": (lambda: [mix(trim("ui_stamp_01"), trim("impact_deep_thud_bounce_08", gain=0.5, lp=700)), mix(trim("ui_stamp_02"), trim("impact_deep_thud_bounce_08", gain=0.55, speed=0.95, lp=700))], 0.55),
    "UiPage": (lambda: [trim(MG + f"magic_spell_book_page_turn_{n:02d}") for n in (1, 2, 3, 4, 5)], 0.3, 0.05),
    "UiKey": (lambda: strokes((0.24, 0.4), (0.99, 1.15), (4.77, 4.93), (6.27, 6.43), (2.15, 2.31)), 0.2),
    "UiTeletype": (lambda: strokes((2.57, 3.35), (3.4, 4.2)), 0.13),
})

# ---------------------------------------------------------------- readings and other free recordings

BSB, FS, LICH = "bigsoundbank/", "freesound/", "lich/"


def stolen(d, wet):
    return hall(under(d, 0.3, 0.012), 1.1, wet, 3600)


def doctor(d, wet, speed=0.92):
    return hall(mask(faster(d, speed)), 0.9, wet, 3000)


def intercom(d, speed=1.0):
    return wire(under(faster(d, speed), 0.14, 0.009))


def speaker(d, speed=0.92):
    """SCP-049 at the desk's microphone, out of the loudspeaker in the test chamber."""
    return hall(wire(mask(faster(d, speed)), 1.5), 1.3, 0.3, 2600)


TROUBLE = lambda: say("D_fever", 11.065, 13.86)
FEEL = lambda: say("D_feel", 1.54, 2.62)


def heard(name, a, b, seed):
    """Somebody who speaks no language anybody knows, whispering."""
    return whisper(L(LICH + name + ".wav", start=a, length=b - a, fade=0.05, tail=0.12)[1], seed)


# Every reading is one of LibriVox's, in the public domain; fetch_readings.py gets them, readings.tsv says whose they are.
RECIPES.update({
    "MusicBox": (lambda: [hall(L(BSB + "0416.ogg", length=15.2, tail=0.8)[1], 2.5, 0.5, 2600)], 0.6, 0.25),
    "GeigerTick": (lambda: [L(FS + "555933.mp3", start=t - 0.002, length=0.05, fade=0.001, tail=0.03) for t in (0.158, 1.281, 1.65, 20.439, 20.797, 21.291)], 0.77),
    "Buzzer": (lambda: [L(BSB + "0593.ogg", start=1.0, length=0.45, tail=0.05)], 0.6, 0.36),

    # ---- SCP-049: one reader
    "LineEvening": (lambda: [doctor(say("D_evening", 11.5, 12.45), 0.22)], 0.9, 0.32),
    "LineUnwell": (lambda: [doctor(say("D_dontlook", 9.1, 10.28), 0.15, 0.82)], 0.9, 0.32),
    "LineSmell": (lambda: [doctor(line(say("D_hush", 10.55, 10.98), 0.75, faster(say("D_yousee", 14.52, 15.95), 0.93)), 0.15)], 0.9, 0.32),
    "LinePestilence": (lambda: [doctor(say("D_pest", 8.26, 9.05), 0.15, 0.88)], 0.9, 0.32),
    "LineAfraid": (lambda: [doctor(say("D_afraid", 1.48, 2.35), 0.08)], 0.9, 0.32),
    "LineStill": (lambda: [doctor(line(say("D_still2", 1.52, 2.25), 0.7, say("D_still2", 9.84, 10.8)), 0.18)], 0.9, 0.32),
    "LineThereItIs": (lambda: [doctor(line(say("D_ah", 10.66, 11.05), 0.55, say("D_there", 6.5, 6.97)), 0.18)], 0.9, 0.32),
    "LineCured": (lambda: [doctor(line(say("D_youarec", 18.58, 18.82), say("D_cured", 14.1, 14.74)), 0.1)], 0.9, 0.32),
    # What it says goes with the experiment that it came out of (Ending049.Cure, Interview, Ward and Trial) and with how containment was lost.
    "Line049LookIll": (lambda: [doctor(say("D_ill2", 13.26, 13.95), 0.15, 0.88)], 0.9, 0.32),
    "Line049ShutEyes": (lambda: [doctor(say("D_still", 10.84, 12.3), 0.18, 0.88)], 0.9, 0.32),
    "Line049Sit": (lambda: [doctor(say("D_sit", 11.28, 11.98), 0.06, 0.9)], 0.9, 0.32),
    "Line049Trouble": (lambda: [doctor(TROUBLE(), 0.12)], 0.9, 0.32),
    "Line049Feel": (lambda: [doctor(FEEL(), 0.12)], 0.9, 0.32),
    "Line049FeelRadio": (lambda: [speaker(FEEL())], 0.9, 0.32),
    "Line049Shudder": (lambda: [doctor(line(say("D_cold", 5.715, 6.47, exact=True), 0.35, say("D_cold", 6.52, 7.1)), 0.15)], 0.9, 0.32),
    "Line049Hand": (lambda: [doctor(say("D_hand", 11.55, 12.36), 0.12)], 0.9, 0.32),
    "Line049Comfort": (lambda: [doctor(say("D_comfort", 13.2, 16.2), 0.18)], 0.9, 0.32),
    "Line049Fever": (lambda: [doctor(say("D_feverend", 9.04, 9.45), 0.15, 0.88)], 0.9, 0.32),
    "Line049There": (lambda: [doctor(say("D_there2", 0.62, 1.16, exact=True), 0.08, 0.85)], 0.9, 0.32),
    "Line049NoMore": (lambda: [doctor(say("D_nomore", 2.92, 3.84), 0.08)], 0.9, 0.32),
    "Line049NoMatter": (lambda: [doctor(say("D_matter", 15.12, 16.1), 0.12)], 0.9, 0.32),
    "Line049LookEyes": (lambda: [doctor(line(say("D_lookeyes", 15.5, 16.1), 0.6, say("D_lookeyes", 17.44, 18.32)), 0.1)], 0.9, 0.32),
    "Line049Close": (lambda: [doctor(say("D_close", 9.42, 11.25), 0.08)], 0.9, 0.32),
    "Line049Until": (lambda: [doctor(say("D_close", 11.78, 13.3), 0.18)], 0.9, 0.32),
    "Line049LookMe": (lambda: [doctor(say("D_lookeyes", 11.62, 12.08), 0.12)], 0.9, 0.32),
    "Line049Smell": (lambda: [doctor(say("D_smell", 0.45, 1.42), 0.15)], 0.9, 0.32),
    "Line049Spare": (lambda: [doctor(say("D_breath", 4.36, 6.12), 0.1)], 0.9, 0.32),
    "Line049Air": (lambda: [doctor(say("D_air", 1.56, 4.4), 0.18)], 0.9, 0.32),
    "Line049OverRadio": (lambda: [speaker(say("D_over2", 12.72, 14.15))], 0.9, 0.32),
    "Line049MyTurn": (lambda: [doctor(say("D_turn", 1.62, 5.35), 0.22)], 0.9, 0.32),
    "Line049NoIllWill": (lambda: [doctor(say("D_illwill", 8.18, 11.42), 0.1)], 0.9, 0.32),
    "Line049Mirror": (lambda: [doctor(say("D_mirror", 11.02, 14.36), 0.1)], 0.9, 0.32),
    "Line049Know": (lambda: [doctor(say("D_know", 13.03, 14.87), 0.22)], 0.9, 0.32),
    "Line049Much": (lambda: [doctor(say("D_much", 0.78, 2.2), 0.12)], 0.9, 0.32),
    "Line049CloseDoor": (lambda: [doctor(say("D_closedoor", 8.24, 9.78), 0.2)], 0.9, 0.32),
    "Line049Better": (lambda: [doctor(say("D_better", 3.14, 3.98), 0.12)], 0.9, 0.32),
    # "Radio" is over the loudspeaker: from the chamber to the desk (the interview), and from the desk to the chamber (the trial).
    "Line049EveningRadio": (lambda: [speaker(say("D_evening", 11.5, 12.45))], 0.9, 0.32),
    "Line049UnwellRadio": (lambda: [speaker(say("D_dontlook", 9.1, 10.28), 0.82)], 0.9, 0.32),
    "Line049EyesRadio": (lambda: [speaker(line(say("D_hush", 10.55, 10.98), 0.75, faster(say("D_yousee", 14.52, 15.95), 0.93)))], 0.9, 0.32),
    "Line049HereRadio": (lambda: [speaker(say("D_here", 0.42, 1.31))], 0.9, 0.32),
    "Line049OlderRadio": (lambda: [speaker(say("D_older", 3.73, 6.95))], 0.9, 0.32),
    "Line049HelpRadio": (lambda: [speaker(say("D_help", 10.985, 12.095, exact=True))], 0.9, 0.32),
    "Line049DoctorRadio": (lambda: [speaker(say("D_doctor", 18.925, 19.88, exact=True))], 0.9, 0.32),
    "Line049WantRadio": (lambda: [speaker(say("D_want", 5.68, 7.15))], 0.9, 0.32),
    "Line049WordsRadio": (lambda: [speaker(say("D_words", 12.412, 18.0, exact=True))], 0.9, 0.32),
    "Line049MyTurnRadio": (lambda: [speaker(say("D_turn", 1.62, 5.35))], 0.9, 0.32),
    "Line049KnowRadio": (lambda: [speaker(say("D_know", 13.03, 14.87))], 0.9, 0.32),
    "Line049CalmRadio": (lambda: [speaker(line(say("D_still2", 8.78, 9.4), 0.55, say("D_still2", 9.84, 10.8)))], 0.9, 0.32),
    "Line049BreathRadio": (lambda: [speaker(line(say("D_breath", 0.86, 1.97), 0.12, say("D_doctor", 19.28, 19.85)))], 0.9, 0.32),
    "VoiceDoctor": (lambda: [wire(mask(faster(d, 0.92)), 1.5) for d in (
        say("D_feel", 1.6, 2.74), line(say("D_still2", 8.8, 9.4), 0.45, say("D_still2", 9.84, 10.8)), say("D_ill3", 9.9, 10.56), say("D_willcure", 5.1, 6.2), say("D_sit", 11.3, 11.95), say("D_morning", 1.45, 2.5), say("D_fear", 2.2, 2.85))], 0.7, 0.2),

    # ---- SCP-939: one voice that it took, many over the intercom, and then the operator's own
    "LineHello": (lambda: [stolen(line(say("S_hello", 1.8, 2.3), 0.45, say("S_who", 9.18, 10.1)), 0.3)], 0.9, 0.32),
    "LinePlease": (lambda: [stolen(line(say("S_please", 7.98, 8.35), 0.5, say("S_took", 4.12, 4.52), 0.05, say("S_others", 9.8, 10.18), 0.55, say("S_letmein", 11.84, 12.5)), 0.28)], 0.9, 0.32),
    "LineThere": (lambda: [stolen(say("S_there3", 1.66, 2.35), 0.05)], 0.9, 0.32),
    "LineOperator": (lambda: [hall(wire(line(say("O_hello3", 6.56, 7.05), 0.45, say("O_anybody", 13.9, 15.25)), 1.6), 1.0, 0.25)], 0.9, 0.32),
    # What it says goes with the experiment it comes out of (Ending939): somebody who froze, somebody who burned, the cartridges of the
    # phonetic desk, somebody in the beam, somebody in the gas.
    "LineHelloCold": (lambda: [stolen(line(say("S_arethere", 2.34, 3.0), 0.4, say("S_arethere", 3.34, 4.2)), 0.3)], 0.9, 0.32),
    "LinePleaseCold": (lambda: [stolen(line(say("S_cold", 12.36, 13.36), 0.6, say("S_socold", 14.16, 15.02)), 0.28)], 0.9, 0.32),
    "LineThereCold": (lambda: [stolen(say("S_areyoucold", 11.74, 12.32), 0.05)], 0.9, 0.32),
    "LineOperatorCold": (lambda: [hall(wire(say("O_cold", 9.42, 12.54), 1.6), 1.0, 0.25)], 0.9, 0.32),
    "LineHelloHot": (lambda: [stolen(say("S_fire", 1.38, 4.95), 0.3)], 0.9, 0.32),
    "LinePleaseHot": (lambda: [stolen(line(say("S_hot", 13.5, 14.28), 0.6, say("S_letmein", 11.84, 12.5)), 0.28)], 0.9, 0.32),
    "LineThereHot": (lambda: [stolen(say("S_warm", 4.18, 4.8), 0.05), stolen(say("S_warm2", 2.18, 4.64), 0.05)], 0.9, 0.32),
    "LineOperatorHot": (lambda: [hall(wire(line(say("O_thirsty", 9.9, 10.75), 1.0, say("O_thirsty", 9.9, 10.75)), 1.6), 1.0, 0.25)], 0.9, 0.32),
    "LineHelloPhonetic": (lambda: [stolen(line(say("P_hello", 8.66, 9.25), 0.6, say("P_name", 13.28, 14.0)), 0.3)], 0.9, 0.32),
    "LinePleasePhonetic": (lambda: [stolen(line(say("P_old", 4.46, 5.5), 0.55, say("P_help", 12.86, 13.3)), 0.28)], 0.9, 0.32),
    "LineTherePhonetic": (lambda: [stolen(say("P_want", 6.6, 7.55), 0.05)], 0.9, 0.32),
    "LineOperatorPhonetic": (lambda: [hall(wire(line(say("O_hello3", 6.56, 7.05), 0.7, say("O_name", 13.66, 14.62)), 1.6), 1.0, 0.25)], 0.9, 0.32),
    "LineHelloRays": (lambda: [stolen(say("S_dark", 4.38, 5.46), 0.3)], 0.9, 0.32),
    "LinePleaseRays": (lambda: [stolen(line(say("S_please", 7.98, 8.35), 0.45, say("S_hurts", 8.38, 9.27), 0.5, say("S_light", 15.1, 15.95)), 0.28)], 0.9, 0.32),
    "LineThereRays": (lambda: [stolen(say("S_seeyou", 12.46, 13.68), 0.05), stolen(say("S_seeyou2", 12.2, 12.79), 0.05)], 0.9, 0.32),
    "LineOperatorRays": (lambda: [hall(wire(say("O_light", 4.28, 5.24), 1.6), 1.0, 0.25)], 0.9, 0.32),
    "LineHelloGas": (lambda: [stolen(say("S_choking", 5.32, 7.96), 0.3)], 0.9, 0.32),
    "LinePleaseGas": (lambda: [stolen(say("S_choking", 8.86, 12.3), 0.28)], 0.9, 0.32),
    "LineThereGas": (lambda: [stolen(say("S_loud", 3.26, 4.68), 0.05)], 0.9, 0.32),
    "LineOperatorGas": (lambda: [hall(wire(say("O_smell", 6.14, 7.46), 1.6), 1.0, 0.25)], 0.9, 0.32),
    # And over the intercom, while the run is on (StolenVoices).
    "VoiceMimicCold": (lambda: [intercom(d) for d in (say("M_cold", 13.68, 15.02), say("M_coldhere", 1.54, 2.72), say("S_socold", 14.16, 15.02))], 0.7, 0.27),
    "VoiceMimicHot": (lambda: [intercom(d) for d in (say("M_hot", 15.64, 16.38), say("M_smoke", 9.68, 11.86), say("S_hot", 13.5, 14.28))], 0.7, 0.27),
    "VoiceMimicPhonetic": (lambda: [intercom(d) for d in (say("M_canhear", 1.6, 3.76), say("M_goaway", 10.68, 13.44), say("S_comein", 3.92, 4.68))], 0.7, 0.27),
    "VoiceMimicRays": (lambda: [intercom(d) for d in (say("M_light", 7.0, 8.86), say("M_nosee", 10.02, 11.5), say("O_light", 4.28, 5.24))], 0.7, 0.27),
    "VoiceMimicGas": (lambda: [intercom(d) for d in (say("M_smell", 16.86, 17.6), say("M_smellthat", 6.24, 7.2), say("M_air", 7.44, 8.66), say("S_choking", 11.28, 12.3))], 0.7, 0.27),
    "VoiceMimic": (lambda: [intercom(d) for d in (
        say("M_david", 15.76, 16.4), say("M_helpme", 8.72, 10.85), say("M_letmein", 8.7, 9.4), say("M_hear", 2.42, 3.26), say("M_answer", 10.4, 11.95),
        say("M_isthat", 4.04, 5.18), say("M_behind", 10.12, 11.3), say("M_helpman", 2.6, 3.7), say("M_anybody", 1.64, 2.35))], 0.7, 0.27),
    "VoiceWhisper": (lambda: [heard("cultist_-_idle_vanilla", *t, k) for k, t in enumerate(((6.2, 8.7), (9.6, 11.7), (14.7, 16.5), (20.5, 22.9)))]
                     + [L(LICH + "hollowman_idle.wav", start=a, length=b - a, hp=200, fade=0.05, tail=0.15)[1] for a, b in ((0.4, 1.7), (10.5, 12.9))], 0.7, 0.21),

    # ---- the phonetic room's cartridges: one reader for all five
    "Phrase": (lambda: [say("P_hello", 8.66, 9.25), say("P_old", 4.46, 5.5), say("P_help", 12.86, 13.3), say("P_name", 13.28, 14.0), say("P_want", 6.6, 7.55)], 0.8, 0.3),
})

os.makedirs(OUT, exist_ok=True)
for key, (make, *loudness) in (PRO_RECIPES if PRO else RECIPES).items():
    if ONLY and key not in ONLY:
        continue
    try:
        clips = make()
    except Exception as missing:  # a pack that was not unpacked
        if not PRO:
            raise
        print(f"{key}: left out ({missing})")
        continue
    for i, clip in enumerate(clips):
        d = clip[1] if isinstance(clip, tuple) else clip
        d = level(d, *loudness)
        path = os.path.abspath(os.path.join(OUT, f"{key}_{i}.ogg"))
        aud.Sound.buffer(d.astype(np.float32).reshape(-1, 1), SR).write(path, SR, 1, aud.FORMAT_S16, aud.CONTAINER_OGG, aud.CODEC_VORBIS, 112000)
        print(f"{key}_{i}  {len(d) / SR:.2f}s  rms {np.sqrt((d ** 2).mean()):.3f}")
