using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A picture or a plain area whose edges run out over one pixel of the screen. Nothing on an overlay canvas is
/// smoothed otherwise: thin rules on a sheet that lies a little askew break up into dashes.
/// </summary>
public class SoftImage : RawImage
{
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Quad(vh, GetPixelAdjustedRect(), uvRect, color, Feather(canvas));
    }

    /// <summary>One pixel of the screen, in the canvas's own units.</summary>
    public static float Feather(Canvas canvas)
    {
        float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
        return 1f / Mathf.Max(scale, 0.05f);
    }

    /// <summary>A rectangle that is full up to half a pixel inside its edge and gone half a pixel outside it.</summary>
    public static void Quad(VertexHelper vh, Rect r, Rect uv, Color32 color, float feather)
    {
        var clear = color;
        clear.a = 0;
        float ix = Mathf.Min(feather * 0.5f, r.width * 0.5f), iy = Mathf.Min(feather * 0.5f, r.height * 0.5f), o = feather * 0.5f;
        int first = vh.currentVertCount;
        Ring(r.xMin + ix, r.yMin + iy, r.xMax - ix, r.yMax - iy, color);
        Ring(r.xMin - o, r.yMin - o, r.xMax + o, r.yMax + o, clear);
        vh.AddTriangle(first, first + 1, first + 2);
        vh.AddTriangle(first, first + 2, first + 3);
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            vh.AddTriangle(first + i, first + 4 + i, first + 4 + j);
            vh.AddTriangle(first + i, first + 4 + j, first + j);
        }

        void Ring(float x0, float y0, float x1, float y1, Color32 c)
        {
            Corner(x0, y0, c); Corner(x0, y1, c); Corner(x1, y1, c); Corner(x1, y0, c);
        }

        void Corner(float x, float y, Color32 c)
        {
            float u = r.width > 0f ? (x - r.xMin) / r.width : 0f, v = r.height > 0f ? (y - r.yMin) / r.height : 0f;
            vh.AddVert(new Vector3(x, y), c, new Vector2(uv.xMin + u * uv.width, uv.yMin + v * uv.height));
        }
    }
}

/// <summary>Up to three arrowheads one over another, inked on a sheet: which way something goes, and how hard.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class InkArrows : MaskableGraphic
{
    int heads;

    /// <summary>1 to 3 upwards, -1 to -3 downwards, 0 for none.</summary>
    public int Heads
    {
        get => heads;
        set { if (heads == value) return; heads = value; SetVerticesDirty(); }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        int n = Mathf.Abs(heads);
        if (n == 0) return;
        var r = GetPixelAdjustedRect();
        float up = Mathf.Sign(heads), head = r.height / 3f, thick = head * 0.62f, feather = SoftImage.Feather(canvas);
        var clear = (Color32)color;
        clear.a = 0;
        for (int i = 0; i < n; i++)
        {
            // Stacked round the middle of the frame, each a chevron of two slanted strokes.
            float y = r.center.y + (i - (n - 1) * 0.5f) * head;
            Stroke(new Vector2(r.xMin, y - up * head * 0.36f), new Vector2(r.center.x, y + up * head * 0.36f));
            Stroke(new Vector2(r.xMax, y - up * head * 0.36f), new Vector2(r.center.x, y + up * head * 0.36f));
        }

        void Stroke(Vector2 a, Vector2 b)
        {
            var half = new Vector2(0f, thick * 0.5f);
            var soft = new Vector2(0f, feather);
            int v = vh.currentVertCount;
            foreach (var (p, c) in new[] { (a - half - soft, clear), (a - half, (Color32)color), (a + half, (Color32)color), (a + half + soft, clear), (b - half - soft, clear), (b - half, (Color32)color), (b + half, (Color32)color), (b + half + soft, clear) })
                vh.AddVert(p, c, Vector2.zero);
            for (int k = 0; k < 3; k++)
            {
                vh.AddTriangle(v + k, v + k + 1, v + k + 5);
                vh.AddTriangle(v + k, v + k + 5, v + k + 4);
            }
        }
    }
}

/// <summary>
/// The bars and the marker behind a text. TextMeshPro's own mark is cut from each font's underline, which in a
/// typewriter's is too thin to cover anything. The words under a bar are not drawn at all.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class TextBars : MaskableGraphic
{
    const string Id = "bar";

    TMP_Text text;
    string drawn;
    Vector2 size;

    /// <summary>A bar where the words would stand; they only give it its length.</summary>
    public static string Bar(string words, string hex) => $"<link=\"{Id}{hex}FF\"><color=#00000000>{words}</color></link>";

    /// <summary>Words with a marker drawn over the paper behind them.</summary>
    public static string Marker(string words, string hexAlpha) => $"<link=\"{Id}{hexAlpha}\">{words}</link>";

    /// <summary>What lies behind a text that is about to be made as the next child of the parent.</summary>
    public static TextBars Make(Transform parent)
    {
        var go = new GameObject("Bars", typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var bars = go.AddComponent<TextBars>();
        bars.raycastTarget = false;
        return bars;
    }

    public void Follow(TMP_Text words) => text = words;

    void LateUpdate()
    {
        if (text == null) return;
        var from = text.rectTransform;
        string now = text.isActiveAndEnabled ? text.text : "";
        if (ReferenceEquals(now, drawn) && size == from.rect.size && !text.havePropertiesChanged) return;
        drawn = now;
        size = from.rect.size;
        var rt = rectTransform;
        rt.anchorMin = from.anchorMin;
        rt.anchorMax = from.anchorMax;
        rt.pivot = from.pivot;
        rt.sizeDelta = from.sizeDelta;
        rt.anchoredPosition = from.anchoredPosition;
        rt.localRotation = from.localRotation;
        rt.localScale = from.localScale;
        if (now.Length > 0) text.ForceMeshUpdate();
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (text == null || string.IsNullOrEmpty(drawn)) return;
        var info = text.textInfo;
        float feather = SoftImage.Feather(canvas);
        for (int l = 0; l < info.linkCount; l++)
        {
            var link = info.linkInfo[l];
            string id = link.GetLinkID();
            if (!id.StartsWith(Id) || !ColorUtility.TryParseHtmlString(id.Substring(Id.Length), out var ink)) continue;
            int end = Mathf.Min(link.linkTextfirstCharacterIndex + link.linkTextLength, info.characterCount);
            int from = -1, to = -1;
            for (int i = link.linkTextfirstCharacterIndex; i <= end; i++)
            {
                bool over = i == end;
                bool blank = !over && char.IsWhiteSpace(info.characterInfo[i].character);
                if (from >= 0 && (over || info.characterInfo[i].lineNumber != info.characterInfo[from].lineNumber))
                {
                    Strip(info.characterInfo[from], info.characterInfo[to], ink);
                    from = -1;
                }
                if (over || blank) continue;
                if (from < 0) from = i;
                to = i;
            }
        }

        void Strip(TMP_CharacterInfo a, TMP_CharacterInfo b, Color ink)
        {
            // Drawn by hand along a ruler: no two bars are quite the same height.
            float em = a.pointSize, wander = Mathf.Repeat(a.origin * 0.137f + a.baseLine * 0.071f, 1f) - 0.5f;
            float y0 = a.baseLine - em * (0.19f + wander * 0.04f), y1 = a.baseLine + em * (0.72f + wander * 0.05f), side = em * 0.05f;
            SoftImage.Quad(vh, Rect.MinMaxRect(a.origin - side, y0, b.xAdvance + side * 0.5f, y1), new Rect(0f, 0f, 1f, 1f), ink, feather);
        }
    }
}
