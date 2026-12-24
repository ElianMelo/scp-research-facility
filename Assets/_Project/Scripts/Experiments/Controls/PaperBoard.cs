using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// A sheet on a clipboard, on the desk or on a nail in the wall: the paper itself (PaperSheet) is photographed onto it, so
/// that it can be read where it is, and what is found out during a run is found on it too. A click takes it in hand
/// (RunPapers), and puts it back.
/// </summary>
public class PaperBoard : PanelControl
{
    const int UiLayer = 5;
    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

    [SerializeField] PaperKind kind;
    [Tooltip("The sheet: a quad whose picture is the paper.")]
    [SerializeField] Renderer page;
    [Tooltip("Where a finger goes on it, in its own space.")]
    [SerializeField] Vector3 finger;

    ExperimentController room;
    ContainmentInterference threat;
    RenderTexture picture, shot;
    GameObject stage;
    Coroutine printing;

    public PaperKind Kind => kind;
    public override bool AcceptsScroll => false;
    public override string Gesture => Loc.T(RunPapers.Current != null && RunPapers.Current.Reading == kind ? "PUT AWAY" : "READ");
    public override Vector3 HandPoint => transform.TransformPoint(finger);
    public override Vector3 Outward(Vector3 eye) => transform.up;
    protected override Transform Touched => page.transform;

    public void Configure(string text, PaperKind which, Renderer sheet, Vector3 touch)
    {
        label = text;
        kind = which;
        page = sheet;
        finger = touch;
        SetHighlightRenderers(sheet);
    }

    void Start()
    {
        room = FindFirstObjectByType<ExperimentController>();
        threat = FindFirstObjectByType<ContainmentInterference>();
        // What crawls over the walls leaves it legible, like the station beside it.
        RoomMelt.Spare(transform);
        if (room != null && room.Study != null) room.Study.Filed += OnFiled;
        Loc.Changed += Print;
        ResearchProgress.Changed += Print;
        Print();
    }

    void OnDestroy()
    {
        if (room != null && room.Study != null) room.Study.Filed -= OnFiled;
        Loc.Changed -= Print;
        ResearchProgress.Changed -= Print;
        Strike();
        if (picture != null) picture.Release();
    }

    void OnFiled(int finding) => Print();

    public override void Grab(Camera cam, Vector2 pointer) => Interact(1);

    public override void Interact(int direction)
    {
        if (RunPapers.Current != null) RunPapers.Current.Toggle(kind);
    }

    /// <summary>Several things may ask for it at once: it is only made once for them, a little later.</summary>
    void Print()
    {
        if (!isActiveAndEnabled) return;
        if (printing != null) StopCoroutine(printing);
        Strike();
        printing = StartCoroutine(Photograph());
    }

    IEnumerator Photograph()
    {
        yield return null;
        if (picture == null)
        {
            picture = new RenderTexture(1024, 1506, 0, RenderTextureFormat.Default) { name = name, useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            page.material.SetTexture(BaseMap, picture);
        }
        // Far below the world, each kind in its own place.
        var corner = new Vector3(-6000f - 2000f * (int)kind, -9000f, 0f);
        stage = new GameObject(name + "_Sheet", typeof(RectTransform)) { layer = UiLayer };
        var canvas = stage.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        var rect = (RectTransform)stage.transform;
        rect.pivot = Vector2.zero;
        rect.sizeDelta = new Vector2(PaperSheet.Wide, PaperSheet.Tall);
        rect.position = corner;
        new PaperSheet(rect, kind, room != null ? room.Protocol : Protocol.Thermal, threat != null ? threat.Station : null, false);

        var film = new GameObject(name + "_Film").AddComponent<Camera>();
        film.transform.SetParent(stage.transform, false);
        film.transform.position = corner + new Vector3(PaperSheet.Wide * 0.5f, PaperSheet.Tall * 0.5f, -50f);
        film.orthographic = true;
        film.orthographicSize = PaperSheet.Tall * 0.5f;
        film.aspect = PaperSheet.Wide / PaperSheet.Tall;
        film.nearClipPlane = 1f;
        film.farClipPlane = 100f;
        film.cullingMask = 1 << UiLayer;
        film.clearFlags = CameraClearFlags.SolidColor;
        film.backgroundColor = Color.black;
        // On a film of its own: what a camera drew on is wiped when the camera goes.
        shot = RenderTexture.GetTemporary(picture.width, picture.height, 24, RenderTextureFormat.Default);
        film.targetTexture = shot;
        film.depth = -20f;
        var data = film.GetUniversalAdditionalCameraData();
        data.renderShadows = false;
        data.renderPostProcessing = false;
        data.antialiasing = AntialiasingMode.None;
        // The bars under the words find their places a frame after the words do.
        for (int i = 0; i < 3; i++) yield return new WaitForEndOfFrame();
        // The camera is done before its film is copied, and the copy is made before the film goes back: nothing is taken away that a frame still draws with.
        film.enabled = false;
        yield return null;
        Graphics.Blit(shot, picture);
        yield return null;
        Strike();
        printing = null;
    }

    /// <summary>Takes the stage and its film away, finished or not.</summary>
    void Strike()
    {
        if (stage != null)
        {
            var film = stage.GetComponentInChildren<Camera>();
            if (film != null) { film.enabled = false; film.targetTexture = null; }
            Destroy(stage);
        }
        if (shot != null) RenderTexture.ReleaseTemporary(shot);
        stage = null;
        shot = null;
    }
}
