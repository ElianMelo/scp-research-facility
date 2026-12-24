using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One thing the player can set: a switch, a choice out of a few or an amount, kept in PlayerPrefs under its key.
/// Setting it clamps it, stores it and tells whoever has to act on it. All of them are listed in GameSettings.
/// </summary>
public sealed class Pref
{
    static readonly List<Pref> all = new List<Pref>();
    public static IReadOnlyList<Pref> All => all;

    public readonly string Key;
    public readonly float Least, Most;
    /// <summary>What it is when the player has never touched it.</summary>
    public float Usual { get; private set; }
    readonly bool whole;
    readonly Action apply;
    float value;

    Pref(string key, float usual, float least, float most, bool whole, Action apply)
    {
        Key = "settings." + key; Usual = value = usual; Least = least; Most = most; this.whole = whole; this.apply = apply;
        all.Add(this);
    }

    public static Pref Switch(string key, bool usual, Action apply = null) => new Pref(key, usual ? 1f : 0f, 0f, 1f, true, apply);
    public static Pref Choice(string key, int usual, int count, Action apply = null) => new Pref(key, usual, 0f, count - 1, true, apply);
    public static Pref Amount(string key, float usual, float least, float most, Action apply = null) => new Pref(key, usual, least, most, false, apply);

    public float Value
    {
        get => value;
        set
        {
            float to = Mathf.Clamp(whole ? Mathf.Round(value) : value, Least, Most);
            if (Mathf.Approximately(to, this.value) && PlayerPrefs.HasKey(Key)) return;
            this.value = to;
            if (whole) PlayerPrefs.SetInt(Key, Mathf.RoundToInt(to)); else PlayerPrefs.SetFloat(Key, to);
            apply?.Invoke();
            GameSettings.Tell();
        }
    }

    public bool On { get => value > 0.5f; set => Value = value ? 1f : 0f; }
    public int Index { get => Mathf.RoundToInt(value); set => Value = value; }

    /// <summary>Where it stands between its least and its most, 0 to 1.</summary>
    public float Along { get => Mathf.InverseLerp(Least, Most, value); set => Value = Mathf.Lerp(Least, Most, value); }

    /// <summary>The player has set it.</summary>
    public bool Touched => PlayerPrefs.HasKey(Key);

    /// <summary>What it usually is, where that is only known while the game runs (the desktop's own size).</summary>
    public void UsuallyIs(float usual)
    {
        Usual = Mathf.Clamp(usual, Least, Most);
        if (!Touched) value = Usual;
    }

    public void Load() => value = !Touched ? Usual : Mathf.Clamp(whole ? PlayerPrefs.GetInt(Key, Mathf.RoundToInt(Usual)) : PlayerPrefs.GetFloat(Key, Usual), Least, Most);

    /// <summary>Back to what it usually is.</summary>
    public void Forget()
    {
        PlayerPrefs.DeleteKey(Key);
        value = Usual;
        apply?.Invoke();
        GameSettings.Tell();
    }
}
