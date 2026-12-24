using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>What the operator can do with a key or a button of the mouse, and the player can put on another.</summary>
public enum GameKey { Forward, Back, Left, Right, LeanLeft, LeanRight, Duck, Flashlight, CloserLook, Grab, ByHand, Tutorial, ReadFile }

/// <summary>
/// The operator's keys: for each thing two places for a key or a mouse button, both changeable from the settings
/// (SettingsScreen) and kept in PlayerPrefs. Ask here and never a keyboard for anything of theirs, and name a key by
/// its Name wherever one is shown, or the screen will lie once it has been changed. The screens' own keys (Esc,
/// Enter, the arrows, a letter in brackets) stay where they are.
/// </summary>
public static class GameKeys
{
    public const int Slots = 2;

    static readonly string[,] usual =
    {
        { "<Keyboard>/w", "<Keyboard>/upArrow" }, { "<Keyboard>/s", "<Keyboard>/downArrow" }, { "<Keyboard>/a", "<Keyboard>/leftArrow" }, { "<Keyboard>/d", "<Keyboard>/rightArrow" },
        { "<Keyboard>/q", "" }, { "<Keyboard>/e", "" }, { "<Keyboard>/c", "<Keyboard>/leftCtrl" }, { "<Keyboard>/f", "" },
        { "<Keyboard>/space", "<Mouse>/middleButton" }, { "<Mouse>/leftButton", "" }, { "<Mouse>/rightButton", "" }, { "<Keyboard>/h", "" },
        { "<Keyboard>/tab", "" },
    };

    public static readonly int Count = Enum.GetValues(typeof(GameKey)).Length;

    static InputActionMap map;
    static InputAction[] actions;
    static InputActionRebindingExtensions.RebindingOperation listening;

    /// <summary>A key is being chosen: the screens leave the keyboard alone.</summary>
    public static bool Listening => listening != null;
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Changed = null;
        listening?.Dispose();
        listening = null;
        map?.Dispose();
        map = null;
    }

    static string Pref(GameKey key, int slot) => $"keys.{key}.{slot}";

    internal static void Load()
    {
        if (map == null)
        {
            map = new InputActionMap("Operator");
            actions = new InputAction[Count];
            for (int i = 0; i < Count; i++)
            {
                actions[i] = map.AddAction(((GameKey)i).ToString(), InputActionType.Button);
                for (int s = 0; s < Slots; s++) actions[i].AddBinding(usual[i, s]);
            }
        }
        for (int i = 0; i < Count; i++)
            for (int s = 0; s < Slots; s++)
            {
                var kept = PlayerPrefs.GetString(Pref((GameKey)i, s), "-");
                if (kept == "-") actions[i].RemoveBindingOverride(s); else actions[i].ApplyBindingOverride(s, kept);
            }
        map.Enable();
    }

    static InputAction Of(GameKey key)
    {
        if (map == null) Load();
        return actions[(int)key];
    }

    // ---------------------------------------------------------------- asking

    public static bool Held(GameKey key) => Of(key).IsPressed();
    public static bool Pressed(GameKey key) => Of(key).WasPressedThisFrame();
    public static bool Released(GameKey key) => Of(key).WasReleasedThisFrame();

    /// <summary>What is on a key, as its own keyboard has it: "W", "SPACE", "RMB", in the player's language; the first place that has anything.</summary>
    public static string Name(GameKey key)
    {
        for (int s = 0; s < Slots; s++)
        {
            var name = Name(key, s);
            if (name != "") return name;
        }
        return "--";
    }

    public static string Name(GameKey key, int slot)
    {
        var path = Of(key).bindings[slot].effectivePath;
        if (string.IsNullOrEmpty(path)) return "";
        switch (path)
        {
            case "<Mouse>/leftButton": return Loc.T("LMB");
            case "<Mouse>/rightButton": return Loc.T("RMB");
            case "<Mouse>/middleButton": return Loc.T("MMB");
            case "<Mouse>/forwardButton": return Loc.T("MOUSE 5");
            case "<Mouse>/backButton": return Loc.T("MOUSE 4");
            case "<Keyboard>/upArrow": return Loc.T("UP");
            case "<Keyboard>/downArrow": return Loc.T("DOWN");
            case "<Keyboard>/leftArrow": return Loc.T("LEFT");
            case "<Keyboard>/rightArrow": return Loc.T("RIGHT");
            case "<Keyboard>/leftCtrl": return Loc.T("L CTRL");
            case "<Keyboard>/rightCtrl": return Loc.T("R CTRL");
            case "<Keyboard>/leftShift": return Loc.T("L SHIFT");
            case "<Keyboard>/rightShift": return Loc.T("R SHIFT");
            case "<Keyboard>/leftAlt": return Loc.T("L ALT");
            case "<Keyboard>/rightAlt": return Loc.T("R ALT");
            case "<Keyboard>/space": return Loc.T("SPACE");
        }
        // As the player's own layout names it: the key a French keyboard has where W is on an English one is Z.
        var control = InputSystem.FindControl(path);
        var name = control != null && !string.IsNullOrEmpty(control.displayName) ? control.displayName : InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
        return name.ToUpperInvariant();
    }

    // ---------------------------------------------------------------- changing

    /// <summary>
    /// Waits for the next key or mouse button and puts it there. Esc leaves it as it was, Delete leaves the place
    /// empty. If something else had that key, the two change places; done is told which (or null), or that it was given up.
    /// </summary>
    public static void Listen(GameKey key, int slot, Action<bool, GameKey?> done)
    {
        Stop();
        var action = Of(key);
        var before = action.bindings[slot].effectivePath;
        map.Disable();
        listening = action.PerformInteractiveRebinding(slot)
            .WithControlsExcluding("<Pointer>/position").WithControlsExcluding("<Pointer>/delta").WithControlsExcluding("<Mouse>/scroll")
            .WithControlsExcluding("<Keyboard>/anyKey").WithControlsExcluding("<Keyboard>/f1").WithControlsExcluding("<Pointer>/press")
            .WithControlsHavingToMatchPath("<Keyboard>").WithControlsHavingToMatchPath("<Mouse>")
            .WithExpectedControlType<ButtonControl>()
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(0.05f)
            .OnCancel(_ => { Finish(); done(false, null); })
            .OnComplete(op =>
            {
                var path = action.bindings[slot].effectivePath;
                Finish();
                if (path == "<Keyboard>/delete" || path == "<Keyboard>/backspace") path = "";
                // Something has to be left to do it with.
                if (path == "" && string.IsNullOrEmpty(action.bindings[1 - slot].effectivePath)) path = before;
                GameKey? other = null;
                if (path != "")
                    for (int i = 0; i < Count; i++)
                        for (int s = 0; s < Slots; s++)
                            if ((i != (int)key || s != slot) && actions[i].bindings[s].effectivePath == path)
                            {
                                if (i != (int)key) other = (GameKey)i;
                                Put((GameKey)i, s, before);
                            }
                Put(key, slot, path);
                Changed?.Invoke();
                done(true, other);
            });
        listening.Start();
    }

    /// <summary>Gives up waiting for a key.</summary>
    public static void Stop() => listening?.Cancel();

    static void Finish()
    {
        var op = listening;
        listening = null;
        op?.Dispose();
        map.Enable();
    }

    static void Put(GameKey key, int slot, string path)
    {
        actions[(int)key].ApplyBindingOverride(slot, path);
        PlayerPrefs.SetString(Pref(key, slot), path);
    }

    /// <summary>Every key back where it was made.</summary>
    public static void Reset()
    {
        Stop();
        for (int i = 0; i < Count; i++)
            for (int s = 0; s < Slots; s++) PlayerPrefs.DeleteKey(Pref((GameKey)i, s));
        Load();
        Changed?.Invoke();
    }
}
