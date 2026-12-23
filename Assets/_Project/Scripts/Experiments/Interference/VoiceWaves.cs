using UnityEngine;

/// <summary>
/// "Many Voices", seen: the voice on the intercom goes through the room. How loud it is at each moment is
/// taken from what is being played, and kept for a second or so, so that what was just said can still be
/// on its way out: rings of it cross the windows and bend the hall behind them (OfficeGlass), the dust on
/// the desk jumps and settles into the figure it makes (RoomMarks), and in the breath on the glass mouths
/// open and close, all saying the same thing, not quite together. The people it has taken; nobody is there.
/// </summary>
public class VoiceWaves : MonoBehaviour
{
    const int Steps = 24;
    const float StepSeconds = 0.05f;
    static readonly int AtId = Shader.PropertyToID("_VoiceAt");
    static readonly int WaveId = Shader.PropertyToID("_VoiceWave");

    AudioSource voice;
    ParticleSystem grit;
    Office office;
    OperatorInteraction view;
    readonly float[] wave = new float[Steps];
    readonly float[] samples = new float[256];
    float loud, stepAt, amount, saidAt = -10f, nextGrit;

    struct Mouth
    {
        public OfficeGlass pane;
        public Vector3 at;
        public float size, shows, open;
        public int slot;
    }
    readonly Mouth[] mouths = new Mouth[5];
    int placed;

    /// <summary>How much of it is to be seen, 0 for none; and how many mouths there are.</summary>
    public float Amount { get; set; }
    public int Speaking { get; set; }
    /// <summary>How loud it is now, 0 to 1.</summary>
    public float Loudness => loud;

    public void Configure(AudioSource source, ParticleSystem dust, Office layout, OperatorInteraction eyes)
    {
        voice = source; grit = dust; office = layout; view = eyes;
        Shader.SetGlobalVector(AtId, Vector4.zero);
        Shader.SetGlobalFloatArray(WaveId, wave);
    }

    void OnDestroy() => Shader.SetGlobalVector(AtId, Vector4.zero);

    /// <summary>It starts to say something.</summary>
    public void Said()
    {
        saidAt = Time.time;
        if (RoomMarks.Current != null && Amount > 0f) RoomMarks.Current.Figure();
    }

    /// <summary>Where on the windows the mouths are: where the seat sees them, apart from one another, nearest the middle of the view first.</summary>
    public void Place()
    {
        placed = 0;
        var cam = view != null ? view.GetComponent<Camera>() : null;
        if (cam == null) return;
        Vector3 from = view.HomePosition;
        var facing = view.HomeRotation;
        var used = new System.Collections.Generic.Dictionary<OfficeGlass, int>();
        for (int i = 0; i < mouths.Length; i++)
        {
            float best = 0f;
            var pick = new Mouth();
            foreach (var pane in office.Panes)
            {
                used.TryGetValue(pane, out int slot);
                if (slot >= 3) continue;
                for (int k = 0; k < 14; k++)
                {
                    float size = Random.Range(0.1f, 0.17f);
                    var p = pane.Centre + pane.Along * (Random.Range(-0.5f, 0.5f) * (pane.Size.x - 0.4f)) + Vector3.up * (Random.Range(-0.28f, 0.3f) * pane.Size.y);
                    var to = Quaternion.Inverse(facing) * (p - from);
                    if (to.z < 0.3f) continue;
                    float tall = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    float x = Mathf.Abs(to.x / to.z) / (tall * cam.aspect), y = Mathf.Abs(to.y / to.z) / tall;
                    if (x > 0.9f || y > 0.85f) continue;
                    // All of it, not half of one behind the monitor.
                    var side = pane.Along * (size * 1.5f);
                    if (!HallStalker.Clear(from, p + pane.Inward * 0.1f) || !HallStalker.Clear(from, p + side + pane.Inward * 0.1f) || !HallStalker.Clear(from, p - side + pane.Inward * 0.1f)) continue;
                    float score = 1.6f - x - 0.5f * y;
                    for (int j = 0; j < placed; j++) if ((mouths[j].at - p).magnitude < mouths[j].size + size + 0.35f) score = 0f;
                    if (score <= best) continue;
                    best = score;
                    // Further off they are made larger, to be seen from the chair.
                    pick = new Mouth { pane = pane, at = p, size = size * Mathf.Clamp(to.magnitude / 1.7f, 0.9f, 1.7f), slot = slot };
                }
            }
            if (best <= 0f) break;
            used[pick.pane] = pick.slot + 1;
            mouths[placed++] = pick;
        }
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        amount = Mathf.MoveTowards(amount, Amount, dt * 1.2f);
        float now = 0f;
        if (amount > 0f && voice != null && voice.isPlaying)
        {
            voice.GetOutputData(samples, 0);
            float sum = 0f;
            foreach (float s in samples) sum += s * s;
            now = Mathf.Clamp01(Mathf.Sqrt(sum / samples.Length) * 9f);
            // Nothing to be measured (sound switched off): syllables all the same.
            if (now < 0.002f && Time.time - saidAt < 2.2f) now = Mathf.Pow(Mathf.Abs(Mathf.Sin((Time.time - saidAt) * 8.3f)), 1.6f) * Mathf.PerlinNoise(Time.time * 3.1f, 4.7f) * 1.5f;
        }
        loud = Mathf.Lerp(loud, Mathf.Clamp01(now), 1f - Mathf.Exp(-(now > loud ? 40f : 16f) * dt));
        stepAt += dt;
        for (; stepAt >= StepSeconds; stepAt -= StepSeconds)
        {
            for (int i = Steps - 1; i > 0; i--) wave[i] = wave[i - 1];
            wave[0] = loud;
        }
        wave[0] = loud;

        for (int i = 0; i < placed; i++)
        {
            ref var m = ref mouths[i];
            m.shows = Mathf.MoveTowards(m.shows, i < Speaking && amount > 0f ? 1f : 0f, dt * 0.55f);
            // Each a little behind the one before it.
            float open = Mathf.Clamp01(wave[Mathf.Min(Steps - 1, i * 3)] * 1.35f);
            m.open = Mathf.Lerp(m.open, open, 1f - Mathf.Exp(-(open > m.open ? 26f : 13f) * dt));
            m.pane.Speak(m.slot, m.at, m.size, m.open, m.shows);
            if (m.open > 0.5f) m.pane.Rattle(0.06f * m.open);
        }

        if (amount <= 0f) { Shader.SetGlobalVector(AtId, Vector4.zero); return; }
        var p0 = voice.transform.position;
        Shader.SetGlobalVector(AtId, new Vector4(p0.x, p0.y, p0.z, amount));
        Shader.SetGlobalFloatArray(WaveId, wave);
        var marks = RoomMarks.Current;
        if (marks == null) return;
        marks.Gather = Mathf.Clamp01(loud * 2.2f);
        // Grit hops off the desk with each syllable.
        if (grit == null || loud < 0.22f || Time.time < nextGrit) return;
        nextGrit = Time.time + 0.03f;
        for (int i = Mathf.RoundToInt(9f * loud * amount); i > 0; i--)
            grit.Emit(new ParticleSystem.EmitParams
            {
                applyShapeToPosition = false,
                position = marks.OnDesk(),
                velocity = new Vector3(Random.Range(-0.06f, 0.06f), Random.Range(0.25f, 0.85f) * loud, Random.Range(-0.06f, 0.06f)),
                startSize = Random.Range(0.0022f, 0.0055f),
                startLifetime = Random.Range(0.25f, 0.6f),
            }, 1);
    }
}
