using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the subject leaves on the control room's own surfaces while the operator is in it (the Traces shader, over
/// whatever else has become of the walls):
///   footprints  one after another, from a door to behind the chair, or up a wall and over the ceiling until they are over the operator's
///               head. The steps are heard where they fall. The statue's feet stand side by side, and are further on each time they are looked for.
///   words       scratched into the paint a stroke at a time. What they say fits the subject (SubjectCatalog has the terminal's lines;
///               these are its own). The statue only writes while nobody is watching the wall.
/// The claws are cut by RoomMarks and drawn by the same shader, so that they go through ice, soot and glass.
/// </summary>
public class RoomTraces : MonoBehaviour
{
    const int Prints = 24, Words = 2, Wide = 1024, High = 256;
    static readonly int PrintsId = Shader.PropertyToID("_Prints"), PrintWayId = Shader.PropertyToID("_PrintWay"), PrintUpId = Shader.PropertyToID("_PrintUp"), KindId = Shader.PropertyToID("_PrintKind"),
        WordsTexId = Shader.PropertyToID("_WordsTex"), WordsAtId = Shader.PropertyToID("_WordsAt"), WordsRightId = Shader.PropertyToID("_WordsRight"), WordsUpId = Shader.PropertyToID("_WordsUp");

    struct Tread { public Vector3 at, up, ahead; public float side; }

    sealed class Hand
    {
        public readonly List<(Vector2 a, Vector2 b, bool first)> strokes = new List<(Vector2, Vector2, bool)>();
        public int index;
        public float along, speed, brush, pause;
        public Vector3 at, right, up;
        public Vector2 metres;    // half the slot, on the wall
        public bool busy, unwatched;
    }

    Office office;
    RoomMarks marks;
    Camera eye;
    OperatorInteraction view;
    OperatorWalk walk;
    ExperimentController experiment;
    Renderer quad, panes;
    readonly Vector4[] prints = new Vector4[Prints], ways = new Vector4[Prints], ups = new Vector4[Prints];
    readonly Vector4[] wordsAt = new Vector4[Words], wordsRight = new Vector4[Words], wordsUp = new Vector4[Words];
    readonly Hand[] hands = { new Hand(), new Hand() };
    readonly Queue<Tread> path = new Queue<Tread>();
    int nextPrint, nextHand, lastText = -1;
    float nextStep;
    byte[] ink;
    Texture2D page;
    bool ready;

    /// <summary>Whether an interference still holds: when it doesn't, all of it goes.</summary>
    public bool Holding { get; set; }
    public bool Walking => path.Count > 0;

    public void Configure(ExperimentController room, Office layout, RoomMarks wall, Camera sees)
    {
        experiment = room; office = layout; marks = wall; eye = sees;
        var source = Resources.Load<Material>("Traces");
        if (source == null || eye == null || office == null) { Debug.LogWarning("No material Traces (Tools > Experiments > Build Room Affliction Materials)", this); return; }
        view = eye.GetComponent<OperatorInteraction>();
        quad = RoomAfflictions.Quad(eye, "Traces", new Material(source));
        var glazed = new Material(source) { renderQueue = RoomAfflictions.AfterPanes + 1 };
        glazed.SetFloat("_Panes", 1f);
        panes = RoomAfflictions.Quad(eye, "TracesWindows", glazed);
        ink = new byte[Wide * High * Words];
        page = new Texture2D(Wide, High * Words, TextureFormat.R8, false, true) { name = "WallWords", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        page.LoadRawTextureData(ink);
        page.Apply(false);
        Shader.SetGlobalTexture(WordsTexId, page);
        ready = true;
        Send();
    }

    void OnDestroy()
    {
        if (quad != null) { Destroy(quad.sharedMaterial); Destroy(quad.gameObject); }
        if (panes != null) { Destroy(panes.sharedMaterial); Destroy(panes.gameObject); }
        if (page != null) Destroy(page);
    }

    SubjectId Who => experiment != null ? experiment.Profile.Id : SubjectId.Scp939;

    // ---------------------------------------------------------------- footprints

    /// <summary>Somebody who isn't there walks in. False if there is no way for them.</summary>
    public bool Walk()
    {
        if (!ready || path.Count > 0) return false;
        if (walk == null) walk = FindFirstObjectByType<OperatorWalk>();
        Shader.SetGlobalFloat(KindId, Who switch { SubjectId.Scp049 => 0f, SubjectId.Scp939 => 1f, SubjectId.Scp650 => 3f, _ => 2f });
        bool climbs = Who is SubjectId.Scp939 or SubjectId.Scp106;
        if (climbs && Random.value < 0.6f && Climb() || Cross() || climbs && Climb())
        {
            nextStep = Time.time + 0.3f;
            return true;
        }
        return false;
    }

    float Stride => Who switch { SubjectId.Scp939 => 0.42f, SubjectId.Scp650 => 0.85f, SubjectId.Scp049 => 0.62f, _ => 0.5f };
    float Apart => Who switch { SubjectId.Scp939 => 0.13f, SubjectId.Scp049 => 0.075f, _ => 0.085f };

    void Lay(IList<Vector3> corners, Vector3 up, ref float side, float skip)
    {
        float gone = -skip, stride = Stride;
        for (int i = 0; i + 1 < corners.Count; i++)
        {
            Vector3 a = corners[i], b = corners[i + 1], ahead = (b - a).normalized;
            float length = Vector3.Distance(a, b);
            for (float d = -gone; d < length; d += stride)
            {
                if (d < 0f) continue;
                if (Who == SubjectId.Scp650)
                {
                    foreach (float s in new[] { -1f, 1f }) path.Enqueue(new Tread { at = a + ahead * d + Vector3.Cross(up, ahead) * (s * Apart), up = up, ahead = ahead, side = s });
                    continue;
                }
                side = -side;
                path.Enqueue(new Tread { at = a + ahead * d + Vector3.Cross(up, ahead) * (side * Apart), up = up, ahead = Quaternion.AngleAxis(side * 7f + Random.Range(-5f, 5f), up) * ahead, side = side });
            }
            gone = (length + gone) % stride;
        }
    }

    /// <summary>Over the floor, from a door to behind the operator.</summary>
    bool Cross()
    {
        if (walk == null || office.Doors.Length == 0) return false;
        int first = Random.Range(0, office.Doors.Length);
        for (int k = 0; k < office.Doors.Length; k++)
        {
            var door = office.Doors[(first + k) % office.Doors.Length].transform;
            var from = door.position - door.forward * 0.4f;
            from.y = 0f;
            var to = view.Behind; to.y = 0f;
            var way = walk.Way(from, to);
            if (way == null || way.Count < 2) continue;
            for (int i = 0; i < way.Count; i++) way[i] = new Vector3(way[i].x, 0.004f, way[i].z);
            float side = 1f;
            Lay(way, Vector3.up, ref side, 0f);
            while (path.Count > Prints) path.Dequeue();
            if (path.Count > 2) return true;
            path.Clear();
        }
        return false;
    }

    /// <summary>Up a wall at the side of the view, and along the ceiling until it is over them.</summary>
    bool Climb()
    {
        if (marks == null) return false;
        for (int k = 0; k < 6; k++)
        {
            if (!marks.Aside(0.18f, out var at, out var n, k > 2)) continue;
            float low = 0.24f, high = marks.Ceiling - 0.2f;
            if (!marks.Plain(new Vector3(at.x, (low + high) * 0.5f, at.z), n, 0.16f, (high - low) * 0.5f - 0.05f)) continue;
            float side = 1f, top = marks.Ceiling - 0.004f;
            Lay(new[] { new Vector3(at.x, low, at.z), new Vector3(at.x, high, at.z) }, n, ref side, 0f);
            var over = view.Feet + (view.Feet - new Vector3(at.x, 0f, at.z)).normalized * 0.25f;
            Lay(new[] { new Vector3(at.x + n.x * 0.2f, top, at.z + n.z * 0.2f), new Vector3(over.x, top, over.z) }, Vector3.down, ref side, 0f);
            while (path.Count > Prints) path.Dequeue();
            if (path.Count > 3) return true;
            path.Clear();
        }
        return false;
    }

    void Tread_(float t)
    {
        var next = path.Peek();
        // The statue doesn't take a step that anybody sees.
        bool still = Who == SubjectId.Scp650;
        if (still && OfficeAmbience.InView(next.at, 0.04f)) { nextStep = t + 0.2f; return; }
        for (int i = 0; i < (still ? 2 : 1) && path.Count > 0; i++)
        {
            next = path.Dequeue();
            prints[nextPrint] = new Vector4(next.at.x, next.at.y, next.at.z, 1f);
            ways[nextPrint] = new Vector4(next.ahead.x, next.ahead.y, next.ahead.z, next.side);
            ups[nextPrint] = new Vector4(next.up.x, next.up.y, next.up.z, Random.value);
            nextPrint = (nextPrint + 1) % Prints;
        }
        OfficeAmbience.At(next.at + next.up * 0.05f, still ? OfficeAudio.Scrape(Random.Range(0, 3)) : OfficeAudio.Step(Who switch { SubjectId.Scp049 => 0, SubjectId.Scp939 => 1, _ => 2 }, Random.Range(0, 5)), still ? 0.16f : 0.34f, Random.Range(0.9f, 1.05f), 9f);
        nextStep = t + (still ? Random.Range(0.8f, 1.8f) : Who == SubjectId.Scp939 ? Random.Range(0.26f, 0.4f) : Random.Range(0.5f, 0.68f));
        // It hesitates before the last of them.
        if (path.Count == 2 && !still) nextStep += 0.9f;
    }

    // ---------------------------------------------------------------- words

    static readonly string[] Of939 = { "LET ME IN", "ITS COLD\nOUT HERE", "PLEASE", "WE HEAR\nYOU", "OPEN IT", "HELP ME" };
    static readonly string[] Of049 = { "YOU ARE\nNOT WELL", "PULSE 112\nRISING", "IT IS IN\nYOU TOO", "HOLD STILL", "DOCTOR", "THE CURE" };
    static readonly string[] Of650 = { "DONT TURN\nAROUND", "LOOK AT ME", "BEHIND\nYOU", "KEEP\nLOOKING" };
    static readonly string[] Of106 = { "########", "COME\nDOWN", "NO DOOR", "STAY", "DOWN HERE" };

    /// <summary>Something is written on the wall beside them. False if there is no wall for it.</summary>
    public bool Write()
    {
        if (!ready || marks == null) return false;
        var h = hands[nextHand];
        if (h.busy) return false;
        var from = Who switch { SubjectId.Scp049 => Of049, SubjectId.Scp650 => Of650, SubjectId.Scp106 => Of106, _ => Of939 };
        foreach (float unit in new[] { 0.0235f, 0.019f, 0.0155f })
        {
            int pick = Random.Range(0, from.Length);
            if (pick == lastText) pick = (pick + 1) % from.Length;
            string text = Bare(Loc.T(from[pick]));
            var size = Measure(text) * unit;
            if (!marks.Blank(size.x * 0.5f + 0.02f, size.y * 0.5f + 0.02f, out var at, out var n)) continue;
            lastText = pick;
            Begin(nextHand, text, at, n, unit);
            nextHand = (nextHand + 1) % Words;
            return true;
        }
        return false;
    }

    /// <summary>Whoever scratches with a nail leaves the accents out.</summary>
    static string Bare(string text)
    {
        var sb = new System.Text.StringBuilder(text.Length);
        foreach (char c in text.Normalize(System.Text.NormalizationForm.FormD))
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString();
    }

    const float Advance = 5.6f, LineHeight = 8.8f;

    static Vector2 Measure(string text)
    {
        int most = 0, lines = 0;
        foreach (var line in text.Split('\n')) { most = Mathf.Max(most, line.Length); lines++; }
        return new Vector2(most * Advance - 1.4f, (lines - 1) * LineHeight + 6f);
    }

    void Begin(int slot, string text, Vector3 at, Vector3 inward, float unit)
    {
        var h = hands[slot];
        var size = Measure(text);
        float px = Mathf.Min(Wide * 0.94f / size.x, High * 0.9f / size.y);
        h.strokes.Clear();
        var lines = text.Split('\n');
        for (int l = 0; l < lines.Length; l++)
        {
            float x = -(lines[l].Length * Advance - 1.4f) * 0.5f, y = size.y * 0.5f - 6f - l * LineHeight;
            float slant = Random.Range(-0.03f, 0.03f);
            foreach (char c in lines[l])
            {
                var foot = new Vector2(x, y + x * slant + Random.Range(-0.45f, 0.45f));
                float large = Random.Range(0.92f, 1.1f), lean = Random.Range(-0.08f, 0.1f);
                foreach (var stroke in Glyph(c))
                    // Some of them twice, not quite in the same place.
                    for (int again = Random.value < 0.3f ? 2 : 1; again > 0; again--)
                        for (int i = 0; i + 3 < stroke.Length; i += 2)
                        {
                            Vector2 P(int k)
                            {
                                var p = new Vector2(stroke[k] - '0', stroke[k + 1] - '0') * large;
                                p.x += p.y * lean;
                                // The same corner every time it is asked for, but for the second pass.
                                float s = foot.x * 3.1f + k * 1.7f + again * 0.41f;
                                return foot + p + new Vector2(Mathf.PerlinNoise(s, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, s) - 0.5f) * 0.9f;
                            }
                            h.strokes.Add((P(i) * px, P(i + 2) * px, i == 0));
                        }
                x += Advance;
            }
        }
        float total = 0f;
        foreach (var (a, b, _) in h.strokes) total += Vector2.Distance(a, b);
        h.speed = total / Mathf.Clamp(total / px / 26f, 3f, 7.5f);
        h.brush = px * 0.56f;
        h.index = 0;
        h.along = 0f;
        h.pause = 0f;
        h.busy = true;
        h.unwatched = Who == SubjectId.Scp650;
        h.at = at;
        h.right = Vector3.Cross(Vector3.up, -inward).normalized;
        h.up = Vector3.up;
        h.metres = new Vector2(Wide, High) * (0.5f / px * unit);
        System.Array.Clear(ink, slot * Wide * High, Wide * High);
        page.LoadRawTextureData(ink);
        page.Apply(false);
        wordsAt[slot] = new Vector4(at.x, at.y, at.z, 1f);
        wordsRight[slot] = new Vector4(h.right.x, h.right.y, h.right.z, h.metres.x);
        wordsUp[slot] = new Vector4(0f, 1f, 0f, h.metres.y);
    }

    /// <summary>The next of it, as far as a hand gets in this frame.</summary>
    bool Scratch(int slot, float dt, float t)
    {
        var h = hands[slot];
        if (h.unwatched && OfficeAmbience.InView(h.at, -0.05f)) return false;
        if (h.pause > 0f) { h.pause -= dt; return false; }
        float left = h.speed * dt * (0.55f + 0.9f * Mathf.PerlinNoise(t * 5f, slot * 3f));
        while (left > 0f && h.index < h.strokes.Count)
        {
            var (a, b, first) = h.strokes[h.index];
            float length = Mathf.Max(0.5f, Vector2.Distance(a, b));
            if (h.along <= 0f && first)
                OfficeAmbience.At(h.at + (h.right * (a.x / Wide * 2f * h.metres.x)) + h.up * (a.y / High * 2f * h.metres.y), OfficeAudio.Scrape(Random.Range(0, 3)), 0.2f, Random.Range(1.5f, 2.1f), 8f);
            float to = Mathf.Min(length, h.along + left);
            for (float d = h.along; d <= to; d += Mathf.Max(1f, h.brush * 0.3f))
            {
                float k = d / length;
                // Pressed hard in the middle of a stroke, off the wall at its end.
                float press = Mathf.Lerp(0.62f, 1f, Mathf.Sin(Mathf.Clamp01(k * 1.1f) * Mathf.PI)) * (0.8f + 0.35f * Mathf.PerlinNoise(d * 0.09f, h.index * 1.9f));
                Dab(slot, Vector2.Lerp(a, b, k), h.brush * press);
            }
            left -= to - h.along;
            h.along = to;
            if (to < length - 0.01f) break;
            h.along = 0f;
            h.index++;
            if (h.index < h.strokes.Count && h.strokes[h.index].first && Random.value < 0.25f) { h.pause = Random.Range(0.05f, 0.35f); break; }
        }
        if (h.index >= h.strokes.Count) h.busy = false;
        return true;
    }

    void Dab(int slot, Vector2 at, float radius)
    {
        float cx = at.x + Wide * 0.5f, cy = at.y + High * 0.5f;
        int x0 = Mathf.Max(1, Mathf.FloorToInt(cx - radius)), x1 = Mathf.Min(Wide - 2, Mathf.CeilToInt(cx + radius));
        int y0 = Mathf.Max(1, Mathf.FloorToInt(cy - radius)), y1 = Mathf.Min(High - 2, Mathf.CeilToInt(cy + radius));
        int foot = slot * Wide * High;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = 1f - Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / radius;
                if (d <= 0f) continue;
                int i = foot + y * Wide + x;
                byte v = (byte)(Mathf.Clamp01(d * 1.25f) * 255f);
                if (v > ink[i]) ink[i] = v;
            }
    }

    /// <summary>A letter as strokes: pairs of figures, across (0 to 4) and up (0 to 6).</summary>
    static string[] Glyph(char c) => c switch
    {
        'A' => new[] { "002640", "1232" },
        'B' => new[] { "0006", "0636453303", "3342413000" },
        'C' => new[] { "4536160501103041" },
        'D' => new[] { "0006", "062644422000" },
        'E' => new[] { "46060040", "0333" },
        'F' => new[] { "460600", "0333" },
        'G' => new[] { "4536160501103041", "414323" },
        'H' => new[] { "0006", "4046", "0343" },
        'I' => new[] { "2026" },
        'J' => new[] { "464130100112" },
        'K' => new[] { "0006", "4602", "1340" },
        'L' => new[] { "060040" },
        'M' => new[] { "0006234640" },
        'N' => new[] { "00064046" },
        'O' or '0' => new[] { "160501103041453616" },
        'P' => new[] { "0006", "063645443303" },
        'Q' => new[] { "160501103041453616", "2240" },
        'R' => new[] { "0006", "063645443303", "2340" },
        'S' => new[] { "453616050413334241301001" },
        'T' => new[] { "0646", "2620" },
        'U' => new[] { "060110304146" },
        'V' => new[] { "062046" },
        'W' => new[] { "0610233046" },
        'X' => new[] { "0046", "0640" },
        'Y' => new[] { "0623", "4623", "2320" },
        'Z' => new[] { "06460040" },
        '1' => new[] { "152620" },
        '2' => new[] { "05163645440040" },
        // Five days, or five of something.
        '#' => new[] { "0106", "1115", "2026", "3136", "0145" },
        '\'' => new[] { "2624" },
        ' ' => new string[0],
        _ => new[] { "2026" },
    };

    // ---------------------------------------------------------------- update

    void LateUpdate()
    {
        if (!ready) return;
        float dt = Time.deltaTime, t = Time.time;
        bool any = marks != null && marks.Clawed, wrote = false;
        if (!Holding) path.Clear();
        else if (path.Count > 0 && t >= nextStep) Tread_(t);
        for (int i = 0; i < Prints; i++)
        {
            if (prints[i].w <= 0f) continue;
            // They dry, and stay; when it is over they go.
            prints[i].w = Holding ? Mathf.MoveTowards(prints[i].w, 0.42f, dt * 0.05f) : Mathf.MoveTowards(prints[i].w, 0f, dt * 0.4f);
            any |= prints[i].w > 0f;
        }
        for (int i = 0; i < Words; i++)
        {
            if (wordsAt[i].w <= 0f) continue;
            if (!Holding) { hands[i].busy = false; wordsAt[i].w = Mathf.MoveTowards(wordsAt[i].w, 0f, dt * 0.4f); }
            else if (hands[i].busy) wrote |= Scratch(i, dt, t);
            any = true;
        }
        if (wrote) { page.LoadRawTextureData(ink); page.Apply(false); }
        quad.enabled = panes.enabled = any;
        if (any) Send();
    }

    void Send()
    {
        Shader.SetGlobalVectorArray(PrintsId, prints);
        Shader.SetGlobalVectorArray(PrintWayId, ways);
        Shader.SetGlobalVectorArray(PrintUpId, ups);
        Shader.SetGlobalVectorArray(WordsAtId, wordsAt);
        Shader.SetGlobalVectorArray(WordsRightId, wordsRight);
        Shader.SetGlobalVectorArray(WordsUpId, wordsUp);
    }
}
