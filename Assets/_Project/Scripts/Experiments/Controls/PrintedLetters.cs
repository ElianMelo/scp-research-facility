using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// What is printed on the desk, the stations and the walls of a control room, in the player's language. The scenes hold
/// it in English. A longer word is printed smaller, so that it stays on its key, its gauge or its plate, and a strip of
/// embossed tape is as long as its word, as far as the next strip leaves it room.
/// </summary>
public class PrintedLetters : MonoBehaviour
{
    /// <summary>Metres: what there is on a key (ControlKit.KeyWidth less its rounded edges), and the tape on both sides of a word (TripoMockupKit.Tag).</summary>
    const float OnKey = 0.042f, Tape = 0.014f, TapeMesh = 0.06f;
    /// <summary>The largest letters on a key, in metres.</summary>
    const float KeyLetters = 0.0125f;

    class Word
    {
        public TextMeshPro text;
        public string english;
        /// <summary>The size in English, the largest it may be in another language, and how wide it may be.</summary>
        public float size, most, room;
        public Transform tape;
        public Vector3 tapeScale;
    }

    readonly List<Word> words = new List<Word>();

    void Start()
    {
        foreach (var text in FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            // Figures and formulas are the same everywhere.
            if (Loc.Printed(text.text) == null) continue;
            var word = new Word { text = text, english = text.text, size = text.fontSize, most = text.fontSize, tape = text.transform.parent != null ? text.transform.parent.Find("Tape") : null };
            if (word.tape != null) word.tapeScale = word.tape.localScale;
            words.Add(word);
        }
        foreach (var word in words) Measure(word);
        Write();
        Loc.Changed += Write;
    }

    void OnDestroy() => Loc.Changed -= Write;

    void Measure(Word word)
    {
        float scale = Mathf.Max(1e-4f, word.text.transform.lossyScale.x), usual = Wide(word.text, word.english), frame = word.text.rectTransform.sizeDelta.x;
        if (word.text.GetComponentInParent<PushButton>(true) is PushButton key && key.Voice == ControlVoice.Key)
        {
            word.room = OnKey / scale;
            word.most = Mathf.Max(word.size, KeyLetters * 10f / scale);
        }
        else if (word.tape != null)
        {
            float next = 0.13f;
            foreach (var other in words)
                if (other != word && other.tape != null) next = Mathf.Min(next, Vector3.Distance(other.tape.position, word.tape.position));
            word.room = Mathf.Max(usual, (next - 0.004f - Tape) / scale);
        }
        // Most are given the width there is for them; the wide ones stand free, with something beside them somewhere.
        else word.room = Mathf.Max(usual, frame * scale < 0.19f ? frame * 0.96f : Mathf.Min(frame * 0.9f, Mathf.Max(usual * 1.35f, 0.1f / scale)));
        if (word.tape != null) return;
        // Two that stand in one line, like the two ends of a dial, share what is between them.
        foreach (var other in words)
        {
            if (other == word || other.text.transform.parent != word.text.transform.parent) continue;
            var apart = other.text.transform.position - word.text.transform.position;
            float along = Mathf.Abs(Vector3.Dot(apart, word.text.transform.right));
            if (along > 0.97f * apart.magnitude) word.room = Mathf.Min(word.room, Mathf.Max(usual, (along - 0.003f) / scale));
        }
    }

    /// <summary>How wide a word is at the size it has now. Measured a hundred times as large, since TextMeshPro rounds to a hundredth and these are centimetres.</summary>
    static float Wide(TextMeshPro text, string what)
    {
        float size = text.fontSize;
        text.fontSize = size * 100f;
        float wide = text.GetPreferredValues(what, Mathf.Infinity, Mathf.Infinity).x * 0.01f;
        text.fontSize = size;
        return wide;
    }

    void Write()
    {
        foreach (var word in words)
        {
            if (word.text == null) continue;
            string here = Loc.Desk(word.english);
            word.text.fontSize = word.size;
            if (here != word.english) word.text.fontSize = Mathf.Min(word.most, word.size * word.room / Mathf.Max(1e-5f, Wide(word.text, here)));
            word.text.text = here;
            if (word.tape == null) continue;
            var tape = word.tapeScale;
            if (here != word.english) tape.x = (Wide(word.text, here) + Tape) / TapeMesh;
            word.tape.localScale = tape;
        }
    }
}
