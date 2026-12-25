using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// FImpossible Creations' animators (Legs, Spine, Look and the rest) are bought packages, so they lie in
/// Assets/_Licensed, which git ignores. Where they are, this defines FIMPOSSIBLE for the game's code by a compiler
/// response file, which git ignores too; where they aren't, it takes that away again and the code does without them.
/// </summary>
[InitializeOnLoad]
static class FImpossibleSetup
{
    const string Packages = "Assets/_Licensed/FImpossible/Plugins - Animating";
    const string Response = "Assets/csc.rsp";
    const string Define = "-define:FIMPOSSIBLE";

    static FImpossibleSetup() => EditorApplication.delayCall += Check;

    static void Check()
    {
        bool there = Directory.Exists(Packages);
        string now = File.Exists(Response) ? File.ReadAllText(Response) : "";
        if (now.Contains(Define) == there) return;
        string next = there ? now.TrimEnd() + (now.Trim().Length > 0 ? "\n" : "") + Define + "\n" : now.Replace(Define, "").Trim();
        if (next.Length > 0) File.WriteAllText(Response, next);
        else AssetDatabase.DeleteAsset(Response);
        AssetDatabase.ImportAsset(Response);
        Debug.Log(there ? "FImpossible's animators are here: FIMPOSSIBLE is defined." : "FImpossible's animators are not here: FIMPOSSIBLE is no longer defined.");
        UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
    }
}
