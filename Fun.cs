using System;
using System.Collections.Generic;
using System.IO;

namespace Kepit
{
    /// Short reactions that play over whatever Claude Code is doing: pokes, snacks, dizziness, late-night yawns, previews.
    public class Fun
    {
        readonly Random rnd = new Random(); readonly List<int> turns = new List<int>();
        Mood? act; int until, yawnAt, way; double far;
        public int Since; // the frame the current reaction began

        public void Start(Mood m, int f, int frames) { act = m; Since = f; until = f + frames; }

        /// The mood to show now, given the one Claude Code calls for.
        public Mood Mix(Mood m, int f, DateTime local)
        {
            if (act != null) { if (f < until) return act.Value; act = null; }
            if (local.Hour >= 5) { yawnAt = 0; return m; }
            if (yawnAt == 0) yawnAt = f + rnd.Next(300, 900);
            if (f < yawnAt || m == Mood.NeedsYou || m == Mood.Done || m == Mood.Sleep || m == Mood.Sorting) return m;
            yawnAt = f + rnd.Next(2000, 4000); Start(Mood.Yawn, f, 24); return Mood.Yawn; // again in 4 to 7 minutes
        }

        public void Grab(double x) { turns.Clear(); way = 0; far = x; }
        /// Call every frame of a drag. A change of direction counts once it has gone 30 units back.
        public void Shake(double x, int f)
        {
            double d = x - far;
            if (way == 0 ? Math.Abs(d) < 30 : d * way >= 0 ) { if (way != 0) far = x; return; }
            if (Math.Abs(d) < 30) return;
            if (way != 0) turns.Add(f);
            way = Math.Sign(d); far = x;
        }
        /// Let go: four turns in the last three seconds leave Kepit dizzy.
        public void Drop(int f) { turns.RemoveAll(delegate(int t) { return f - t > 27; }); if (turns.Count >= 4) Start(Mood.Dizzy, f, 32); turns.Clear(); }
    }

    /// Kepit's sounds, made from notes rather than audio files. Off unless switched on in the menu.
    public static class Sounds
    {
        /// A small WAV file: "done", "needs", "level" or "snack".
        public static byte[] Wav(string name)
        {
            const int rate = 22050;
            // start (s), pitch (Hz), length (s)
            double[] n = name == "done" ? new double[] { 0, 523, .16, .11, 659, .16, .22, 784, .4 }
                : name == "needs" ? new double[] { 0, 659, .14, .13, 880, .22, .42, 659, .14, .55, 880, .3 }
                : name == "level" ? new double[] { 0, 523, .12, .1, 659, .12, .2, 784, .12, .3, 1047, .5, .3, 784, .5 }
                : new double[] { 0, 420, .06, .14, 380, .06, .28, 460, .08 };
            double[] mix = new double[(int)(rate * (n[n.Length - 3] + n[n.Length - 1] + .05))];
            for (int k = 0; k < n.Length; k += 3)
                for (int i = 0, from = (int)(n[k] * rate), len = (int)(n[k + 2] * rate); i < len; i++)
                {
                    double t = i / (double)rate, w = 2 * Math.PI * n[k + 1] * t, left = 1 - i / (double)len;
                    mix[from + i] += (Math.Sin(w) + .25 * Math.Sin(2 * w)) * Math.Min(1, t / .006) * left * left * .22;
                }
            MemoryStream ms = new MemoryStream(); BinaryWriter b = new BinaryWriter(ms);
            b.Write("RIFF".ToCharArray()); b.Write(36 + mix.Length * 2); b.Write("WAVEfmt ".ToCharArray()); b.Write(16); b.Write((short)1); b.Write((short)1);
            b.Write(rate); b.Write(rate * 2); b.Write((short)2); b.Write((short)16); b.Write("data".ToCharArray()); b.Write(mix.Length * 2);
            foreach (double v in mix) b.Write((short)(Math.Max(-1, Math.Min(1, v)) * 32000));
            b.Flush(); return ms.ToArray();
        }

        /// What to play when the mood changes, or null.
        public static string For(Mood before, Mood now)
        {
            return now == before ? null : now == Mood.NeedsYou ? "needs" : now == Mood.Done ? "done" : null;
        }
    }
}
