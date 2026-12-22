using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The sounds of interference. Those with a recording in the SoundBank play it; the rest, and any
/// whose recording is missing, are synthesized: voices made by
/// formant synthesis, a glottal pulse train shaped by three vowel resonances gliding from syllable
/// to syllable, pushed through a bad intercom; thuds and bangs; loops for rumble, drone, hum and
/// sizzling corrosion; Geiger ticks; the countermeasure's charging whine.
/// Clips are made once and cached.
/// </summary>
public static class AnomalyAudio
{
    public enum VoiceStyle
    {
        /// <summary>SCP-939's imitation of a victim: higher, frightened, wavering, rising like a question, and slightly wrong.</summary>
        Mimic,
        /// <summary>SCP-049: low, slow, courteous, falling at the end of each phrase.</summary>
        Doctor,
        /// <summary>Breath without a voice: a whisper.</summary>
        Whisper,
    }

    internal const int Rate = 22050;
    static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

    internal static AudioClip Cached(string key, System.Func<AudioClip> make)
    {
        if (!cache.TryGetValue(key, out var clip) || clip == null) cache[key] = clip = make();
        return clip;
    }

    internal static AudioClip Clip(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    internal static void Normalize(float[] d, float peak)
    {
        float max = 1e-5f;
        foreach (var s in d) max = Mathf.Max(max, Mathf.Abs(s));
        float k = peak / max;
        for (int i = 0; i < d.Length; i++) d[i] *= k;
    }

    /// <summary>Makes a loop seamless: the last <paramref name="fade"/> seconds are blended into the start and cut.</summary>
    internal static float[] Loop(float[] d, float fade)
    {
        int n = Mathf.Min(d.Length / 3, Mathf.RoundToInt(fade * Rate));
        var o = new float[d.Length - n];
        for (int i = 0; i < o.Length; i++) o[i] = d[i];
        for (int i = 0; i < n; i++)
        {
            float w = i / (float)n;
            o[i] = d[i] * w + d[o.Length + i] * (1f - w);
        }
        return o;
    }

    /// <summary>A two-pole band-pass (constant peak gain), retuned as its centre moves.</summary>
    internal struct Resonator
    {
        float b0, b2, a1, a2, x1, x2, y1, y2;

        public void Tune(float f, float q)
        {
            float w = 2f * Mathf.PI * Mathf.Clamp(f, 40f, Rate * 0.45f) / Rate;
            float alpha = Mathf.Sin(w) / (2f * q);
            float a0 = 1f + alpha;
            b0 = alpha / a0; b2 = -alpha / a0; a1 = -2f * Mathf.Cos(w) / a0; a2 = (1f - alpha) / a0;
        }

        public float Step(float x)
        {
            float y = b0 * x + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            return y;
        }
    }

    // Vowel formants (F1, F2, F3) in Hz: a, e, i, o, u, and the neutral vowel.
    static readonly Vector3[] Vowels =
    {
        new Vector3(730, 1090, 2440), new Vector3(530, 1840, 2480), new Vector3(270, 2290, 3010),
        new Vector3(570, 840, 2410), new Vector3(300, 870, 2240), new Vector3(640, 1190, 2390),
    };

    // ---------------------------------------------------------------- voices

    /// <summary>SCP-939 with its voices dropped: a snarl, or without a recording a stolen voice pitched into one.</summary>
    public static AudioClip Snarl(int seed) => SoundBank.Take("Snarl", seed) ?? Voice(seed, VoiceStyle.Mimic);

    /// <summary>A phrase of murmured speech in a style: words you can almost make out.</summary>
    public static AudioClip Voice(int seed, VoiceStyle style) => Cached($"voice{style}{seed}", () => MakeVoice(seed, style));

    static AudioClip MakeVoice(int seed, VoiceStyle style)
    {
        var rng = new System.Random(seed * 7919 + (int)style * 104729);
        float R() => (float)rng.NextDouble();

        // The phrase: words of one to three syllables with short gaps.
        var syllables = new List<(float start, float length, Vector3 formants, bool consonant, float stress)>();
        float t = 0.08f;
        int words = style == VoiceStyle.Doctor ? 3 + rng.Next(3) : 2 + rng.Next(3);
        float formantScale = style == VoiceStyle.Mimic ? 1.14f : style == VoiceStyle.Doctor ? 0.94f : 1.05f;
        for (int w = 0; w < words; w++)
        {
            int count = 1 + rng.Next(style == VoiceStyle.Doctor ? 3 : 2);
            for (int s = 0; s < count; s++)
            {
                float length = style == VoiceStyle.Doctor ? 0.17f + R() * 0.14f : 0.12f + R() * 0.12f;
                syllables.Add((t, length, Vowels[rng.Next(Vowels.Length)] * formantScale, R() < 0.55f, s == 0 ? 1f : 0.75f));
                t += length;
            }
            t += style == VoiceStyle.Doctor ? 0.12f + R() * 0.18f : 0.06f + R() * 0.14f;
        }
        float duration = t + 0.25f;
        var data = new float[Mathf.CeilToInt(duration * Rate)];

        float f0 = style == VoiceStyle.Mimic ? 205f : 98f;
        float phase = 0f, jitter = 0f;
        var f1 = new Resonator(); var f2 = new Resonator(); var f3 = new Resonator();
        var hiss = new Resonator(); hiss.Tune(4200f, 1.2f);
        Vector3 formants = syllables[0].formants;
        int syl = 0;
        float lp = 0f, hp = 0f, hold = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float time = i / (float)Rate;
            while (syl < syllables.Count - 1 && time >= syllables[syl + 1].start) syl++;
            var cur = syllables[syl];
            float u = Mathf.Clamp01((time - cur.start) / cur.length);
            bool voiced = time >= cur.start && time < cur.start + cur.length;

            // Glide towards the syllable's vowel; retune every 32 samples.
            formants = Vector3.Lerp(formants, cur.formants, 0.0025f);
            if ((i & 31) == 0)
            {
                f1.Tune(formants.x, 7f);
                f2.Tune(formants.y, 11f);
                f3.Tune(formants.z, 13f);
            }

            // Pitch: the style's contour, vibrato and jitter.
            float phraseU = time / duration;
            float contour = style == VoiceStyle.Mimic
                ? 1f + 0.25f * u * cur.stress + 0.3f * Mathf.Max(0f, phraseU - 0.7f) // rising, pleading
                : 1.08f - 0.18f * phraseU - 0.06f * u;                                // settling, falling
            if ((i & 63) == 0) jitter = (R() - 0.5f) * (style == VoiceStyle.Mimic ? 0.06f : 0.02f);
            float vibrato = style == VoiceStyle.Mimic ? 0.045f * Mathf.Sin(time * 2f * Mathf.PI * 6.5f) : 0.015f * Mathf.Sin(time * 2f * Mathf.PI * 4.2f);
            float f = f0 * contour * (1f + vibrato + jitter);
            phase += f / Rate;
            if (phase >= 1f) phase -= 1f;

            // Source: a glottal pulse (open for 40 % of each period) and breath.
            float pulse = phase < 0.4f ? Mathf.Sin(Mathf.PI * phase / 0.4f) : 0f;
            float noise = R() * 2f - 1f;
            float breath = style == VoiceStyle.Whisper ? 1f : 0.12f;
            float source = style == VoiceStyle.Whisper ? noise * 0.6f : pulse - 0.32f + noise * breath;

            float env = voiced ? Mathf.Clamp01(u * cur.length / 0.018f) * Mathf.Clamp01((1f - u) * cur.length / 0.045f) * cur.stress : 0f;
            float s = (f1.Step(source) * 1.0f + f2.Step(source) * 0.62f + f3.Step(source) * 0.3f) * env;

            // A consonant at the start of some syllables: a short fricative.
            if (cur.consonant && time >= cur.start && time < cur.start + 0.035f)
                s += hiss.Step(noise) * 0.5f * (1f - (time - cur.start) / 0.035f);

            data[i] = s;
        }

        // Through the intercom: band-limited, a little crushed; the mimic sample-held to wrongness.
        int holdEvery = style == VoiceStyle.Mimic ? 3 : 2;
        for (int i = 0; i < data.Length; i++)
        {
            lp += (data[i] - lp) * 0.55f;
            hp += (lp - hp) * 0.08f;
            float x = lp - hp;
            if (i % holdEvery == 0) hold = x;
            data[i] = Mathf.Round(hold * 48f) / 48f + ((float)rng.NextDouble() - 0.5f) * 0.004f;
        }
        Normalize(data, 0.8f);
        for (int i = 0; i < data.Length; i++) data[i] = (float)System.Math.Tanh(data[i] * 1.6f) * 0.75f;
        return Clip("Voice", data);
    }

    // ---------------------------------------------------------------- impacts

    /// <summary>Something heavy hitting the wall or floor: a low boom with a gritty edge and rattle.</summary>
    public static AudioClip Thud(int seed) => SoundBank.Take("Thud", seed) ?? Cached("thud" + seed, () =>
    {
        var rng = new System.Random(seed + 11);
        var d = new float[(int)(Rate * 1.1f)];
        float lp = 0f, ph = 0f;
        float pitch = 48f + seed % 3 * 6f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            ph += pitch * (1f + 1.5f * Mathf.Exp(-t * 18f)) / Rate;
            float boom = Mathf.Sin(ph * 2f * Mathf.PI) * Mathf.Exp(-t * 4.2f);
            lp += (((float)rng.NextDouble() * 2f - 1f) - lp) * 0.08f;
            float grit = lp * Mathf.Exp(-t * 14f) * 1.2f;
            float rattle = t > 0.08f ? ((float)rng.NextDouble() * 2f - 1f) * 0.06f * Mathf.Exp(-(t - 0.08f) * 9f) * (Mathf.Sin(t * 90f) > 0.6f ? 1f : 0f) : 0f;
            d[i] = boom + grit + rattle;
        }
        Normalize(d, 0.9f);
        return Clip("Thud", d);
    });

    /// <summary>A fist or body against a steel door: a thud with the door's metal ringing.</summary>
    public static AudioClip Bang(int seed) => SoundBank.Take("Bang", seed) ?? Cached("bang" + seed, () =>
    {
        var thud = new float[Thud(seed).samples];
        Thud(seed).GetData(thud, 0);
        var d = new float[(int)(Rate * 1.3f)];
        float[] partials = { 173f, 241f, 409f, 617f, 883f };
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float ring = 0f;
            for (int k = 0; k < partials.Length; k++)
                ring += Mathf.Sin(2f * Mathf.PI * partials[k] * (1f + seed * 0.013f) * t) * Mathf.Exp(-t * (3f + k * 1.6f)) / (k + 1.5f);
            d[i] = (i < thud.Length ? thud[i] * 0.8f : 0f) + ring * 0.7f;
        }
        Normalize(d, 0.9f);
        return Clip("Bang", d);
    });

    // ---------------------------------------------------------------- loops

    /// <summary>Low brown-noise rumble, as of something heavy moving in the structure.</summary>
    public static AudioClip Rumble() => SoundBank.Any("Rumble") ?? Cached("rumble", () =>
    {
        var rng = new System.Random(3);
        var d = new float[(int)(Rate * 4.5f)];
        float brown = 0f, lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            brown = Mathf.Clamp(brown + ((float)rng.NextDouble() * 2f - 1f) * 0.02f, -1f, 1f) * 0.999f;
            lp += (brown - lp) * 0.03f;
            float t = i / (float)Rate;
            d[i] = lp * (0.7f + 0.3f * Mathf.Sin(t * 1.3f));
        }
        Normalize(d, 0.8f);
        return Clip("Rumble", Loop(d, 0.5f));
    });

    /// <summary>A sub-bass drone with slow beating: dread.</summary>
    public static AudioClip Drone() => SoundBank.Any("Drone") ?? Cached("drone", () =>
    {
        var d = new float[(int)(Rate * 6.5f)];
        float[] f = { 41.2f, 41.9f, 61.7f, 82.6f, 123.1f };
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate, s = 0f;
            for (int k = 0; k < f.Length; k++) s += Mathf.Sin(2f * Mathf.PI * f[k] * t + k) / (k + 1f);
            d[i] = s * (0.75f + 0.25f * Mathf.Sin(t * 0.9f));
        }
        Normalize(d, 0.8f);
        return Clip("Drone", Loop(d, 0.5f));
    });

    /// <summary>Corrosion: hiss, crackle, the odd wet drip.</summary>
    public static AudioClip Sizzle() => Cached("sizzle", () =>
    {
        var rng = new System.Random(5);
        var d = new float[(int)(Rate * 5f)];
        float hp = 0f, prev = 0f, dripT = -1f, dripF = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            hp = n - prev; prev = n;
            float crackle = rng.NextDouble() < 0.004 ? (float)rng.NextDouble() * 2f - 1f : 0f;
            if (dripT < 0f && rng.NextDouble() < 0.00012) { dripT = 0f; dripF = 1100f + (float)rng.NextDouble() * 500f; }
            float drip = 0f;
            if (dripT >= 0f)
            {
                drip = Mathf.Sin(2f * Mathf.PI * dripF * Mathf.Exp(-dripT * 9f) * dripT) * Mathf.Exp(-dripT * 22f);
                dripT += 1f / Rate;
                if (dripT > 0.3f) dripT = -1f;
            }
            d[i] = hp * 0.08f * (0.6f + 0.4f * Mathf.PerlinNoise(t * 2f, 0.3f)) + crackle * 0.8f + drip * 0.6f;
        }
        Normalize(d, 0.7f);
        return Clip("Sizzle", Loop(d, 0.3f));
    });

    /// <summary>An open line: band-limited hiss with a slow flutter (an intercom channel, air in a duct).</summary>
    public static AudioClip Hiss() => SoundBank.Any("Hiss") ?? Cached("hiss", () =>
    {
        var rng = new System.Random(29);
        var d = new float[(int)(Rate * 4f)];
        float lp = 0f, hp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += (n - lp) * 0.35f;
            hp += (lp - hp) * 0.04f;
            d[i] = (lp - hp) * (0.7f + 0.3f * Mathf.PerlinNoise(t * 1.7f, 0.9f));
        }
        Normalize(d, 0.5f);
        return Clip("Hiss", Loop(d, 0.4f));
    });

    /// <summary>Electrical hum: mains and its buzzing harmonics, for saturated electronics.</summary>
    public static AudioClip Hum() => SoundBank.Any("Hum") ?? Cached("hum", () =>
    {
        var d = new float[(int)(Rate * 2.5f)];
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float s = Mathf.Sin(2f * Mathf.PI * 50f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 100f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 150f * t);
            d[i] = Mathf.Clamp(s * 1.6f, -1f, 1f) * 0.5f + 0.15f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 300f * t)) * 0.3f;
        }
        Normalize(d, 0.6f);
        return Clip("Hum", Loop(d, 0.2f));
    });

    // ---------------------------------------------------------------- one-shots

    /// <summary>One Geiger counter tick.</summary>
    public static AudioClip Tick() => Cached("tick", () =>
    {
        var rng = new System.Random(9);
        var d = new float[Rate / 120];
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            d[i] = (((float)rng.NextDouble() * 2f - 1f) * 0.6f + Mathf.Sin(2f * Mathf.PI * 3800f * t) * 0.5f) * Mathf.Exp(-t * 900f);
        }
        return Clip("Tick", d);
    });

    /// <summary>A burst of radio static.</summary>
    public static AudioClip Static() => SoundBank.Any("Static") ?? Cached("static", () =>
    {
        var rng = new System.Random(13);
        var d = new float[(int)(Rate * 0.7f)];
        float prev = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            float hp = n - prev * 0.7f; prev = n;
            float flutter = 0.5f + 0.5f * Mathf.PerlinNoise(t * 40f, 0.5f);
            d[i] = hp * flutter * Mathf.Clamp01(t * 60f) * Mathf.Clamp01((0.7f - t) * 10f);
        }
        Normalize(d, 0.6f);
        return Clip("Static", d);
    });

    /// <summary>The countermeasure charging: a rising electrical whine.</summary>
    public static AudioClip Whine(float seconds) => Cached("whine" + seconds, () =>
    {
        var d = new float[(int)(Rate * seconds)];
        float ph = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float u = i / (float)d.Length;
            float f = 180f * Mathf.Pow(8f, u);
            ph += f / Rate;
            float s = Mathf.Sin(2f * Mathf.PI * ph) + 0.35f * Mathf.Sin(4f * Mathf.PI * ph) + 0.15f * Mathf.Sin(6f * Mathf.PI * ph);
            d[i] = s * (0.25f + 0.75f * u) * Mathf.Clamp01(u * 30f);
        }
        Normalize(d, 0.45f);
        return Clip("Whine", d);
    });

    /// <summary>Audio feedback: a speaker howling.</summary>
    public static AudioClip Screech() => SoundBank.Any("Screech") ?? Cached("screech", () =>
    {
        var d = new float[(int)(Rate * 1.8f)];
        float ph = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float f = 2150f + 60f * Mathf.Sin(t * 2f * Mathf.PI * 5.5f) + t * 120f;
            ph += f / Rate;
            float s = Mathf.Sin(2f * Mathf.PI * ph) + 0.3f * Mathf.Sin(6f * Mathf.PI * ph);
            d[i] = Mathf.Clamp(s * 1.4f, -1f, 1f) * Mathf.Clamp01(t * 3f) * Mathf.Clamp01((1.8f - t) * 8f);
        }
        Normalize(d, 0.5f);
        return Clip("Screech", d);
    });

    /// <summary>A countermeasure firing: a heavy relay, then air rushing out.</summary>
    public static AudioClip Clunk() => SoundBank.Any("Clunk") ?? Cached("clunk", () =>
    {
        var rng = new System.Random(17);
        var d = new float[(int)(Rate * 1.4f)];
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float thump = Mathf.Sin(2f * Mathf.PI * 85f * t) * Mathf.Exp(-t * 18f);
            float click = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 400f);
            lp += (((float)rng.NextDouble() * 2f - 1f) - lp) * 0.3f;
            float air = lp * Mathf.Clamp01((t - 0.05f) * 10f) * Mathf.Exp(-t * 2.2f) * 0.5f;
            d[i] = thump + click * 0.6f + air;
        }
        Normalize(d, 0.8f);
        return Clip("Clunk", d);
    });

    /// <summary>A countermeasure refused: a dull buzzer.</summary>
    public static AudioClip Buzzer() => Cached("buzzer", () =>
    {
        var d = new float[(int)(Rate * 0.45f)];
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            d[i] = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 110f * t)) * 0.4f * Mathf.Clamp01((0.45f - t) * 20f);
        }
        return Clip("Buzzer", d);
    });

    /// <summary>The moment containment is lost: a dissonant cluster that hits, swells and is cut.</summary>
    public static AudioClip Stinger() => SoundBank.Any("Stinger") ?? Cached("stinger", () =>
    {
        var rng = new System.Random(23);
        var d = new float[(int)(Rate * 3.2f)];
        float[] f = { 55f, 58.3f, 77.8f, 110f, 116.5f, 155.6f, 233f };
        var ph = new float[f.Length];
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate, s = 0f;
            for (int k = 0; k < f.Length; k++)
            {
                ph[k] += f[k] * (1f + 0.004f * Mathf.Sin(t * (3f + k))) / Rate;
                s += (ph[k] % 1f * 2f - 1f) / (k * 0.5f + 1f); // saws
            }
            lp += (s - lp) * 0.12f;
            float hit = Mathf.Exp(-t * 3f) + 0.5f * Mathf.Clamp01(t / 2.6f);
            float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 6f) * 0.5f;
            d[i] = (lp * hit + noise) * Mathf.Clamp01((3.2f - t) * 25f);
        }
        Normalize(d, 0.9f);
        return Clip("Stinger", d);
    });

    /// <summary>
    /// Its scream into the lens: a torn throat (saws pushed through moving vowels), a cluster of
    /// howling partials that slides up and shakes, a sub drop underneath, all clipped hard. It hits
    /// at once and is cut dead. The recorded ones are a voice for each subject.
    /// </summary>
    public static AudioClip Shriek(SubjectId who) => SoundBank.Any("Shriek" + SubjectCatalog.Of(who).Code) ?? Shriek();

    static AudioClip Shriek() => Cached("shriek", () =>
    {
        var rng = new System.Random(41);
        const float length = 1.5f;
        var d = new float[(int)(Rate * length)];
        float[] partials = { 611f, 833f, 1187f, 1571f, 2093f, 2749f };
        var ph = new float[partials.Length];
        var f1 = new Resonator(); var f2 = new Resonator();
        float throat = 0f, sub = 0f, wobble = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate, u = t / length;
            if ((i & 127) == 0) wobble = Mathf.Lerp(wobble, (float)rng.NextDouble() * 2f - 1f, 0.6f);
            if ((i & 31) == 0)
            {
                f1.Tune(Mathf.Lerp(950f, 700f, u) + 120f * wobble, 4f);
                f2.Tune(Mathf.Lerp(2500f, 1700f, u) + 260f * wobble, 5f);
            }
            float rise = 1f + 0.35f * Mathf.Clamp01(t * 6f) - 0.2f * u;
            throat += 137f * rise * (1f + 0.12f * wobble) / Rate;
            float noise = (float)rng.NextDouble() * 2f - 1f;
            float raw = (throat % 1f * 2f - 1f) * (0.6f + 0.4f * Mathf.Sin(t * 2f * Mathf.PI * 34f)) + noise * 0.55f;
            float voice = f1.Step(raw) * 1.5f + f2.Step(raw) * 1.2f;
            float howl = 0f;
            for (int k = 0; k < partials.Length; k++)
            {
                ph[k] += partials[k] * rise * (1f + 0.02f * Mathf.Sin(t * (31f + 7f * k)) + 0.015f * wobble) / Rate;
                howl += Mathf.Sin(2f * Mathf.PI * ph[k]) / (1f + 0.35f * k);
            }
            sub += Mathf.Lerp(78f, 31f, Mathf.Clamp01(t * 1.6f)) / Rate;
            float boom = Mathf.Sin(2f * Mathf.PI * sub) * Mathf.Exp(-t * 1.6f);
            float s = voice * 1.4f + howl * 0.32f + boom * 1.1f + noise * 0.7f * Mathf.Exp(-t * 14f);
            d[i] = (float)System.Math.Tanh(s * 2.1f) * Mathf.Clamp01(t * 400f) * Mathf.Clamp01((length - t) * 60f);
        }
        Normalize(d, 0.95f);
        return Clip("Shriek", d);
    });

    /// <summary>The dark given weight: a very low hit that opens slowly, for a shape coming out of the black.</summary>
    public static AudioClip Dread() => SoundBank.Any("Dread") ?? Cached("dread", () =>
    {
        var rng = new System.Random(43);
        var d = new float[(int)(Rate * 2.8f)];
        float p1 = 0f, p2 = 0f, lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            p1 += 36f * (1f + 1.2f * Mathf.Exp(-t * 7f)) / Rate;
            p2 += (52f + 1.5f * Mathf.Sin(t * 2.1f)) / Rate;
            lp += (((float)rng.NextDouble() * 2f - 1f) - lp) * 0.02f;
            float hit = Mathf.Sin(2f * Mathf.PI * p1) * Mathf.Exp(-t * 1.9f);
            float swell = (p2 % 1f * 2f - 1f) * 0.16f * Mathf.Clamp01(t * 0.9f) * Mathf.Clamp01((2.8f - t) * 1.6f);
            float air = lp * 2.4f * Mathf.Clamp01(t * 1.2f) * Mathf.Clamp01((2.8f - t) * 1.6f);
            d[i] = hit + swell + air;
        }
        Normalize(d, 0.9f);
        return Clip("Dread", d);
    });
}
