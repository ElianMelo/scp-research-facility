using UnityEngine;

/// <summary>
/// What SCP-939's ending takes over from the experiment that it broke out of. It talks in the voice of somebody who was
/// in there: who froze, who burned, who lay in the beam or in the gas; out of the phonetic chamber it plays back that
/// desk's own cartridges, and the last thing that the operator sent it, in the tone it was sent in. What was done to it is
/// still on it as well: it comes in shivering, or smoking, or giving off a light of its own, or with the gas along the floor.
/// (Game additions, all of it. That it keeps voices and gives them back is in its file.)
/// </summary>
public sealed partial class Ending939
{
    /// <summary>For the O5 Override: which of them comes next. Null: as the room has it.</summary>
    public static string Forced;
    public const string Plain = "";

    struct Telling
    {
        // What stands under the picture is exactly what is said.
        public string hello, please, own;
        public string[] there;
        public string[] filed;
    }

    const string Bitten = "One bite, to the back of the skull.", Locks = "Voice locks have been taken off every door in this wing.";

    static Telling Told(string about) => about switch
    {
        StolenVoices.Cold => new Telling
        {
            hello = "Are you there?   I can't see you.", please = "It's so cold here.   I'm so cold.", there = new[] { "Are you cold?" }, own = "It is cold.   It is very cold.",
            filed = new[]
            {
                Bitten, "",
                "Forty minutes later the operator was heard to say that it was cold in there. It was twenty-one degrees. Two of the response team went in with a blanket.", "", Locks,
            },
        },
        StolenVoices.Hot => new Telling
        {
            hello = "My eyes are hot, and inside I am on fire.", please = "It is so hot.   Let me in.", there = new[] { "You are warm.", "You're a trifle warm, don't you think you are?" }, own = "I'm thirsty.   I'm thirsty.",
            filed = new[]
            {
                "One bite, to the back of the skull. The prints it left are burnt into the floor.", "",
                "Forty minutes later somebody in there said that they were thirsty, in the operator's voice. Two of the response team brought water.", "", Locks,
            },
        },
        StolenVoices.Phonetic => new Telling
        {
            hello = "Hello?   What is your name?", please = "How old are you?   Please help!", there = new[] { "What do you want?" }, own = "Hello?   What is your name?",
            filed = new[]
            {
                Bitten, "",
                "Forty minutes later the operator's voice asked the response team for a name. One of them gave it. It has been calling that name since, at every door of this wing.", "", Locks,
            },
        },
        StolenVoices.Rays => new Telling
        {
            hello = "It is so dark.", please = "Please.   How it hurts.   Put out the light.", there = new[] { "I can see you.", "I can see you." }, own = "What is that light?",
            filed = new[]
            {
                "One bite, to the back of the skull. The badge on the operator's coat shows a year's dose. None of it came from the source.", "",
                "Forty minutes later the operator was heard asking about a light. There was none on in there. Two of the response team went in with theirs.", "", Locks,
            },
        },
        StolenVoices.Gas => new Telling
        {
            hello = "I am so sick now, so dizzy and blind.", please = "Will somebody lead me out where I can breathe?   I am choking here.", there = new[] { "Don't breathe too loud." }, own = "What's the smell of flowers?",
            filed = new[]
            {
                "One bite, to the back of the skull. The operator had been holding their breath.", "",
                "Forty minutes later the operator's voice asked about a smell of flowers. Nothing that is used here smells of any. Two of the response team took off their masks to find out.", "", Locks,
            },
        },
        _ => new Telling
        {
            hello = "Hello?   Who is there?", please = "Please.   They took the others.   Let me in.", there = new[] { "There you are." }, own = "Hello?   Is there anybody there?",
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
        about = Forced ?? StolenVoices.About(experiment);
        // A chamber that was neither hot nor cold: any of the three.
        if (Forced == null && about == "" && experiment is ThermalExperiment) about = Random.value < 0.42f ? StolenVoices.Cold : Random.value < 0.7f ? StolenVoices.Hot : Plain;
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
                    skin = AudioBuses.Route(new GameObject("Skin").AddComponent<AudioSource>(), AudioBus.Effects);
                    skin.transform.SetParent(stage, false);
                    (skin.clip, skin.loop, skin.spatialBlend, skin.rolloffMode, skin.minDistance, skin.maxDistance, skin.volume, skin.ignoreListenerVolume) = (AnomalyAudio.Sizzle(), true, 0.92f, AudioRolloffMode.Linear, 0.4f, 6f, 0f, true);
                    skin.Play();
                }
                skin.transform.position = one.Chest;
                skin.volume = Mathf.MoveTowards(skin.volume, one.Shown ? 0.26f * here : 0f, Time.deltaTime);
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

    /// <summary>It has asked for it: the lamp in the hall stutters, and dies. From there on it is lit by what comes out of itself. since: how long it has stood in the door.</summary>
    void PutOut(float since, Way way)
    {
        if (since < 0f) return;
        bool Now(float when) => since >= when && since - Time.deltaTime < when;
        if (Now(0.35f)) Sound(emergency.transform.position, OfficeAudio.LampPop(), 0.4f, 1.1f);
        float left = since < 0.35f ? 1f : since < 0.45f ? 0.25f : since < 0.62f ? 0.75f : since < 0.74f ? 0.12f : since < 0.86f ? 0.4f : 0f;
        emergency.intensity = Glow * left;
        rim.intensity *= Mathf.Lerp(0.25f, 1f, left);
    }

    /// <summary>Everything of it at once, for the bite and what comes after.</summary>
    void NoAir()
    {
        foreach (var l in glows) if (l != null) l.intensity = 0f;
        if (skin != null) skin.volume = 0f;
        twice = 0f;
    }
}
