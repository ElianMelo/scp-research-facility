/* ----------------------------------------------------------------- *
 * WORLD: High-quality speech analysis, manipulation and synthesis   *
 * system, developed by M. Morise (https://github.com/mmorise/World) *
 *                                                                   *
 * Copyright (c) 2010 M. Morise. All rights reserved.                *
 *                                                                   *
 * Redistribution and use in source and binary forms, with or        *
 * without modification, are permitted provided that the following   *
 * conditions are met:                                               *
 * - Redistributions of source code must retain the above copyright  *
 *   notice, this list of conditions and the following disclaimer.   *
 * - Redistributions in binary form must reproduce the above         *
 *   copyright notice, this list of conditions and the following     *
 *   disclaimer in the documentation and/or other materials provided *
 *   with the distribution.                                          *
 * - Neither the name of the M. Morise nor the names of its          *
 *   contributors may be used to endorse or promote products derived *
 *   from this software without specific prior written permission.   *
 *                                                                   *
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND            *
 * CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,       *
 * INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF          *
 * MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE          *
 * DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR CONTRIBUTORS *
 * BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL,          *
 * EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED   *
 * TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,     *
 * DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON *
 * ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,   *
 * OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY    *
 * OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE           *
 * POSSIBILITY OF SUCH DAMAGE.                                       *
 * ----------------------------------------------------------------- */
using System;

/// <summary>
/// Takes a recorded voice apart and puts one together again: how high it is, what shape the mouth has and how much breath
/// is in it, each on its own, so that any of them can be changed without the others (VoiceActor does that). The parts of the
/// WORLD vocoder that this needs, written in C# after the original: DIO and StoneMask for the pitch, CheapTrick for the
/// mouth, D4C for the breath, and its synthesis. What isn't in the original is the growl, and that the two responses of a
/// pulse go through the transforms together, which is half the work.
/// Nothing in here touches Unity, so it can run beside the game.
/// </summary>
public static class WorldVocoder
{
    /// <summary>Seconds between two frames of a voice.</summary>
    public const double Frame = 0.005;
    const double Floor = 71, Ceiling = 800, Unvoiced = 500, Tiny = 1e-12;

    /// <summary>A voice taken apart, a frame every 5 ms.</summary>
    public class Voice
    {
        public int Rate, Size;
        /// <summary>In Hz, 0 where there is no voice.</summary>
        public double[] Pitch;
        /// <summary>By frame and frequency, up to half the rate: the power of the mouth's shape, and what share of it is breath (0 to 1).</summary>
        public double[][] Mouth, Breath;
        public int Frames => Pitch.Length;
        public double Seconds => (Frames - 1) * Frame;
    }

    /// <summary>Fills in the mouth's shape and the breath at a moment of the voice that is being made.</summary>
    public delegate void Shape(double seconds, double[] mouth, double[] breath);

    // ---------------------------------------------------------------- taking apart

    public static Voice Analyse(float[] samples, int rate)
    {
        var x = new double[samples.Length];
        for (int i = 0; i < x.Length; i++) x[i] = samples[i];
        var random = new Noise();
        var pitch = Dio(x, rate);
        for (int i = 0; i < pitch.Length; i++) pitch[i] = StoneMask(x, rate, i * Frame, pitch[i]);
        int size = PowerOfTwo(3.0 * rate / Floor + 1);
        return new Voice { Rate = rate, Size = size, Pitch = pitch, Mouth = CheapTrick(x, rate, pitch, size, random), Breath = D4C(x, rate, pitch, size, random) };
    }

    static int PowerOfTwo(double least) => 1 << (1 + (int)Math.Log(least, 2));
    static int Round(double x) => x > 0 ? (int)(x + 0.5) : (int)(x - 0.5);

    // ---- pitch: DIO

    /// <summary>The voice through seven low-pass filters: in one of them only its lowest partial is left, and there all four kinds of crossings agree.</summary>
    static double[] Dio(double[] x, int rate)
    {
        const double perOctave = 2;
        int bands = 1 + (int)(Math.Log(Ceiling / Floor, 2) * perOctave), length = x.Length, frames = (int)(length / (double)rate / Frame) + 1;
        int cut = Round(rate / 50.0);
        double lowest = Floor * Math.Pow(2, 1 / perOctave);
        int size = PowerOfTwo(length + cut * 2 + 1 + 4 * (int)(1 + rate / lowest / 2));
        var fft = new Fft(size);
        double[] re = new double[size], im = new double[size];
        double mean = 0;
        foreach (double v in x) mean += v;
        mean /= length;
        for (int i = 0; i < length; i++) re[i] = x[i] - mean;
        LowCut(cut * 2 + 1, im);
        // Two real signals in one transform, and their product is the filtered voice.
        fft.Forward(re, im);
        double[] yr = new double[size / 2 + 1], yi = new double[size / 2 + 1];
        for (int k = 0; k <= size / 2; k++)
        {
            Pair(re, im, k, out double ar, out double ai, out double br, out double bi);
            yr[k] = ar * br - ai * bi; yi[k] = ar * bi + ai * br;
        }

        double[][] candidates = new double[bands][], scores = new double[bands][];
        for (int b = 0; b < bands; b++)
        {
            double boundary = Floor * Math.Pow(2, (b + 1) / perOctave);
            int half = Round(rate / boundary / 2);
            Array.Clear(re, 0, size); Array.Clear(im, 0, size);
            Nuttall(half * 4, re);
            fft.Forward(re, im);
            for (int k = 0; k <= size / 2; k++)
            {
                double r = yr[k] * re[k] - yi[k] * im[k], i = yr[k] * im[k] + yi[k] * re[k];
                re[k] = r; im[k] = i;
            }
            fft.BackwardReal(re, im);
            var low = new double[length];
            Array.Copy(re, half * 2, low, 0, length);
            Crossings(low, rate, boundary, frames, candidates[b] = new double[frames], scores[b] = new double[frames]);
        }

        var best = new double[frames];
        for (int i = 0; i < frames; i++)
        {
            double least = scores[0][i];
            best[i] = candidates[0][i];
            for (int b = 1; b < bands; b++) if (scores[b][i] < least) { least = scores[b][i]; best[i] = candidates[b][i]; }
        }
        return Mend(best, candidates);
    }

    static void LowCut(int n, double[] into)
    {
        double sum = 0;
        for (int i = 1; i <= n; i++) sum += into[i - 1] = 0.5 - 0.5 * Math.Cos(i * 2 * Math.PI / (n + 1));
        for (int i = 0; i < n; i++) into[i] = -into[i] / sum;
        int half = (n - 1) / 2;
        for (int i = 0; i < half; i++) into[into.Length - half + i] = into[i];
        for (int i = 0; i < n; i++) into[i] = into[i + half];
        into[0] += 1;
    }

    /// <summary>What the pitch would be by the distances between rising zeros, falling ones, peaks and dips, and how far those four disagree.</summary>
    static void Crossings(double[] low, int rate, double boundary, int frames, double[] candidate, double[] score)
    {
        int n = low.Length;
        var sets = new double[4][];
        for (int kind = 0; kind < 4; kind++)
        {
            if (kind == 1 || kind == 3) for (int i = 0; i < n; i++) low[i] = -low[i];
            if (kind == 2) for (int i = 0; i < n - 1; i++) low[i] -= low[i + 1];
            sets[kind] = Intervals(low, kind < 2 ? n : n - 1, rate, frames);
        }
        for (int i = 0; i < frames; i++)
        {
            candidate[i] = 0; score[i] = 1e5 / Tiny;
            if (sets[0] == null || sets[1] == null || sets[2] == null || sets[3] == null) continue;
            double mean = (sets[0][i] + sets[1][i] + sets[2][i] + sets[3][i]) / 4, off = 0;
            foreach (var s in sets) off += (s[i] - mean) * (s[i] - mean);
            if (mean > boundary || mean < boundary / 2 || mean > Ceiling || mean < Floor) continue;
            candidate[i] = mean;
            score[i] = Math.Sqrt(off / 3) / (mean + Tiny);
        }
    }

    static double[] Intervals(double[] y, int n, int rate, int frames)
    {
        var at = new System.Collections.Generic.List<double>();
        for (int i = 0; i < n - 1; i++) if (y[i] > 0 && y[i + 1] <= 0) at.Add(i + 1 - y[i] / (y[i + 1] - y[i]));
        int count = at.Count - 1;
        if (count <= 2) return null;
        double[] where = new double[count], what = new double[count], times = new double[frames], found = new double[frames];
        for (int i = 0; i < count; i++) { what[i] = rate / (at[i + 1] - at[i]); where[i] = (at[i] + at[i + 1]) / 2 / rate; }
        for (int i = 0; i < frames; i++) times[i] = i * Frame;
        Interpolate(where, what, times, found);
        return found;
    }

    /// <summary>Straight lines through (x, y), and on past both ends.</summary>
    static void Interpolate(double[] x, double[] y, double[] at, double[] into)
    {
        int k = 0;
        for (int i = 0; i < at.Length; i++)
        {
            while (k < x.Length - 2 && at[i] >= x[k + 1]) k++;
            into[i] = y[k] + (at[i] - x[k]) / (x[k + 1] - x[k]) * (y[k + 1] - y[k]);
        }
    }

    /// <summary>Takes out what jumps, and what lasts too short to be a voice, then grows what is left into its neighbourhood.</summary>
    static double[] Mend(double[] best, double[][] candidates)
    {
        const double allowed = 0.1;
        int n = best.Length, least = (int)(0.5 + 1 / Frame / Floor) * 2 + 1;
        var made = new double[n];
        if (n <= least) return made;
        double[] kept = new double[n], steady = new double[n];
        for (int i = least; i < n - least; i++) kept[i] = best[i];
        for (int i = least; i < n; i++) steady[i] = Math.Abs((kept[i] - kept[i - 1]) / (Tiny + kept[i])) < allowed ? kept[i] : 0;
        Array.Copy(steady, made, n);
        int centre = (least - 1) / 2;
        for (int i = centre; i < n - centre; i++)
            for (int j = -centre; j <= centre; j++) if (steady[i + j] == 0) { made[i] = 0; break; }

        var starts = new System.Collections.Generic.List<int>();
        var ends = new System.Collections.Generic.List<int>();
        for (int i = 1; i < n; i++)
        {
            if (made[i] == 0 && made[i - 1] != 0) ends.Add(i - 1);
            else if (made[i - 1] == 0 && made[i] != 0) starts.Add(i);
        }
        for (int s = 0; s < ends.Count; s++)
        {
            int limit = s == ends.Count - 1 ? n - 1 : ends[s + 1];
            for (int j = Math.Max(1, ends[s]); j < limit; j++) if ((made[j + 1] = Nearest(made[j], made[j - 1], candidates, j + 1, allowed)) == 0) break;
        }
        for (int s = starts.Count - 1; s >= 0; s--)
        {
            int limit = s == 0 ? 1 : starts[s - 1];
            for (int j = Math.Min(n - 2, starts[s]); j > limit; j--) if ((made[j - 1] = Nearest(made[j], made[j + 1], candidates, j - 1, allowed)) == 0) break;
        }
        return made;
    }

    static double Nearest(double now, double before, double[][] candidates, int at, double allowed)
    {
        double wanted = (now * 3 - before) / 2, found = candidates[0][at];
        foreach (var c in candidates) if (Math.Abs(wanted - c[at]) < Math.Abs(wanted - found)) found = c[at];
        return Math.Abs(1 - found / wanted) > allowed ? 0 : found;
    }

    // ---- pitch: StoneMask

    /// <summary>The pitch at one moment, made exact by how fast the phase of its first six partials turns.</summary>
    static double StoneMask(double[] x, int rate, double time, double pitch)
    {
        if (pitch <= 40 || pitch > rate / 12.0) return 0;
        int half = (int)(1.5 * rate / pitch + 1), n = half * 2 + 1;
        double length = (double)n / rate;
        int size = PowerOfTwo(n) * 2;
        double[] window = new double[n], re = new double[size], im = new double[size];
        var at = new int[n];
        for (int i = 0; i < n; i++)
        {
            at[i] = Round((time + (i - half) / (double)rate) * rate);
            double t = (at[i] - 1.0) / rate - time;
            window[i] = 0.42 + 0.5 * Math.Cos(2 * Math.PI * t / length) + 0.08 * Math.Cos(4 * Math.PI * t / length);
        }
        for (int i = 0; i < n; i++)
        {
            double slope = i == 0 ? -window[1] / 2 : i == n - 1 ? window[n - 2] / 2 : -(window[i + 1] - window[i - 1]) / 2;
            double s = x[Math.Max(0, Math.Min(x.Length - 1, at[i] - 1))];
            re[i] = s * window[i]; im[i] = s * slope;
        }
        Fft.Of(size).Forward(re, im);
        double first = Partials(re, im, size, rate, pitch, 2);
        double exact = first <= 0 || first > pitch * 2 ? 0 : Partials(re, im, size, rate, first, 6);
        return Math.Abs(exact - pitch) > pitch * 0.2 ? pitch : exact;
    }

    static double Partials(double[] re, double[] im, int size, int rate, double pitch, int count)
    {
        double above = 0, below = 0;
        for (int h = 1; h <= count; h++)
        {
            int k = Math.Min(Round(pitch * size / rate * h), size / 2);
            Pair(re, im, k, out double mr, out double mi, out double dr, out double di);
            double power = mr * mr + mi * mi, loud = Math.Sqrt(power);
            above += loud * (power == 0 ? 0 : (double)k * rate / size + (mr * di - mi * dr) / power * rate / 2 / Math.PI);
            below += loud * h;
        }
        return above / (below + Tiny);
    }

    // ---- the mouth: CheapTrick

    static double[][] CheapTrick(double[] x, int rate, double[] pitch, int size, Noise random)
    {
        const double q = -0.15;
        double floor = 3.0 * rate / (size - 3.0);
        var fft = Fft.Of(size);
        var all = new double[pitch.Length][];
        double[] re = new double[size], im = new double[size], power = new double[size / 2 + 2];
        for (int f = 0; f < pitch.Length; f++)
        {
            double p = pitch[f] <= floor ? Unvoiced : pitch[f];
            Array.Clear(re, 0, size); Array.Clear(im, 0, size);
            Cut(x, rate, p, f * Frame, 3, false, true, re, random);
            fft.Forward(re, im);
            for (int k = 0; k <= size / 2; k++) power[k] = re[k] * re[k] + im[k] * im[k];
            FillBottom(power, p, rate, size);
            Smooth(power, p * 2 / 3, rate, size);
            Array.Clear(im, 0, size);
            for (int k = 0; k <= size / 2; k++) re[k] = Math.Log(power[k] + Math.Abs(random.Next()) * 2.2e-16);
            for (int k = 1; k < size / 2; k++) re[size - k] = re[k];
            fft.Forward(re, im);
            for (int k = 0; k <= size / 2; k++)
            {
                double t = (double)k / rate, s = k == 0 ? 1 : Math.Sin(Math.PI * p * t) / (Math.PI * p * t);
                re[k] = re[k] * s * (1 - 2 * q + 2 * q * Math.Cos(2 * Math.PI * t * p)) / size;
                im[k] = 0;
            }
            fft.BackwardReal(re, im);
            var mouth = all[f] = new double[size / 2 + 1];
            for (int k = 0; k <= size / 2; k++) mouth[k] = Math.Exp(re[k]);
        }
        return all;
    }

    /// <summary>A piece of the recording some periods long, under a window, without its mean. Returns how many samples it has.</summary>
    static int Cut(double[] x, int rate, double pitch, double time, double periods, bool blackman, bool level, double[] into, Noise random)
    {
        int half = Round(periods * rate / pitch / 2), n = half * 2 + 1, origin = Round(time * rate + 0.001);
        double sum = 0, windows = 0, squares = 0;
        var window = new double[n];
        for (int i = 0; i < n; i++)
        {
            double a = Math.PI * 2 * (i - half) / periods / rate * pitch;
            window[i] = blackman ? 0.42 + 0.5 * Math.Cos(a) + 0.08 * Math.Cos(a * 2) : 0.5 * Math.Cos(a) + 0.5;
            squares += window[i] * window[i];
        }
        double k = level ? 1 / Math.Sqrt(squares) : 1;
        for (int i = 0; i < n; i++)
        {
            window[i] *= k;
            into[i] = x[Math.Min(x.Length - 1, Math.Max(0, origin + i - half))] * window[i] + random.Next() * Tiny;
            sum += into[i]; windows += window[i];
        }
        for (int i = 0; i < n; i++) into[i] -= window[i] * sum / windows;
        return n;
    }

    /// <summary>Below the pitch there is nothing in a voice: what lies above it is mirrored down there.</summary>
    static void FillBottom(double[] power, double pitch, int rate, int size)
    {
        int upTo = 1 + (int)(pitch * size / rate);
        var add = new double[upTo];
        for (int i = 0; i < upTo; i++)
        {
            double at = pitch * size / rate - i;
            int k = (int)at;
            add[i] = power[k] + (power[k + 1] - power[k]) * (at - k);
        }
        for (int i = 0; i < upTo; i++) power[i] += add[i];
    }

    /// <summary>The mean over a band as wide as this round each frequency.</summary>
    static void Smooth(double[] spectrum, double width, int rate, int size)
    {
        int edge = (int)(width * size / rate) + 1, half = size / 2, n = half + edge * 2 + 1;
        double step = (double)rate / size;
        var sum = new double[n];
        for (int i = 0; i < n; i++)
        {
            double v = i < edge ? spectrum[edge - i] : i < half + edge ? spectrum[i - edge] : spectrum[half - (i - (half + edge))];
            sum[i] = v * step + (i > 0 ? sum[i - 1] : 0);
        }
        double Until(double hertz)
        {
            double at = hertz / step + edge - 0.5;
            int k = (int)at;
            return sum[k] + (k + 1 < n ? (sum[k + 1] - sum[k]) * (at - k) : 0);
        }
        for (int i = 0; i <= half; i++) spectrum[i] = (Until(i * step + width / 2) - Until(i * step - width / 2)) / width;
    }

    // ---- the breath: D4C

    static double[][] D4C(double[] x, int rate, double[] pitch, int size, Noise random)
    {
        const double interval = 3000;
        int half = size / 2, wide = PowerOfTwo(4.0 * rate / 47 + 1), bands = (int)(Math.Min(15000, rate / 2.0 - interval) / interval);
        var fft = Fft.Of(wide);
        var window = new double[(int)(interval * wide / rate) * 2 + 1];
        Nuttall(window.Length, window);
        double[] coarse = new double[bands + 2], axis = new double[bands + 2], every = new double[half + 1], found = new double[half + 1];
        coarse[0] = -60; coarse[bands + 1] = -Tiny;
        for (int i = 0; i <= bands; i++) axis[i] = i * interval;
        axis[bands + 1] = rate / 2.0;
        for (int k = 0; k <= half; k++) every[k] = (double)k * rate / size;

        double[] re = new double[wide], im = new double[wide];
        var all = new double[pitch.Length][];
        for (int f = 0; f < pitch.Length; f++)
        {
            var breath = all[f] = new double[half + 1];
            for (int k = 0; k <= half; k++) breath[k] = 1 - Tiny;
            if (pitch[f] == 0 || !Voiced(x, rate, Math.Max(40, pitch[f]), f * Frame, random)) continue;
            double p = Math.Max(47, pitch[f]);
            double[] centroid = new double[wide / 2 + 2], power = new double[wide / 2 + 2], delay = new double[wide / 2 + 2], smooth = new double[wide / 2 + 2];
            Centroid(x, rate, p, f * Frame - 0.25 / p, wide, re, im, centroid, random);
            Centroid(x, rate, p, f * Frame + 0.25 / p, wide, re, im, centroid, random);
            FillBottom(centroid, p, rate, wide);
            Array.Clear(re, 0, wide); Array.Clear(im, 0, wide);
            Cut(x, rate, p, f * Frame, 4, false, false, re, random);
            fft.Forward(re, im);
            for (int k = 0; k <= wide / 2; k++) power[k] = re[k] * re[k] + im[k] * im[k];
            FillBottom(power, p, rate, wide);
            Smooth(power, p, rate, wide);
            for (int k = 0; k <= wide / 2; k++) delay[k] = centroid[k] / power[k];
            Smooth(delay, p / 2, rate, wide);
            Array.Copy(delay, smooth, delay.Length);
            Smooth(smooth, p, rate, wide);
            for (int k = 0; k <= wide / 2; k++) delay[k] -= smooth[k];
            for (int b = 0; b < bands; b++) coarse[b + 1] = Math.Min(0, Coarse(delay, window, (int)(interval * (b + 1) * wide / rate), wide, re, im) + (p - 100) / 50);
            Interpolate(axis, coarse, every, found);
            for (int k = 0; k <= half; k++) breath[k] = Math.Pow(10, found[k] / 20);
        }
        return all;
    }

    /// <summary>A voice has nearly all of its power below 4 kHz, a hiss hasn't.</summary>
    static bool Voiced(double[] x, int rate, double pitch, double time, Noise random)
    {
        int size = PowerOfTwo(3.0 * rate / 40 + 1);
        double[] re = new double[size], im = new double[size];
        Cut(x, rate, pitch, time, 3, true, false, re, random);
        Fft.Of(size).Forward(re, im);
        int from = (int)Math.Ceiling(100.0 * size / rate), middle = (int)Math.Ceiling(4000.0 * size / rate), to = Math.Min(size / 2, (int)Math.Ceiling(7900.0 * size / rate));
        double low = 0, whole = 0;
        for (int k = from + 1; k <= to; k++)
        {
            double p = re[k] * re[k] + im[k] * im[k];
            whole += p;
            if (k <= middle) low += p;
        }
        return low / whole > 0.85;
    }

    static void Centroid(double[] x, int rate, double pitch, double time, int size, double[] re, double[] im, double[] add, Noise random)
    {
        Array.Clear(re, 0, size); Array.Clear(im, 0, size);
        int n = Cut(x, rate, pitch, time, 4, true, false, re, random);
        double power = 0;
        for (int i = 0; i < n; i++) power += re[i] * re[i];
        power = Math.Sqrt(power);
        for (int i = 0; i < n; i++) { re[i] /= power; im[i] = re[i] * (i + 1); }
        Fft.Of(size).Forward(re, im);
        for (int k = 0; k <= size / 2; k++)
        {
            Pair(re, im, k, out double ar, out double ai, out double br, out double bi);
            add[k] += ar * br + ai * bi;
        }
    }

    static double Coarse(double[] delay, double[] window, int centre, int size, double[] re, double[] im)
    {
        Array.Clear(re, 0, size); Array.Clear(im, 0, size);
        int half = window.Length / 2, edge = Round(size * 8.0 / window.Length);
        for (int i = 0; i <= half * 2; i++) re[i] = delay[centre - half + i] * window[i];
        Fft.Of(size).Forward(re, im);
        var power = new double[size / 2 + 1];
        double whole = 0, low = 0;
        for (int k = 0; k <= size / 2; k++) whole += power[k] = re[k] * re[k] + im[k] * im[k];
        Array.Sort(power);
        for (int k = 0; k < size / 2 - edge; k++) low += power[k];
        return 10 * Math.Log10(low / whole);
    }

    // ---------------------------------------------------------------- putting together

    /// <summary>
    /// A voice made anew, one pulse of the throat after another, each with the mouth's shape and the breath of its moment.
    /// By frame: the pitch in Hz (0 for a hiss), and if there is any the growl, 0 to 1: every second pulse weaker and none
    /// quite in time, as in a throat that is pressed.
    /// </summary>
    public static float[] Speak(int rate, int size, double[] pitch, double[] growl, Shape shape)
    {
        int length = (int)((pitch.Length - 1) * Frame * rate) + 1, half = size / 2;
        var made = new double[length];
        var fft = Fft.Of(size);
        var random = new Noise();
        double[] mouth = new double[half + 1], breath = new double[half + 1], re = new double[size], im = new double[size], nr = new double[size], ni = new double[size], remover = new double[size];
        double sum = 0;
        for (int i = 0; i < half; i++) { remover[i] = remover[size - 1 - i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * (i + 1.0) / (1.0 + size)); sum += remover[i] * 2; }
        for (int i = 0; i < size; i++) remover[i] /= sum;

        // Where the pulses are, to a fraction of a sample.
        var at = new System.Collections.Generic.List<int>();
        var late = new System.Collections.Generic.List<double>();
        var voiced = new System.Collections.Generic.List<bool>();
        double phase = 0;
        for (int i = 0; i < length; i++)
        {
            double f = i / (double)rate / Frame;
            int k = Math.Min((int)f, pitch.Length - 2);
            double u = f - k, a = pitch[k], b = pitch[k + 1];
            bool sung = (a > 0 ? 1 - u : 0) + (b > 0 ? u : 0) > 0.5;
            // At the edge of a voice there is nothing to go on to: the pitch stays.
            double hertz = !sung ? Unvoiced : a <= 0 ? b : b <= 0 ? a : a + (b - a) * u, before = phase;
            phase += hertz / rate;
            if (phase < 1) continue;
            phase -= 1;
            at.Add(Math.Max(0, i - 1)); late.Add((1 - before) / (hertz / rate)); voiced.Add(sung);
        }

        for (int p = 0; p < at.Count; p++)
        {
            int noise = at[Math.Min(at.Count - 1, p + 1)] - at[p];
            if (noise <= 0) noise = 1;
            double time = at[p] / (double)rate;
            shape(time, mouth, breath);
            // The pulse and the breath together: the logarithm of what each has of the mouth, folded into a causal response.
            bool sung = voiced[p] && breath[0] * breath[0] < 0.999;
            for (int k = 0; k <= half; k++)
            {
                double air = voiced[p] ? Math.Max(0.001, Math.Min(0.999999999999, breath[k])) : 1;
                air *= air;
                re[k] = Math.Log(mouth[k] * (1 - air) + Tiny) / 2;
                im[k] = Math.Log(mouth[k] * air + 1e-30) / 2;
            }
            for (int k = 1; k < half; k++) { re[size - k] = re[k]; im[size - k] = im[k]; }
            fft.Forward(re, im);
            for (int k = 1; k < half; k++) { re[k] *= 2; im[k] *= 2; }
            Array.Clear(re, half + 1, half - 1); Array.Clear(im, half + 1, half - 1);
            fft.Forward(re, im);

            double mean = 0;
            for (int i = 0; i < noise && i < size; i++) mean += nr[i] = random.Next();
            mean /= noise;
            for (int i = 0; i < noise && i < size; i++) nr[i] -= mean;
            if (noise < size) Array.Clear(nr, noise, size - noise);
            Array.Clear(ni, 0, size);
            fft.Forward(nr, ni);

            double rough = growl == null ? 0 : growl[Math.Min(growl.Length - 1, (int)(time / Frame + 0.5))];
            double shift = late[p] + rough * (random.Next() * 0.03 + (p % 2 == 0 ? 0 : 0.05)) * noise, turn = 2 * Math.PI * shift / size;
            double loud = !sung ? 0 : Math.Sqrt(noise) * (1 - rough * (p % 2 == 0 ? 0 : 0.6)) * (1 + rough * random.Next() * 0.15);
            for (int k = 0; k <= half; k++)
            {
                Pair(re, im, k, out double pr, out double pi, out double ar, out double ai);
                double e = Math.Exp(pr / size) * loud, w = pi / size - turn * k, sr = e * Math.Cos(w), si = e * Math.Sin(w);
                e = Math.Exp(ar / size); w = ai / size;
                double hr = e * Math.Cos(w), hi = e * Math.Sin(w), br = hr * nr[k] - hi * ni[k], bi = hr * ni[k] + hi * nr[k];
                // Both of them back in one go: the pulse comes out in the real part, the breath in the other.
                nr[k] = sr - bi; ni[k] = si + br;
                if (k > 0 && k < half) { nr[size - k] = sr + bi; ni[size - k] = br - si; }
            }
            fft.Backward(nr, ni);

            double still = 0;
            for (int i = 0; i < half; i++) still += nr[i];
            int start = at[p] - half + 1;
            for (int i = 0; i < size; i++)
            {
                int to = start + i;
                if (to < 0 || to >= length) continue;
                int from = (i + half) % size;
                made[to] += ((i < half ? 0 : nr[from]) - still * remover[i] + ni[from]) / size;
            }
        }
        var samples = new float[length];
        for (int i = 0; i < length; i++) samples[i] = (float)made[i];
        return samples;
    }

    // ---------------------------------------------------------------- tools

    static void Nuttall(int n, double[] into)
    {
        for (int i = 0; i < n; i++)
        {
            double t = i / (n - 1.0);
            into[i] = 0.355768 - 0.487396 * Math.Cos(2 * Math.PI * t) + 0.144232 * Math.Cos(4 * Math.PI * t) - 0.012604 * Math.Cos(6 * Math.PI * t);
        }
    }

    /// <summary>The spectra of two real signals, out of the transform of the one as the real part and the other as the imaginary one.</summary>
    static void Pair(double[] re, double[] im, int k, out double ar, out double ai, out double br, out double bi)
    {
        int m = (re.Length - k) & (re.Length - 1);
        ar = (re[k] + re[m]) / 2; ai = (im[k] - im[m]) / 2;
        br = (im[k] + im[m]) / 2; bi = (re[m] - re[k]) / 2;
    }

    /// <summary>WORLD's own noise: a normal distribution, the same every time.</summary>
    class Noise
    {
        uint x = 123456789, y = 362436069, z = 521288629, w = 88675123;
        public double Next()
        {
            uint sum = 0;
            for (int i = 0; i < 12; i++)
            {
                uint t = x ^ (x << 11);
                x = y; y = z; z = w;
                w = (w ^ (w >> 19)) ^ (t ^ (t >> 8));
                sum += w >> 4;
            }
            return sum / 268435456.0 - 6;
        }
    }

    /// <summary>A Fourier transform of a power of two, in place, not divided by anything.</summary>
    class Fft
    {
        readonly int n;
        readonly int[] swap;
        readonly double[] cos, sin;
        static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Fft> Made = new System.Collections.Concurrent.ConcurrentDictionary<int, Fft>();
        public static Fft Of(int size) => Made.GetOrAdd(size, s => new Fft(s));

        public Fft(int size)
        {
            n = size;
            swap = new int[n]; cos = new double[n / 2]; sin = new double[n / 2];
            for (int i = 0, j = 0; i < n; i++)
            {
                swap[i] = j;
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
            }
            for (int i = 0; i < n / 2; i++) { cos[i] = Math.Cos(2 * Math.PI * i / n); sin[i] = -Math.Sin(2 * Math.PI * i / n); }
        }

        public void Forward(double[] re, double[] im)
        {
            for (int i = 0; i < n; i++)
            {
                int j = swap[i];
                if (j <= i) continue;
                double r = re[i], m = im[i];
                re[i] = re[j]; im[i] = im[j]; re[j] = r; im[j] = m;
            }
            for (int half = 1; half < n; half <<= 1)
            {
                int step = n / (half * 2);
                for (int i = 0; i < n; i += half * 2)
                    for (int a = i, t = 0; a < i + half; a++, t += step)
                    {
                        int b = a + half;
                        double c = cos[t], s = sin[t], r = re[b] * c - im[b] * s, m = re[b] * s + im[b] * c;
                        re[b] = re[a] - r; im[b] = im[a] - m;
                        re[a] += r; im[a] += m;
                    }
            }
        }

        public void Backward(double[] re, double[] im) => Forward(im, re);

        /// <summary>Back to a real signal, of which only the lower half of the spectrum is filled in.</summary>
        public void BackwardReal(double[] re, double[] im)
        {
            for (int k = 1; k < n / 2; k++) { re[n - k] = re[k]; im[n - k] = -im[k]; }
            Backward(re, im);
        }
    }
}
