using System;

/// <summary>
/// Says one of the phonetic room's phrases the way its faders are set. The recording is taken apart (WorldVocoder), and every
/// tone changes what a frightened, sad, furious, glad or desperate person changes: how high they speak and how far that
/// swings, whether it rises or sinks, how fast they are, how much breath is in it, how dull or sharp and how large the voice
/// is, whether it trembles, breaks or growls. Each does it as far as its fader goes, and what is mixed is heard together.
/// Nothing in here touches Unity: a phrase is made beside the game (PhoneticExperiment).
/// </summary>
public static class VoiceActor
{
    /// <summary>What a tone at full does to the plain voice.</summary>
    struct Manner
    {
        /// <summary>Semitones: all of it up, a rise from its start to its end, an arch over its middle.</summary>
        public double Pitch, Rise, Arch;
        /// <summary>How far the reader's own melody swings, how long it takes and how large the frequencies of the mouth are: 1 is as it was read.</summary>
        public double Swing, Pace, Mouth;
        /// <summary>Trembling: semitones, times a second, and how much of the loudness goes with it.</summary>
        public double Tremble, Often, Shiver;
        /// <summary>0 to 1: breath instead of voice, a pressed throat, too loud for the microphone, and a voice that breaks.</summary>
        public double Breath, Growl, Drive, Sob;
        /// <summary>Decibels: for each octave above the middle of the voice, and all of it.</summary>
        public double Edge, Loud;
    }

    // In the order of the board's faders (VoiceMap.ToneNames).
    static readonly Manner[] Manners =
    {
        // Neutral: as it was read.
        new Manner { Swing = 1, Pace = 1, Mouth = 1 },
        // Fear: high and thin, in a hurry, shaking all through.
        new Manner { Pitch = 5, Rise = 2.5, Swing = 0.7, Pace = 0.88, Mouth = 1.07, Tremble = 1.3, Often = 8.5, Shiver = 0.6, Breath = 0.55, Edge = -0.5, Loud = -2 },
        // Sadness: low, flat and slow, sinking to the end, more breath than voice.
        new Manner { Pitch = -4, Rise = -4, Swing = 0.35, Pace = 1.65, Mouth = 0.95, Tremble = 0.3, Often = 5, Shiver = 0.15, Breath = 0.45, Edge = -6, Loud = -4 },
        // Anger: deep and large, bitten off, out of a pressed throat.
        new Manner { Pitch = -6, Rise = -3, Arch = 2, Swing = 1.25, Pace = 1.05, Mouth = 0.86, Growl = 0.7, Drive = 0.8, Edge = 3, Loud = 2 },
        // Joy: bright and singing, up at the end, through a smile.
        new Manner { Pitch = 5, Rise = 5, Arch = 3, Swing = 1.6, Pace = 1, Mouth = 1.14, Edge = 2.5 },
        // Despair: a long wail that breaks and falls.
        new Manner { Pitch = 9, Rise = -5, Arch = 3, Swing = 0.9, Pace = 1.55, Mouth = 1.03, Tremble = 1.8, Often = 4.3, Shiver = 0.35, Breath = 0.3, Growl = 0.35, Drive = 0.4, Sob = 0.8, Edge = 2, Loud = 1 },
    };

    /// <summary>With half of a tone in the voice, more than half of it is heard: a face gives itself away at once.</summary>
    const double Shows = 0.65;
    /// <summary>How much the carrier buzzes through the voice, and how much of it is heard by itself: enough for the dial, not so much that the tone is lost.</summary>
    const double Buzz = 0.26, Hum = 0.13;
    const double Lowest = 62, Highest = 900, Level = 0.17;

    /// <summary>A phrase taken apart, and what has to be known about it to say it another way.</summary>
    public class Reading
    {
        internal WorldVocoder.Voice Voice;
        // Of the voice in Hz, the melody round it in semitones for every frame, and how much each frame is drawn out when it is said slowly (0 to 1).
        internal double Middle;
        internal double[] Melody, Drawn;
        internal int From, To;
        public int Rate => Voice.Rate;
    }

    /// <summary>Takes a recording apart. Takes a good moment: once for each phrase.</summary>
    public static Reading Study(float[] samples, int rate)
    {
        var v = WorldVocoder.Analyse(samples, rate);
        int n = v.Frames;
        var loud = new double[n];
        double most = 0;
        for (int i = 0; i < n; i++)
        {
            for (int k = 1; k < v.Mouth[i].Length / 3; k++) loud[i] += v.Mouth[i][k];
            most = Math.Max(most, loud[i]);
        }
        // The silence round it goes, and a hum that is taken for a voice in it.
        int from = 0, to = n - 1;
        while (from < n - 2 && loud[from] < most * 0.0008) from++;
        while (to > from + 1 && loud[to] < most * 0.0008) to--;
        var read = new Reading { Voice = v, From = Math.Max(0, from - 3), To = Math.Min(n - 1, to + 6), Melody = new double[n], Drawn = new double[n] };
        double sum = 0, weight = 0;
        for (int i = read.From; i <= read.To; i++) if (v.Pitch[i] > 0) { double w = Math.Sqrt(loud[i]); sum += Math.Log(v.Pitch[i], 2) * w; weight += w; }
        read.Middle = weight > 0 ? Math.Pow(2, sum / weight) : 200;
        double last = 0;
        for (int i = 0; i < n; i++)
        {
            // Never more than an octave from its middle, however wild it was read.
            if (v.Pitch[i] > 0) last = 12 * Math.Tanh(Math.Log(v.Pitch[i] / read.Middle, 2));
            read.Melody[i] = last;
            // Vowels are drawn out, not consonants.
            read.Drawn[i] = v.Pitch[i] > 0 ? Math.Min(1, 0.35 + Math.Sqrt(loud[i] / most) * 1.6) : 0.25;
        }
        return read;
    }

    /// <summary>
    /// The phrase in a mix of tones (how much of each there is, all of them together 1: VoiceMap.Shares), on a carrier in Hz.
    /// </summary>
    public static float[] Say(Reading read, float[] shares, float carrier)
    {
        var v = read.Voice;
        var m = Mix(shares);

        // How long each frame of the recording takes, so that all of the voice takes Pace times as long.
        int count = read.To - read.From + 1;
        double drawn = 0;
        for (int i = read.From; i <= read.To; i++) drawn += read.Drawn[i];
        double more = (m.Pace - 1) * count / drawn;
        var ends = new double[count];
        double length = 0;
        for (int i = 0; i < count; i++) ends[i] = length += WorldVocoder.Frame * Math.Max(0.4, 1 + more * read.Drawn[read.From + i]);

        // Frame by frame: the place in the recording, the pitch, and how loud.
        int frames = (int)(length / WorldVocoder.Frame) + 1;
        double[] place = new double[frames], pitch = new double[frames], bend = new double[frames], gain = new double[frames], growl = new double[frames];
        for (int i = 0, at = 0; i < frames; i++)
        {
            double t = i * WorldVocoder.Frame, u = t / length;
            while (at < count - 1 && ends[at] < t) at++;
            double began = at == 0 ? 0 : ends[at - 1];
            place[i] = Math.Min(read.To, read.From + at + Math.Min(1, (t - began) / (ends[at] - began)));
            int k = (int)place[i], next = Math.Min(k + 1, v.Frames - 1);

            double wave = Math.Sin(2 * Math.PI * m.Often * t), sob = m.Sob * Math.Pow(Math.Max(0, Math.Sin(2 * Math.PI * 2.7 * t - 1.2)), 5);
            // A shaking voice shakes the more the longer it has to hold, and never quite evenly.
            double shake = Math.Min(1, 0.4 + t * 2.5) * (0.8 + 0.2 * Math.Sin(t * 13.7));
            bend[i] = m.Pitch + m.Rise * (u - 0.5) * 2 + m.Arch * (Math.Sin(Math.PI * u) - 0.64) + m.Tremble * wave * shake - 3.5 * sob;
            double melody = read.Melody[k] + (read.Melody[next] - read.Melody[k]) * (place[i] - k);
            double hertz = read.Middle * Math.Pow(2, (melody * m.Swing + bend[i]) / 12);
            pitch[i] = v.Pitch[place[i] - k < 0.5 ? k : next] > 0 ? Math.Max(Lowest, Math.Min(Highest, hertz)) : 0;
            gain[i] = (1 - m.Shiver * shake * (0.5 + 0.5 * wave)) * (1 - 0.8 * sob);
            growl[i] = m.Growl;
        }

        // What the mouth does to each frequency besides: the breath comes in above the lowest partials, the edge above the middle of the voice.
        int bins = v.Size / 2 + 1;
        double[] airy = new double[bins], edge = new double[bins];
        for (int k = 0; k < bins; k++)
        {
            double f = (double)k * v.Rate / v.Size, a = Math.Max(0, Math.Min(1, (f - 250) / 2200));
            airy[k] = m.Breath * (0.12 + 0.88 * a * a * (3 - 2 * a));
            edge[k] = Math.Pow(10, m.Edge * Math.Log(Math.Max(250, Math.Min(7000, f)) / 700, 2) / 10);
        }

        var said = WorldVocoder.Speak(v.Rate, v.Size, pitch, m.Growl > 0.01 ? growl : null, (t, mouth, breath) =>
        {
            double at = place[Math.Min(frames - 1, (int)(t / WorldVocoder.Frame + 0.5))];
            int i = Math.Min((int)at, v.Frames - 2);
            double u = at - i;
            double[] ma = v.Mouth[i], mb = v.Mouth[i + 1], ba = v.Breath[i], bb = v.Breath[i + 1];
            for (int k = 0; k < bins; k++)
            {
                // A smaller mouth has all of its frequencies higher.
                double from = Math.Min(bins - 1.001, k / m.Mouth);
                int j = (int)from;
                double w = from - j;
                mouth[k] = ((ma[j] * (1 - w) + ma[j + 1] * w) * (1 - u) + (mb[j] * (1 - w) + mb[j + 1] * w) * u) * edge[k];
                double air = ba[j] * (1 - u) + bb[j] * u;
                breath[k] = air + (1 - air) * airy[k];
            }
        });
        Finish(said, v.Rate, m, bend, gain, carrier);
        return said;
    }

    /// <summary>The tones that are in it, each as much as it shows, added to the plain voice.</summary>
    static Manner Mix(float[] shares)
    {
        double toned = 0;
        for (int i = 1; i < Manners.Length; i++) toned += shares[i];
        var plain = Manners[0];
        if (toned < 0.001) return plain;
        var m = plain;
        double all = Math.Pow(Math.Min(1, toned), Shows), often = 0, trembling = 0, pace = 0, mouth = 0;
        for (int i = 1; i < Manners.Length; i++)
        {
            double w = all * shares[i] / toned;
            var t = Manners[i];
            m.Pitch += t.Pitch * w; m.Rise += t.Rise * w; m.Arch += t.Arch * w;
            m.Swing += (t.Swing - 1) * w; pace += Math.Log(t.Pace) * w; mouth += Math.Log(t.Mouth) * w;
            m.Tremble += t.Tremble * w; m.Shiver += t.Shiver * w; often += t.Often * t.Tremble * w; trembling += t.Tremble * w;
            m.Breath += t.Breath * w; m.Growl += t.Growl * w; m.Drive += t.Drive * w; m.Sob += t.Sob * w;
            m.Edge += t.Edge * w; m.Loud += t.Loud * w;
        }
        m.Pace = Math.Exp(pace); m.Mouth = Math.Exp(mouth);
        m.Often = trembling > 0 ? often / trembling : 0;
        return m;
    }

    /// <summary>The shaking and the breaks in its loudness, the microphone that gives in, the carrier, which bends along with the voice, and the level.</summary>
    static void Finish(float[] said, int rate, Manner m, double[] bend, double[] gain, float carrier)
    {
        double Of(double[] frames, int sample)
        {
            double f = sample / (double)rate / WorldVocoder.Frame;
            int k = Math.Min((int)f, frames.Length - 1), next = Math.Min(k + 1, frames.Length - 1);
            return frames[k] + (frames[next] - frames[k]) * Math.Min(1, f - k);
        }
        Even(said, 1);
        double phase = 0, loud = 0;
        int fade = rate / 125;
        for (int i = 0; i < said.Length; i++)
        {
            double s = said[i] * Of(gain, i), push = 1 + 5 * m.Drive;
            // As loud as before for a quiet voice, and flat at the top.
            if (m.Drive > 0.01) s = s * (1 - m.Drive) + Math.Tanh(s * push * 0.6) / 0.6 / Math.Sqrt(push) * m.Drive;
            loud = Math.Max(Math.Abs(s), loud - loud * 40 / rate);
            phase += carrier * Math.Pow(2, Of(bend, i) / 12) / rate;
            phase -= Math.Floor(phase);
            double c = Math.Sin(2 * Math.PI * phase);
            s = s * (1 - Buzz + Buzz * c) + c * loud * Hum;
            said[i] = (float)(s * Math.Min(1, Math.Min(i, said.Length - 1 - i) / (double)fade));
        }
        Even(said, Level * Math.Pow(10, m.Loud / 20));
        // Nothing goes over the top: what is loud is rounded off.
        for (int i = 0; i < said.Length; i++)
        {
            double a = Math.Abs(said[i]);
            if (a > 0.6) said[i] = (float)(Math.Sign(said[i]) * (0.6 + 0.35 * Math.Tanh((a - 0.6) / 0.35)));
        }
    }

    /// <summary>As loud as this where something is said, whatever the pauses.</summary>
    static void Even(float[] d, double level)
    {
        double most = 0, sum = 0;
        int count = 0, step = 512;
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < d.Length; i += step)
            {
                double e = 0;
                int n = Math.Min(step, d.Length - i);
                for (int j = i; j < i + n; j++) e += d[j] * (double)d[j];
                if (pass == 0) most = Math.Max(most, e / n);
                else if (e / n > most * 0.05) { sum += e; count += n; }
            }
        if (count == 0 || sum <= 0) return;
        float k = (float)(level / Math.Sqrt(sum / count));
        for (int i = 0; i < d.Length; i++) d[i] *= k;
    }
}
