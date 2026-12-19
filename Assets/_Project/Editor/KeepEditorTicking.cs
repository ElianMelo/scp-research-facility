using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Turns on the Pipeline package's auto-tick once per Editor session, so the Editor keeps
/// compiling and answering commands while its window is in the background (Unity otherwise
/// throttles an unfocused Editor until someone clicks into it). Auto-tick itself only lasts
/// for the session it was set in. Turn it off for the session with
/// `unity command editor set_auto_tick --enabled false`; it comes back on the next launch.
/// Remove this file to stop it.
/// </summary>
[InitializeOnLoad]
static class KeepEditorTicking
{
    const string AppliedKey = "ScpResearchFacility.AutoTickApplied";

    static KeepEditorTicking()
    {
        if (Application.isBatchMode || SessionState.GetBool(AppliedKey, false)) return;
        // Wait one update: the Pipeline server restores its own state on load, and delayCall
        // would not run until the Editor is focused.
        EditorApplication.update += ApplyOnce;
    }

    static void ApplyOnce()
    {
        EditorApplication.update -= ApplyOnce;
        SessionState.SetBool(AppliedKey, true);
        var type = Type.GetType("Unity.Pipeline.Editor.Commands.AutoTickCommand, Unity.Pipeline.Editor");
        var set = type?.GetMethod("Set", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (set == null)
        {
            Debug.LogWarning("KeepEditorTicking: the Pipeline package's auto-tick was not found; the Editor will throttle while unfocused.");
            return;
        }
        var args = new object[] { true, 16, true, null };
        if (!(bool)set.Invoke(null, args))
            Debug.LogWarning("KeepEditorTicking: " + args[3]);
    }
}
