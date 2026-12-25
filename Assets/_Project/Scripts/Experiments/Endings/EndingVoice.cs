using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Says the lines of the endings. Each is a recording of somebody reading (Line... in the SoundBank, from LibriVox: see
/// ASSET_CREDITS.md). For a copy of the game without them there is a small formant synthesizer here that speaks real
/// words, sound by sound (AnomalyAudio's voices only murmur); with the words under the picture they are heard. Each speaker is a throat of its own: the voice SCP-939 stole and, afterwards, the operator's; SCP-049 behind
/// its mask. A line said twice is the same sound twice, which is how 939 repeats itself.
///
/// Lines are written in sounds (the ARPAbet names, a 1 after a vowel for stress), with , . and ? for the pauses and
/// the way the voice goes at them.
/// </summary>
public static class EndingVoice
{
    public enum Who { Stolen, Operator, Doctor }

    const int Rate = AnomalyAudio.Rate;

    struct Sound
    {
        public Vector3 from, to;             // formants at its start and its end
        public float ms, voice, breath;      // length, and how much of the throat and of the breath is in it
        public float hiss, at, wide;         // noise made at the teeth: how much, where, how broad
        public char kind;                    // v vowel, c consonant, s stop
    }

    static readonly Dictionary<string, Sound> sounds = new Dictionary<string, Sound>
    {
        ["AA"] = Vowel(730, 1090, 2440, 130), ["AE"] = Vowel(660, 1720, 2410, 130), ["AH"] = Vowel(640, 1190, 2390, 85), ["AO"] = Vowel(570, 840, 2410, 130),
        ["AX"] = Vowel(500, 1450, 2450, 55), ["EH"] = Vowel(530, 1840, 2480, 100), ["ER"] = Vowel(490, 1330, 1650, 120), ["IH"] = Vowel(390, 1990, 2550, 75),
        ["IY"] = Vowel(280, 2290, 3010, 115), ["UH"] = Vowel(440, 1020, 2240, 80), ["UW"] = Vowel(310, 900, 2240, 115),
        ["OW"] = Glide(new Vector3(560, 900, 2400), new Vector3(330, 800, 2300), 170), ["EY"] = Glide(new Vector3(500, 1850, 2500), new Vector3(300, 2250, 2900), 150),
        ["AY"] = Glide(new Vector3(730, 1150, 2440), new Vector3(330, 2150, 2700), 170), ["AW"] = Glide(new Vector3(730, 1200, 2440), new Vector3(350, 850, 2300), 170),
        ["M"] = Hum(270, 1000, 2200, 75), ["N"] = Hum(270, 1600, 2550, 70), ["NG"] = Hum(270, 2100, 2650, 90),
        ["L"] = Loose(360, 1080, 2650, 65, 0.6f), ["R"] = Loose(330, 1180, 1520, 70, 0.62f), ["W"] = Loose(300, 650, 2200, 65, 0.55f), ["Y"] = Loose(270, 2250, 3000, 55, 0.55f),
        ["S"] = Hiss(6300, 1700, 105, 0.026f, 0f), ["SH"] = Hiss(2900, 1000, 120, 0.07f, 0f), ["F"] = Hiss(4600, 4200, 95, 0.03f, 0f), ["TH"] = Hiss(5400, 4000, 85, 0.026f, 0f),
        ["Z"] = Hiss(6000, 1700, 80, 0.02f, 0.34f), ["V"] = Hiss(3800, 3500, 60, 0.014f, 0.4f), ["DH"] = Hiss(4600, 4000, 45, 0.012f, 0.45f),
        ["HH"] = new Sound { from = new Vector3(560, 1500, 2500), to = new Vector3(560, 1400, 2500), ms = 70, breath = 0.55f, kind = 'c' },
        ["P"] = Stop(900, 0.13f, 0f), ["T"] = Stop(4300, 0.085f, 0f), ["K"] = Stop(2000, 0.12f, 0f), ["B"] = Stop(800, 0.12f, 0.16f), ["D"] = Stop(3600, 0.05f, 0.16f), ["G"] = Stop(1700, 0.09f, 0.16f),
    };

    static Sound Vowel(float a, float b, float c, float ms) => new Sound { from = new Vector3(a, b, c), to = new Vector3(a, b, c), ms = ms, voice = 1f, breath = 0.03f, kind = 'v' };
    static Sound Glide(Vector3 from, Vector3 to, float ms) => new Sound { from = from, to = to, ms = ms, voice = 1f, breath = 0.03f, kind = 'v' };
    static Sound Hum(float a, float b, float c, float ms) => new Sound { from = new Vector3(a, b, c), to = new Vector3(a, b, c), ms = ms, voice = 0.42f, kind = 'c' };
    static Sound Loose(float a, float b, float c, float ms, float voice) => new Sound { from = new Vector3(a, b, c), to = new Vector3(a, b, c), ms = ms, voice = voice, breath = 0.02f, kind = 'c' };
    static Sound Hiss(float at, float wide, float ms, float hiss, float voice) =>
        new Sound { from = new Vector3(320, 1500, 2550), to = new Vector3(320, 1500, 2550), ms = ms, hiss = hiss, at = at, wide = wide, voice = voice, kind = 'c' };
    static Sound Stop(float at, float hiss, float voice) =>
        new Sound { from = new Vector3(280, at < 1000 ? 850 : at > 3000 ? 1750 : 2100, 2500), to = new Vector3(280, at < 1000 ? 850 : at > 3000 ? 1750 : 2100, 2500), ms = 52, hiss = hiss, at = at, wide = at * 0.45f, voice = voice, kind = 's' };

    /// <summary>
    /// A line: the recording called take, which has its room and its throat in it already, or else spoken here, once as it is and
    /// then kept. echo: how much of a bare room is round it. radio: through a security camera's microphone.
    /// </summary>
    public static AudioClip Say(Who who, string take, string line, float echo = 0.25f, bool radio = false) =>
        SoundBank.Take(take) ?? AnomalyAudio.Cached($"say{who}{radio}{echo:0.0}{line}", () =>
        {
            var d = Speak(who, line, 1f);
            // Under the voice 939 has taken there is always its own throat, an octave down and never quite together with it.
            if (who == Who.Stolen) Mix(d, Speak(who, line, 0.5f), 0.30f, 0.012f);
            if (who == Who.Doctor) Mix(d, Speak(who, line, 0.5f), 0.16f, 0f);
            if (radio) Through(d);
            d = Room(d, echo);
            AnomalyAudio.Normalize(d, 0.85f);
            return AnomalyAudio.Clip("Say" + who, d);
        });

    static void Mix(float[] into, float[] other, float amount, float late)
    {
        int n = Mathf.RoundToInt(late * Rate);
        for (int i = n; i < into.Length && i - n < other.Length; i++) into[i] += other[i - n] * amount;
    }

    /// <summary>A tuned pipe (two poles), as in a throat.</summary>
    struct Pipe
    {
        float a, b, c, y1, y2;
        public void Tune(float f, float wide)
        {
            f = Mathf.Min(f, Rate * 0.46f);
            c = -Mathf.Exp(-2f * Mathf.PI * wide / Rate);
            b = 2f * Mathf.Exp(-Mathf.PI * wide / Rate) * Mathf.Cos(2f * Mathf.PI * f / Rate);
            a = 1f - b - c;
        }
        public float Step(float x)
        {
            float y = a * x + b * y1 + c * y2;
            y2 = y1; y1 = y;
            return y;
        }
    }

    static float[] Speak(Who who, string line, float octave)
    {
        // Pitch, the size of the throat, how fast, how much the pitch moves, how rough it is.
        var (f0, size, slow, lively, rough) = who switch
        {
            Who.Stolen => (212f, 1.16f, 1.10f, 0.9f, 0.012f),
            Who.Operator => (122f, 1.0f, 1.05f, 1f, 0.012f),
            _ => (86f, 0.93f, 1.42f, 0.75f, 0.006f),
        };
        f0 *= octave;
        if (octave < 1f) size *= 0.8f;

        // The line laid out in time: each sound with its pitch at its start and its end.
        var plan = new List<(Sound s, float start, float length, float p0, float p1, bool burst)>();
        var words = line.Split(' ');
        float t = 0.05f;
        for (int from = 0; from < words.Length;)
        {
            int to = from;
            while (to < words.Length && words[to] != "." && words[to] != "?" && words[to] != ",") to++;
            string end = to < words.Length ? words[to] : ".";
            int last = to - 1;
            while (last > from && !(sounds.TryGetValue(words[last].TrimEnd('1'), out var tail) && tail.kind == 'v')) last--;
            for (int i = from; i < to; i++)
            {
                bool stress = words[i].EndsWith("1");
                if (!sounds.TryGetValue(words[i].TrimEnd('1'), out var s)) continue;
                float u = (i - from) / Mathf.Max(1f, to - from - 1f);
                float pitch = 1f + lively * (0.10f - 0.16f * u) + (stress ? 0.10f * lively : 0f);
                float next = pitch - 0.02f * lively;
                float length = s.ms * 0.001f * slow * (s.kind == 'v' ? stress ? 1.3f : 0.9f : 1f);
                if (i == last)
                {
                    length *= end == "," ? 1.25f : 1.55f;
                    next = end == "?" ? pitch + 0.42f : end == "." ? pitch - 0.22f * lively : pitch;
                }
                if (s.kind == 's')
                {
                    plan.Add((s, t, length, pitch, pitch, false));
                    t += length;
                    float burst = s.voice > 0f ? 0.016f : 0.034f;
                    plan.Add((s, t, burst, pitch, pitch, true));
                    t += burst;
                    continue;
                }
                plan.Add((s, t, length, pitch, next, false));
                t += length;
            }
            t += (end == "," ? 0.16f : 0.36f) * slow;
            from = to + 1;
        }

        var d = new float[Mathf.CeilToInt((t + 0.2f) * Rate)];
        var random = new System.Random(line.Length * 7919 + (int)who * 31);
        float White() => (float)random.NextDouble() * 2f - 1f;
        var f1 = new Pipe(); var f2 = new Pipe(); var f3 = new Pipe(); var f4 = new Pipe(); var teeth = new Pipe(); var teeth2 = new Pipe();
        f4.Tune(3650f * size, 260f);
        var formant = new Vector3(500, 1500, 2500);
        float voice = 0f, breath = 0f, hiss = 0f, phase = 0f, pitchNow = 1f, wobble = 0f, before = 0f, lips = 0f;
        float quick = 1f - Mathf.Exp(-1f / (Rate * 0.016f)), quicker = 1f - Mathf.Exp(-1f / (Rate * 0.005f));
        int at = -1;
        for (int i = 0; i < d.Length; i++)
        {
            float time = i / (float)Rate;
            while (at + 1 < plan.Count && time >= plan[at + 1].start) at++;
            float wantVoice = 0f, wantBreath = 0f, wantHiss = 0f;
            var goal = formant;
            if (at >= 0)
            {
                var (s, start, length, p0, p1, burst) = plan[at];
                float u = (time - start) / length;
                if (u <= 1f)
                {
                    goal = Vector3.Lerp(s.from, s.to, Mathf.SmoothStep(0f, 1f, u)) * size;
                    pitchNow = Mathf.Lerp(pitchNow, Mathf.Lerp(p0, p1, u), quick * 0.4f);
                    if (s.kind == 's')
                    {
                        wantVoice = s.voice;
                        if (burst) { wantHiss = s.hiss * (1f - 0.6f * u); wantBreath = s.voice > 0f ? 0f : 0.35f * u; }
                    }
                    else { wantVoice = s.voice; wantBreath = s.breath; wantHiss = s.hiss; }
                }
                // The mouth is already on its way to the next sound.
                if (u > 0.7f && at + 1 < plan.Count && plan[at + 1].start - time < 0.05f) goal = Vector3.Lerp(goal, plan[at + 1].s.from * size, (u - 0.7f) * 1.6f);
                if ((i & 31) == 0 && s.hiss > 0f) { teeth.Tune(s.at * Mathf.Lerp(1f, size, 0.5f), s.wide); teeth2.Tune(s.at * 1.25f, s.wide * 1.4f); }
            }
            formant += (goal - formant) * quick;
            voice += (wantVoice - voice) * quicker;
            breath += (wantBreath - breath) * quicker;
            hiss += (wantHiss - hiss) * quicker;
            if ((i & 15) == 0)
            {
                f1.Tune(formant.x, 85f);
                f2.Tune(formant.y, 110f);
                f3.Tune(formant.z, 170f);
            }
            if ((i & 127) == 0) wobble = White() * rough;
            // The throat opening slowly and shutting fast, some air always going through it.
            phase += f0 * pitchNow * (1f + wobble + 0.012f * Mathf.Sin(time * 31f)) / Rate;
            if (phase >= 1f) phase -= 1f;
            float open = phase < 0.42f ? 0.5f - 0.5f * Mathf.Cos(Mathf.PI * phase / 0.42f) : phase < 0.60f ? Mathf.Cos(Mathf.PI * 0.5f * (phase - 0.42f) / 0.18f) : 0f;
            float white = White();
            float source = (open - before) * 9f * voice + white * (breath * 0.6f + 0.05f * voice * open);
            before = open;
            float mouth = f4.Step(f3.Step(f2.Step(f1.Step(source))));
            // Lips throw the high part of a voice further than the low: without this it is mumbled.
            float bright = mouth - lips * 0.72f;
            lips = mouth;
            d[i] = bright * 1.9f + teeth2.Step(teeth.Step(white)) * hiss * 1.2f;
        }
        if (who == Who.Doctor)
        {
            // A mask in the way: the top of it gone, and something hollow in front of the mouth.
            var beak = new Pipe();
            beak.Tune(620f, 240f);
            float low = 0f;
            for (int i = 0; i < d.Length; i++) { low += (d[i] - low) * 0.72f; d[i] = low + beak.Step(d[i]) * 0.3f; }
        }
        AnomalyAudio.Normalize(d, 0.8f);
        return d;
    }

    /// <summary>A security camera's microphone: narrow, and too loud for itself.</summary>
    static void Through(float[] d)
    {
        float low = 0f, high = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            low += (d[i] - low) * 0.42f;
            high += (low - high) * 0.12f;
            d[i] = (float)System.Math.Tanh((low - high) * 4.5f) * 0.6f;
        }
    }

    /// <summary>Bare walls round it.</summary>
    static float[] Room(float[] dry, float amount)
    {
        var o = new float[dry.Length + Mathf.RoundToInt(0.8f * Rate)];
        System.Array.Copy(dry, o, dry.Length);
        if (amount <= 0f) return o;
        foreach (float ms in new[] { 29.7f, 37.1f, 41.1f, 43.7f })
        {
            var line = new float[Mathf.RoundToInt(ms * 0.001f * Rate)];
            float low = 0f;
            for (int i = 0; i < o.Length; i++)
            {
                int k = i % line.Length;
                float back = line[k];
                low += (back - low) * 0.45f;
                line[k] = (i < dry.Length ? dry[i] : 0f) + low * 0.78f;
                o[i] += back * amount * 0.42f;
            }
        }
        return o;
    }
}
