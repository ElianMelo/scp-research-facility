using UnityEngine;

/// <summary>
/// What SCP-939's endings take over from the experiment that it broke out of. It talks in the voice of somebody who was
/// in there: who froze, who burned, who lay in the beam or in the gas; out of the phonetic chamber it plays back that
/// desk's own cartridges, and the last thing that the operator sent it, in the tone it was sent in. What was done to it is
/// still on it as well: it comes in shivering, or smoking, or giving off a light of its own, or with the gas along the floor.
/// The user has approved every one of these lines.
/// (Game additions, all of it. That it keeps voices and gives them back is in its file.)
/// </summary>
public sealed partial class Ending939
{
    struct Telling
    {
        // What stands under the picture is exactly what is said.
        public string hello, please, own;
        public string number;
        public string[] there;
        public string[] filed;
    }

    const string Bitten = "One bite, to the back of the skull.", Locks = "Voice locks have been taken off every door in this wing.";

    static Telling Told(string about) => about switch
    {
        StolenVoices.Cold => new Telling
        {
            number = "939-41", hello = "Are you there?   I can't see you.", please = "It's so cold here.   I'm so cold.", there = new[] { "Are you cold?" }, own = "It is cold.   It is very cold.",
            filed = new[]
            {
                Bitten, "",
                "Forty minutes later the operator was heard to say that it was cold in there. It was twenty-one degrees. Two of the response team went in with a blanket.", "", Locks,
            },
        },
        StolenVoices.Hot => new Telling
        {
            number = "939-41", hello = "My eyes are hot, and inside I am on fire.", please = "It is so hot.   Let me in.", there = new[] { "You are warm.", "You're a trifle warm, don't you think you are?" }, own = "I'm thirsty.   I'm thirsty.",
            filed = new[]
            {
                "One bite, to the back of the skull. The prints it left are burnt into the floor.", "",
                "Forty minutes later somebody in there said that they were thirsty, in the operator's voice. Two of the response team brought water.", "", Locks,
            },
        },
        StolenVoices.Phonetic => new Telling
        {
            number = "939-42", hello = "Hello?   What is your name?", please = "How old are you?   Please help!", there = new[] { "What do you want?" }, own = "Hello?   What is your name?",
            filed = new[]
            {
                "Both doors of the control room were down, and holding. One of them was opened from inside, by hand, to a voice that asked for help.", "",
                "The operator was found further down the hall. That door was shut again behind them. One bite, to the back of the skull. The prints on the button are their own.", "",
                "Forty minutes later the operator's voice asked the relief for a name. They gave it. It has been calling that name since, at every door of this wing.",
            },
        },
        StolenVoices.Rays => new Telling
        {
            number = "939-43", hello = "It is so dark.", please = "Please.   How it hurts.   Put out the light.", there = new[] { "I can see you.", "I can see you." }, own = "What is that light?",
            filed = new[]
            {
                "Two bursts, set off by hand from the desk. SCP-939 cried out at the first one, and came on. After such a flash an eye needs two minutes. The operator had less than one.", "",
                "The last thing that the operator saw was still on both retinas. It can be made out quite well, down to the number of the teeth. There are forty-one cuts. None of them was deep enough to kill.", "",
                "SCP-939 took the body back to its chamber, under the infrared lamp. When that is put out, it asks about the light, in the operator's voice.",
            },
        },
        StolenVoices.Gas => new Telling
        {
            number = "939-44", hello = "I am so sick now, so dizzy and blind.", please = "Will somebody lead me out where I can breathe?   I am choking here.", there = new[] { "Don't breathe too loud." }, own = "What's the smell of flowers?",
            filed = new[]
            {
                "The terminal has the operator signing in four times within the hour. Each time they had begun the same shift, and each time there was less left of them.", "",
                "What SCP-939 breathes out, AMN-C227, takes the last hour from people. They don't struggle against what they no longer remember. There is a respirator on its hook by the desk. It works.", "",
                "The last time, only the voice signed in. The blood runs in one line from the chair to the catwalk, and ends there.",
            },
        },
        _ => new Telling
        {
            number = "939-41", hello = "Hello?   Who is there?", please = "Please.   They took the others.   Let me in.", there = new[] { "There you are." }, own = "Hello?   Is there anybody there?",
            filed = new[]
            {
                Bitten, "",
                "Forty minutes later the voice lock at the end of the hall was opened from outside. The log has the operator asking, twice, whether somebody was in there. It is their voice. Two of the response team answered it.", "", Locks,
            },
        },
    };

    string about;
    Telling told;

    /// <summary>What it was, made out once: when the scene begins, or when it was left before that.</summary>
    void Recall()
    {
        if (about != null) return;
        about = OutOf ?? StolenVoices.About(experiment);
        // A chamber that was neither hot nor cold: any of the three.
        if (OutOf == null && about == "" && experiment is ThermalExperiment) about = Random.value < 0.42f ? StolenVoices.Cold : Random.value < 0.7f ? StolenVoices.Hot : Plain;
        if (SoundBank.Take("LinePlease" + about) == null) about = Plain;
        told = Told(about);
    }

    AudioClip Line(string name, EndingVoice.Who who, string sounds, float echo, bool radio = false, int take = 0) =>
        SoundBank.Take(name + about, take) ?? EndingVoice.Say(who, name, sounds, echo, radio);

    // ---------------------------------------------------------------- what is still on it

    // What it was in lies on whatever stands in the door: from behind.
    Color Behind => about switch
    {
        StolenVoices.Cold => new Color(0.42f, 0.66f, 1f), StolenVoices.Hot => new Color(1f, 0.36f, 0.07f), StolenVoices.Rays => new Color(0.36f, 0.34f, 1f),
        StolenVoices.Gas => new Color(0.72f, 0.80f, 0.16f), _ => new Color(1f, 0.16f, 0.09f),
    };
    Color Warning => about == StolenVoices.Gas ? new Color(0.86f, 0.62f, 0.10f) : new Color(1f, 0.13f, 0.07f);

    readonly Light[] glows = new Light[2];
    AudioSource skin;
    float cloudAt, driftAt, fogAt, wispAt, tickAt;
    /// <summary>
    /// The air round them, each frame. here: how much of it there is, 0 to 1. Goes after everything else that the scene
    /// says about their mouths.
    /// </summary>
    void Air(EndingBeast one, EndingBeast other, Way way, float here)
    {
        foreach (var it in new[] { one, other })
        {
            if (it == null || !it.Shown) continue;
            bool second = it == other;
            var mouth = it.Head + it.Bone("Head").up * 0.02f;
            var ahead = Vector3.ProjectOnPlane(it.Head - it.Chest, Vector3.up).normalized;
            switch (about)
            {
                case StolenVoices.Cold:
                    it.Shiver = 2.2f * here;
                    // Its breath stands in the air, and the cold runs off its back and along the floor.
                    if (!second && Time.time >= cloudAt)
                    {
                        cloudAt = Time.time + Random.Range(1.1f, 1.5f);
                        for (int i = 0; i < 4; i++)
                            Puff(mouth + ahead * (0.10f + 0.04f * i), ahead * Random.Range(0.18f, 0.32f) + Vector3.up * Random.Range(-0.02f, 0.05f), Random.Range(0.08f, 0.15f), Random.Range(1.2f, 2f), new Color(0.8f, 0.9f, 1f, 0.30f * here));
                    }
                    if (Time.time >= driftAt) Drift(it, Vector3.down * 0.22f, 0.20f, 0.36f, 2.4f, new Color(0.76f, 0.88f, 1f, 0.32f * here));
                    break;
                case StolenVoices.Hot:
                    // It pants, and it smokes.
                    it.Breath = 4.5f;
                    it.Mouth.Open += (0.12f + 0.08f * Mathf.Sin(Time.time * 11f + (second ? 2f : 0f))) * here * (second ? 0.3f : 1f);
                    if (Time.time >= driftAt) Drift(it, Vector3.up * 0.34f, 0.12f, 0.24f, 2.1f, new Color(0.62f, 0.55f, 0.5f, 0.42f * here));
                    Glows(it, second ? 1 : 0, new Color(1f, 0.30f, 0.05f), (0.9f + 0.35f * Mathf.PerlinNoise(Time.time * 5f, second ? 9f : 3f)) * here, 1.5f);
                    break;
                case StolenVoices.Rays:
                    // What went into it comes out again.
                    Glows(it, second ? 1 : 0, new Color(0.30f, 0.42f, 1f), (second ? 0.8f : 1.5f + 0.15f * Mathf.Sin(Time.time * 2.3f)) * here, 2.3f);
                    break;
                case StolenVoices.Gas:
                    it.Mouth.Taste = Mathf.Max(it.Mouth.Taste, 0.8f * here);
                    if (!second && Time.time >= cloudAt)
                    {
                        cloudAt = Time.time + Random.Range(1.4f, 1.9f);
                        for (int i = 0; i < 3; i++)
                            Puff(mouth + ahead * (0.10f + 0.04f * i), ahead * Random.Range(0.12f, 0.24f) + Vector3.down * 0.06f, Random.Range(0.09f, 0.16f), Random.Range(1.4f, 2.2f), new Color(0.78f, 0.82f, 0.40f, 0.42f * here));
                    }
                    break;
            }
        }
        if (Time.time >= driftAt) driftAt = Time.time + 0.11f;

        switch (about)
        {
            case StolenVoices.Cold:
                // The operator's own shows as well, for as long as they breathe.
                if (breathRate > 0f && Time.time >= wispAt)
                {
                    wispAt = Time.time + 60f / breathRate;
                    var from = eye + Gaze * new Vector3(0f, -0.11f, 0.17f);
                    for (int i = 0; i < 4; i++) Puff(from + Gaze * Vector3.forward * 0.03f * i, Gaze * new Vector3(Random.Range(-0.03f, 0.03f), Random.Range(0.02f, 0.07f), Random.Range(0.16f, 0.3f)), Random.Range(0.05f, 0.09f), Random.Range(1f, 1.6f), new Color(0.8f, 0.9f, 1f, 0.40f));
                }
                break;
            case StolenVoices.Hot:
                if (skin == null)
                {
                    skin = AudioBuses.Apart(new GameObject("Skin").AddComponent<AudioSource>());
                    skin.transform.SetParent(stage, false);
                    (skin.clip, skin.loop, skin.spatialBlend, skin.rolloffMode, skin.minDistance, skin.maxDistance, skin.volume) = (AnomalyAudio.Sizzle(), true, 0.92f, AudioRolloffMode.Linear, 0.4f, 6f, 0f);
                    skin.Play();
                }
                skin.transform.position = one.Chest;
                skin.pitch = Rate;
                skin.volume = Mathf.MoveTowards(skin.volume, one.Shown ? 0.26f * here * AudioBuses.Level(AudioBus.Effects) : 0f, Time.deltaTime);
                break;
            case StolenVoices.Rays:
                // The counter on the desk says how near it is, whichever of them.
                if (Time.time < tickAt || here <= 0f) break;
                float near = Mathf.Min(one.Shown ? Vector3.Distance(one.Chest, eye) : 9f, other.Shown ? Vector3.Distance(other.Chest, eye) : 9f);
                tickAt = Time.time - Mathf.Log(Mathf.Max(0.02f, Random.value)) / Mathf.Lerp(26f, 1.5f, Mathf.Pow(Mathf.InverseLerp(0.7f, 4.5f, near), 0.6f));
                Sound(Monitor + Vector3.down * 0.3f, AnomalyAudio.Tick(), 0.34f, 1f, 6f);
                break;
            case StolenVoices.Gas:
                // In through the door and along the floor, before anybody comes.
                if (Time.time < fogAt || here <= 0f) break;
                fogAt = Time.time + 0.06f;
                var across = Vector3.Cross(Vector3.up, way.inward);
                Puff(way.In(Random.Range(-1.2f, 1.6f)) + across * Random.Range(-0.7f, 0.7f) + Vector3.up * Random.Range(0.06f, 0.30f), way.inward * Random.Range(0.12f, 0.34f) + across * Random.Range(-0.08f, 0.08f),
                    Random.Range(0.45f, 0.8f), Random.Range(3f, 4.6f), new Color(0.74f, 0.78f, 0.34f, 0.46f * here));
                twice = Mathf.MoveTowards(twice, 0.10f * here, Time.deltaTime * 0.05f);
                break;
        }
    }

    /// <summary>Off some place along its back.</summary>
    void Drift(EndingBeast it, Vector3 goes, float least, float most, float seconds, Color colour)
    {
        var hips = it.Bone("Hips").position;
        var at = Vector3.Lerp(hips, it.Chest, Random.Range(-0.1f, 1.25f));
        Puff(at + Random.insideUnitSphere * 0.12f, goes + Random.insideUnitSphere * 0.07f, Random.Range(least, most), seconds * Random.Range(0.8f, 1.2f), colour);
    }

    /// <summary>A light that comes from inside it, and falls on the floor under it.</summary>
    void Glows(EndingBeast it, int which, Color colour, float strength, float range)
    {
        var l = glows[which] != null ? glows[which] : glows[which] = Lamp("Glow", it.Chest, colour, range, 0f, Everything);
        l.transform.position = it.Chest + Vector3.down * 0.22f;
        l.intensity = strength;
    }

    /// <summary>Everything of it at once, for the bite and what comes after.</summary>
    void NoAir()
    {
        foreach (var l in glows) if (l != null) l.intensity = 0f;
        if (skin != null) skin.volume = 0f;
        twice = 0f;
    }
}
