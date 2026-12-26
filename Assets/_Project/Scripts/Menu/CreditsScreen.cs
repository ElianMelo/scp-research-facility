using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The credits, running up the television. Whoever a licence says has to be named is in here: when something from a new
/// source goes into the game (ASSET_CREDITS.md, ANIMATION_CREDITS.md), it goes in here too. The wheel, the arrows or a
/// drag wind them; left alone, they run on.
/// </summary>
public class CreditsScreen
{
    // # a heading; the rest as it stands, "who | what" on one line.
    const string Words = @"
#SCP: RESEARCH FACILITY
A game about running experiments on things that should not be

#SET IN THE WORLD OF THE SCP FOUNDATION
scp-wiki.wikidot.com
SCP-939, SCP-049, SCP-650 and SCP-106 are creations of the SCP Wiki and its authors
Creative Commons Attribution-ShareAlike 3.0
The Foundation's emblem and everything here that is made after those files is under the same licence

#THE SUBJECTS
SCP Unity asset pack, CC BY-SA 3.0, adapted
Apocryphos | models, rig, animation
Aruspice | models, textures
Shadowscale | textures
Shakles | rigs, animation
PixelPuffin | concept art

#MOTION CAPTURE
The 100STYLE Dataset by Ian Mason, CC BY 4.0, adapted
Idle MoCap | Morro Motion
Human Animations, Zombie Monster Animations | Kevin Iglesias

#PAPER, FOLDERS AND STAMPS
Vintage paper texture | pinkorchid_too (Sandra), CC BY 2.0, adapted
Vintage Paper Texture | James Puckett, CC BY 2.0, adapted
Manila folder | allispossible.org.uk, CC BY 2.0, adapted
'Restricted Data' stamp | RestrictedData, CC BY 2.0, adapted
Old paper sheet texture | Yael Atletl Bueno Rojas, CC0
Marble, tape, coffee rings | ambientCG, CC0

#LETTERING
VT323 | The VT323 Project Authors, SIL OFL 1.1
Special Elite | Astigmatic, Apache 2.0
Oswald | The Oswald Project Authors, SIL OFL 1.1
Indie Flower | Kimberly Geswein, SIL OFL 1.1

#THINGS IN THE ROOMS
Anni | Stylized Control Panel
Factory props | Electrical shield
Pretorius Lab | Industry Props
Abandoned World | Control Panels Pack
KMProd | Sci-Fi Old Rusty Props
Rokay3D | Morgue Room
DNKDEV | Hospital Horror Pack
RetroStyle Games | Cold Nine
AK STUDIO ART | Surveillance Camera
Studio New Punch | Zombie Male

#SOUND
Gamemaster Audio | Pro Sound Collection, Magic and Spell Sounds
SoundBits | Mangled Screams, Free Sound FX Collection
InspectorJ | UI - Mechanical
LICH_REAPER's Horror Voicepack | CC BY 3.0, adapted
youtube.com/watch?v=7gf5eoXsLYg
BigSoundBank | Music box, buzzer, CC0
cookies+policy | Geiger counter, CC0
And on opengameart.org, given to everyone under CC0
bart, CleytonKauffman, rubberduck, primbal, themightyglider
StarNinjas, OwlishMedia, AntumDeluge, Ogrebane, sinny
0new4y, YCbCr, qubodup, psychhead_, BMacZero, Thimras
Darsycho, Spring Spring, SketchMan3, yd

#VOICES
Read for LibriVox, in the public domain, and changed for the game
Richard Kilmer | SCP-049
Lynne T, Elizabeth Klett, Celine Major | the voices SCP-939 took
Tom Weiss, Patti Cunningham, Kenneth Sergeant Gaghan, UnaVersal
David Wales | the operator
Daryl Wor | the phonetic cartridges
Their tones: WORLD vocoder | (c) 2010 M. Morise, modified BSD, adapted
Over the intercom: Tom Weiss, Sonia, Patti Cunningham
SionedV, Corinna Schultz, Crln Yldz Ksr, Mark F. Smith
Roger Melin, Deon Gines, KirksVoice, Anthony Wilson, Sharon Kilmer
Phil Chenevert, Adrian Praetzellis, Gregg Margarite

#MADE WITH
Unity
Blender
Tripo

#SECURE. CONTAIN. PROTECT.
";

    const float ViewTop = 170f, ViewHigh = 770f, Speed = 62f;

    readonly RectTransform root, roll;
    readonly Func<Vector2> pointer;
    readonly TextMeshProUGUI title, hints;
    readonly FacilityUi.Row back;
    readonly float tall;
    float at, wound;
    int opened = -1;
    Vector2 lastPointer;

    public bool IsOpen => root.gameObject.activeSelf;
    public event Action Closed;

    public CreditsScreen(RectTransform root, Func<Vector2> pointer)
    {
        this.root = root; this.pointer = pointer;
        title = FacilityUi.Text(root, "Title", 72, 52, 800, 66, 66, TextAlignmentOptions.TopLeft);
        FacilityUi.Rule(root, 72, 128, 1296);
        var view = FacilityUi.Panel(root, "View", 72, ViewTop, 1296, ViewHigh, new Color(0f, 0f, 0f, 0f), false);
        view.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 90);
        roll = new GameObject("Roll", typeof(RectTransform)).GetComponent<RectTransform>();
        FacilityUi.Place(roll, view, 0, 0, 1296, 100);
        float y = 0f;
        foreach (var raw in Words.Trim().Split('\n'))
        {
            var line = raw.Trim();
            if (line == "") { y += 44f; continue; }
            if (line[0] == '#')
            {
                var head = FacilityUi.Text(roll, "Heading", 0, y, 1296, 58, 52, TextAlignmentOptions.Top);
                head.text = line.Substring(1);
                y += 70f;
                continue;
            }
            int bar = line.IndexOf(" | ", StringComparison.Ordinal);
            if (bar < 0)
            {
                var text = FacilityUi.Text(roll, "Line", 0, y, 1296, 40, 34, TextAlignmentOptions.Top);
                text.color = FacilityUi.Dim;
                text.text = line;
                float wide = text.GetPreferredValues(line).x;
                if (wide > 1290f) text.fontSize *= 1290f / wide;
            }
            else
            {
                FacilityUi.Text(roll, "Who", 0, y, 632, 40, 34, TextAlignmentOptions.TopRight).text = line.Substring(0, bar);
                var what = FacilityUi.Text(roll, "What", 664, y, 632, 40, 34, TextAlignmentOptions.TopLeft);
                what.text = line.Substring(bar + 3);
                what.color = FacilityUi.Dim;
                float wide = what.GetPreferredValues(what.text).x;
                if (wide > 630f) what.fontSize *= 630f / wide;
            }
            y += 42f;
        }
        tall = y;
        FacilityUi.Rule(root, 72, 962, 1296);
        back = FacilityUi.MakeRow(root, "Row_Back", 72, 980, 420, 52, 34, "");
        hints = FacilityUi.Text(root, "Hints", 520, 986, 848, 40, 30, TextAlignmentOptions.TopRight);
        hints.color = FacilityUi.Dim;
        root.gameObject.SetActive(false);
    }

    public void Open()
    {
        root.gameObject.SetActive(true);
        opened = Time.frameCount;
        at = -ViewHigh * 0.55f;
        wound = 0f;
        title.text = Loc.T("CREDITS");
        back.Text = $"[ESC]  {Loc.T("BACK")}";
        back.Paint(false);
        hints.text = $"[{Loc.T("WHEEL")}] {Loc.T("WIND")}";
    }

    public void Close()
    {
        if (!IsOpen) return;
        root.gameObject.SetActive(false);
        UiSounds.Tick();
        Closed?.Invoke();
    }

    public void Work()
    {
        if (!IsOpen) return;
        float dt = Time.unscaledDeltaTime;
        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        var here = pointer();
        if (Time.frameCount > opened)
        {
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame) { Close(); return; }
                float key = (keyboard.downArrowKey.isPressed || keyboard.sKey.isPressed ? 1f : 0f) - (keyboard.upArrowKey.isPressed || keyboard.wKey.isPressed ? 1f : 0f);
                if (key != 0f) { at += key * 700f * dt; wound = 1.2f; }
            }
            if (mouse != null)
            {
                bool over = back.Contains(here);
                back.Paint(over);
                if (over && mouse.leftButton.wasPressedThisFrame) { Close(); return; }
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) { at -= Mathf.Sign(wheel) * 120f; wound = 1.2f; }
                if (mouse.leftButton.isPressed && !mouse.leftButton.wasPressedThisFrame && !over) { at += here.y - lastPointer.y; wound = 1.2f; }
            }
        }
        lastPointer = here;
        wound -= dt;
        if (wound <= 0f) at += Speed * dt;
        // Round again when it is through.
        if (at > tall + 60f) at = -ViewHigh;
        at = Mathf.Max(at, -ViewHigh);
        roll.anchoredPosition = new Vector2(0f, at);
    }
}
