using UnityEngine;

/// <summary>
/// The arms of SCP-650 where a scene needs them (Ending650): they are blunt, without hands, and their ends are put on places. It is a
/// pose like the ones it has, not a movement: it is only ever set while nobody sees it. Put on last, over the pose that it stands in.
/// </summary>
[DefaultExecutionOrder(55)]
public sealed class StatueArms : MonoBehaviour
{
    /// <summary>From the elbow to the blunt end, in the forearm's own space, along its own up.</summary>
    static readonly Vector3 End = new Vector3(0f, 0.322f, 0f);

    readonly Transform[] upper = new Transform[2], fore = new Transform[2];
    readonly Vector3?[] ends = new Vector3?[2];
    readonly Vector3[] elbows = new Vector3[2];

    public static StatueArms On(EndingActor actor)
    {
        var arms = actor.Root.gameObject.AddComponent<StatueArms>();
        for (int i = 0; i < 2; i++)
        {
            string side = i == 1 ? "Right" : "Left";
            (arms.upper[i], arms.fore[i]) = (actor.Bone(side + "Arm"), actor.Bone(side + "ForeArm"));
        }
        return arms;
    }

    /// <summary>The end of one of them goes to a place; the elbow goes out that way.</summary>
    public void Put(bool right, Vector3 end, Vector3 elbow) => (ends[right ? 1 : 0], elbows[right ? 1 : 0]) = (end, elbow);

    /// <summary>As its pose has them again (from the next one on that it is put in).</summary>
    public void Let() => ends[0] = ends[1] = null;

    /// <summary>Where the blunt end of an arm is now.</summary>
    public Vector3 At(bool right) => fore[right ? 1 : 0] is Transform t ? t.TransformPoint(End) : transform.position;

    void LateUpdate()
    {
        for (int i = 0; i < 2; i++)
        {
            Transform u = upper[i], f = fore[i];
            if (ends[i] == null || u == null || f == null) continue;
            float a = Vector3.Distance(u.position, f.position), b = Vector3.Distance(f.position, f.TransformPoint(End));
            var to = ends[i].Value - u.position;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, (a + b) * 0.998f);
            var way = to.normalized;
            float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            var out_ = Vector3.ProjectOnPlane(elbows[i], way).normalized;
            var elbow = u.position + way * (cos * a) + out_ * (Mathf.Sqrt(Mathf.Max(0f, 1f - cos * cos)) * a);
            u.rotation = Quaternion.FromToRotation(f.position - u.position, elbow - u.position) * u.rotation;
            f.rotation = Quaternion.FromToRotation(f.TransformPoint(End) - f.position, u.position + way * d - f.position) * f.rotation;
        }
    }
}
