using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The lit parts of the controls (ControlGlow): rings of light-guide round buttons, knobs, levers and
/// switches, the slots of sliders, and plates that light a key or a cartridge from below, like a backlit
/// keyboard, whose legend the light comes through. Only that part of a control is lit; its keys and caps are
/// plain plastic. No control has a lamp: what a lit part throws on the panel, the frame and the keys round it is
/// worked out from that part's own shape (Spill). Parts are measured in metres, Y out of the
/// surface, and stood on their mounts whatever scale those have.
/// </summary>
internal static class GlowKit
{
    const string Dir = "Assets/_Project/Models/Controls/Lenses", MaterialDir = "Assets/_Project/Materials/Controls/";

    /// <summary>A part that is set into a surface by its face looks to its own -Z.</summary>
    static readonly Quaternion Upright = Quaternion.Euler(-90f, 0f, 0f);

    internal static readonly Color Green = new Color(0.2f, 1f, 0.32f), Red = new Color(1f, 0.07f, 0.035f), Amber = new Color(1f, 0.52f, 0.08f),
        Orange = new Color(1f, 0.24f, 0.03f), Blue = new Color(0.08f, 0.36f, 1f), Cyan = new Color(0.12f, 0.78f, 1f), Warm = new Color(1f, 0.7f, 0.24f), Violet = new Color(0.5f, 0.24f, 1f);

    static Material plastic, thrown, legend;

    static Material Plastic => plastic != null ? plastic : plastic = Load("Control_Glow", "SCP/Controls/Glow");
    static Material Thrown => thrown != null ? thrown : thrown = Load("Control_Spill", "SCP/Controls/Spill");

    static Material Load(string name, string shader)
    {
        var path = $"{MaterialDir}{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find(shader));
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    /// <summary>The light behind a key of a given plastic: its hue at full strength. Never grey, which is what a failing one looks like.</summary>
    internal static Color Hue(Color plastic)
    {
        Color.RGBToHSV(plastic, out float h, out float s, out _);
        return Color.HSVToRGB(h, Mathf.Clamp(s * 1.08f, 0.62f, 0.96f), 1f);
    }

    static Color Body(Color light, float value = 0.05f)
    {
        Color.RGBToHSV(light, out float h, out float s, out _);
        return Color.HSVToRGB(h, s * 0.75f, value);
    }

    // ---------------------------------------------------------------- lenses

    static ControlGlow.Lens Part(Transform mount, string name, ShapeBuilder shape, Vector3 at, Quaternion turn, ControlGlow.Shape kind, Color light)
    {
        if (!AssetDatabase.IsValidFolder(Dir)) { Directory.CreateDirectory(Dir); AssetDatabase.ImportAsset(Dir); }
        var path = $"{Dir}/{name}.asset";
        var mesh = shape.ToMesh(name, out var used);
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old != null) { EditorUtility.CopySerialized(mesh, old); Object.DestroyImmediate(mesh); mesh = old; }
        else AssetDatabase.CreateAsset(mesh, path);
        var go = new GameObject("Glow_" + kind);
        go.transform.SetParent(mount, false);
        go.transform.localPosition = at;
        go.transform.localRotation = turn;
        var s = mount.lossyScale;
        go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = used;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return new ControlGlow.Lens { renderer = r, slot = Mathf.Max(0, System.Array.IndexOf(used, Plastic)), shape = kind, own = true, body = Body(light) };
    }

    static string Mm(params float[] sizes) => string.Join("_", sizes.Select(v => Mathf.RoundToInt(v * 10000f)));

    /// <summary>A ring of light-guide, domed on top, from y0 to y1 off its mount.</summary>
    static ControlGlow.Lens Ring(Transform mount, Vector3 at, Quaternion turn, float inner, float outer, float y0, float y1, Color light, float first = 0f, float span = 360f, bool fills = false)
    {
        var shape = new ShapeBuilder();
        float mid = (inner + outer) * 0.5f, half = (outer - inner) * 0.5f, dome = Mathf.Min(half, (y1 - y0) * 0.7f);
        var line = new List<Vector2> { new Vector2(outer, y0) };
        for (int i = 0; i <= 8; i++)
        {
            float a = i / 8f * Mathf.PI;
            line.Add(new Vector2(mid + Mathf.Cos(a) * half, y1 - dome + Mathf.Sin(a) * dome));
        }
        line.Add(new Vector2(inner, y0));
        shape.Ring(Plastic, 72, line.ToArray());
        var lens = Part(mount, $"Ring_{Mm(inner, outer, y0, y1)}", shape, at, turn, ControlGlow.Shape.Ring, light);
        lens.arc = new Vector2(first, span);
        lens.fills = fills;
        return lens;
    }

    /// <summary>
    /// The light a lit part throws on what is round it, out to a reach: a box of air round the part, in which
    /// SCP/Controls/Spill lights every surface that looks at it. Given by half the part's size (or its radius) and its height.
    /// </summary>
    static ControlGlow.Lens Spill(Transform mount, Vector3 at, Quaternion turn, ControlGlow.Shape kind, Vector2 half, float height, float reach, float strength, Color light)
    {
        var shape = new ShapeBuilder();
        shape.Block(Thrown, new Vector3(0f, height, 0f), new Vector3(half.x + reach, reach, half.y + reach) * 2f);
        var lens = Part(mount, $"Spill_{Mm(half.x, half.y, height, reach)}", shape, at, turn, kind, light);
        lens.renderer.name = "Glow_Spill";
        lens.spill = new Vector4(half.x, half.y, height, reach);
        lens.share = strength;
        return lens;
    }

    /// <summary>The light a ring or a bar throws, as far along as it is lit itself.</summary>
    static ControlGlow.Lens Spill(ControlGlow.Lens part, float reach, float strength, Color light)
    {
        var t = part.renderer.transform;
        var b = Box(t);
        // Out of the top of its dome.
        var lens = Spill(t.parent, t.localPosition, t.localRotation, part.shape, new Vector2(b.extents.x, b.extents.z), b.max.y * 0.9f, reach, strength, light);
        lens.arc = part.arc;
        lens.fills = part.fills;
        return lens;
    }

    /// <summary>A bar of light-guide lying along Z, lit from its near end up to a setting: first metre and span.</summary>
    static ControlGlow.Lens Bar(Transform mount, Vector3 at, Quaternion turn, float width, float length, float y0, float y1, Color light, float first, float span, bool fills)
    {
        var shape = new ShapeBuilder();
        shape.Plate(Plastic, width, length, y1 - y0, width * 0.49f, Mathf.Min(width * 0.45f, y1 - y0), 0f, y0);
        var lens = Part(mount, $"Bar_{Mm(width, length, y0, y1)}", shape, at, turn, ControlGlow.Shape.Bar, light);
        lens.arc = new Vector2(first, span);
        lens.fills = fills;
        return lens;
    }

    /// <summary>
    /// The plate under a key or a cartridge, lit by a lamp below the middle of the cap: brightest where it comes out
    /// from under the cap's edge, dying away over what shows of it. cap is half the cap's size.
    /// </summary>
    static ControlGlow.Lens Under(Transform mount, Vector3 at, Quaternion turn, Vector2 size, Vector2 cap, float thickness, float fade, Color light, float share)
    {
        var shape = new ShapeBuilder();
        shape.Plate(Plastic, size.x, size.y, thickness, 0.004f, thickness * 0.4f);
        var lens = Part(mount, $"Under_{Mm(size.x, size.y, thickness)}", shape, at, turn, ControlGlow.Shape.Under, light);
        lens.scale = new Vector3(cap.x, 0.006f, cap.y);
        lens.arc = new Vector2(fade, 0f);
        lens.share = share;
        return lens;
    }

    /// <summary>The legend moulded through a key's cap: its light comes through the letters.</summary>
    static ControlGlow.Lens Legend(TextMeshPro text)
    {
        if (legend == null) legend = Load("Control_Legend", "SCP/Controls/Legend");
        // The letters are the font's own: its atlas, and how that was made.
        var font = text.font.material;
        legend.SetTexture("_MainTex", font.GetTexture("_MainTex"));
        foreach (var name in new[] { "_TextureWidth", "_TextureHeight", "_GradientScale", "_WeightNormal", "_WeightBold", "_ScaleX", "_ScaleY" }) legend.SetFloat(name, font.GetFloat(name));
        EditorUtility.SetDirty(legend);
        text.fontSharedMaterial = legend;
        text.ForceMeshUpdate();
        return new ControlGlow.Lens { renderer = text.GetComponent<Renderer>(), shape = ControlGlow.Shape.Pad, own = true };
    }

    /// <summary>A piece of the control itself made of lit plastic: the submesh in one of its material slots.</summary>
    static ControlGlow.Lens Slot(Renderer r, int slot, Color light, Color body, float share = 1f)
    {
        var used = r.sharedMaterials;
        used[slot] = Plastic;
        r.sharedMaterials = used;
        var mesh = r.GetComponent<MeshFilter>().sharedMesh;
        var b = mesh.GetSubMesh(Mathf.Min(slot, mesh.subMeshCount - 1)).bounds;
        var e = b.extents;
        // Its thinnest way is the way the light comes out.
        float thin = Mathf.Min(e.x, Mathf.Min(e.y, e.z));
        float Over(float v) => v <= thin * 1.0001f ? 0f : 1f / v;
        return new ControlGlow.Lens { renderer = r, slot = slot, shape = ControlGlow.Shape.Pad, centre = b.center, scale = new Vector3(Over(e.x), Over(e.y), Over(e.z)), share = share, body = body };
    }

    static int SlotOf(Renderer r, string named) => r == null ? -1 : System.Array.FindIndex(r.sharedMaterials, m => m != null && m.name == named);

    static ControlGlow Fit(GameObject host, Color light, params ControlGlow.Lens[] lenses)
    {
        var glow = host.AddComponent<ControlGlow>();
        glow.Configure(light, lenses.Where(l => l != null).ToArray());
        return glow;
    }

    static string MeshOf(Transform part) => part.GetComponent<MeshFilter>().sharedMesh.name;
    static Bounds Box(Transform part) => part.GetComponent<MeshFilter>().sharedMesh.bounds;

    // ---------------------------------------------------------------- controls

    /// <summary>A round button or a mushroom: a lit ring round the foot of its cap. The cap is plain plastic. reach is above 1 for one on a wall, which has to be found in the dark.</summary>
    internal static void Button(PushButton button, Transform housing, Color light, float reach = 1f)
    {
        ControlGlow.Lens ring;
        switch (MeshOf(housing))
        {
            // Its collar leans back a little.
            case "ButtonHousing": ring = Ring(housing, Vector3.zero, Upright * Quaternion.Euler(-5.7f, 0f, 0f), 0.0372f, 0.0436f, 0.006f, 0.0192f, light); break;
            case "MushroomHousing": ring = Ring(housing, Vector3.zero, Upright, 0.0608f, 0.0662f, 0.003f, 0.0098f, light); break;
            default:
                // The Tripo housing: on its front, round the cap.
                var b = Box(housing);
                float half = Mathf.Min(b.size.x, b.size.y) * housing.lossyScale.x * 0.5f;
                ring = Ring(housing, new Vector3(b.center.x, b.center.y, b.min.z), Upright, half * 0.84f, half * 0.93f, -0.002f, 0.005f, light);
                break;
        }
        ring.fills = true;
        Fit(button.gameObject, light, ring, reach > 1f ? Spill(ring, 0.17f * reach, 0.85f, light) : Spill(ring, 0.075f, 0.6f, light));
    }

    /// <summary>The button that ends the run, in its box: a ring round its collar, which fills as it is held down.</summary>
    internal static void Stop(EndRunButton button, Transform box, Color light)
    {
        var ring = Ring(box, new Vector3(0f, ControlKit.StopTop, ControlKit.StopAhead), Quaternion.identity, 0.0475f, 0.0535f, -0.001f, 0.0062f, light, 0f, 360f, true);
        Fit(button.gameObject, light, ring, Spill(ring, 0.07f, 0.55f, light));
    }

    /// <summary>A knob on a dial plate: a ring round the plate, lit from the first setting to where the knob points.</summary>
    internal static void Knob(StepControl knob, Transform plate, Color light, float from, float to)
    {
        ControlGlow.Lens ring;
        var name = MeshOf(plate);
        float reach = 0.06f;
        if (name == "DialPlate" || name == "TuningPlate") ring = Ring(plate, Vector3.zero, Upright, 0.0696f, 0.0752f, 0f, 0.0062f, light, from, to - from, true);
        else
        {
            // The square plates: on their face, round the bezel.
            var b = Box(plate);
            float w = b.size.x * plate.lossyScale.x;
            ring = Ring(plate, b.center, Upright, w * 0.333f, w * 0.36f, w * 0.095f, w * 0.129f, light, from, to - from, true);
            reach = w * 0.22f;
        }
        Fit(knob.gameObject, light, ring, Spill(ring, reach, 0.6f, light));
    }

    /// <summary>A slider: its slot lit from the near end up to the knob, and the jewel in the knob.</summary>
    internal static void Slider(StepControl slider, Transform track, Color light)
    {
        ControlGlow.Lens slot;
        if (MeshOf(track) == "SliderTrack") slot = Bar(track, Vector3.zero, Quaternion.identity, 0.0104f, 0.246f, 0.03f, 0.0508f, light, -0.108f, 0.216f, true);
        else
        {
            var b = Box(track);
            float length = b.size.z * track.lossyScale.z, height = b.max.y * track.lossyScale.y;
            slot = Bar(track, new Vector3(b.center.x, 0f, b.center.z), Quaternion.identity, 0.008f, length * 0.8f, height - 0.002f, height + 0.0015f, light, -length * 0.35f, length * 0.7f, true);
        }
        var knob = slider.GetComponent<Renderer>();
        int jewel = SlotOf(knob, "Control_Red");
        Fit(slider.gameObject, light, slot, jewel >= 0 ? Slot(knob, jewel, light, Body(light, 0.15f)) : null, Spill(slot, 0.06f, 0.6f, light));
    }

    /// <summary>A toggle: a ring round its nut, and the tip of its bat.</summary>
    internal static void Toggle(StepControl toggle, Transform plate, Color light)
    {
        const float nut = -0.0045f;
        var ring = Ring(plate, Upright * new Vector3(0f, 0f, nut), Upright, 0.0138f, 0.0178f, 0.0028f, 0.0074f, light);
        var sleeve = new ShapeBuilder();
        sleeve.Turn(Plastic, 32, new Vector2(0.0056f, 0.033f), new Vector2(0.0074f, 0.0348f), new Vector2(0.0084f, 0.043f), new Vector2(0.0085f, 0.0475f), new Vector2(0.0077f, 0.0518f),
            new Vector2(0.0057f, 0.0547f), new Vector2(0.0027f, 0.0561f), new Vector2(0f, 0.0564f));
        var tip = Part(toggle.transform, "ToggleTip", sleeve, Vector3.zero, Quaternion.identity, ControlGlow.Shape.Pad, light);
        tip.centre = new Vector3(0f, 0.046f, 0f);
        tip.scale = new Vector3(0f, 1f / 0.014f, 0f);
        tip.share = 0.62f;
        tip.body = Body(light, 0.12f);
        Fit(toggle.gameObject, light, ring, tip, Spill(ring, 0.045f, 0.55f, light));
    }

    /// <summary>A lever: a ring round the foot of its boot. One with several settings fills it as it goes forward.</summary>
    internal static void Lever(StepControl lever, Transform mount, Color light, bool fills)
    {
        ControlGlow.Lens ring;
        // The packs' plates slope to the operator.
        var lean = Quaternion.Euler(-5.1f, 0f, 0f);
        switch (MeshOf(mount))
        {
            case "LeverBase": ring = Ring(mount, Vector3.zero, lean, 0.0662f, 0.0725f, 0.028f, 0.0415f, light); break;
            case "StickBase": ring = Ring(mount, Vector3.zero, lean, 0.0538f, 0.0596f, 0.018f, 0.0328f, light); break;
            default:
                var b = Box(mount);
                float half = Mathf.Min(b.size.x, b.size.z) * mount.lossyScale.x * 0.5f;
                ring = Ring(mount, new Vector3(b.center.x, 0f, b.center.z), Quaternion.identity, half + 0.001f, half + 0.007f, 0f, 0.008f, light);
                break;
        }
        if (fills) { ring.arc = new Vector2(-150f, 300f); ring.fills = true; }
        Fit(lever.gameObject, light, ring, Spill(ring, 0.1f, 0.6f, light));
    }

    /// <summary>The key switch: a ring round its barrel, lit while the emitters are armed.</summary>
    internal static void Lock(StepControl key, Transform barrel, Color light)
    {
        var ring = Ring(barrel, Vector3.zero, Upright, 0.0252f, 0.0306f, 0.003f, 0.0086f, light);
        Fit(key.gameObject, light, ring, Spill(ring, 0.055f, 0.55f, light));
    }

    /// <summary>The hand wheel overhead: a ring round the nut on its hub, which carries the wheel.</summary>
    internal static void Wheel(StepControl hub, Transform wheel, Color light)
    {
        var ring = Ring(wheel, Box(wheel).center, Upright, 0.0235f, 0.0305f, 0.02f, 0.042f, light);
        Fit(hub.gameObject, light, ring, Spill(ring, 0.16f, 0.9f, light));
    }

    // ---------------------------------------------------------------- the countermeasure stations (StationKit); a mount's front looks to its -Z

    /// <summary>A free knob, a hand wheel or a tap: a ring on the plate round it, lit from its first angle to where it stands.</summary>
    internal static void Round(PanelControl control, Transform mount, float radius, Color light, float from = 0f, float to = 360f)
    {
        var ring = Ring(mount, Vector3.zero, Upright, radius, radius + 0.0052f, 0f, 0.0052f, light, from, to - from, true);
        Fit(control.gameObject, light, ring, Spill(ring, 0.034f, 0.55f, light));
    }

    /// <summary>A shield on its slide: the slot it runs in, lit from the bottom up to it.</summary>
    internal static void Groove(PanelControl control, Transform mount, float travel, Color light)
    {
        var slot = Bar(mount, Vector3.zero, Upright, 0.0076f, travel + 0.03f, 0.001f, 0.0052f, light, -travel * 0.5f, travel, true);
        Fit(control.gameObject, light, slot, Spill(slot, 0.03f, 0.5f, light));
    }

    /// <summary>The station's handle: a heavy ring round it that fills as far as it has been pulled. It has to be found from across a dark room.</summary>
    internal static void Release(PanelControl handle, Transform mount, float radius, Color light, float from, float to)
    {
        var ring = Ring(mount, Vector3.zero, Upright, radius, radius + 0.0085f, 0f, 0.0095f, light, from, to - from, true);
        Fit(handle.gameObject, light, ring, Spill(ring, 0.24f, 0.9f, light));
    }

    /// <summary>
    /// A key, lit like one of a backlit keyboard: from below. The well it stands in is a lit plate, the light comes
    /// out from under the cap on every side, up the inside of the frame and the sides of the keys next to it, and
    /// through the legend. The cap itself is plain plastic.
    /// </summary>
    internal static void Key(PushButton key, Transform frame)
    {
        var light = Hue(key.GetComponent<Renderer>().sharedMaterials.Last().GetColor("_BaseColor"));
        var cap = new Vector2(ControlKit.KeyWidth, ControlKit.KeyLength) * 0.5f;
        var at = frame.InverseTransformPoint(key.transform.position);
        var well = Under(frame, at + Vector3.up * 0.0004f, Quaternion.identity, new Vector2(ControlKit.KeyPitchX - 0.0034f, ControlKit.KeyPitchZ - 0.0042f), cap, 0.0012f, 0.0042f, light, 1.15f);
        // The lit gap between the plate and the foot of the cap.
        var spill = Spill(frame, at, Quaternion.identity, ControlGlow.Shape.Pad, cap, 0.0035f, 0.05f, 1.5f, light);
        // It stays in the frame: the rim stands higher than the lamps.
        var b = Box(frame);
        spill.rim = new Vector4(b.center.x - at.x, b.center.z - at.z, b.extents.x - ControlKit.KeyRim + 0.001f, b.extents.z - ControlKit.KeyRim + 0.001f);
        Fit(key.gameObject, light, Legend(key.GetComponentInChildren<TextMeshPro>()), well, spill);
    }

    /// <summary>A tape cartridge: its window, and the light that comes out from under it.</summary>
    internal static void Cartridge(PushButton cartridge, Color light)
    {
        var part = cartridge.transform;
        var r = part.GetComponent<Renderer>();
        int window = SlotOf(r, "Control_Hole");
        var b = Box(part);
        var s = part.lossyScale;
        var cap = new Vector2(b.size.x * s.x, b.size.y * s.y) * 0.5f;
        var foot = new Vector3(b.center.x, b.center.y, b.max.z);
        var under = Under(part, foot, Upright, cap * 2f + Vector2.one * 0.009f, cap, 0.003f, 0.0045f, light, 1.2f);
        Fit(cartridge.gameObject, light, under, window >= 0 ? Slot(r, window, light, new Color(0.02f, 0.015f, 0.01f)) : null, Spill(part, foot, Upright, ControlGlow.Shape.Pad, cap, 0.005f, 0.05f, 0.8f, light));
    }

    /// <summary>
    /// A column of the equalizer, whose buttons are all one mesh: the slot its fader runs in is lit. The
    /// slot is found in the part's own shape, from in front.
    /// </summary>
    internal static void Columns(PushButton[] zones, Transform part, Color light)
    {
        var b = Box(part);
        float scale = part.lossyScale.x;
        var probe = new GameObject("Probe") { hideFlags = HideFlags.HideAndDontSave };
        probe.transform.SetPositionAndRotation(part.position, part.rotation);
        probe.transform.localScale = part.lossyScale;
        var shell = probe.AddComponent<MeshCollider>();
        shell.sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
        Physics.SyncTransforms();
        // How far the front stands out of the part's middle (metres), at a point of its face.
        float Out(float x, float y) => shell.Raycast(new Ray(part.TransformPoint(new Vector3(x, y, b.min.z - 0.2f)), part.forward), out var hit, 1f) ? -part.InverseTransformPoint(hit.point).z * scale : -1f;
        float across = zones[0].GetComponent<BoxCollider>().size.x, row = b.min.y + b.size.y * 0.72f;
        foreach (var zone in zones)
        {
            float x = zone.GetComponent<BoxCollider>().center.x;
            float face = Out(x + across * 0.4f, row), from = 0f, to = 0f;
            bool found = false;
            for (float d = -0.35f; d <= 0.35f; d += 0.01f)
            {
                if (Out(x + across * d, row) > face - 0.003f) continue;
                if (!found) from = x + across * d;
                to = x + across * d;
                found = true;
            }
            float middle = found ? (from + to) * 0.5f : x, low = b.min.y + b.size.y * 0.36f, high = b.min.y + b.size.y * 0.92f;
            float length = (high - low) * scale;
            var slot = Bar(part, new Vector3(middle, (low + high) * 0.5f, 0f), Upright, 0.0052f, length, face - 0.006f, face + 0.0012f, light, -length * 0.5f, length, false);
            Fit(zone.gameObject, light, slot, Spill(slot, 0.03f, 0.5f, light));
        }
        Object.DestroyImmediate(probe);
    }

    /// <summary>The breaker's two pilot lamps: green while the halls are lit (on its lever, the control), red once they have tripped. Returns the red one.</summary>
    internal static ControlGlow Breaker(StepControl blade, Transform box)
    {
        var r = box.GetComponent<Renderer>();
        ControlGlow Pilot(GameObject host, string piece, Color light, float side)
        {
            int slot = SlotOf(r, piece);
            var b = Box(box);
            var s = box.lossyScale;
            ControlGlow.Lens lens;
            Vector3 local;
            if (slot >= 0)
            {
                lens = Slot(r, slot, light, Body(light, 0.2f));
                local = lens.centre;
            }
            else
            {
                // The Tripo knife switch has no lamps: a jewel on either side of the top of its plate.
                local = new Vector3(b.center.x + b.extents.x * 0.6f * side, b.max.y - b.size.y * 0.1f, b.min.z);
                var dome = new ShapeBuilder();
                dome.Turn(Plastic, 24, new Vector2(0.011f, -0.004f), new Vector2(0.011f, 0.002f), new Vector2(0.0085f, 0.007f), new Vector2(0.0045f, 0.0095f), new Vector2(0f, 0.0102f));
                lens = Part(box, "Jewel", dome, local, Upright, ControlGlow.Shape.Pad, light);
                lens.scale = new Vector3(1f / 0.011f, 0f, 1f / 0.011f);
            }
            return Fit(host, light, lens, Spill(box, local, Upright, ControlGlow.Shape.Bar, Vector2.one * 0.004f, 0.012f, 0.16f, 0.9f, light));
        }
        Pilot(blade.gameObject, "Lamp1off", Green, 1f);
        return Pilot(box.gameObject, "Lamp2off", Red, -1f);
    }

    /// <summary>A short strip lamp that is always on, lying along the line from a to b: where the light on a panel comes from.</summary>
    internal static void Tube(Transform parent, string name, Vector3 a, Vector3 b, float radius, Color light)
    {
        var path = $"{MaterialDir}Control_{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Plastic);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_Glow", light);
        mat.SetColor("_Body", Body(light, 0.4f));
        mat.SetFloat("_Level", 0.62f);
        mat.SetFloat("_Shape", 2f);
        EditorUtility.SetDirty(mat);
        var shape = new ShapeBuilder();
        float length = Vector3.Distance(a, b);
        shape.Rod(mat, Vector3.back * length * 0.5f, Vector3.forward * length * 0.5f, radius, 14);
        var lens = Part(parent, $"Tube_{Mm(length, radius)}", shape, Vector3.zero, Quaternion.identity, ControlGlow.Shape.Bar, light);
        lens.renderer.name = name;
        lens.renderer.sharedMaterial = mat;
        lens.renderer.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(b - a));
    }
}
