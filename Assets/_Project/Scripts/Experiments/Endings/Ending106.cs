using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SCP-106, "The Old Man". It rots through whatever it touches, it hangs and waits, it cripples what it catches and
/// takes it to a place of its own where it says how far things are and how long they last. It doesn't hurry, because it
/// is enjoying it. So: a drip on the desk, and what it drips from. Then the floor. Then a hall with a lit door at the
/// end, which is no nearer whichever way it is walked, with the old man in it. And then it lets go, which it does
/// sometimes with the ones it wants to hunt again.
/// (Game addition: what the hall looks like. The rest is its file's.)
/// </summary>
public sealed class Ending106 : Ending
{
    protected override (string, string, string[]) File => ("106-23", "RETURNED.  DECEASED.", new[]
    {
        "Missing for two hours. Found in their own chair, alive, both ankles broken.",
        "",
        "They told the recovery team that it was over and that it had let them go. They asked for the ceiling light to be left on.",
        "",
        "It came back for them fifty minutes later. SCP-106 is known to release some of the people it takes. It is thought that it likes to begin again.",
    });

    static readonly Vector3 Elsewhere = new Vector3(0f, -900f, 0f);
    const float Spacing = 6f, Half = 30f;

    protected override IEnumerator Story()
    {
        var stain = Resources.Load<Material>("EndingStain");
        var man = Actor();
        man.Eyes = true;
        yield return Black(1.4f);

        // ---- a drip.
        Sit();
        var desk = OnDesk(Vector3.Cross(Vector3.up, ahead) * 0.12f);
        var pool = Patch(stain, desk + Vector3.up * 0.006f, Vector3.up, 0.34f, 3.1f, 4f);
        var drops = Drops();
        // Far enough off that its face, which hangs forward of its feet, is in front of theirs and not over it.
        var above = seat + ahead * 1.04f;
        above.y = ceilingY - 0.01f;
        var rot0 = Patch(stain, above, Vector3.down, 1.9f, 8.3f, 3f);
        Spread(pool, 0f);
        Spread(rot0, 0.72f, 0.12f);
        man.Hang(new Vector3(above.x, ceilingY + 0.78f, above.z), -ahead);
        man.Act("StandOld", 0.3f, 0f, 0f);
        man.Shown = false;
        float wet = 0f;
        yield return Shot(6.2f, (t, u) =>
        {
            level = Smooth(0f, 0.6f, t);
            RoomLight = 0.6f;
            ScreenLight = 0.7f;
            if (At(0f)) { World(0.45f, 0.8f); breathRate = 19f; breathVolume = 0.18f; }
            foreach (float at in new[] { 1.2f, 2.9f, 4.1f, 5.0f })
            {
                if (At(at - 0.24f)) Drop(drops, new Vector3(desk.x, ceilingY - 0.3f, desk.z), desk.y);
                if (At(at)) { wet += 0.24f; Sound(desk, OfficeAudio.Drip(Mathf.RoundToInt(at)), 0.75f, 0.8f, 6f); }
            }
            Spread(pool, Mathf.MoveTowards(Grown(pool), wet, Time.deltaTime * 0.9f), 0.3f);
            if (t < 1.35f) Look(Monitor, 0.8f);
            else Look(desk, 0.9f);
            Zoom(t < 1.35f ? BaseFov : BaseFov - 14f, 2f);
            if (At(2.9f)) World(0.1f, 0.6f);
        });

        // ---- it is hanging out of the ceiling. It has been there for some time.
        var from = man.Head;
        var under = Lamp("Under", seat + ahead * 0.15f + Vector3.down * 0.15f, new Color(0.80f, 1f, 0.84f), 3f, 0.36f, OnlyThem, null);
        yield return Shot(5.4f, (t, u) =>
        {
            if (At(0f)) man.Shown = true;
            if (At(0f)) man.Act("StandOld", 0.3f, 0.12f, 0f);
            Look(t < 0.35f ? desk : man.Head + Vector3.down * 0.17f, 1.5f);
            Zoom(BaseFov - 4f - 12f * Smooth(1.5f, 3.7f, t), 1.4f);
            man.Watch(eye, 1f, 0.1f, 0f, 88f);
            man.Jaw(9f);
            if (At(1.25f)) { breathRate = 0f; Sound(EndingAudio.Breath(true, 1), 0.42f, 1.3f); }
            if (At(1.7f)) { heartRate = 108f; heartVolume = 0.4f; }
            // It smiles. It is the only thing in the room that moves.
            if (t > 2.2f) man.Jaw(9f + 11f * Smooth(2.2f, 3.6f, t));
            unsteady = 1.4f;
            // The lamp goes, and comes back on the stain.
            bool dark = t > 3.7f && t < 4.35f;
            RoomLight = dark ? 0f : t > 4.35f && t < 4.5f ? 0.2f : 0.6f;
            ScreenLight = dark ? 0.05f : 0.7f;
            under.enabled = !dark && t < 3.7f;
            if (At(3.7f)) Sound(seat + Vector3.up, OfficeAudio.LampPop(), 0.45f);
            if (At(3.95f)) { man.Shown = false; Spread(rot0, 0.8f, 0.1f); }
            if (At(4.35f)) Sound(seat + Vector3.up, OfficeAudio.LampStrike(), 0.35f);
        });

        // ---- and then the floor.
        var side = Vector3.Cross(Vector3.up, ahead);
        var hole = Floor(seat - ahead * 0.35f + side * 0.85f, 0.5f);
        if ((hole - seat).magnitude > 2.4f) hole = new Vector3(seat.x, floorY, seat.z) - ahead * 0.9f;
        var away = Vector3.ProjectOnPlane(hole - seat, Vector3.up).normalized;
        var well = Patch(stain, Vector3.Lerp(hole, new Vector3(seat.x, floorY, seat.z), 0.42f) + Vector3.up * 0.008f, Vector3.up, 2.7f, 5.7f, 3.2f);
        Spread(well, 0f, 1f);
        man.Stand(hole, -away);
        var low = Lamp("Low", hole + Vector3.up * 1.9f - away * 0.5f, new Color(0.86f, 1f, 0.86f), 3.4f, 1.2f, OnlyThem, hole + Vector3.up * 0.5f, 90f, true);
        yield return Shot(6.4f, (t, u) =>
        {
            Spread(well, Smooth(0.1f, 2.6f, t) * 0.96f, 1f);
            if (At(0.05f)) Sound(hole, EndingAudio.Swallow(), 0.6f, 0.62f, 8f);
            if (At(1.0f)) Sound(hole, AnomalyAudio.Sizzle(), 0.35f, 0.8f, 6f);
            var where = t < 0.7f ? man.At + Vector3.up * 1.9f : t < 2.4f ? hole + Vector3.up * 0.05f : man.Head;
            Look(where, t < 2.4f ? 0.9f : 0.7f);
            if (At(1.9f)) { man.Act("FloorEmergeSlow", 0f, 0.72f, 0f); breathRate = 38f; breathVolume = 0.32f; }
            if (t > 1.9f) man.Watch(eye, Smooth(3f, 4.2f, t), 0.6f, 12f);
            heartRate = 108f + 40f * u;
            heartVolume = 0.4f + 0.3f * u;
            unsteady = 1.6f;
            if (At(4.9f)) man.Act("StandGrasp", 0f, 0.8f, 0.6f);
            if (t > 4.9f)
            {
                man.Stand(Vector3.Lerp(hole, hole - away * 0.18f, Smooth(4.9f, 6.2f, t)), -away, 14f * Smooth(4.9f, 6.2f, t));
                man.Reach(true, Vector3.Lerp(man.Hand(true), new Vector3(seat.x, floorY + 0.45f, seat.z) + away * 0.18f, Smooth(4.9f, 6.0f, t)), 1f, -away + Vector3.down);
            }
        });

        // ---- it has them by the leg.
        var sunk = new Vector3(seat.x, floorY + 0.02f, seat.z) + away * 0.45f;
        yield return Shot(3.2f, (t, u) =>
        {
            if (At(0f)) { Sound(EndingAudio.Crack(0), 1f, 0.8f); breathRate = 0f; }
            if (At(0.32f)) { Sound(EndingAudio.Crack(2), 0.9f, 0.7f); Sound(EndingAudio.Breath(true, 0), 0.7f, 1.7f); }
            float pull = Mathf.Clamp01((t - 0.1f) / 0.42f), down = Smooth(0.75f, 2.7f, t);
            eye = Vector3.Lerp(seat, seat + away * 0.38f + Vector3.down * 0.5f, 1f - (1f - pull) * (1f - pull));
            eye = Vector3.Lerp(eye, sunk, down * down);
            roll = 24f * pull * (1f - 0.6f * down);
            Look(t < 1.5f ? man.Head : man.Head + Vector3.up * 0.5f, 0.45f);
            man.Stand(hole - away * 0.18f + Vector3.down * (0.75f * down), -away, 16f);
            man.Watch(eye, 1f, 0.3f, 14f);
            man.Jaw(16f);
            man.Reach(true, eye + Vector3.down * 0.55f, 1f, -away + Vector3.down);
            unsteady = 2.2f;
            heartRate = 150f;
            rise = Mathf.Lerp(-0.2f, 1.25f, Smooth(1.35f, 2.75f, t));
            if (At(1.4f)) { Sound(EndingAudio.Swallow(), 0.95f, 0.8f); Muffle(0.95f); World(0f, 1f); }
            level = 1f - Smooth(2.7f, 3.1f, t);
        });
        under.enabled = low.enabled = false;
        man.Shown = false;
        heartRate = 0f;
        yield return Black(1.7f, t => { if (At(0.3f)) Beat(0.8f, 0.6f); if (At(1.2f)) Beat(0.6f, 0.55f); });

        // ---- a hall. There is a door with a light in it.
        yield return Hall(man);

        // ---- the chair. The desk. The hum of the monitor. It is over.
        Clear();
        Sit();
        Destroy(pool.gameObject);
        Destroy(rot0.gameObject);
        Destroy(well.gameObject);
        yield return Black(1.5f, t => { if (At(0.4f)) World(1f, 0.5f); });
        yield return Shot(9.2f, (t, u) =>
        {
            if (At(0f))
            {
                relieved = true;
                Controls(0.6f);
                if (experiment.Screen != null)
                {
                    experiment.Screen.Alert("");
                    experiment.Screen.Log("SCP-106 recontained.", TerminalScreen.Green);
                    experiment.Screen.Log("All clear. Relief is on its way.", TerminalScreen.Green);
                }
            }
            RoomLight = 1f;
            ScreenLight = 1f;
            lids = 1f - Smooth(0.1f, 1.0f, t);
            blur = 0.4f * (1f - Smooth(0.5f, 2.2f, t));
            Shaking = 1f;
            unsteady = 1.5f - 0.8f * u;
            if (hands != null) hands.Shown = t > 1.7f && t < 6.4f;
            if (At(0.6f)) { breathRate = 30f; breathVolume = 0.32f; }
            breathRate = t > 0.6f ? Mathf.Lerp(30f, 13f, Smooth(2f, 7f, t)) : 0f;
            breathVolume = Mathf.Lerp(0.32f, 0.16f, Smooth(2f, 7f, t));
            if (t < 1.8f) Look(Monitor, 1f);
            else if (t < 4.6f) Look(Monitor + Vector3.down * 0.32f, 1.2f);
            else if (t < 7.75f) Look(Monitor, 1.4f);
            if (At(7.0f)) breathRate = 0f;
            // One drop, on the desk in front of them.
            if (At(7.1f - 0.24f)) Drop(drops, new Vector3(desk.x, ceilingY - 0.3f, desk.z), desk.y);
            if (At(7.1f)) { Sound(desk, OfficeAudio.Drip(1), 0.85f, 0.8f, 6f); World(0f, 3f); mark = Patch(stain, desk + Vector3.up * 0.006f, Vector3.up, 0.22f, 1.9f, 4f); }
            if (mark != null) Spread(mark, Mathf.Min(0.6f, (t - 7.1f) * 1.4f), 0.3f);
            if (t > 7.0f) { breathRate = 0f; if (t < 8.2f) Look(desk, 0.6f); }
            // And up, to where it came from. That is not shown.
            if (t > 8.2f) Look(seat + ahead * 0.55f + Vector3.up * 1.2f, 1.1f);
            if (t > 8.72f) level = 0f;
        });
        if (hands != null) hands.Shown = false;
        Shaking = 0f;
    }

    Renderer mark;

    // ---------------------------------------------------------------- its own place

    IEnumerator Hall(EndingActor man)
    {
        var look = Resources.Load<Material>("EndingHall");
        var hall = new GameObject("Hall").transform;
        hall.SetParent(stage, false);
        hall.position = Elsewhere;
        var walls = hall.gameObject.AddComponent<MeshFilter>();
        walls.sharedMesh = Corridor();
        var skin = new Material(look);
        hall.gameObject.AddComponent<MeshRenderer>().sharedMaterial = skin;
        skin.SetFloat("_Spacing", Spacing);
        skin.SetFloat("_Half", Half);
        var glow = Lamp("Glow", Elsewhere, new Color(0.72f, 1f, 0.8f), 12f, 0f, OnlyThem, Elsewhere + Vector3.forward, 60f);
        var top = Lamp("Top", Elsewhere, new Color(1f, 0.85f, 0.5f), 4f, 0f, OnlyThem);
        Hands(false);
        Muffle(0.35f);
        Under(AnomalyAudio.Drone(), 0.3f);

        // They limp: both ankles are gone. The hall is walked once this way and once that, and it is the same way.
        float z = -7f, facing = 1f, gait = 0f, pace = 0f;
        float ahead0 = 17f;
        man.Shown = true;
        void Set(float metres, string state, float speed)
        {
            man.Act(state, 0.2f, speed, 0f);
            ahead0 = metres;
        }
        void Go(float want, float dying)
        {
            pace = Mathf.MoveTowards(pace, want, Time.deltaTime * 1.6f);
            float before = gait;
            gait += Time.deltaTime * pace * 1.55f;
            z += facing * pace * 0.62f * Time.deltaTime * (0.35f + 0.65f * Mathf.Abs(Mathf.Sin(gait * Mathf.PI)));
            float dip = Mathf.Pow(Mathf.Abs(Mathf.Cos(gait * Mathf.PI)), 2f);
            eye = Elsewhere + new Vector3(0.10f * Mathf.Sin(gait * Mathf.PI * 0.5f), 1.42f - 0.07f * dip * Mathf.Clamp01(pace), z);
            roll = 3.6f * Mathf.Sin(gait * Mathf.PI * 0.5f) * Mathf.Clamp01(pace);
            if (Mathf.Floor(gait) > Mathf.Floor(before)) Sound(OfficeAudio.Step(2, Random.Range(0, 4)), 0.34f, 0.85f, Mathf.Floor(gait) % 2 == 0 ? -0.15f : 0.15f);
            // It stands between them and the light, wherever they look.
            float at = z + facing * ahead0;
            float far = at - z, off = far * far * 0.0035f * skin.GetFloat("_Warp");
            var feet = Elsewhere + new Vector3(Mathf.Sin(at * 0.21f + Time.time * 0.33f) * off, 0f, at);
            man.Stand(feet, new Vector3(0f, 0f, -facing));
            man.Watch(eye, 1f, 0.3f, 10f);
            glow.transform.position = feet + new Vector3(0f, 1.5f, facing * 2.6f);
            glow.transform.rotation = Quaternion.LookRotation(feet + Vector3.up * 1.1f - glow.transform.position);
            glow.intensity = 9f;
            top.transform.position = feet + new Vector3(0.3f, 2.2f, -facing * 0.7f);
            top.intensity = Mathf.Lerp(0.15f, 0.9f, Mathf.InverseLerp(9f, 1.5f, ahead0)) * (1f - dying);
            skin.SetFloat("_Dying", dying);
        }
        void Face(float t, float time) => Look(eye + new Vector3(0f, -0.06f, facing * 6f), time);

        eye = Elsewhere + new Vector3(0f, 0.25f, z);
        LookNow(eye + Vector3.forward);
        Set(17f, "StandOld", 0.6f);
        yield return Shot(6.4f, (t, u) =>
        {
            lids = 1f - Smooth(0.1f, 1.0f, t);
            fade = 0.35f;
            blur = 0.3f * (1f - Smooth(0.5f, 2.5f, t));
            unsteady = 1.4f;
            if (At(0.5f)) { breathRate = 30f; breathVolume = 0.34f; heartRate = 96f; heartVolume = 0.3f; }
            float up = Smooth(0.9f, 2.4f, t);
            Go(t > 2.2f ? 1f : 0f, 0f);
            eye.y = Mathf.Lerp(Elsewhere.y + 0.25f, eye.y, up);
            roll = Mathf.Lerp(34f, roll, up);
            Face(t, 0.8f);
        });
        // Round, and away from it. The same hall, the same door, and it is nearer.
        foreach (var (metres, state, speed, seconds, dying) in new[] { (9.5f, "StandOld", 0.6f, 4.0f, 0.15f), (4.8f, "Drag", 0.8f, 3.4f, 0.35f), (2.5f, "StandGrasp", 0.7f, 2.7f, 0.6f) })
        {
            float turn = facing;
            bool set = false;
            yield return Shot(seconds, (t, u) =>
            {
                fade = 0.35f;
                unsteady = 1.7f;
                // While the back is to it, it is wherever it wants to be.
                if (!set && t > 0.42f) { set = true; facing = -turn; Set(metres, state, speed); man.Tremble(0f); }
                Go(t < 1.0f ? 0.1f : 1f, dying);
                if (state == "Drag" && t > 0.9f) ahead0 -= Time.deltaTime * 0.4f;
                float a = Mathf.SmoothStep(0f, 1f, t / 0.95f) * Mathf.PI;
                var way = new Vector3(Mathf.Sin(a) * turn, -0.01f, Mathf.Cos(a) * turn);
                LookNow(eye + way * 6f);
                heartRate = 100f + 50f * Mathf.InverseLerp(9.5f, 2.5f, metres);
                heartVolume = 0.35f + 0.3f * Mathf.InverseLerp(9.5f, 2.5f, metres);
                breathRate = 36f;
                if (At(0.95f)) Sound(AnomalyAudio.Voice(Mathf.RoundToInt(metres), AnomalyAudio.VoiceStyle.Whisper), 0.28f + 0.5f / metres, 0.62f);
            });
        }
        // There is nowhere left to turn to. The hand is very cold, then it is nothing.
        float last = facing;
        bool there = false;
        yield return Shot(4.6f, (t, u) =>
        {
            fade = 0.35f;
            unsteady = 1.2f;
            if (!there && t > 0.42f) { there = true; facing = -last; Set(0.62f, "StandGrasp", 0.5f); }
            Go(0f, 0.85f);
            float a = Mathf.SmoothStep(0f, 1f, t / 0.95f) * Mathf.PI;
            var way = new Vector3(Mathf.Sin(a) * last, 0f, Mathf.Cos(a) * last);
            if (t < 0.96f) LookNow(eye + way * 6f);
            else Look(man.Head, 0.7f);
            if (!there) return;
            man.Lean(8f);
            man.Watch(eye, 1f, 0.2f, 12f);
            man.Jaw(8f + 12f * Smooth(1.2f, 2.4f, t));
            var palm = eye + Gaze * Vector3.Lerp(new Vector3(0.26f, -0.42f, 0.42f), new Vector3(0.035f, -0.07f, 0.13f), Smooth(1.3f, 2.9f, t));
            man.Reach(true, palm, Smooth(1.0f, 1.5f, t), Gaze * new Vector3(-0.15f, 0.95f, 0.1f));
            top.intensity = 0.8f;
            if (At(1.6f)) { breathRate = 0f; Sound(EndingAudio.Breath(true, 2), 0.45f, 1.2f); }
            heartRate = t < 2.9f ? 156f : 0f;
            if (At(2.9f)) { Sound(AnomalyAudio.Sizzle(), 0.6f, 0.8f); Under(null, 0f); }
            rotAt = new Vector2(0.55f, 0.42f);
            rot = Smooth(2.8f, 4.3f, t);
            level = 1f - Smooth(4.2f, 4.5f, t);
        });
        Quiet();
        Muffle(0f);
        man.Shown = false;
        Destroy(hall.gameObject);
        Destroy(skin);
        glow.enabled = top.enabled = false;
    }

    /// <summary>
    /// The hall: floor, ceiling and walls in short lengths (so that it can bend), a black doorway every few metres on
    /// either side, a lamp between them, and a lit door at both ends.
    /// </summary>
    static Mesh Corridor()
    {
        const float wide = 1.15f, high = 2.55f;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var tri = new List<int>();
        void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 normal, Color colour)
        {
            int k = v.Count;
            v.AddRange(new[] { a, b, d, e });
            for (int i = 0; i < 4; i++) { n.Add(normal); c.Add(colour); }
            tri.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }
        for (float z = -Half; z < Half - 0.01f; z += 1f)
        {
            float f = z + 1f;
            Quad(new Vector3(-wide, 0, z), new Vector3(-wide, 0, f), new Vector3(wide, 0, f), new Vector3(wide, 0, z), Vector3.up, Color.clear);
            Quad(new Vector3(-wide, high, z), new Vector3(wide, high, z), new Vector3(wide, high, f), new Vector3(-wide, high, f), Vector3.down, Color.clear);
            foreach (float s in new[] { -1f, 1f })
                Quad(new Vector3(s * wide, 0, z), new Vector3(s * wide, high, z), new Vector3(s * wide, high, f), new Vector3(s * wide, 0, f), new Vector3(-s, 0, 0), Color.clear);
        }
        for (float z = -Half + Spacing * 0.5f; z < Half; z += Spacing)
            foreach (float s in new[] { -1f, 1f })
            {
                // The opening, and a frame standing out from the wall round it.
                float x = s * (wide - 0.012f), o = s * (wide - 0.07f), shift = z + (s > 0f ? 0.9f : -0.6f);
                Quad(new Vector3(x, 0.02f, shift - 0.45f), new Vector3(x, 2.05f, shift - 0.45f), new Vector3(x, 2.05f, shift + 0.45f), new Vector3(x, 0.02f, shift + 0.45f), new Vector3(-s, 0, 0), Color.red);
                foreach (float e in new[] { -1f, 1f })
                {
                    float i = shift + e * 0.45f, j = shift + e * 0.56f;
                    Quad(new Vector3(o, 0, i), new Vector3(o, 2.16f, i), new Vector3(o, 2.16f, j), new Vector3(o, 0, j), new Vector3(-s, 0, 0), Color.clear);
                    Quad(new Vector3(o, 0, i), new Vector3(o, 2.05f, i), new Vector3(x, 2.05f, i), new Vector3(x, 0, i), new Vector3(0, 0, -e), Color.clear);
                    Quad(new Vector3(o, 0, j), new Vector3(o, 2.16f, j), new Vector3(x, 2.16f, j), new Vector3(x, 0, j), new Vector3(0, 0, e), Color.clear);
                }
                Quad(new Vector3(o, 2.05f, shift - 0.56f), new Vector3(o, 2.16f, shift - 0.56f), new Vector3(o, 2.16f, shift + 0.56f), new Vector3(o, 2.05f, shift + 0.56f), new Vector3(-s, 0, 0), Color.clear);
            }
        for (float z = -Half + Spacing; z < Half - 0.1f; z += Spacing)
            Quad(new Vector3(-0.06f, high - 0.03f, z - 0.5f), new Vector3(0.06f, high - 0.03f, z - 0.5f), new Vector3(0.06f, high - 0.03f, z + 0.5f), new Vector3(-0.06f, high - 0.03f, z + 0.5f), Vector3.down, new Color(0, 0, 1, 0));
        foreach (float s in new[] { -1f, 1f })
        {
            float z = s * Half;
            Quad(new Vector3(-wide, 0, z), new Vector3(wide, 0, z), new Vector3(wide, high, z), new Vector3(-wide, high, z), new Vector3(0, 0, -s), Color.clear);
            float d = z - s * 0.03f;
            Quad(new Vector3(-0.52f, 0, d), new Vector3(0.52f, 0, d), new Vector3(0.52f, 2.1f, d), new Vector3(-0.52f, 2.1f, d), new Vector3(0, 0, -s), new Color(0, 1, 0, 0));
        }
        var mesh = new Mesh { name = "Hall", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetColors(c);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        var bounds = mesh.bounds;
        bounds.Expand(8f);
        mesh.bounds = bounds;
        return mesh;
    }

    // ---------------------------------------------------------------- the black stuff

    static readonly int GrowId = Shader.PropertyToID("_Grow"), BoilId = Shader.PropertyToID("_Boil"), SeedId = Shader.PropertyToID("_Seed"), DetailId = Shader.PropertyToID("_Detail");

    /// <summary>A stain on a surface: metres across, not yet spread.</summary>
    Renderer Patch(Material look, Vector3 at, Vector3 outward, float size, float seed, float detail)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(go.GetComponent<Collider>());
        go.name = "Stain";
        go.transform.SetParent(stage, false);
        go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-outward, ahead));
        go.transform.localScale = new Vector3(size, size, 1f);
        var r = go.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.material = look;
        r.material.SetFloat(SeedId, seed);
        r.material.SetFloat(DetailId, detail);
        r.material.SetFloat(GrowId, 0f);
        return r;
    }

    static float Grown(Renderer patch) => patch.material.GetFloat(GrowId);

    static void Spread(Renderer patch, float grown, float boiling = 0f)
    {
        patch.material.SetFloat(GrowId, grown);
        patch.material.SetFloat(BoilId, boiling);
        patch.enabled = grown > 0.002f;
    }

    /// <summary>A place on the desk in front of the operator, clear of its edge.</summary>
    Vector3 OnDesk(Vector3 aside)
    {
        for (float d = 0.35f; d < 1.1f; d += 0.03f)
        {
            var at = Desk(seat + aside + ahead * d);
            if (at.y > floorY + 0.6f && Cast(new Vector3(at.x, seat.y + 0.1f, at.z), Vector3.down, 1.3f, out _)) return Desk(seat + aside + ahead * (d + 0.17f));
        }
        return Desk(seat + aside + ahead * 0.8f);
    }

    /// <summary>The desk under a point.</summary>
    Vector3 Desk(Vector3 near)
    {
        near.y = seat.y + 0.1f;
        return Cast(near, Vector3.down, 1.3f, out var hit) ? hit.point : new Vector3(near.x, floorY + 0.78f, near.z);
    }

    Transform Drops()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(go.GetComponent<Collider>());
        go.name = "Drop";
        go.transform.SetParent(stage, false);
        go.transform.localScale = new Vector3(0.007f, 0.022f, 0.007f);
        var black = new Material(experiment.Subject.GetComponentInChildren<Renderer>(true).sharedMaterial);
        if (black.HasProperty("_BaseMap")) black.SetTexture("_BaseMap", null);
        if (black.HasProperty("_BaseColor")) black.SetColor("_BaseColor", new Color(0.01f, 0.008f, 0.006f));
        if (black.HasProperty("_Smoothness")) black.SetFloat("_Smoothness", 0.95f);
        go.GetComponent<Renderer>().material = black;
        go.SetActive(false);
        return go.transform;
    }

    void Drop(Transform drop, Vector3 from, float to) => StartCoroutine(Fall(drop, from, to));

    static IEnumerator Fall(Transform drop, Vector3 from, float to)
    {
        drop.gameObject.SetActive(true);
        // Timed to land with its sound.
        for (float t = 0f; t < 0.24f; t += Time.deltaTime)
        {
            float u = t / 0.24f;
            drop.position = new Vector3(from.x, Mathf.Lerp(from.y, to, u * (0.4f + 0.6f * u)), from.z);
            yield return null;
        }
        drop.gameObject.SetActive(false);
    }
}
