using UnityEngine;

/// <summary>
/// Moves an SCP around its chamber according to its mood, the experiment's agitation:
/// calm (below 0.2) it rests and drifts about, alert it stops and watches the camera,
/// agitated it paces, hostile (above 0.8, and in a breach) it rushes the camera and lunges.
/// Each subject moves in its own way (see Style). Free spots and clear paths come from the
/// chamber's colliders, so it never walks through equipment.
/// </summary>
public class SubjectMotion : MonoBehaviour
{
    public enum Style
    {
        /// <summary>SCP-939: an animated pack predator. Sleeps, prowls, runs, attacks.</summary>
        Prowler,
        /// <summary>SCP-049: a figure in robes. Walks with a sway, studies the camera, lurches.</summary>
        Walker,
        /// <summary>SCP-650: a statue. Never seen moving: between frames it is somewhere else, nearer.</summary>
        Statue,
        /// <summary>SCP-106: sinks into the floor and rises somewhere else.</summary>
        Phaser,
    }

    [SerializeField] Style style;
    [SerializeField] ExperimentController experiment;
    [Tooltip("The camera watching the chamber: alert subjects face it, hostile ones come at it.")]
    [SerializeField] Transform observer;
    [SerializeField] Vector3 areaCentre;
    [SerializeField] Vector2 areaHalfSize = new Vector2(2f, 2f);
    [Tooltip("How much room the subject takes up, for free spots and clear paths.")]
    [SerializeField] float radius = 0.45f;
    [Tooltip("Degrees from the transform's yaw to the way the model faces.")]
    [SerializeField] float yawOffset;
    [SerializeField] float height = 2f;
    [SerializeField] Animator animator;

    const float Calm = 0.2f, Alert = 0.5f, Agitated = 0.8f;

    Collider[] own;
    Camera view;
    float groundY;
    Vector3 target;
    bool moving;
    float wait = 2f;
    float idleTime;
    float stepPhase;
    float lunge;
    float sink;          // Phaser: 0 standing, 1 under the floor
    int sinkDir;         // +1 sinking, -1 rising
    string playing;
    Vector3 basePosition;
    float yaw;           // the transform's heading; leans and sways are applied on top
    Quaternion tilt;     // the rest rotation without its heading (an imported model's own axes)

    bool started;

    public Style MotionStyle => style;
    public float YawOffset => yawOffset;
    public float Height => height;
    public Animator Animator => animator;
    /// <summary>The floor it stands on (its height when the room loaded).</summary>
    public float GroundY => started ? groundY : transform.position.y;
    /// <summary>The middle of the floor it moves about on.</summary>
    public Vector3 AreaCentre => areaCentre;
    /// <summary>Its rest rotation without the heading: an imported model's own axes.</summary>
    public Quaternion RestTilt => started ? tilt : Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f)) * transform.rotation;

    public void Configure(Style s, ExperimentController e, Transform watcher, Bounds area, float r, float faceOffset, float h, Animator a)
    {
        style = s; experiment = e; observer = watcher;
        areaCentre = area.center; areaHalfSize = new Vector2(area.extents.x, area.extents.z);
        radius = r; yawOffset = faceOffset; height = h; animator = a;
    }

    void Start()
    {
        own = GetComponentsInChildren<Collider>();
        view = observer != null ? observer.GetComponent<Camera>() : null;
        groundY = transform.position.y;
        basePosition = transform.position;
        yaw = transform.eulerAngles.y;
        tilt = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * transform.rotation;
        target = basePosition;
        if (animator != null) animator.applyRootMotion = false;
        Play("Idle");
        started = true;
    }

    /// <summary>
    /// Between two frames it is somewhere nearer the camera, turned to face it (SCP-650 while the
    /// chamber lights are out). Returns whether it found a spot.
    /// </summary>
    public bool JumpCloser()
    {
        if (!started || observer == null || !TryPick(1f, out var spot, false)) return false;
        var now = basePosition - observer.position; now.y = 0f;
        var next = spot - observer.position; next.y = 0f;
        if (next.magnitude > now.magnitude && !TryPick(1f, out spot, false)) return false;
        basePosition = spot;
        transform.position = spot;
        Face(observer.position, 9999f);
        Turn(Quaternion.identity);
        wait = Mathf.Max(wait, 2f);
        return true;
    }

    float Mood => experiment != null ? experiment.Mood : 0f;

    void Update()
    {
        float mood = Mood;
        switch (style)
        {
            case Style.Statue: UpdateStatue(mood); break;
            case Style.Phaser: UpdatePhaser(mood); break;
            default: UpdateWalker(mood); break;
        }
    }

    // ---------------------------------------------------------------- walking subjects

    float Speed(float mood) => style == Style.Prowler
        ? (mood < Calm ? 0.45f : mood < Alert ? 0.6f : mood < Agitated ? 1.0f : 2.6f)
        : (mood < Calm ? 0.3f : mood < Alert ? 0.4f : mood < Agitated ? 0.7f : 1.2f);

    float TurnRate(float mood) => Mathf.Lerp(70f, 320f, mood);

    void UpdateWalker(float mood)
    {
        var pos = basePosition;
        if (lunge > 0f)
        {
            lunge -= Time.deltaTime;
            Face(observer.position, 400f);
            Animate(mood, 0f);
            Apply(pos, mood, 0f);
            return;
        }

        if (moving)
        {
            var to = target - pos; to.y = 0f;
            float facing = Face(target, TurnRate(mood));
            if (to.magnitude < 0.05f)
            {
                moving = false;
                wait = Wait(mood);
                idleTime = 0f;
                if (mood >= Agitated && Near(observer.position, 2.6f)) Lunge();
            }
            else
            {
                // Turn first, then step off: a body doesn't slide sideways.
                float speed = facing < 35f ? Speed(mood) : 0f;
                pos += to.normalized * Mathf.Min(speed * Time.deltaTime, to.magnitude);
                basePosition = pos;
                Animate(mood, speed);
                Apply(pos, mood, speed);
                return;
            }
        }

        idleTime += Time.deltaTime;
        wait = Mathf.Min(wait, MaxWait(mood));
        // Alert and above, it turns to the camera while it stands; calm, it looks where it likes.
        if (mood >= Calm && observer != null) Face(observer.position, TurnRate(mood) * 0.5f);
        wait -= Time.deltaTime * (Experiment() ? 1f : 0.5f);
        if (wait <= 0f)
        {
            if (TryPick(mood, out target)) moving = true;
            else wait = 0.5f;
        }
        Animate(mood, 0f);
        Apply(pos, mood, 0f);
    }

    bool Experiment() => experiment != null && experiment.Mood > 0.01f;

    /// <summary>The longest Wait for a mood: a wait picked while calm is cut short when it stirs.</summary>
    static float MaxWait(float mood) => mood < Calm ? 10f : mood < Alert ? 5f : mood < Agitated ? 1.4f : 0.4f;

    float Wait(float mood) =>
        mood < Calm ? Random.Range(4f, 10f) :
        mood < Alert ? Random.Range(2f, 5f) :
        mood < Agitated ? Random.Range(0.3f, 1.4f) :
        Random.Range(0f, 0.4f);

    void Lunge()
    {
        lunge = style == Style.Prowler ? 2.2f : 0.9f;
        if (style == Style.Prowler) Play(Random.value < 0.5f ? "Attack1" : "Attack2", 0.1f);
    }

    /// <summary>Sets the transform from the walk, with the Walker's step bob, sway and twitches.</summary>
    void Apply(Vector3 pos, float mood, float speed)
    {
        if (style != Style.Walker)
        {
            transform.position = new Vector3(pos.x, groundY, pos.z);
            Turn(Quaternion.identity);
            return;
        }
        stepPhase += Time.deltaTime * speed * 9f;
        float bob = speed > 0f ? Mathf.Abs(Mathf.Sin(stepPhase)) * 0.035f : 0f;
        float t = Time.time;
        float breathe = Mathf.Sin(t * 1.3f) * 0.006f;
        transform.position = new Vector3(pos.x, groundY + bob + breathe, pos.z);

        // Sway with the steps, a forward lean when hurrying, jerks when agitated, a lurch to lunge.
        float roll = speed > 0f ? Mathf.Sin(stepPhase) * 2.5f : Mathf.Sin(t * 0.7f) * 0.8f;
        float pitch = speed * 4f + (lunge > 0f ? Mathf.Sin((0.9f - lunge) / 0.9f * Mathf.PI) * 18f : 0f);
        if (mood >= Alert)
        {
            float j = (mood - Alert) / (1f - Alert);
            roll += (Mathf.PerlinNoise(t * 14f, 3.1f) - 0.5f) * 14f * j;
            pitch += (Mathf.PerlinNoise(t * 11f, 8.4f) - 0.5f) * 10f * j;
        }
        Turn(Quaternion.AngleAxis(pitch, ModelForwardLocal(Vector3.right)) * Quaternion.AngleAxis(roll, ModelForwardLocal(Vector3.forward)));
    }

    /// <summary>Sets the rotation: the heading, then extra (in the heading's frame), then the model's own tilt.</summary>
    void Turn(Quaternion extra) => transform.rotation = Quaternion.Euler(0f, yaw, 0f) * extra * tilt;

    /// <summary>A direction in the model's own frame (its face forward) in the transform's frame.</summary>
    Vector3 ModelForwardLocal(Vector3 v) => Quaternion.Euler(0f, -yawOffset, 0f) * v;

    void Animate(float mood, float speed)
    {
        if (animator == null) return;
        if (lunge > 0f) return;
        if (speed > 1.6f) { Play("Running"); animator.speed = Mathf.Clamp(speed / 2.6f, 0.8f, 1.3f); return; }
        if (speed > 0f) { Play("Walking"); animator.speed = Mathf.Clamp(speed / 0.6f, 0.7f, 1.8f); return; }
        animator.speed = mood >= Agitated ? 1.4f : 1f;
        // Calm and left alone for a while, it lies down to sleep.
        Play(mood < Calm && idleTime > 6f ? "Sleeping" : "Idle", 0.4f);
    }

    void Play(string state, float fade = 0.25f)
    {
        if (animator == null || playing == state) return;
        playing = state;
        animator.CrossFadeInFixedTime(state, fade);
    }

    /// <summary>Turns towards a point at most rate degrees a second. Returns the angle still to turn.</summary>
    float Face(Vector3 point, float rate)
    {
        var d = point - transform.position; d.y = 0f;
        if (d.sqrMagnitude < 1e-4f) return 0f;
        float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + yawOffset;
        yaw = Mathf.MoveTowardsAngle(yaw, want, rate * Time.deltaTime);
        return Mathf.Abs(Mathf.DeltaAngle(yaw, want));
    }

    bool Near(Vector3 point, float distance)
    {
        var d = point - basePosition; d.y = 0f;
        return d.magnitude < distance;
    }

    // ---------------------------------------------------------------- picking spots

    /// <summary>
    /// A free spot it can walk to in a straight line. The angrier it is, the more it heads for
    /// the camera's side of the chamber.
    /// </summary>
    bool TryPick(float mood, out Vector3 spot, bool needPath = true)
    {
        var from = basePosition;
        for (int i = 0; i < 24; i++)
        {
            var p = areaCentre + new Vector3(Random.Range(-areaHalfSize.x, areaHalfSize.x), 0f, Random.Range(-areaHalfSize.y, areaHalfSize.y));
            if (mood >= Alert && observer != null)
            {
                var o = new Vector3(observer.position.x, p.y, observer.position.z);
                p = Vector3.Lerp(p, o, Mathf.InverseLerp(Alert, 1f, mood) * Random.Range(0.3f, 0.8f));
                p = Clamp(p);
            }
            p.y = groundY;
            var step = p - from; step.y = 0f;
            if (style != Style.Statue && style != Style.Phaser && step.magnitude < 0.6f) continue;
            if (!InView(p) || !Free(p)) continue;
            if (needPath && !Clear(from, p)) continue;
            spot = p;
            return true;
        }
        spot = from;
        return false;
    }

    /// <summary>
    /// Whether a spot is in the camera's shot, feet to head, and not right under it: the subject
    /// stays where the operator can watch it.
    /// </summary>
    bool InView(Vector3 p)
    {
        if (view == null) return true;
        var flat = view.transform.position - p; flat.y = 0f;
        if (flat.magnitude < 1.9f) return false;
        foreach (var h in new[] { 0.1f, height * 0.85f })
        {
            var v = view.WorldToViewportPoint(p + Vector3.up * h);
            if (v.z <= 0f || v.x < 0.1f || v.x > 0.9f || v.y < 0.04f || v.y > 0.96f) return false;
        }
        return true;
    }

    Vector3 Clamp(Vector3 p) => new Vector3(
        Mathf.Clamp(p.x, areaCentre.x - areaHalfSize.x, areaCentre.x + areaHalfSize.x), p.y,
        Mathf.Clamp(p.z, areaCentre.z - areaHalfSize.y, areaCentre.z + areaHalfSize.y));

    bool Own(Collider c)
    {
        foreach (var o in own) if (o == c) return true;
        return false;
    }

    // Checked from knee height up, so floor plates and drains don't count.
    bool Free(Vector3 p)
    {
        var centre = new Vector3(p.x, groundY + 0.35f + radius, p.z);
        foreach (var c in Physics.OverlapCapsule(centre, centre + Vector3.up * Mathf.Max(0f, height - 0.8f - radius * 2f), radius * 0.85f, ~0, QueryTriggerInteraction.Ignore))
            if (!Own(c)) return false;
        return true;
    }

    bool Clear(Vector3 a, Vector3 b)
    {
        var start = new Vector3(a.x, groundY + 0.35f + radius, a.z);
        var d = b - a; d.y = 0f;
        // Something it already stands in (distance 0: a prop's box reaching over its spot) doesn't
        // hold it in; it may walk out of it.
        foreach (var h in Physics.SphereCastAll(start, radius * 0.8f, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (!Own(h.collider) && h.distance > 0f) return false;
        return true;
    }

    // ---------------------------------------------------------------- SCP-650

    void UpdateStatue(float mood)
    {
        // It is never seen to move. Between camera frames it is suddenly elsewhere, turned to the
        // camera, and the angrier it gets the more often it moves and the nearer it comes.
        wait = Mathf.Min(wait, mood < Calm ? 35f : mood < Alert ? 18f : mood < Agitated ? 9f : 3.5f) - Time.deltaTime;
        if (wait > 0f) return;
        wait = mood < Calm ? Random.Range(20f, 35f) : mood < Alert ? Random.Range(10f, 18f) : mood < Agitated ? Random.Range(5f, 9f) : Random.Range(1.5f, 3.5f);
        if (!Experiment() && mood < Calm) return;
        if (!TryPick(mood, out var spot, false)) return;
        basePosition = spot;
        transform.position = spot;
        if (mood >= Calm && observer != null)
        {
            var d = observer.position - spot;
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + yawOffset + Random.Range(-12f, 12f) * (1f - mood);
        }
        else yaw = Random.Range(0f, 360f);
        Turn(Quaternion.identity);
    }

    // ---------------------------------------------------------------- SCP-106

    void UpdatePhaser(float mood)
    {
        float t = Time.time;
        if (sinkDir != 0)
        {
            // Sinks slowly into the floor, rises faster the angrier it is.
            float rate = sinkDir > 0 ? Mathf.Lerp(0.45f, 1.2f, mood) : Mathf.Lerp(0.35f, 1.5f, mood);
            sink = Mathf.Clamp01(sink + sinkDir * rate * Time.deltaTime);
            if (sinkDir > 0 && sink >= 1f)
            {
                // Under the floor: come up somewhere else, facing the camera.
                if (TryPick(mood, out var spot, false)) basePosition = spot;
                transform.position = basePosition;
                if (observer != null) Face(observer.position, 9999f);
                sinkDir = -1;
            }
            else if (sinkDir < 0 && sink <= 0f)
            {
                sinkDir = 0;
                wait = Wait(mood) + (mood < Alert ? 4f : 1f);
            }
        }
        else
        {
            if (mood >= Calm && observer != null) Face(observer.position, TurnRate(mood) * 0.3f);
            if (!moving) wait = Mathf.Min(wait, MaxWait(mood) + (mood < Alert ? 4f : 1f));
            wait -= Time.deltaTime * (Experiment() ? 1f : 0.4f);
            if (wait <= 0f)
            {
                // Calm, it shuffles a short way; stirred up, it goes through the floor.
                if (mood < Calm && TryPick(mood, out var spot))
                {
                    target = spot;
                    moving = true;
                    wait = 999f;
                }
                else sinkDir = 1;
            }
        }

        if (moving)
        {
            var to = target - basePosition; to.y = 0f;
            float facing = Face(target, 60f);
            if (to.magnitude < 0.05f) { moving = false; wait = Wait(mood); }
            else if (facing < 30f) basePosition += to.normalized * Mathf.Min(0.18f * Time.deltaTime, to.magnitude);
        }

        // A slow sway, and a tremor when agitated.
        float sway = Mathf.Sin(t * 0.6f) * 1.5f;
        float tremor = mood >= Alert ? (Mathf.PerlinNoise(t * 16f, 2.2f) - 0.5f) * 6f * mood : 0f;
        Turn(Quaternion.AngleAxis(sway + tremor, ModelForwardLocal(Vector3.forward)));
        float down = sink * sink * (height + 0.1f);
        transform.position = new Vector3(basePosition.x, groundY - down, basePosition.z);
    }
}
