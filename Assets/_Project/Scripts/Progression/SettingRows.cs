using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The player's settings (GameSettings) as rows of a facility screen: a switch that a click or Enter throws, and
/// bars that are dragged with the mouse or stepped with the left and right keys. The screen they are on moves
/// between the rows and paints them.
/// </summary>
public class SettingRows
{
    const float BarWidth = 250f, BarHeight = 16f, Step = 0.05f;

    class Setting
    {
        public FacilityUi.Row row;
        public string about;
        public Func<string> reading;
        public Action flip;
        public Func<float> amount;
        public Action<float> set;
        public RectTransform bar, fill;
        public TextMeshProUGUI value;
    }

    readonly List<Setting> settings = new List<Setting>();
    Setting dragged;

    public FacilityUi.Row[] Rows => settings.Select(s => s.row).ToArray();

    /// <summary>Lays the rows out down a panel, from a place and at a width; each is so high, with a gap under it.</summary>
    public SettingRows(Transform panel, float x, float y, float width, float height, float gap)
    {
        Setting Add(string name, string about)
        {
            var row = FacilityUi.MakeRow(panel, "Row_" + name, x, y + settings.Count * (height + gap), width, height, 30, name);
            var value = FacilityUi.Text(row.Rect, "Value", width - 134, 0, 110, height, 30, TextAlignmentOptions.Right);
            var setting = new Setting { row = row, about = about, value = value };
            settings.Add(setting);
            return setting;
        }
        void Bar(string name, string about, Func<float> amount, Action<float> set, Func<string> reading)
        {
            var s = Add(name, about);
            s.amount = amount; s.set = set; s.reading = reading;
            s.bar = FacilityUi.Panel(s.row.Rect, "Bar", width - 142 - BarWidth, (height - BarHeight) * 0.5f, BarWidth, BarHeight, new Color(0f, 0.02f, 0.01f, 0.9f), true);
            s.fill = FacilityUi.Panel(s.bar, "Fill", 2, 2, 0, BarHeight - 4, FacilityUi.Dim, false);
        }

        var tutorial = Add("TUTORIAL MESSAGES", "THE [H] PROMPT, AND HOW A CONTROL IS WORKED BESIDE ITS NAME");
        tutorial.flip = () => GameSettings.Tutorial = !GameSettings.Tutorial;
        tutorial.reading = () => GameSettings.Tutorial ? "ON" : "OFF";
        Bar("MOUSE SPEED", "HOW FAST THE MOUSE TURNS THE VIEW",
            () => Mathf.InverseLerp(GameSettings.SlowestLook, GameSettings.FastestLook, GameSettings.LookSpeed),
            v => GameSettings.LookSpeed = Mathf.Lerp(GameSettings.SlowestLook, GameSettings.FastestLook, v),
            () => $"{Mathf.RoundToInt(GameSettings.LookSpeed * 100f)} %");
        Bar("VOLUME", "HOW LOUD EVERYTHING IS", () => GameSettings.Volume, v => GameSettings.Volume = v, () => $"{Mathf.RoundToInt(GameSettings.Volume * 100f)} %");
    }

    /// <summary>What a row does, in a line.</summary>
    public string About(int index) => settings[index].about;

    /// <summary>A row was clicked or entered: a switch goes over.</summary>
    public void Pick(int index)
    {
        if (settings[index].flip == null) return;
        settings[index].flip();
        UiSounds.Tick();
    }

    /// <summary>Every frame while they are up: the bars follow the mouse and the left and right keys. selected is the row the screen is on, below zero for none of these.</summary>
    public void Work(int selected, Keyboard keyboard, Mouse mouse)
    {
        if (mouse != null)
        {
            var pointer = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
                dragged = settings.Find(s => s.bar != null && s.row.Contains(pointer) && Along(s, pointer) is > -0.06f and < 1.06f);
            if (!mouse.leftButton.isPressed) dragged = null;
            if (dragged != null) Set(dragged, Along(dragged, pointer));
        }
        if (keyboard != null && selected >= 0)
        {
            bool less = keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame, more = keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame;
            if (less != more)
            {
                var s = settings[selected];
                if (s.flip != null) Pick(selected);
                else Set(s, s.amount() + (more ? Step : -Step));
            }
        }
        for (int i = 0; i < settings.Count; i++)
        {
            var s = settings[i];
            bool lit = i == selected || s == dragged;
            string reading = s.reading();
            if (s.value.text != reading) s.value.text = reading;
            s.value.color = lit || s.flip != null && GameSettings.Tutorial ? FacilityUi.Green : FacilityUi.Dim;
            if (s.bar == null) continue;
            s.fill.sizeDelta = new Vector2((BarWidth - 4f) * s.amount(), BarHeight - 4f);
            s.fill.GetComponent<Image>().color = lit ? FacilityUi.Green : FacilityUi.Dim;
        }
    }

    static float Along(Setting s, Vector2 pointer) =>
        RectTransformUtility.ScreenPointToLocalPointInRectangle(s.bar, pointer, null, out var at) ? at.x / BarWidth : -1f;

    /// <summary>In steps, each of them heard: the world's own sounds are held while paused.</summary>
    static void Set(Setting s, float amount)
    {
        amount = Mathf.Clamp01(Mathf.Round(amount / Step) * Step);
        if (Mathf.Abs(amount - s.amount()) < 0.001f) return;
        s.set(amount);
        UiSounds.Tick();
    }
}
