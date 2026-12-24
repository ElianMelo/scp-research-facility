using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;

/// <summary>
/// One of the control room's windows stops showing the hall and looks into this same room, from behind: the monitor is
/// lit, the chair is taken, and whoever sits in it turns their head when the operator turns theirs, a moment later. Looked
/// at a second time there is somebody behind them.
/// It is a true view: a camera stands behind the chair as the operator's eye stands before the pane, and is clipped at the
/// opening. The one in the chair is made here and is on the layer only mirrors see (UnseenGuest). It comes up through a fog on
/// the glass, slowly, and goes the same way.
/// </summary>
[DefaultExecutionOrder(60)]
public class WrongWindow : MonoBehaviour
{
    const float FramesPerSecond = 14f, Late = 0.55f;
    static readonly int ShownId = Shader.PropertyToID("_Shown"), TexId = Shader.PropertyToID("_WrongTex"), ViewId = Shader.PropertyToID("_WrongView");

    Office office;
    Camera eye, behind;
    OperatorInteraction view;
    UnseenGuest guest;
    OfficeGlass pane;
    Transform sheet, sitter, head;
    Material look;
    readonly List<Material> made = new List<Material>();
    RenderTexture picture;
    AudioSource hum;
    readonly Queue<(float t, Quaternion body, Quaternion head)> late = new Queue<(float, Quaternion, Quaternion)>();
    float shown, until, nextFrame, looked, away;
    bool failed, twice;

    public bool Holding { get; set; }
    public bool Here => shown > 0f || Time.time < until;

    public void Configure(Office layout, Camera sees, UnseenGuest who)
    {
        office = layout; eye = sees; guest = who;
        view = eye != null ? eye.GetComponent<OperatorInteraction>() : null;
    }

    /// <summary>One of the windows goes over to it. False if none is where it would be seen.</summary>
    public bool Come()
    {
        if (Here || !Prepare()) return false;
        float best = 0f;
        pane = null;
        foreach (var p in office.Panes)
        {
            if (p.Size.x < 0.4f) continue;
            var to = p.Centre - eye.transform.position;
            if (Vector3.Dot(to, p.Inward) > -0.25f || to.magnitude > 4.5f || !HallStalker.Clear(eye.transform.position, p.Centre + p.Inward * 0.1f)) continue;
            // Beside what is looked at, or just past it.
            float off = Vector3.Angle(eye.transform.forward, to), score = 1f - Mathf.Abs(off - 38f) / 130f + Random.value * 0.3f + Mathf.Min(0.3f, p.Size.x * p.Size.y * 0.15f);
            if (score <= best) continue;
            best = score; pane = p;
        }
        if (pane == null) return false;
        sheet.SetPositionAndRotation(pane.Centre - pane.Inward * 0.035f, Quaternion.LookRotation(-pane.Inward, Vector3.up));
        sheet.localScale = new Vector3(pane.Size.x, pane.Size.y, 1f);
        until = Time.time + Random.Range(16f, 22f);
        looked = away = 0f;
        twice = false;
        late.Clear();
        hum.transform.position = pane.Centre;
        OfficeAmbience.At(pane.Centre, OfficeAudio.Breathing(), 0.14f, 0.7f, 8f);
        return true;
    }

    void LateUpdate()
    {
        if (behind != null) behind.enabled = false;
        if (sheet == null) return;
        float dt = Time.deltaTime, t = Time.time;
        bool up = t < until && Holding;
        if (!Holding) until = Mathf.Min(until, t);
        shown = Mathf.MoveTowards(shown, up ? 1f : 0f, dt * (up ? 0.24f : 0.4f));
        bool on = shown > 0f;
        if (sheet.gameObject.activeSelf != on) { sheet.gameObject.SetActive(on); sitter.gameObject.SetActive(on); }
        if (!on)
        {
            if (hum.isPlaying) hum.Stop();
            if (guest != null && pane != null) guest.AtChair = guest.Watched = guest.InWindow = false;
            pane = null;
            return;
        }
        look.SetFloat(ShownId, Mathf.SmoothStep(0f, 1f, shown));
        if (!hum.isPlaying) hum.Play();
        hum.volume = 0.1f * shown;

        var v = eye.WorldToViewportPoint(pane.Centre);
        bool sees = v.z > 0f && v.x > -0.12f && v.x < 1.12f && v.y > -0.2f && v.y < 1.2f;
        if (sees && shown > 0.7f) looked += dt;
        away = sees ? 0f : away + dt;
        // Looked away from, once: the next time there are two of them.
        if (!twice && looked > 0.8f && away > 0.5f) { twice = true; until = Mathf.Max(until, t + 12f); }
        guest.Watched = sees;
        guest.AtChair = guest.InWindow = twice;

        // They do what the operator does, a little after.
        late.Enqueue((t, view.Body, eye.transform.rotation));
        while (late.Count > 1 && late.Peek().t < t - Late) late.Dequeue();
        var then = late.Peek();
        var home = view.HomePosition;
        var body = view.AtDesk ? then.body : Quaternion.LookRotation(Vector3.ProjectOnPlane(view.HomeRotation * Vector3.forward, Vector3.up), Vector3.up);
        sitter.SetPositionAndRotation(home, body);
        head.rotation = Quaternion.Slerp(body, view.AtDesk ? then.head : body, 0.85f);
        head.localPosition = new Vector3(0f, -0.1f + 0.003f * Mathf.Sin(t * 1.5f), -0.03f);

        if (!sees || t < nextFrame) return;
        nextFrame = t + 1f / FramesPerSecond;
        Film(home);
    }

    /// <summary>From the pane as the eye sees it to an opening behind the chair, and what is seen through that.</summary>
    void Film(Vector3 home)
    {
        var ahead = Vector3.ProjectOnPlane(view.HomeRotation * Vector3.forward, Vector3.up).normalized;
        // As far behind them as the room goes.
        float back = 0.75f;
        while (back < 1.7f && office.Inside(new Vector2(home.x - ahead.x * (back + 0.1f), home.z - ahead.z * (back + 0.1f)), 0.12f)) back += 0.1f;
        float k = Mathf.Clamp(1.9f / pane.Size.x, 0.6f, 1.25f);
        var opening = Matrix4x4.TRS(new Vector3(home.x, 1.36f, home.z) - ahead * back, Quaternion.LookRotation(ahead, Vector3.up), Vector3.one * k);
        var here = Matrix4x4.TRS(pane.Centre, Quaternion.LookRotation(-pane.Inward, Vector3.up), Vector3.one);
        var carry = opening * here.inverse;
        var from = carry.MultiplyPoint3x4(eye.transform.position);
        var turn = Quaternion.LookRotation(ahead, Vector3.up);
        var centre = Quaternion.Inverse(turn) * ((Vector3)opening.GetColumn(3) - from);
        float near = Mathf.Max(0.05f, centre.z);
        var half = pane.Size * (0.5f * k) + Vector2.one * 0.04f;
        int mask = eye.cullingMask != 0 ? eye.cullingMask : ~0;
        if (guest != null && guest.Layer >= 0) mask |= 1 << guest.Layer;
        behind.cullingMask = mask & ~(1 << LayerMask.NameToLayer("UI"));
        behind.transform.SetPositionAndRotation(from, turn);
        behind.nearClipPlane = near;
        behind.farClipPlane = near + 12f;
        behind.projectionMatrix = Matrix4x4.Frustum(centre.x - half.x, centre.x + half.x, centre.y - half.y, centre.y + half.y, near, near + 12f);
        look.SetMatrix(ViewId, behind.projectionMatrix * behind.worldToCameraMatrix * carry);
        behind.enabled = true;
    }

    // ---------------------------------------------------------------- making it

    bool Prepare()
    {
        if (sheet != null) return true;
        if (failed || eye == null || view == null || guest == null || guest.Layer < 0 || office.Panes.Length == 0) return false;
        failed = true;
        Material source = Resources.Load<Material>("WrongWindow"), cloth = Resources.Load<Material>("SeatedCloth");
        if (source == null || cloth == null) return false;
        var size = GraphicsQuality.Picture(800, 450);
        picture = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.DefaultHDR) { name = "WrongWindow", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        behind = new GameObject("WrongWindowCam").AddComponent<Camera>();
        behind.transform.SetParent(transform, false);
        behind.enabled = false;
        behind.targetTexture = picture;
        behind.clearFlags = CameraClearFlags.SolidColor;
        behind.backgroundColor = Color.black;
        behind.depth = eye.depth - 5f;
        var data = behind.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        data.requiresColorOption = CameraOverrideOption.Off;
        data.requiresDepthOption = CameraOverrideOption.Off;

        look = new Material(source);
        look.SetTexture(TexId, picture);
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "WrongWindow";
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = look;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sheet = go.transform;
        go.SetActive(false);
        hum = OfficeAmbience.Source(new GameObject("Audio_WrongWindow"), 0.9f, 6f);
        hum.transform.SetParent(transform, false);
        hum.clip = OfficeAudio.RoomTone();
        hum.loop = true;
        hum.pitch = 0.6f;
        Seat(cloth);
        failed = false;
        return true;
    }

    /// <summary>Somebody in the operator's chair and coat: nobody but their back is ever seen.</summary>
    void Seat(Material cloth)
    {
        sitter = new GameObject("Sitter").transform;
        sitter.SetParent(transform, false);
        Material Of(Color colour, float smooth)
        {
            var m = new Material(cloth);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", smooth);
            made.Add(m);
            return m;
        }
        Material coat = Of(new Color(0.5f, 0.49f, 0.45f), 0.08f), hair = Of(new Color(0.03f, 0.022f, 0.018f), 0.38f), skin = Of(new Color(0.42f, 0.28f, 0.21f), 0.3f);
        // Heights are down from the eyes; each ring: the middle of it, half its width, half its depth.
        Loft(sitter, "Torso", coat, true, new[]
        {
            (new Vector3(0f, -0.8f, -0.03f), 0.185f, 0.135f), (new Vector3(0f, -0.64f, -0.045f), 0.175f, 0.12f), (new Vector3(0f, -0.5f, -0.06f), 0.18f, 0.118f), (new Vector3(0f, -0.38f, -0.07f), 0.2f, 0.12f),
            (new Vector3(0f, -0.3f, -0.07f), 0.213f, 0.112f), (new Vector3(0f, -0.25f, -0.066f), 0.2f, 0.096f), (new Vector3(0f, -0.215f, -0.06f), 0.15f, 0.082f), (new Vector3(0f, -0.185f, -0.055f), 0.092f, 0.072f), (new Vector3(0f, -0.15f, -0.05f), 0.074f, 0.07f), (new Vector3(0f, -0.135f, -0.05f), 0.066f, 0.062f),
        });
        foreach (float s in new[] { -1f, 1f })
            Loft(sitter, "Sleeve", coat, false, new[]
            {
                (new Vector3(s * 0.15f, -0.265f, -0.065f), 0.05f, 0.05f), (new Vector3(s * 0.2f, -0.29f, -0.062f), 0.066f, 0.066f), (new Vector3(s * 0.232f, -0.36f, -0.052f), 0.06f, 0.063f), (new Vector3(s * 0.25f, -0.47f, -0.025f), 0.054f, 0.057f), (new Vector3(s * 0.256f, -0.545f, 0.01f), 0.053f, 0.055f),
                (new Vector3(s * 0.24f, -0.565f, 0.09f), 0.05f, 0.05f), (new Vector3(s * 0.2f, -0.55f, 0.22f), 0.044f, 0.044f),
            });
        head = new GameObject("Head").transform;
        head.SetParent(sitter, false);
        // From the top of the neck: the neck, then the head over it, then the hair over that.
        Loft(head, "Neck", skin, false, new[] { (new Vector3(0f, -0.07f, -0.02f), 0.058f, 0.06f), (new Vector3(0f, 0.01f, -0.008f), 0.054f, 0.058f), (new Vector3(0f, 0.05f, 0f), 0.05f, 0.055f) });
        Ball(head, "Skull", skin, new Vector3(0f, 0.105f, 0.022f), new Vector3(0.074f, 0.115f, 0.092f));
        Ball(head, "Hair", hair, new Vector3(0f, 0.127f, 0.004f), new Vector3(0.08f, 0.108f, 0.098f));
        foreach (float s in new[] { -1f, 1f }) Ball(head, "Ear", skin, new Vector3(s * 0.08f, 0.095f, 0.018f), new Vector3(0.012f, 0.03f, 0.019f));

        // The room's own chair stands to one side while the operator is up: another, for the window.
        var walk = FindFirstObjectByType<OperatorWalk>();
        if (walk != null && walk.Chair != null)
        {
            var chair = Instantiate(walk.Chair.gameObject, sitter);
            foreach (var c in chair.GetComponentsInChildren<Component>(true))
                if (!(c is Transform || c is MeshFilter || c is MeshRenderer)) Destroy(c);
            var rest = walk.ChairRest;
            chair.transform.localPosition = new Vector3(rest.x, rest.y, rest.z) - view.HomePosition;
            chair.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (var r in chair.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
        }
        foreach (var t in sitter.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = guest.Layer;
        foreach (var r in sitter.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sitter.gameObject.SetActive(false);
    }

    /// <summary>A skin over rings: upright ones run up (or down) y, and a limb's are square to the way it goes.</summary>
    static void Loft(Transform parent, string name, Material look, bool upright, (Vector3 at, float wide, float deep)[] rings)
    {
        const int around = 20;
        var v = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < rings.Length; i++)
        {
            var way = upright ? Vector3.up : (rings[Mathf.Min(i + 1, rings.Length - 1)].at - rings[Mathf.Max(i - 1, 0)].at).normalized;
            var turn = Quaternion.FromToRotation(Vector3.up, way);
            for (int k = 0; k < around; k++)
            {
                float a = k * Mathf.PI * 2f / around;
                v.Add(rings[i].at + turn * new Vector3(Mathf.Cos(a) * rings[i].wide, 0f, Mathf.Sin(a) * rings[i].deep));
                if (i == 0) continue;
                int p = i * around + k, q = i * around + (k + 1) % around;
                tris.AddRange(new[] { p, q, p - around, q, q - around, p - around });
            }
        }
        foreach (int end in new[] { 0, rings.Length - 1 })
        {
            int c = v.Count;
            v.Add(rings[end].at);
            for (int k = 0; k < around; k++)
            {
                int p = end * around + k, q = end * around + (k + 1) % around;
                tris.AddRange(end == 0 ? new[] { c, p, q } : new[] { c, q, p });
            }
        }
        var m = new Mesh { name = name };
        m.SetVertices(v);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        Show(parent, name, look, m);
    }

    static void Ball(Transform parent, string name, Material look, Vector3 at, Vector3 half)
    {
        var rings = new (Vector3, float, float)[13];
        for (int i = 0; i < rings.Length; i++)
        {
            float a = Mathf.Lerp(-0.49f, 0.49f, i / (rings.Length - 1f)) * Mathf.PI, r = Mathf.Cos(a);
            rings[i] = (at + Vector3.up * (Mathf.Sin(a) * half.y), half.x * r, half.z * r);
        }
        Loft(parent, name, look, true, rings);
    }

    static void Show(Transform parent, string name, Material look, Mesh mesh)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = look;
        r.renderingLayerMask = 3u;
    }

    void OnDestroy()
    {
        if (picture != null) picture.Release();
        if (look != null) Destroy(look);
        foreach (var m in made) Destroy(m);
    }
}
