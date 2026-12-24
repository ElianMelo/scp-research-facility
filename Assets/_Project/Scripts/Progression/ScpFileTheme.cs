using TMPro;
using UnityEngine;

/// <summary>
/// The papers, stamps, fonts and photographs of the SCP file (ScpFileScreen), loaded from Resources.
/// Made by Tools → Experiments → Build SCP File; the pictures are cut from photographs and scans by Tools/ScpFile/make_file.py.
/// </summary>
public class ScpFileTheme : ScriptableObject
{
    [Tooltip("What the file is typed in, its headings and numbers, and Dr. C.'s hand.")]
    public TMP_FontAsset typewriter, heavy, hand;
    public Texture2D[] papers = new Texture2D[0];
    public Texture2D folder, tab, desk, emblem, barcode, hazard, shadow, wear, paperclip, tape;
    public Texture2D classified, confirmed, researched, restricted;
    [Tooltip("The mask of each emotion, by Emotion.")]
    public Texture2D[] emotions = new Texture2D[0];
    [Tooltip("One portrait for each subject, by SubjectId.")]
    public Texture2D[] portraits = new Texture2D[0];
    [Tooltip("A still of each pairing from its chamber's camera: protocol × 4 + subject.")]
    public Texture[] stills = new Texture[0];
}
