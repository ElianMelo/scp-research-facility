using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The subject on the walls of the control room, without being in it. While a run is on nothing may jump out
/// of the screen (what comes when it is lost is an Ending); what there is instead is in the room, on its real
/// surfaces, beside whatever the operator is looking at:
///   its shadow    walks in along the wall from the side, stops, leans towards what they are doing;
///   its body      presses through the wall from the other side, the wall stretched over it;
///   its print     what a flash has left of it on the paint, bleached round a black shape (SCP-650);
///   beyond        where the walls have turned to glass (the GlassWalls shader draws it): a black shape in the haze behind
///                 them, that walks up, stops and turns round to the room.
/// It never comes suddenly and never to the middle of the view, and it goes when it is looked straight at. With the flashlight held
/// on it, it can't: the light thins it until it is gone, and that calms the subject a little.
/// All three are one copy of the subject on a stage of its own far below the facility, filmed black on white
/// from where the lamp would stand (or square on, for its body) and put on the walls through the film's own
/// matrix (the WallFigure shader). From close by, as at a countermeasure station, only a strip of wall is in view:
/// then it is put there by its head, at the height of the operator's eyes, and not by its feet.
/// </summary>
public class WallFigure : MonoBehaviour
{
    public static WallFigure Current { get; private set; }

    public enum Act { Shadow, Print, Body, Beyond }

    const uint LampLayer = 1u << 7;
    const int Size = 512;
    static readonly Vector3 Stage = new Vector3(160f, -900f, 0f);
    static readonly int FilmId = Shader.PropertyToID("_WallFilm"), ToId = Shader.PropertyToID("_WallTo"), LampId = Shader.PropertyToID("_WallLamp"),
        ShadeId = Shader.PropertyToID("_WallShade"), TanId = Shader.PropertyToID("_WallTan"), OutId = Shader.PropertyToID("_WallOut"), FromId = Shader.PropertyToID("_WallFrom"),
        BeyondToId = Shader.PropertyToID("_BeyondTo"), BeyondPlaneId = Shader.PropertyToID("_BeyondPlane"), BeyondShadeId = Shader.PropertyToID("_BeyondShade");

    ExperimentController experiment;
    Camera eye;
    StaringFigure figure;
    Camera cam;
    GameObject stage;
    RenderTexture film;
    Renderer paint;
    Material look;
    AudioSource breath;
    bool failed, leaving, noticed, hang, walking, close;
    OperatorFlashlight torch;
    const float BurnFor = 0.85f;
    float level, burnt, strength, left, seed, side, offset, tall, looked, age, lasts, depth;
    Vector3 at, inward, along;
    Vector2 head;

    /// <summary>It is there now, and as what.</summary>
    public bool Here { get; private set; }
    public Act Doing { get; private set; }
    /// <summary>Where on the wall.</summary>
    public Vector3 Place => at;
    /// <summary>Drawn back out of the room by as much (0 to 1): the station's handle does it.</summary>
    public float Held { get; set; }

    public void Configure(ExperimentController room, Camera sees)
    {
        experiment = room; eye = sees;
        torch = sees != null ? sees.GetComponent<OperatorFlashlight>() : null;
        Shader.SetGlobalVector(BeyondShadeId, Vector4.zero);
        Current = this;
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        Shader.SetGlobalVector(BeyondShadeId, Vector4.zero);
        if (stage != null) Destroy(stage);
        if (paint != null) Destroy(paint.gameObject);
        if (look != null) Destroy(look);
        if (film != null) film.Release();
    }

    /// <summary>Makes the copy ahead of time.</summary>
    public bool Prepare()
    {
        if (figure != null) return true;
        if (failed || experiment == null || experiment.Subject == null || eye == null) return false;
        failed = true;
        var source = Resources.Load<Material>("WallFigure");
        int layer = -1;
        for (int i = 31; i >= 8 && layer < 0; i--)
            if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) layer = i;
        if (source == null || layer < 0) return false;

        stage = new GameObject("WallFigureStage");
        stage.transform.position = Stage;
        // No lamp reaches it: a black shape on white is all that is wanted.
        figure = StaringFigure.Copy(experiment.Subject, stage.transform, layer, LampLayer);
        figure.Glints = false;
        figure.Visible = false;
        film = new RenderTexture(Size, Size, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
        {
            name = "WallFigure", useMipMap = true, autoGenerateMips = true, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear,
        };
        cam = new GameObject("WallFigureCam").AddComponent<Camera>();
        cam.transform.SetParent(stage.transform, false);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.white;
        cam.cullingMask = 1 << layer;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 16f;
        cam.depth = -21f;
        cam.targetTexture = film;
        cam.enabled = false;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;

        look = new Material(source);
        look.SetTexture(FilmId, film);
        Shader.SetGlobalTexture(FilmId, film);
        // In front of the operator's eyes; the shader finds the room behind it.
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "WallFigureQuad";
        Destroy(quad.GetComponent<Collider>());
        quad.layer = eye.gameObject.layer;
        quad.transform.SetParent(eye.transform, false);
        quad.transform.localPosition = new Vector3(0f, 0f, Mathf.Max(eye.nearClipPlane * 3f, 0.06f));
        quad.transform.localScale = Vector3.one * 0.05f;
        paint = quad.GetComponent<Renderer>();
        paint.sharedMaterial = look;
        paint.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        paint.enabled = false;

        breath = AudioBuses.Route(new GameObject("Audio_WallFigure").AddComponent<AudioSource>(), AudioBus.Effects);
        breath.transform.SetParent(transform, false);
        breath.playOnAwake = false;
        breath.loop = true;
        breath.spatialBlend = 0.9f;
        breath.dopplerLevel = 0f;
        breath.rolloffMode = AudioRolloffMode.Linear;
        breath.minDistance = 0.8f;
        breath.maxDistance = 8f;
        failed = false;
        return true;
    }

    /// <summary>
    /// It comes to a wall at the side of what the operator is looking at. strong: how plainly it shows (0 to 1);
    /// size: how big, beside life. found: with no such wall in view it may come to the nearest one out of it (a print always may). False if it is there already or no such wall is in view.
    /// </summary>
    public bool Come(Act act, float strong, float seconds, float size = 1f, bool found = false)
    {
        var marks = RoomMarks.Current;
        if (act == Act.Beyond)
        {
            // Only where there is glass to see it through.
            bool through = false;
            for (int i = 0; i < 5 && !through && !Here && marks != null && Prepare(); i++)
                through = marks.Aside(0.05f, out at, out inward) && RoomAfflictions.Current != null && RoomAfflictions.Current.Open(at);
            if (!through) return false;
        }
        else if (Here || marks == null || !Prepare() || !marks.Aside(act == Act.Body ? 0.26f : 0.16f, out at, out inward)
            && !marks.Aside(act == Act.Body ? 0.12f : 0f, out at, out inward)
            && !((found || act == Act.Print) && marks.Aside(0f, out at, out inward, true))) return false;
        Here = true;
        Doing = act;
        leaving = noticed = false;
        strength = strong;
        left = lasts = seconds;
        level = looked = age = burnt = 0f;
        seed = Random.value * 50f;
        along = Vector3.Cross(Vector3.up, inward);
        var ahead = eye.transform.position + eye.transform.forward * Vector3.Distance(eye.transform.position, at);
        // Which way along the wall the middle of the view is.
        side = Vector3.Dot(ahead - at, along) >= 0f ? 1f : -1f;
        hang = figure.Style == SubjectMotion.Style.Phaser && act == Act.Shadow;
        close = act != Act.Beyond && Vector3.Distance(eye.transform.position, at) < 1.8f;
        // On all fours along the floor, or up against the wall when that is all that can be seen of it.
        bool up = figure.Style == SubjectMotion.Style.Prowler && (act == Act.Body || close);
        tall = figure.Style switch { SubjectMotion.Style.Prowler => up ? 1.5f : figure.Beast != null ? 1.2f : 0.95f, SubjectMotion.Style.Walker => 1.95f, _ => 1.75f } * (close ? Mathf.Min(size, 1f) * 0.78f : size);
        figure.Rear = up ? 62f : 0f;
        head = Vector2.positiveInfinity;
        // 939 can't walk along a wall that it is up against.
        walking = (act == Act.Shadow || act == Act.Beyond) && figure.Moves && !(up && figure.Beast != null);
        offset = walking ? act == Act.Beyond ? 1.7f : close ? 0.6f : 1.15f : 0f;
        depth = figure.Moves ? 1.7f : 0.75f;
        figure.Visible = true;
        // At the pace at which it goes along the wall, or its feet would slide.
        if (walking) figure.Perform(hang ? "Creep" : "Walking", hang ? 0.7f : figure.Beast != null ? 0.5f * figure.Height / tall / figure.Beast.Gait : 0.75f, 0f);
        else if (act == Act.Body && figure.Moves) figure.Perform(figure.Style == SubjectMotion.Style.Phaser ? "StandGrasp" : figure.Style == SubjectMotion.Style.Walker ? "Beckon" : "Idle", 0.35f, 0f);
        paint.enabled = act != Act.Beyond;
        cam.enabled = true;
        breath.transform.position = at + inward * 0.15f + Vector3.up * 0.2f;
        Breathe();
        // Twice, for its head to be found before it is placed by it.
        LateUpdate();
        LateUpdate();
        return true;
    }

    /// <summary>It goes, now.</summary>
    public void Away()
    {
        if (!Here) return;
        Here = false;
        figure.Visible = false;
        cam.enabled = false;
        paint.enabled = false;
        Shader.SetGlobalVector(BeyondShadeId, Vector4.zero);
        breath.Stop();
    }

    /// <summary>There is light on the walls: a shadow or a print goes quickly.</summary>
    public void Wash()
    {
        if (!Here) return;
        leaving = noticed = true;
        lasts = Mathf.Min(lasts, 1.2f);
    }

    /// <summary>What is heard of it, from where it is. 650 has no breath.</summary>
    void Breathe()
    {
        breath.Stop();
        breath.volume = 0f;
        switch (figure.Style)
        {
            case SubjectMotion.Style.Statue: return;
            case SubjectMotion.Style.Walker:
                breath.clip = AnomalyAudio.Voice(Random.Range(0, 7), AnomalyAudio.VoiceStyle.Whisper);
                breath.pitch = 0.8f;
                break;
            default:
                breath.clip = OfficeAudio.Breathing();
                breath.pitch = figure.Style == SubjectMotion.Style.Prowler ? 0.92f : 0.62f;
                break;
        }
        breath.Play();
    }

    void LateUpdate()
    {
        if (!Here) return;
        float dt = Time.deltaTime;

        // Looked straight at, it goes, but not before the flashlight can be put on it; a print is only paint and stays.
        var to = at + Vector3.up * (tall * 0.55f - at.y) - eye.transform.position;
        // Any part of it that isn't behind a cabinet.
        var up = Vector3.up * (tall * 0.3f);
        bool lit = torch != null && (torch.Lights(eye.transform.position + to, 0.12f) || torch.Lights(eye.transform.position + to + up, 0.12f) || torch.Lights(at, 0.12f));
        looked = !lit && Vector3.Dot(to.normalized, eye.transform.forward) > 0.985f ? looked + dt : 0f;
        if (level > 0.25f) burnt = lit ? burnt + dt * torch.Level : Mathf.Max(0f, burnt - dt * 0.6f);
        if (burnt >= BurnFor)
        {
            OfficeAmbience.At(at + inward * 0.1f, AnomalyAudio.Sizzle(), 0.3f, 0.85f, 8f);
            torch.Falter(0.16f);
            Away();
            experiment.Banished(0.06f, "The light has taken the shape off the wall.");
            return;
        }
        float held = 1f - 0.8f * Mathf.Clamp01(burnt / BurnFor);
        // Behind the glass it is let be seen a little longer: then the lamps there fail.
        if (Doing != Act.Print && looked > (Doing == Act.Beyond ? 1.6f : 1.2f)) noticed = leaving = true;
        left -= dt;
        if (left <= 0f) leaving = true;

        float shown;
        if (Doing == Act.Print)
        {
            age += dt / Mathf.Max(0.1f, lasts);
            if (age >= 1f) { Away(); return; }
            level = Mathf.MoveTowards(level, 1f, dt * 1.6f);
            shown = level * held;
        }
        else
        {
            level = Mathf.MoveTowards(level, leaving ? 0f : 1f, dt / (leaving ? noticed ? 0.7f : 1.8f : 2.2f));
            if (leaving && level <= 0f) { Away(); return; }
            shown = Mathf.SmoothStep(0f, 1f, level) * held;
        }
        float much = strength * (1f - 0.85f * Mathf.Clamp01(Held));
        breath.volume = shown * much * (figure.Style == SubjectMotion.Style.Walker ? 0.3f : 0.4f);

        if (walking)
        {
            // On until it is beside them, then it stands there.
            offset = Mathf.MoveTowards(offset, 0f, dt * (figure.Style == SubjectMotion.Style.Prowler ? 0.5f : 0.36f));
            if (offset <= 0f)
            {
                walking = false;
                figure.Perform(figure.Style switch { SubjectMotion.Style.Prowler => "Listen", SubjectMotion.Style.Walker => "StandStiff", _ => "StandGrasp" }, 0.6f, 0.5f);
            }
        }
        if (Doing == Act.Body) Press(shown * much);
        else if (Doing == Act.Beyond) Stand(shown * much, dt);
        else Throw(shown, much);
    }

    /// <summary>The lamp it stands in the way of is behind the operator, towards the middle of what they see, so that it falls outwards along the wall.</summary>
    void Throw(float shown, float much)
    {
        float half = tall * 0.5f, ceiling = RoomMarks.Current != null ? RoomMarks.Current.Ceiling : 2.6f;
        // Its feet are on the floor, a little out from the wall; what hangs is from the top of it.
        var middle = Middle(hang ? ceiling - half + 0.06f : half - 0.06f) - along * (side * offset);
        float t = Time.time;
        var lamp = middle + inward * 2.35f + along * (side * (0.75f + 0.05f * (Mathf.PerlinNoise(t * 1.3f, seed) - 0.5f)));
        lamp.y = (close ? middle.y + (hang ? -0.3f : 0.3f) : hang ? 0.75f : 1.95f) + 0.04f * (Mathf.PerlinNoise(seed, t * 1.7f) - 0.5f);
        const float share = 0.56f;
        var body = Vector3.Lerp(lamp, middle, share);
        float scale = tall * share / figure.Height;

        // The world, seen from the stage: the same way round, scaled to the copy.
        var centre = Stage + Vector3.up * (figure.Height * 0.5f);
        var m = Matrix4x4.TRS(centre, Quaternion.identity, Vector3.one / scale) * Matrix4x4.Translate(-body);
        // From the side, so that it can be told what it is: a beak, a jaw, a hand.
        var facing = along * side;
        // 939's hips are its middle, and its neck is half of it.
        figure.Place(Stage + (hang ? Vector3.up * figure.Height : figure.Beast != null ? facing * -0.35f : Vector3.zero), hang);
        if (figure.Moves)
        {
            float leant = walking ? 0.25f : 0.8f;
            var gaze = figure.Root.position + facing * 2.5f + Vector3.up * (hang ? -figure.Height * 0.75f : figure.Height * (figure.Style == SubjectMotion.Style.Walker ? 0.62f : 0.8f));
            figure.Stare(noticed ? m.MultiplyPoint3x4(eye.transform.position) : gaze, leant, walking ? 0.1f : 0.6f, facing);
        }
        else figure.Face(figure.Root.position + (inward * 0.7f + facing * 0.5f) * 5f);
        Head(centre);

        var from = m.MultiplyPoint3x4(lamp);
        float reach = figure.Height * (figure.Style == SubjectMotion.Style.Prowler ? 1.45f : 0.72f), away = Vector3.Distance(from, centre);
        cam.orthographic = false;
        cam.fieldOfView = 2f * Mathf.Atan(reach / away) * Mathf.Rad2Deg;
        cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(centre - from, Vector3.up));
        look.SetMatrix(ToId, cam.projectionMatrix * cam.worldToCameraMatrix * m);
        look.SetVector(LampId, new Vector4(lamp.x, lamp.y, lamp.z, Vector3.Distance(lamp, body)));
        look.SetVector(ShadeId, new Vector4(much, close ? 0.03f : 0.075f, shown, Doing == Act.Print ? age : -1f));
        look.SetFloat(TanId, reach / away);
    }

    /// <summary>The point of the wall its middle is over: that high, or from close by wherever its head comes to the height of the operator's eyes.</summary>
    Vector3 Middle(float height)
    {
        if (!close || float.IsInfinity(head.x)) return new Vector3(at.x, height, at.z);
        return new Vector3(at.x, Mathf.Min(at.y, eye.transform.position.y + 0.05f) - head.y, at.z) - along * head.x;
    }

    /// <summary>How far along and up from its middle its head is (m on the wall), followed slowly, so that it can still move it.</summary>
    void Head(Vector3 centre)
    {
        var d = (figure.HeadPoint() - centre) * (tall / figure.Height);
        var now = new Vector2(Vector3.Dot(d, along), d.y);
        head = float.IsInfinity(head.x) ? now : Vector2.Lerp(head, now, 1f - Mathf.Exp(-1.2f * Time.deltaTime));
    }

    /// <summary>It is behind the glass, on the floor there: it comes along it, stops, turns round, and then stands nearer.</summary>
    void Stand(float much, float dt)
    {
        if (figure.Moves && !walking && !leaving) depth = Mathf.MoveTowards(depth, 0.5f, dt * 0.16f);
        if (figure.Style == SubjectMotion.Style.Prowler && !walking)
        {
            // On all fours what stands along the wall would hide it: it gets up to look in, as it does at the windows.
            figure.Rear = Mathf.MoveTowards(figure.Rear, 62f, dt * 38f);
            tall = Mathf.Lerp(figure.Beast != null ? 1.2f : 0.95f, 1.3f, Mathf.SmoothStep(0f, 1f, figure.Rear / 62f));
        }
        var middle = new Vector3(at.x, tall * 0.5f - 0.03f, at.z) - inward * depth - along * (side * offset);
        float scale = tall / figure.Height;
        var centre = Stage + Vector3.up * (figure.Height * 0.5f);
        var m = Matrix4x4.TRS(centre, Quaternion.identity, Vector3.one / scale) * Matrix4x4.Translate(-middle);
        figure.Place(Stage);
        var sees = m.MultiplyPoint3x4(eye.transform.position);
        if (figure.Moves) figure.Stare(walking ? figure.Root.position + along * (side * 3f) + Vector3.up * figure.Height * 0.8f : sees, walking ? 0.2f : 0.7f, walking ? 0.1f : 0.6f, walking ? along * side : inward);
        else figure.Face(figure.Root.position + inward * 5f);
        float reach = figure.Height * (figure.Style == SubjectMotion.Style.Prowler ? 1.5f : 0.72f);
        cam.orthographic = true;
        cam.orthographicSize = reach;
        cam.transform.SetPositionAndRotation(centre + inward * 6f, Quaternion.LookRotation(-inward, Vector3.up));
        Shader.SetGlobalMatrix(BeyondToId, cam.projectionMatrix * cam.worldToCameraMatrix * m);
        Shader.SetGlobalVector(BeyondPlaneId, new Vector4(inward.x, inward.y, inward.z, Vector3.Dot(middle, inward)));
        // Seen, it is gone with the lamps, and they come back without it.
        Shader.SetGlobalVector(BeyondShadeId, new Vector4(much, noticed ? Mathf.Clamp01(level * 3f) : 0f, 0f, 0f));
    }

    /// <summary>It leans on the wall from the other side.</summary>
    void Press(float much)
    {
        float scale = tall / figure.Height, t = Time.time;
        var middle = Middle(tall * 0.5f + 0.12f);
        var centre = Stage + Vector3.up * (figure.Height * 0.5f);
        var m = Matrix4x4.TRS(centre, Quaternion.identity, Vector3.one / scale) * Matrix4x4.Translate(-middle);
        figure.Place(Stage);
        // Square on, its face to the room, turning after the operator; 939 from the side, or its neck and its head are lost before its chest.
        var sees = m.MultiplyPoint3x4(eye.transform.position);
        if (figure.Moves) figure.Stare(sees, 0.8f, 0.8f, figure.Beast != null ? inward * 0.5f + along * side : inward);
        else figure.Face(figure.Root.position + inward * 5f);
        Head(centre);
        float reach = figure.Height * (figure.Style == SubjectMotion.Style.Prowler ? figure.Beast != null ? 1.3f : 0.95f : 0.62f);
        cam.orthographic = true;
        cam.orthographicSize = reach;
        cam.transform.SetPositionAndRotation(centre + inward * 6f, Quaternion.LookRotation(-inward, Vector3.up));
        // It works at it: a push, a rest, a harder push.
        float push = figure.Moves ? 0.72f + 0.28f * Mathf.Sin(t * 1.4f + seed) * Mathf.Sin(t * 0.53f + seed) : 0.9f;
        look.SetMatrix(ToId, cam.projectionMatrix * cam.worldToCameraMatrix * m);
        look.SetVector(ShadeId, new Vector4(much * push, 0f, 1f, -2f));
        look.SetVector(OutId, new Vector4(inward.x, inward.y, inward.z, reach * 2f * scale));
        // Lit from above, and from where the middle of the view is.
        look.SetVector(FromId, (Vector3.up * 0.75f + along * (side * 0.6f) + inward * 0.55f).normalized);
    }
}
