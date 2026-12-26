using UnityEngine;
#if FIMPOSSIBLE
using FIMSpace.FSpine;
#endif

/// <summary>
/// SCP-939's neck in the chamber and in the halls, as it has one in its ending (EndingBeast): the shoulders lead and
/// the head comes after them, so that it swings when the body turns and is never quite still. It goes over the clip and
/// under what turns the head to somebody (SubjectRig.Swing).
///
/// The work is FImpossible Creations' Spine Animator, a bought package in Assets/_Licensed, which git ignores. Without
/// it (no FIMPOSSIBLE, see FImpossibleSetup) the neck is the clip's.
/// </summary>
public static class SubjectNeck
{
#if FIMPOSSIBLE
    /// <summary>Gives a body its neck, from the last of its back to its head. Nothing if it has no such bones.</summary>
    public static void On(Transform body)
    {
        Transform chest = null, head = null;
        foreach (var t in body.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Spine3") chest = t;
            else if (t.name == "Head") head = t;
        }
        if (chest == null || head == null || !head.IsChildOf(chest)) return;
        var neck = body.gameObject.AddComponent<FSpineAnimator>();
        neck.BaseTransform = body;
        neck.CreateSpineChain(chest, head);
        neck.LastBoneLeading = false;
        neck.StartAfterTPose = false;
        neck.SpineAnimatorAmount = 0.45f;
        neck.Springiness = 0.35f;
        neck.MotionInfluence = 0.5f;
        neck.MaxStretching = 0f;
        neck.AngleLimit = 18f;
        neck.PivotOffsetOnStart = false;
    }
#else
    public static void On(Transform body) { }
#endif
}
