using UnityEngine;

/// <summary>
/// The sounds of the control room and the halls round it: recorded where the SoundBank has them,
/// synthesized where not (AnomalyAudio):
/// the room's tone and the draught in the halls, old lamps popping and striking, the shutters, steps,
/// knocks, pipes, metal under strain, breathing, a heartbeat, a music box somewhere it shouldn't be.
/// </summary>
public static class OfficeAudio
{
    const int Rate = AnomalyAudio.Rate;

    static AudioClip Make(string key, float seconds, int seed, System.Func<float, System.Random, float> sample, float peak, float loop = 0f) => AnomalyAudio.Cached("office_" + key, () =>
    {
        var rng = new System.Random(seed);
        var d = new float[(int)(Rate * seconds)];
        for (int i = 0; i < d.Length; i++) d[i] = sample(i / (float)Rate, rng);
        AnomalyAudio.Normalize(d, peak);
        return AnomalyAudio.Clip(key, loop > 0f ? AnomalyAudio.Loop(d, loop) : d);
    });

    static float White(System.Random r) => (float)r.NextDouble() * 2f - 1f;
    static float Sin(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);

    // ---------------------------------------------------------------- beds

    /// <summary>The control room itself: ventilation behind the wall, a transformer, the CRT's whistle.</summary>
    public static AudioClip RoomTone()
    {
        if (SoundBank.Take("RoomTone") is AudioClip recorded) return recorded;
        float lp = 0f, lp2 = 0f;
        return Make("RoomTone", 9f, 101, (t, r) =>
        {
            lp += (White(r) - lp) * 0.045f;
            lp2 += (lp - lp2) * 0.05f;
            float hum = Sin(50f, t) * 0.03f + Sin(100f, t) * 0.045f + Sin(150f, t) * 0.012f + Sin(300f, t) * 0.004f;
            return lp2 * (1f + 0.25f * Mathf.Sin(t * 0.9f)) + hum + Sin(7800f, t) * 0.0015f;
        }, 0.5f, 1f);
    }

    /// <summary>Air moving in the empty halls: a hollow, wandering moan.</summary>
    public static AudioClip HallWind()
    {
        if (SoundBank.Take("HallWind") is AudioClip recorded) return recorded;
        var a = new AnomalyAudio.Resonator(); var b = new AnomalyAudio.Resonator(); var c = new AnomalyAudio.Resonator();
        int n = 0;
        return Make("HallWind", 14f, 103, (t, r) =>
        {
            if ((n++ & 63) == 0)
            {
                a.Tune(118f + 26f * Mathf.PerlinNoise(t * 0.4f, 0.2f), 14f);
                b.Tune(236f + 70f * Mathf.PerlinNoise(t * 0.3f, 4.2f), 18f);
                c.Tune(505f + 150f * Mathf.PerlinNoise(t * 0.55f, 8.1f), 22f);
            }
            float x = White(r);
            float gust = 0.45f + 0.55f * Mathf.PerlinNoise(t * 0.5f, 1.7f);
            return (a.Step(x) + b.Step(x) * 0.6f * gust + c.Step(x) * 0.28f * gust * gust) * gust;
        }, 0.6f, 2f);
    }

    /// <summary>A desk fan with a worn bearing.</summary>
    public static AudioClip Fan()
    {
        float lp = 0f;
        return Make("Fan", 4f, 107, (t, r) =>
        {
            lp += (White(r) - lp) * 0.12f;
            float blade = 0.75f + 0.25f * Sin(22f, t);
            float tick = Mathf.Pow(Mathf.Max(0f, Sin(7.33f, t)), 60f) * White(r) * 0.35f;
            return lp * blade + Sin(98f, t) * 0.02f + tick * 0.4f;
        }, 0.5f, 0.4f);
    }

    /// <summary>The shutter's motor winding it up.</summary>
    public static AudioClip ShutterMotor()
    {
        if (SoundBank.Take("ShutterMotor") is AudioClip recorded) return recorded;
        float lp = 0f;
        return Make("ShutterMotor", 1.6f, 109, (t, r) =>
        {
            lp += (White(r) - lp) * 0.35f;
            float ratchet = Mathf.Pow(0.5f + 0.5f * Sin(17f, t), 12f);
            return (Mathf.Sign(Sin(61f, t)) * 0.18f + Sin(122f, t) * 0.22f + lp * 0.25f) * (0.6f + 0.4f * ratchet) + ratchet * White(r) * 0.25f;
        }, 0.6f, 0.15f);
    }

    /// <summary>Slow breathing, close: out, a rattle, in.</summary>
    public static AudioClip Breathing()
    {
        if (SoundBank.Take("Breathing") is AudioClip recorded) return recorded;
        var f = new AnomalyAudio.Resonator(); var g = new AnomalyAudio.Resonator();
        int n = 0;
        return Make("Breathing", 6.4f, 113, (t, r) =>
        {
            float u = t % 3.2f;
            bool outward = u < 1.5f;
            float env = outward ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(u / 1.5f)) : 0.55f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((u - 1.75f) / 1.05f));
            if (u > 1.5f && u < 1.75f) env = 0f;
            if ((n++ & 31) == 0) { f.Tune(outward ? 560f - 160f * u : 880f, 3.2f); g.Tune(outward ? 1500f : 2300f, 4f); }
            float x = White(r);
            float rattle = outward ? 0.6f + 0.4f * Mathf.Sign(Mathf.Sin(t * 210f + 3f * Mathf.Sin(t * 13f))) : 1f;
            return (f.Step(x) + 0.35f * g.Step(x)) * env * rattle;
        }, 0.7f, 0.1f);
    }

    /// <summary>Two beats: the operator's own heart, once it is near.</summary>
    public static AudioClip Heartbeat() => SoundBank.Any("Heartbeat") ?? Make("Heartbeat", 0.7f, 127, (t, r) =>
    {
        float Beat(float at, float k) => t < at ? 0f : Mathf.Sin(2f * Mathf.PI * (44f + 26f * Mathf.Exp(-(t - at) * 40f)) * (t - at)) * Mathf.Exp(-(t - at) * 17f) * k;
        return Beat(0.01f, 1f) + Beat(0.24f, 0.7f);
    }, 0.95f);

    // ---------------------------------------------------------------- lamps, doors, hands

    /// <summary>A control with bad contacts (ControlFaults).</summary>
    public static AudioClip BadContact()
    {
        float lp = 0f, spit = 0f;
        return Make("BadContact", 2.3f, 211, (t, r) =>
        {
            // Mains hum breaking up over a loose contact, and it spitting.
            float gate = Mathf.PerlinNoise(t * 21f, 4.3f) > 0.47f ? 1f : 0.12f;
            if (r.NextDouble() < 0.0011) spit = 1f;
            spit *= 0.994f;
            lp += (White(r) - lp) * 0.6f;
            float hum = Mathf.Clamp(Sin(100f, t) * 1.7f + Sin(300f, t) * 0.5f, -0.75f, 0.75f);
            return hum * 0.42f * gate + lp * (0.1f * gate + spit * 0.9f);
        }, 0.6f, 0.12f);
    }

    /// <summary>A lamp's filament going.</summary>
    public static AudioClip LampPop() => SoundBank.Any("LampPop") ?? Make("LampPop", 0.5f, 131, (t, r) =>
        White(r) * Mathf.Exp(-t * 260f) + Sin(1900f, t) * Mathf.Exp(-t * 60f) * 0.25f + Sin(100f, t) * Mathf.Exp(-t * 14f) * 0.3f, 0.8f);

    /// <summary>A tube striking: starter clicks and a buzz that catches.</summary>
    public static AudioClip LampStrike() => SoundBank.Any("LampStrike") ?? Make("LampStrike", 1.2f, 137, (t, r) =>
    {
        float s = 0f;
        foreach (var at in new[] { 0.02f, 0.21f, 0.33f, 0.62f }) if (t > at) s += White(r) * Mathf.Exp(-(t - at) * 320f) + Sin(2600f, t - at) * Mathf.Exp(-(t - at) * 90f) * 0.3f;
        return s + Mathf.Sign(Sin(100f, t)) * 0.07f * Mathf.Clamp01((t - 0.6f) * 4f) * Mathf.Clamp01((1.2f - t) * 3f);
    }, 0.7f);

    public static AudioClip Latch() => SoundBank.Any("Latch") ?? Make("Latch", 0.35f, 139, (t, r) =>
        White(r) * Mathf.Exp(-t * 150f) * 0.7f + Sin(210f, t) * Mathf.Exp(-t * 30f) + (t > 0.09f ? White(r) * Mathf.Exp(-(t - 0.09f) * 200f) * 0.5f : 0f), 0.8f);

    /// <summary>A steel shutter hitting the floor: a boom, and its slats ringing after.</summary>
    public static AudioClip ShutterSlam()
    {
        if (SoundBank.Take("ShutterSlam") is AudioClip recorded) return recorded;
        float lp = 0f;
        return Make("ShutterSlam", 1.8f, 149, (t, r) =>
        {
            lp += (White(r) - lp) * 0.25f;
            float boom = Mathf.Sin(2f * Mathf.PI * (52f + 40f * Mathf.Exp(-t * 25f)) * t) * Mathf.Exp(-t * 6f);
            float ring = 0f;
            float[] f = { 311f, 457f, 688f, 941f, 1370f, 1822f };
            for (int k = 0; k < f.Length; k++) ring += Sin(f[k], t + k * 0.01f) * Mathf.Exp(-t * (4f + k * 1.8f)) / (k + 2f);
            float rattle = lp * Mathf.Exp(-t * 5f) * (0.5f + 0.5f * Mathf.Sign(Mathf.Sin(t * 150f)));
            return boom * 1.1f + ring * 0.8f + rattle * 0.9f + White(r) * Mathf.Exp(-t * 90f) * 0.8f;
        }, 0.95f);
    }

    /// <summary>The flashlight's switch.</summary>
    public static AudioClip Switch() => SoundBank.Any("Switch") ?? Make("Switch", 0.09f, 151, (t, r) => White(r) * Mathf.Exp(-t * 420f) + Sin(1300f, t) * Mathf.Exp(-t * 160f) * 0.5f, 0.6f);

    // ---------------------------------------------------------------- what is out there

    /// <summary>A step on wet concrete. Kinds: 0 a boot, 1 a claw, 2 a bare foot dragged through slime.</summary>
    public static AudioClip Step(int kind, int seed)
    {
        if (SoundBank.Take(kind == 1 ? "StepClaw" : kind == 2 ? "StepWet" : "StepBoot", seed) is AudioClip recorded) return recorded;
        float lp = 0f;
        return Make($"Step{kind}_{seed}", kind == 2 ? 0.75f : 0.4f, 157 + seed * 7 + kind * 31, (t, r) =>
        {
            float n = White(r);
            lp += (n - lp) * (kind == 1 ? 0.6f : 0.16f);
            float thump = Sin(kind == 1 ? 120f : 72f + seed * 5f, t) * Mathf.Exp(-t * 34f);
            if (kind == 1)
            {
                float claws = 0f;
                for (int k = 0; k < 4; k++) { float at = 0.012f * k + 0.003f * seed; if (t > at) claws += n * Mathf.Exp(-(t - at) * 380f); }
                return thump * 0.7f + claws * 0.6f;
            }
            if (kind == 2)
            {
                float drag = lp * Mathf.Clamp01(t * 6f) * Mathf.Clamp01((0.7f - t) * 5f) * (0.55f + 0.45f * Mathf.PerlinNoise(t * 60f, seed));
                return thump * 0.6f + drag * 1.3f;
            }
            float grit = lp * Mathf.Exp(-t * 26f) * 0.9f;
            return thump + grit + (t > 0.11f ? lp * Mathf.Exp(-(t - 0.11f) * 40f) * 0.5f : 0f);
        }, 0.8f);
    }

    /// <summary>Knuckles on glass or steel: three, unhurried.</summary>
    public static AudioClip Knock(int seed) => SoundBank.Take("Knock", seed) ?? Make("Knock" + seed, 1.7f, 167 + seed, (t, r) =>
    {
        float s = 0f;
        for (int k = 0; k < 3; k++)
        {
            float at = k * (0.38f + 0.05f * seed);
            if (t < at) continue;
            float u = t - at;
            s += Sin(410f + seed * 35f, u) * Mathf.Exp(-u * 38f) * 0.7f + Sin(158f, u) * Mathf.Exp(-u * 24f) + White(r) * Mathf.Exp(-u * 500f) * 0.5f;
        }
        return s;
    }, 0.8f);

    /// <summary>Steel under strain, a long way off.</summary>
    public static AudioClip Groan(int seed)
    {
        if (SoundBank.Take("Groan", seed) is AudioClip recorded) return recorded;
        var a = new AnomalyAudio.Resonator(); var b = new AnomalyAudio.Resonator();
        float ph = 0f;
        int n = 0;
        return Make("Groan" + seed, 4.2f, 173 + seed, (t, r) =>
        {
            float bend = Mathf.PerlinNoise(t * 0.8f, seed * 3.1f);
            float f = 46f + seed * 9f + 58f * bend * Mathf.Sin(t * 0.75f);
            ph += f / Rate;
            // Stick and slip: a rough saw through two resonances.
            float saw = (ph % 1f) * 2f - 1f;
            if ((n++ & 63) == 0) { a.Tune(180f + 160f * bend, 9f); b.Tune(610f + 240f * bend, 12f); }
            float env = Mathf.Clamp01(t * 1.2f) * Mathf.Clamp01((4.2f - t) * 0.8f);
            return (a.Step(saw) + b.Step(saw) * 0.45f + White(r) * 0.01f) * env * (0.4f + 0.6f * bend);
        }, 0.8f);
    }

    /// <summary>A pipe struck somewhere down the line, two or three times.</summary>
    public static AudioClip Pipe(int seed) => SoundBank.Take("Pipe", seed) ?? Make("Pipe" + seed, 2.4f, 179 + seed, (t, r) =>
    {
        float s = 0f;
        int hits = 1 + seed % 3;
        for (int k = 0; k < hits; k++)
        {
            float at = k * (0.31f + 0.12f * (seed % 2));
            if (t < at) continue;
            float u = t - at, f = 288f + seed * 37f;
            s += (Sin(f, u) * Mathf.Exp(-u * 3.2f) + Sin(f * 2.71f, u) * Mathf.Exp(-u * 5.5f) * 0.5f + Sin(f * 5.18f, u) * Mathf.Exp(-u * 9f) * 0.25f) * (1f - 0.25f * k);
        }
        return s;
    }, 0.7f);

    public static AudioClip Drip(int seed) => SoundBank.Take("Drip", seed) ?? Make("Drip" + seed, 0.45f, 181 + seed, (t, r) =>
        Mathf.Sin(2f * Mathf.PI * (820f + seed * 140f) * t * (1f + 2.2f * t)) * Mathf.Exp(-t * 26f) + (t > 0.06f ? Sin(1500f + seed * 90f, t) * Mathf.Exp(-(t - 0.06f) * 60f) * 0.35f : 0f), 0.6f);

    /// <summary>Something heavy shifted a little on the floor, where nobody is.</summary>
    public static AudioClip Scrape(int seed)
    {
        if (SoundBank.Take("Scrape", seed) is AudioClip recorded) return recorded;
        var a = new AnomalyAudio.Resonator();
        a.Tune(640f + seed * 130f, 6f);
        return Make("Scrape" + seed, 0.9f, 191 + seed, (t, r) =>
            a.Step(White(r) * (Mathf.PerlinNoise(t * 85f, seed) > 0.42f ? 1f : 0.15f)) * Mathf.Clamp01(t * 14f) * Mathf.Clamp01((0.85f - t) * 6f), 0.7f);
    }

    /// <summary>
    /// A music box running down, badly out of tune, in some room along the hall. A few plain notes,
    /// not a tune anyone wrote.
    /// </summary>
    public static AudioClip MusicBox() => AnomalyAudio.Cached("office_MusicBox", () =>
    {
        var rng = new System.Random(193);
        float[] scale = { 659.3f, 783.99f, 880f, 987.8f, 1174.7f, 1318.5f };
        int[] notes = { 0, 2, 4, 3, 1, 2, 0, 5, 3, 4, 1, 0 };
        var d = new float[(int)(Rate * 11f)];
        float at = 0.1f, gap = 0.42f;
        foreach (var note in notes)
        {
            float f = scale[note] * (1f + ((float)rng.NextDouble() - 0.5f) * 0.035f);
            int from = (int)(at * Rate);
            for (int i = from; i < d.Length; i++)
            {
                float u = (i - from) / (float)Rate;
                if (u > 2.2f) break;
                float sag = f * (1f - 0.02f * u);
                d[i] += (Sin(sag, u) + 0.4f * Sin(sag * 3.01f, u) * Mathf.Exp(-u * 6f) + 0.2f * Sin(sag * 6.2f, u) * Mathf.Exp(-u * 14f)) * Mathf.Exp(-u * 2.6f);
            }
            at += gap;
            gap *= 1.09f; // the spring runs down
        }
        AnomalyAudio.Normalize(d, 0.6f);
        return AnomalyAudio.Clip("MusicBox", d);
    });

    /// <summary>It is suddenly there: a struck, bowed cluster, over quickly.</summary>
    public static AudioClip Sting(int seed)
    {
        if (SoundBank.Take("Sting", seed) is AudioClip recorded) return recorded;
        float ph1 = 0f, ph2 = 0f, ph3 = 0f;
        return Make("Sting" + seed, 1.7f, 197 + seed, (t, r) =>
        {
            float up = 1f + 0.05f * t * (seed % 2 == 0 ? 1f : -1f);
            ph1 += (311f + seed * 17f) * up / Rate; ph2 += (329f + seed * 17f) * up / Rate; ph3 += (466f + seed * 11f) * up / Rate;
            float saw = (ph1 % 1f) + (ph2 % 1f) + (ph3 % 1f) - 1.5f;
            float env = Mathf.Clamp01(t * 90f) * Mathf.Exp(-t * 2.6f);
            return saw * env * (0.8f + 0.2f * Sin(27f, t)) + Sin(49f, t) * Mathf.Exp(-t * 5f) * 1.2f + White(r) * Mathf.Exp(-t * 70f) * 0.6f;
        }, 0.85f);
    }
}
