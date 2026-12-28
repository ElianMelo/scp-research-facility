using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// What has been shown and heard of an ending, kept so that it can be wound back (Ending.Wind). A scene is acted out in the real room:
/// things are moved, lamps go out, somebody dies, and none of it can be undone. So nothing is played backwards but this: the
/// picture as it stood on the screen, some thirty times in each of the scene's own seconds, and the sound as it reached the ears.
/// The pictures are packed beside the game, each as well as it can be in about Fat bytes: 100 to 200 MB for a whole scene.
/// </summary>
public sealed class EndingTape : IDisposable
{
    /// <summary>One picture, with what was written over it (so that it can be written again, and stays sharp).</summary>
    public sealed class Frame
    {
        public float at;
        public int shot;
        public string said, label;
        public bool camera;
        internal NativeArray<byte> packed;
        internal volatile bool there;
    }

    const int Tall = 1080, AtOnce = 6, Fat = 88 << 10, Best = 88, Worst = 52;
    const long Budget = 300L << 20;
    readonly int wide, tall;
    readonly List<Frame> frames = new List<Frame>();
    readonly Stack<NativeArray<byte>> pool = new Stack<NativeArray<byte>>();
    readonly ConcurrentQueue<(NativeArray<byte> raw, Frame frame)> packed = new ConcurrentQueue<(NativeArray<byte>, Frame)>();
    readonly Texture2D[] shown = new Texture2D[2];
    readonly Frame[] shows = new Frame[2];
    RenderTexture small;
    int working, last, quality = 80;
    float due, dueReally, every = 1f / 30f;
    bool gone;

    /// <summary>What the pictures take, in bytes.</summary>
    public long Size { get; private set; }
    public int Count => frames.Count;

    public EndingTape(int width, int height, AudioListener ears, Transform parent)
    {
        tall = Mathf.Min(Tall, height) & ~1;
        wide = Mathf.RoundToInt((float)width / height * tall) & ~1;
        small = new RenderTexture(wide, tall, 0, RenderTextureFormat.ARGB32) { name = "Tape" };
        small.Create();
        rate = AudioSettings.outputSampleRate;
        Chunks(0);
        if (ears != null)
        {
            recorder = ears.gameObject.AddComponent<Recorder>();
            recorder.tape = this;
        }
        var go = new GameObject("Tape");
        go.transform.SetParent(parent, false);
        speaker = go.AddComponent<AudioSource>();
        speaker.playOnAwake = false;
        speaker.loop = true;
        speaker.spatialBlend = 0f;
        // It is heard as it was: through nothing that it has been through already, and while all the rest is held.
        speaker.bypassEffects = false;
        speaker.bypassListenerEffects = speaker.bypassReverbZones = true;
        speaker.ignoreListenerPause = speaker.ignoreListenerVolume = true;
        speaker.clip = silence = AudioClip.Create("Silence", rate / 10, 2, rate, false);
        go.AddComponent<Player>().tape = this;
    }

    // ---------------------------------------------------------------- the picture

    /// <summary>Takes the picture that is on the screen, if it is time for one. at: the scene's own time; look: what it is seen through; camera: a security camera's.</summary>
    public void Keep(float at, int shot, RenderTexture picture, Material look, string said, string label, bool camera)
    {
        if (!SystemInfo.supportsAsyncGPUReadback) return;
        Tidy();
        // A cut is always kept, whenever it comes. On a machine that can't keep up there are fewer pictures, and no wait for them.
        bool cut = shot != last || frames.Count > 0 && (frames[frames.Count - 1].said != said || frames[frames.Count - 1].label != label);
        if (!cut && (at < due || Time.unscaledTime < dueReally) || working >= AtOnce) return;
        due = at + every * 0.9f;
        dueReally = Time.unscaledTime + 1f / 45f;
        last = shot;
        look.SetFloat(GrainId, 0f);
        Graphics.Blit(picture, small, look);
        look.SetFloat(GrainId, 1f);
        var raw = pool.Count > 0 ? pool.Pop() : new NativeArray<byte>(wide * tall * 4, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
        var frame = new Frame { at = at, shot = shot, said = said, label = label, camera = camera };
        frames.Add(frame);
        working++;
        AsyncGPUReadback.RequestIntoNativeArray(ref raw, small, 0, r => Pack(raw, frame, r.hasError));
    }

    void Pack(NativeArray<byte> raw, Frame frame, bool failed)
    {
        if (failed || gone) { packed.Enqueue((raw, frame)); return; }
        var format = small.graphicsFormat;
        int well = quality;
        Task.Run(() =>
        {
            try
            {
                frame.packed = ImageConversion.EncodeNativeArrayToJPG(raw, format, (uint)wide, (uint)tall, 0, well);
                frame.there = true;
            }
            finally { packed.Enqueue((raw, frame)); }
        });
    }

    void Tidy()
    {
        while (packed.TryDequeue(out var done))
        {
            working--;
            pool.Push(done.raw);
            if (!done.frame.there) { frames.Remove(done.frame); continue; }
            int takes = done.frame.packed.Length;
            Size += takes;
            // A busy picture is packed harder, a dark one hardly at all.
            quality = Mathf.Clamp(quality + (takes > Fat ? -3 : takes < Fat * 0.8f ? 1 : 0), Worst, Best);
        }
        if (Size < Budget) return;
        // Too long a scene for thirty in a second: every other one goes, and from here on half as many are kept.
        every *= 2f;
        int kept = 0;
        for (int i = 0; i < frames.Count; i++)
        {
            var f = frames[i];
            bool drop = i % 2 == 1 && f.there && f != shows[0] && f != shows[1] && f.shot == frames[i - 1].shot && f.said == frames[i - 1].said;
            if (!drop) { frames[kept++] = f; continue; }
            Size -= f.packed.Length;
            f.packed.Dispose();
        }
        frames.RemoveRange(kept, frames.Count - kept);
    }

    /// <summary>The picture that stood on the screen at that moment, the one after it, and how far it is from the one to the other. Null as long as there is none.</summary>
    public Frame At(float time, bool blend, out Texture now, out Texture next, out float between)
    {
        Tidy();
        now = next = null;
        between = 0f;
        int low = 0, high = frames.Count - 1;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (frames[mid].at <= time) low = mid; else high = mid - 1;
        }
        while (low > 0 && !frames[low].there) low--;
        if (low >= frames.Count || !frames[low].there) return null;
        var frame = frames[low];
        Frame then = null;
        // Slowed down, one runs into the next; never over a cut.
        if (blend && low + 1 < frames.Count && frames[low + 1].there && frames[low + 1].shot == frame.shot && frames[low + 1].at - frame.at < 0.15f) then = frames[low + 1];
        now = Unpacked(frame, then);
        if (then != null)
        {
            next = Unpacked(then, frame);
            between = Mathf.Clamp01((time - frame.at) / Mathf.Max(1e-3f, then.at - frame.at));
        }
        return frame;
    }

    Texture Unpacked(Frame frame, Frame keep)
    {
        if (shows[0] == frame) return shown[0];
        if (shows[1] == frame) return shown[1];
        int i = shows[0] != null && shows[0] == keep ? 1 : 0;
        if (shown[i] == null) shown[i] = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "TapePicture", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        shown[i].LoadImage(frame.packed.AsReadOnlySpan(), false);
        shows[i] = frame;
        return shown[i];
    }

    static readonly int GrainId = Shader.PropertyToID("_Grain");

    // ---------------------------------------------------------------- the sound
    // Kept at the scene's own pace, whatever pace it was played at, so that a scene that was slowed down isn't slow on the tape as well.
    // Both of these are called on the audio thread, and may only touch what is here.

    sealed class Recorder : MonoBehaviour { public EndingTape tape; void OnAudioFilterRead(float[] data, int channels) => tape?.Hear(data, channels); }
    sealed class Player : MonoBehaviour { public EndingTape tape; void OnAudioFilterRead(float[] data, int channels) => tape?.Speak(data, channels); }

    const int Seconds = 8;
    readonly short[][] sound = new short[256][];
    readonly int rate;
    readonly Recorder recorder;
    readonly AudioSource speaker;
    readonly AudioClip silence;
    volatile float clock, pace = 1f, loudness = 1f;
    volatile bool hears;
    double heard;
    float wasLeft, wasRight, level = 1f;

    volatile float turns, volume;
    volatile bool speaks;
    volatile int sought;
    float seekTo;
    int found;
    double head;
    float louder;

    /// <summary>The scene has got that far, and goes at that pace. loud: how loud it is heard meanwhile; what is kept is as loud as ever.</summary>
    public void Hearing(float time, float atPace, float loud)
    {
        clock = time;
        pace = Mathf.Max(0.01f, atPace);
        loudness = loud;
        Chunks(time);
        hears = true;
    }

    public void Deaf() => hears = false;

    void Chunks(float time)
    {
        int here = (int)(time / Seconds);
        for (int i = here; i < Mathf.Min(sound.Length, here + 2); i++) sound[i] ??= new short[Seconds * rate * 2];
    }

    void Hear(float[] data, int channels)
    {
        int count = data.Length / channels, right = channels > 1 ? 1 : 0;
        if (hears)
        {
            float step = pace;
            double at = heard, meant = (double)clock * rate;
            if (Math.Abs(meant - at) > rate * 0.2) at = meant;
            for (int i = 0; i < count; i++)
            {
                float l = data[i * channels], r = data[i * channels + right];
                double to = at + step;
                for (long s = (long)Math.Ceiling(at); s < to; s++)
                {
                    float u = (float)((s - at) / step);
                    long k = s * 2 / (Seconds * rate * 2L);
                    var chunk = k >= 0 && k < sound.Length ? sound[k] : null;
                    if (chunk == null) continue;
                    int j = (int)(s * 2 - k * (Seconds * rate * 2L));
                    chunk[j] = (short)(Math.Max(-1f, Math.Min(1f, wasLeft + (l - wasLeft) * u)) * 32767f);
                    chunk[j + 1] = (short)(Math.Max(-1f, Math.Min(1f, wasRight + (r - wasRight) * u)) * 32767f);
                }
                (wasLeft, wasRight, at) = (l, r, to);
            }
            heard = at;
        }
        float goal = loudness;
        if (level == 1f && goal == 1f) return;
        for (int i = 0; i < count; i++)
        {
            level += (goal - level) * 0.002f;
            for (int c = 0; c < channels; c++) data[i * channels + c] *= level;
        }
        if (Math.Abs(level - goal) < 0.002f) level = goal;
    }

    /// <summary>The tape is running: where it is, how fast it goes (backwards below 0), and how loud.</summary>
    public void Run(float time, float speed, float loud)
    {
        if (!speaks || Math.Abs(head / rate - time) > 0.12) { seekTo = time; sought++; }
        turns = speed;
        volume = loud;
        speaks = true;
        if (!speaker.isPlaying) speaker.Play();
    }

    public void Stop()
    {
        speaks = false;
        speaker.Stop();
    }

    void Speak(float[] data, int channels)
    {
        if (!speaks) { Array.Clear(data, 0, data.Length); louder = 0f; return; }
        if (found != sought) { found = sought; head = (double)seekTo * rate; louder = 0f; }
        int count = data.Length / channels;
        double at = head;
        float step = turns, goal = volume;
        // Wound, it runs over many samples for each that is heard: their mean, or it is nothing but hiss.
        int over = Math.Max(1, Math.Min(12, (int)Math.Abs(step)));
        for (int i = 0; i < count; i++)
        {
            float l = 0f, r = 0f;
            for (int k = 0; k < over; k++)
            {
                double p = at + step * k / over;
                long s = (long)Math.Floor(p);
                float u = (float)(p - s);
                l += Sample(s, 0) * (1f - u) + Sample(s + 1, 0) * u;
                r += Sample(s, 1) * (1f - u) + Sample(s + 1, 1) * u;
            }
            louder += (goal - louder) * 0.003f;
            l *= louder / over;
            r *= louder / over;
            if (channels == 1) data[i] = 0.5f * (l + r);
            else for (int c = 0; c < channels; c++) data[i * channels + c] = c == 0 ? l : c == 1 ? r : 0f;
            at += step;
        }
        head = at;
    }

    float Sample(long s, int side)
    {
        if (s < 0) return 0f;
        long all = s * 2 + side, size = Seconds * rate * 2L, k = all / size;
        var chunk = k < sound.Length ? sound[k] : null;
        return chunk == null ? 0f : chunk[(int)(all - k * size)] / 32767f;
    }

    // ----------------------------------------------------------------

    public void Dispose()
    {
        if (gone) return;
        gone = true;
        hears = speaks = false;
        if (recorder != null) { recorder.tape = null; UnityEngine.Object.Destroy(recorder); }
        if (speaker != null) UnityEngine.Object.Destroy(speaker.gameObject);
        UnityEngine.Object.Destroy(silence);
        // What is still on its way has somewhere to arrive until it has.
        AsyncGPUReadback.WaitAllRequests();
        for (int i = 0; i < 200 && packed.Count < working; i++) System.Threading.Thread.Sleep(5);
        Tidy();
        foreach (var f in frames) if (f.there) f.packed.Dispose();
        frames.Clear();
        while (pool.Count > 0) pool.Pop().Dispose();
        foreach (var t in shown) if (t != null) UnityEngine.Object.Destroy(t);
        small.Release();
        UnityEngine.Object.Destroy(small);
    }
}
