using System;
using System.Collections.Generic;
#if CROSS
using Avalonia;
using Avalonia.Media;
#else
using System.Windows;
using System.Windows.Media;
#endif

namespace Kepit
{
    public enum Outfit { Auto, None, Christmas, Snowman, Party, NewYear, Raya, Deepavali, Merdeka, Halloween, Birthday, Headphones, Straw, Pirate, Wizard, Crown }

    /// Draws Kepit, a mochi crab, on a 68 x 56 pixel grid. Everything is code; there are no image files.
    /// Style: flat colours, no outlines, one oversized claw, and a body that squashes and stretches.
    public class Crab
    {
        public const int W = 68, H = 56;
        const int CX = 32, Ground = 50;
        const string Ink = "#3B1F1A", Skin = "#FFB84D", Claw = "#F2705E", Blush = "#FF8F6B";

        static readonly Dictionary<string, Brush> brushes = new Dictionary<string, Brush>();
        DrawingContext dc; double s; int hash;
        public int Babies; // busy subagents; up to three are drawn
        public int Since; // the frame a snack, yawn or dizzy spell began

        static Brush B(string c)
        {
            Brush b;
#if CROSS
            if (!brushes.TryGetValue(c, out b)) { b = new SolidColorBrush(Color.Parse(c)); brushes[c] = b; }
#else
            if (!brushes.TryGetValue(c, out b)) { b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); brushes[c] = b; }
#endif
            return b;
        }
        /// Changes whenever the picture would, so callers can skip redrawing an identical one.
        public int Signature(Mood mood, Outfit outfit, int f, int lookX, int lookY) { hash = 17; Draw(null, 1, mood, outfit, f, lookX, lookY); return hash; }
        void Mix(int v) { hash = unchecked(hash * 31 + v); }
        void R(string c, double x, double y, double w, double h)
        {
            if (dc == null) { Mix(c.GetHashCode()); Mix(x.GetHashCode()); Mix(y.GetHashCode()); Mix(w.GetHashCode()); Mix(h.GetHashCode()); return; }
            if (w > 0 && h > 0) dc.DrawRectangle(B(c), null, new Rect(x * s, y * s, w * s, h * s));
        }
        /// Rectangles (x,y,w,h ...) in one flat colour.
        void Blob(string c, params int[] r) { for (int i = 0; i < r.Length; i += 4) R(c, r[i], r[i + 1], r[i + 2], r[i + 3]); }
        void Arm(int x0, int y0, int x1, int y1)
        {
            int n = Math.Max(1, Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)));
            for (int i = 0; i <= n; i++) R(Claw, x0 + (x1 - x0) * i / n - 1, y0 + (y1 - y0) * i / n - 1, 3, 3);
        }
        /// The oversized claw: a round mitten with a notch, wrist at (x, y).
        void BigClaw(int x, int y, bool open)
        {
            int g = open ? 1 : 0;
            Blob(Claw, x - 3, y - 1, 7, 1, x - 4, y - 2, 9, 1, x - 5, y - 6, 11, 4,
                 x - 5 - g, y - 9, 4, 4, x - 4 - g, y - 10, 3, 1, x + 1 + g, y - 9, 5, 4, x + 2 + g, y - 10, 3, 1);
        }
        void SmallClaw(int x, int y, bool open)
        {
            int g = open ? 1 : 0;
            Blob(Claw, x - 2, y - 3, 5, 3, x - 2 - g, y - 5, 2, 2, x + 1 + g, y - 5, 2, 2);
        }

        public void Draw(DrawingContext ctx, double scale, Mood mood, Outfit outfit, int f, int lookX, int lookY)
        {
            dc = ctx; s = scale;
            bool rise = mood == Mood.LevelUp; if (rise) mood = Mood.Done; // the same jump, with stars for confetti
            int dy = 0, w = 16, h = 19; // lift, half-width, height
            switch (mood)
            {
                case Mood.Done:
                    int k = f % 8;
                    dy = new int[] { 0, -3, -6, -7, -6, -3, 0, 0 }[k]; w += new int[] { 0, -1, -1, 0, 0, -1, 1, 2 }[k]; h += new int[] { 0, 2, 1, 0, 0, 2, -2, -4 }[k]; break;
                case Mood.Poke: case Mood.NeedsYou: k = f % 6; w += k < 2 ? 1 : k < 4 ? -1 : 0; h += k < 2 ? -2 : k < 4 ? 1 : 0; break;
                case Mood.Drag: dy = -4; w = 14; h = 22 + f / 2 % 2; break;
                case Mood.Sleep: w = f % 24 < 12 ? 18 : 17; h = f % 24 < 12 ? 14 : 15; break;
                case Mood.Walk: dy = f % 4 < 2 ? -1 : 0; h += f % 4 < 2 ? 1 : -1; break;
                case Mood.Typing: h -= f % 2; break;
                case Mood.Hammer: if (f % 6 >= 4) { w++; h -= 2; } break;
                case Mood.Surf: dy = new int[] { -6, -7, -8, -9, -8, -7 }[f / 2 % 6]; h -= f / 2 % 6 < 2 ? 1 : 0; break;
                case Mood.Snack: w += f / 2 % 2; h -= f / 2 % 2; break;
                case Mood.Dizzy: w += f % 8 < 4 ? 1 : 0; h -= f % 8 < 4 ? 2 : 0; break;
                case Mood.Yawn: h += Gape(f) / 2; w -= Gape(f) / 4; break;
                default: if (f % 16 >= 8) h--; break;
            }
            int foot = Ground - 2 + dy, top = foot - h;

            int shadow = 14 + dy / 2;
            if (mood != Mood.Surf) R("#28000000", CX - shadow, Ground, shadow * 2, 2);
            Buddy(outfit, f);
            if (mood == Mood.Surf) Board(foot + 2, f);
            Feet(mood, foot, f);

            int[] l, r; Hands(mood, f, dy, out l, out r);
            Arm(CX - w + 2, foot - 7, l[0], l[1] - 2); Arm(CX + w - 3, foot - 7, r[0], r[1] - 2);
            Body(top, w, h);
            if (outfit == Outfit.Snowman) Scarf(foot - 5, w);
            Face(mood, top, h, f, lookX, lookY);
            if (mood == Mood.Cook) ChefHat(top + 1); else Hat(outfit, top + 1, f);

            if (mood == Mood.Typing) Laptop(f);
            if (mood == Mood.Hammer) Hammer(l[0], l[1], f);
            if (mood == Mood.Search) Lens(l[0], l[1]);
            if (mood == Mood.Sorting) Papers(f);
            if (mood == Mood.Cook) Pot(l[0], l[1], f);
            if (mood == Mood.Snack) Bite(f);
            BigClaw(l[0], l[1], l[2] == 1); SmallClaw(r[0], r[1], r[2] == 1);
            if (mood == Mood.Surf) Waves(f);
            Effects(rise ? Mood.LevelUp : mood, outfit, f);
            if (mood != Mood.Drag) for (int i = 0; i < Math.Min(3, Babies); i++) Baby(new int[] { 46, 57, 35 }[i], f + i * 5);
        }

        /// A little helper that hops along in front, waving one claw at a time.
        void Baby(int x, int f)
        {
            int hop = new int[] { 0, 1, 2, 1, 0, 0, 0, 0 }[f % 8], y = 43 - hop, up = f / 4 % 2;
            if (hop > 0) R("#28000000", x + 1, 51, 8, 1);
            Blob(Claw, x - 1, y + 2 - up * 2, 2, 3, x + 9, y + up * 2, 2, 3, x + 2, y + 7, 2, 2, x + 6, y + 7, 2, 2);
            Blob("#FFD07F", x + 2, y, 6, 1, x + 1, y + 1, 8, 1, x, y + 2, 10, 4, x + 1, y + 6, 8, 1);
            R(Ink, x + 2, y + 2, 1, 2); R(Ink, x + 7, y + 2, 1, 2); R(Ink, x + 4, y + 4, 2, 1);
        }

        /// Hand positions: wrist x, wrist y, open. The left hand is the big claw.
        void Hands(Mood m, int f, int dy, out int[] l, out int[] r)
        {
            l = new int[] { CX - 19, 46 + dy, 0 }; r = new int[] { CX + 17, 45 + dy, 0 };
            switch (m)
            {
                case Mood.Idle: if (f % 60 < 6) l[2] = f / 2 % 2; if (f % 60 > 30 && f % 60 < 36) r[2] = f / 2 % 2; break;
                case Mood.Sleep: l[1] = 49; r[1] = 49; r[0]++; break;
                case Mood.Thinking: l = new int[] { CX - 11, f % 8 < 4 ? 50 : 51, 0 }; break;
                case Mood.Typing: l = new int[] { CX - 16, f % 2 == 0 ? 47 : 50, 0 }; r = new int[] { CX + 13, f % 2 == 0 ? 50 : 47, 0 }; break;
                case Mood.Hammer: l[1] = new int[] { 40, 37, 35, 37, 46, 46 }[f % 6]; break;
                case Mood.Search: l = new int[] { CX - 20 + new int[] { 0, 1, 2, 3, 3, 2, 1, 0 }[f / 2 % 8], 42, 0 }; break;
                case Mood.NeedsYou: l = new int[] { CX - 20 + (f % 4 < 2 ? 0 : 2), 30, f / 2 % 2 }; break;
                case Mood.Poke: l[1] = 39; r[1] = 38; l[2] = r[2] = f / 2 % 2; break;
                case Mood.Done: l[1] = 32 + dy; r[1] = 32 + dy; l[2] = r[2] = f / 2 % 2; break;
                case Mood.Drag: l[1] = 32 + f % 2; r[1] = 32 + f % 2; l[2] = r[2] = 1; break;
                case Mood.Walk: l[2] = f / 2 % 2; r[2] = 1 - l[2]; break;
                case Mood.Surf: l = new int[] { CX - 21, 40 + dy + f / 4 % 2, f / 4 % 2 }; r = new int[] { CX + 20, 40 + dy - f / 4 % 2, 1 }; break;
                case Mood.Cook: l = new int[] { 8 + new int[] { 0, 1, 2, 2, 1, 0, -1, -1 }[f % 8], 37 + new int[] { 0, 0, 0, 1, 1, 1, 1, 0 }[f % 8], 0 }; break;
                case Mood.Snack: if (Bites(f) < 4) { l = new int[] { CX - 13, 50, 0 }; r = new int[] { CX + 10, 48, 0 }; } else { l[1] = 40; r[1] = 39; l[2] = r[2] = f / 2 % 2; } break;
                case Mood.Dizzy: l[0] += f % 8 < 4 ? 0 : 2; l[1] = 48; r[0] += f % 8 < 4 ? 0 : 2; r[1] = 47; break;
                case Mood.Yawn: if (Gape(f) > 0) r = new int[] { CX + 9, 47, 0 }; break;
                case Mood.Sorting:
                    { int k = f % 40, t = k % 8, n = k / 8; // four tosses, then pat the pile straight
                      if (n < 4) { l = new int[] { CX - 20, 46 - new int[] { 0, 6, 9, 6, 3, 0, 0, 0 }[t], t > 0 && t < 4 ? 1 : 0 }; r = new int[] { CX + 19, 45 - n * 2 - (t > 4 ? 4 : 0), t > 4 ? 1 : 0 }; }
                      else { l = new int[] { CX - 19, 46, 0 }; r = new int[] { CX + 19, t % 4 < 2 ? 34 : 38, 0 }; } } break;
            }
        }

        void Feet(Mood m, int foot, int f)
        {
            int[] xs = { CX - 11, CX - 6, CX + 3, CX + 8 };
            for (int i = 0; i < 4; i++)
            {
                int len = m == Mood.Drag ? 4 + (f + i) % 2 : m == Mood.Sleep ? 1 : 2;
                if (m == Mood.Walk && (f / 2 + i) % 2 == 0) len = 1;
                Blob(Claw, xs[i], foot - 2, 3, 2 + len);
            }
        }

        /// A rounded dumpling: superellipse, slightly flatter at the bottom.
        void Body(int top, int w, int h)
        {
            for (int i = 0; i < h; i++)
            {
                double t = (i + 0.5) / h * 2 - 1, p = t < 0 ? 2.2 : 3.4;
                int hw = (int)Math.Round(w * Math.Pow(1 - Math.Pow(Math.Abs(t), p), 1 / p));
                R(Skin, CX - hw, top + i, hw * 2, 1);
            }
        }

        void Face(Mood m, int top, int h, int f, int lx, int ly)
        {
            if (m == Mood.Typing) { lx = f / 6 % 3 - 1; ly = 1; }
            if (m == Mood.Thinking) { lx = 1; ly = -1; }
            if (m == Mood.Surf) { lx = 1; ly = 0; }
            if (m == Mood.Yawn || m == Mood.Dizzy) lx = ly = 0;
            if (m == Mood.Snack) { lx = 0; ly = Bites(f) > 3 ? 0 : 1; }
            if (m == Mood.Search || m == Mood.Hammer || m == Mood.Cook) { lx = -1; ly = 0; }
            if (m == Mood.Sorting) { int k = f % 40, t = k % 8; lx = k >= 32 || t > 4 ? 1 : t < 3 ? -1 : 0; ly = k < 32 && t > 1 && t < 6 ? -1 : 0; } // watch the sheet
            int y = top + h * 2 / 5 + ly;
            bool shut = m == Mood.Sleep || (m == Mood.Yawn && Gape(f) > 0) || (f % 37 < 2 && m != Mood.Drag), happy = m == Mood.Done || m == Mood.Poke || (m == Mood.Snack && Bites(f) > 3);
            foreach (int x in new int[] { CX - 7 + lx, CX + 5 + lx })
            {
                if (m == Mood.Dizzy) Blob(Ink, x - 1, y, 1, 1, x + 2, y, 1, 1, x, y + 1, 2, 1, x - 1, y + 2, 1, 1, x + 2, y + 2, 1, 1);
                else if (happy) { R(Ink, x - 1, y + 1, 1, 1); R(Ink, x, y, 2, 1); R(Ink, x + 2, y + 1, 1, 1); }
                else if (shut) R(Ink, x - 1, y + 2, 4, 1);
                else R(Ink, x, y, 2, 3);
            }
            R(Blush, CX - 11 + lx, y + 4, 3, 2); R(Blush, CX + 8 + lx, y + 4, 3, 2);
            if (happy) { R(Ink, CX - 2 + lx, y + 3, 4, 1); R(Ink, CX - 1 + lx, y + 4, 2, 1); }
            else if (m == Mood.Yawn && Gape(f) > 0) { int g = Gape(f); R(Ink, CX - 2 + lx, y + 3, 4, g); if (g > 3) R(Claw, CX - 1 + lx, y + 1 + g, 2, 2); R("#8FD3FF", CX + 8 + lx, y + 2, 1, 2); }
            else if (m == Mood.Dizzy) { R(Ink, CX - 2 + lx, y + 4 - f / 4 % 2, 2, 1); R(Ink, CX + lx, y + 3 + f / 4 % 2, 2, 1); }
            else if (m == Mood.Snack) R(Ink, CX - 1 + lx, y + 3, 2, f / 2 % 2 == 0 ? 2 : 1);
            else if (m == Mood.Drag || m == Mood.NeedsYou) R(Ink, CX - 1 + lx, y + 3, 2, 2);
            else R(Ink, CX - 1 + lx, y + 3, 2, 1);
        }

        void Scarf(int y, int w)
        {
            R("#D93A3F", CX - w + 1, y, w * 2 - 2, 3); R("#D93A3F", CX + 6, y + 3, 4, 4);
            for (int x = CX - w + 3; x < CX + w - 3; x += 6) R("#FFFFFF", x, y, 2, 3);
            R("#FFFFFF", CX + 6, y + 5, 4, 1);
        }

        void Laptop(int f)
        {
            Blob("#8E9BB5", CX - 9, 41, 18, 9); Blob("#6C7892", CX - 11, 50, 22, 2);
            R("#FFFFFF", CX - 1, 44, 2, 1); R("#FFFFFF", CX - 2, 45, 4, 2);
            string[] c = { "#6CC9B8", "#F6BE45", "#EC7896" };
            for (int i = 0; i < 3; i++) { int t = (f + i * 5) % 15; if (t < 12) R(c[i], CX - 18 + i * 17 + i % 2, 30 - t, 2 + i % 2, 1); }
        }

        void Hammer(int x, int y, int f)
        {
            Blob("#7C8A94", 1, 46, 12, 3, 4, 49, 6, 3);
            if (f % 6 >= 4) { Blob("#A9713F", x - 9, y - 6, 8, 2); Blob("#56626C", x - 12, y - 8, 5, 8); }
            else { Blob("#A9713F", x, y - 15, 2, 8); Blob("#56626C", x - 4, y - 19, 10, 5); }
            if (f % 6 == 4) foreach (int[] p in new int[][] { new int[] { 0, 35 }, new int[] { 5, 32 }, new int[] { 9, 34 } }) R("#FFC21F", p[0], p[1], 2, 2);
        }

        void Lens(int x, int y)
        {
            Blob("#A9713F", x, y - 12, 2, 5);
            int cx = x + 1, cy = y - 17;
            Blob("#56626C", cx - 4, cy - 5, 8, 11, cx - 5, cy - 4, 10, 9);
            Blob("#BFEAFA", cx - 3, cy - 3, 6, 7, cx - 4, cy - 2, 8, 5); Blob("#FFFFFF", cx - 2, cy - 2, 2, 1, cx - 3, cy - 1, 1, 2);
        }

        /// Compacting: a messy pile on the left is tossed over, sheet by sheet, into a neat one on the right.
        void Papers(int f)
        {
            int k = f % 40, t = k % 8, n = Math.Min(4, k / 8);
            string[] tab = { "#6CC9B8", "#6FB9F0", "#F6BE45", "#EC7896", "#B58CF0" };
            for (int i = 0; i < 5 - n - (n < 4 && t > 0 ? 1 : 0); i++) Sheet(4 + new int[] { 0, 2, -2, 1, -1 }[i], 48 - i * 2, tab[4 - i]);
            for (int i = 0; i <= n; i++) Sheet(CX + 13, 48 - i * 2, tab[i == 0 ? 4 : i - 1]);
            if (n < 4 && t > 0)
            {
                int x = 6 + t * 5, y = new int[] { 40, 26, 13, 6, 4, 8, 18, 31 }[t], lean = t < 4 ? -1 : 1;
                Blob("#FFFFFF", x + lean, y, 9, 3, x, y + 3, 9, 4, x - lean, y + 7, 9, 3);
                R(tab[n], x + lean, y, 9, 2); R("#A9B4C6", x + 2, y + 4, 5, 1); R("#A9B4C6", x + 2 - lean, y + 7, 4, 1);
            }
            if (k >= 32 && t % 4 >= 2) { R("#FFC21F", CX + 11, 36, 1, 3); R("#FFC21F", CX + 26, 36, 1, 3); R("#FFC21F", CX + 10, 37, 3, 1); R("#FFC21F", CX + 25, 37, 3, 1); }
        }
        void Sheet(int x, int y, string c) { R("#FFFFFF", x, y, 12, 1); R("#7F8CA6", x, y + 1, 12, 1); R(c, x + 8, y, 3, 2); }

        /// Web searches: a surfboard on moving waves. The board goes behind the feet, the waves in front.
        void Board(int y, int f)
        {
            Blob("#17867A", CX - 22, y, 41, 1, CX - 24, y + 1, 46, 2, CX - 20, y + 3, 37, 1, CX + 17, y - 1, 6, 2, CX + 20, y - 3, 4, 3);
            Blob("#FFE66D", CX - 23, y + 1, 45, 1); Blob("#17867A", CX - 19, y + 3, 3, 4); // stripe and fin
        }
        void Waves(int f)
        {
            for (int x = 0; x < W; x += 2)
            {
                int p = (x / 2 + f) % 10, y = 49 - (p < 2 || p > 8 ? 0 : p < 4 || p > 6 ? 1 : 2);
                R("#4AA8E8", x, y, 2, 54 - y); if (p > 2 && p < 8) R("#FFFFFF", x, y, 2, 1);
                R("#2F86C9", x, 52, 2, 2);
            }
            for (int i = 0; i < 3; i++) { int t = (f + i * 4) % 12; if (t < 8) R("#BFEAFA", 12 - t - i, 44 - t + t * t / 6 + i, 2, 2); }
        }

        /// Builds: a chef's hat, and a pot stirred with the big claw.
        void ChefHat(int y)
        {
            Blob("#FFFFFF", CX - 6, y - 5, 12, 5, CX - 8, y - 10, 16, 5, CX - 7, y - 11, 14, 1, CX - 3, y - 13, 7, 2);
            Blob("#D5DEEA", CX - 6, y - 1, 12, 1, CX - 3, y - 5, 1, 3, CX + 2, y - 5, 1, 3);
        }
        void Pot(int x, int y, int f)
        {
            Blob("#A9713F", x, y, 2, 6);
            Blob("#56626C", 1, 43, 15, 7, 2, 50, 13, 1, -1, 45, 2, 2, 16, 45, 2, 2); Blob("#7C8A94", 0, 42, 17, 2, 3, 45, 2, 4);
            R(f / 3 % 2 == 0 ? "#FFB84D" : "#F2705E", 4 + f / 3 % 3 * 4, 41, 2, 1);
            for (int i = 0; i < 3; i++) { int t = (f + i * 6) % 18; if (t < 14) R("#C8FFFFFF", 1 + i * 6 + t / 3 % 2, 30 - t, 2 + t / 7, 2); }
        }

        /// Snacks last 40 frames: four bites, then hearts.
        int Bites(int f) { return (f - Since + 4000) % 40 / 7; }
        void Bite(int f)
        {
            int n = Bites(f), kind = Since % 3; if (n > 3) return;
            string[][] rows = {
                new string[] { "#C98A4B", "#C98A4B", "#D99B5A", "#D99B5A", "#D99B5A", "#D99B5A", "#C98A4B", "#C98A4B" },   // cookie
                new string[] { "#F78FB3", "#F78FB3", "#FFFFFF", "#FFFFFF", "#F78FB3", "#F78FB3", "#FFFFFF", "#6DBB45" },   // kuih lapis
                new string[] { "#F2555A", "#F2555A", "#F2555A", "#F2555A", "#F2555A", "#F2555A", "#E8F5C8", "#4E9A3B" } }; // watermelon
            for (int i = n * 2; i < 8; i++)
            {
                int hw = kind == 1 ? 5 : kind == 0 ? new int[] { 3, 5, 6, 6, 6, 6, 5, 3 }[i] : new int[] { 1, 2, 3, 4, 5, 6, 6, 5 }[i];
                R(rows[kind][i], CX - hw, 42 + i, hw * 2, 1);
            }
            if (kind == 0) { if (n < 2) R(Ink, CX - 3, 44 + n, 2, 1); R(Ink, CX + 2, 47, 2, 1); R(Ink, CX - 2, 48, 1, 1); }
            if (kind == 2) { if (n < 2) R(Ink, CX - 1, 45, 1, 1); R(Ink, CX + 2, 47, 1, 1); R(Ink, CX - 3, 47, 1, 1); }
            if (n > 0) for (int i = 0; i < 3; i++) R(rows[kind][0], CX - 9 + i * 8, 40 + (f * 2 + i * 3) % 9, 1, 1); // crumbs
        }

        /// How wide a yawn is open, 0 to 6. One yawn takes 24 frames.
        int Gape(int f) { int k = (f - Since + 4800) % 24; return k < 4 || k > 20 ? 0 : Math.Min(6, Math.Min(k - 3, 21 - k)); }

        void Hat(Outfit o, int top, int f)
        {
            int y = top;
            switch (o)
            {
                case Outfit.Christmas:
                    Blob("#D93A3F", CX - 5, y - 4, 10, 3, CX - 4, y - 7, 8, 3, CX - 3, y - 9, 6, 2, CX - 1, y - 11, 4, 2);
                    Blob("#EEF4FA", CX - 6, y - 2, 12, 3); Blob("#EEF4FA", CX + 1, y - 14, 3, 3); break;
                case Outfit.Snowman:
                    Blob("#5C7FD6", CX - 5, y - 4, 10, 4, CX - 4, y - 6, 8, 2); Blob("#DCE6FF", CX - 6, y - 1, 12, 2); Blob("#EEF4FA", CX - 2, y - 9, 4, 3);
                    break;
                case Outfit.NewYear:
                    Blob("#C8202B", CX - 5, y - 4, 10, 4, CX - 3, y - 6, 6, 2); Blob("#FFD84D", CX - 1, y - 8, 2, 2); R("#FFD84D", CX - 5, y - 1, 10, 1); R("#FFD84D", CX - 1, y - 4, 2, 2); break;
                case Outfit.Raya:
                    Blob("#26352F", CX - 5, y - 6, 10, 6); R("#3C5148", CX - 5, y - 6, 10, 1); R("#E8C04A", CX - 5, y - 1, 10, 1); break;
                case Outfit.Deepavali:
                    for (int i = 0; i < 6; i++) Blob(i % 2 == 0 ? "#FF9A1F" : "#FFD23E", CX - 9 + i * 3, y - (i == 0 || i == 5 ? 0 : i == 1 || i == 4 ? 1 : 2), 3, 3); break;
                case Outfit.Merdeka:
                    Blob("#22419A", CX - 6, y - 3, 12, 3); R("#FFFFFF", CX - 6, y - 1, 12, 1); R("#FFD23E", CX - 1, y - 3, 2, 2);
                    Blob("#D93A3F", CX - 4, y - 6, 8, 2); break;
                case Outfit.Halloween:
                    Blob("#5B3A8C", CX - 4, y - 5, 8, 4, CX - 3, y - 8, 6, 3, CX - 1, y - 11, 4, 3, CX + 2, y - 12, 3, 2); Blob("#5B3A8C", CX - 6, y - 1, 12, 2); R("#FF9A1F", CX - 4, y - 2, 8, 1); break;
                case Outfit.Birthday:
                    Blob("#FF7FA8", CX - 4, y - 3, 8, 3, CX - 3, y - 6, 6, 3, CX - 2, y - 9, 4, 3); Blob("#FFD84D", CX - 1, y - 12, 2, 2);
                    R("#FFFFFF", CX - 3, y - 2, 2, 1); R("#7FDCCF", CX + 1, y - 4, 2, 1); R("#FFFFFF", CX - 1, y - 7, 2, 1); break;
                case Outfit.Headphones:
                    Blob("#39415F", CX - 7, y - 3, 14, 2, CX - 11, y - 2, 5, 2, CX + 6, y - 2, 5, 2, CX - 14, y, 4, 2, CX + 10, y, 4, 2, CX - 16, y + 2, 3, 3, CX + 13, y + 2, 3, 3);
                    Blob("#4B5FD0", CX - 19, y + 4, 5, 8, CX + 14, y + 4, 5, 8); Blob("#8FA2FF", CX - 18, y + 5, 2, 6, CX + 16, y + 5, 2, 6); break;
                case Outfit.Straw:
                    Blob("#F7E3A1", CX - 12, y - 1, 24, 2, CX - 6, y - 6, 12, 5, CX - 5, y - 7, 10, 1); Blob("#D9B75E", CX - 12, y, 24, 1, CX - 3, y - 6, 1, 2, CX + 2, y - 6, 1, 2); R("#D93A3F", CX - 6, y - 3, 12, 2); break;
                case Outfit.Pirate:
                    Blob("#2B2A33", CX - 10, y - 3, 20, 3, CX - 11, y - 5, 4, 3, CX + 7, y - 5, 4, 3, CX - 7, y - 8, 14, 5, CX - 4, y - 10, 8, 2); R("#E8C04A", CX - 10, y - 1, 20, 1);
                    Blob("#FFFFFF", CX - 2, y - 8, 4, 3, CX - 1, y - 5, 2, 1); R("#2B2A33", CX - 1, y - 7, 1, 1); R("#2B2A33", CX + 1, y - 7, 1, 1); break;
                case Outfit.Wizard:
                    Blob("#3454B4", CX - 9, y - 1, 18, 2, CX - 5, y - 5, 10, 4, CX - 4, y - 8, 8, 3, CX - 3, y - 11, 6, 3, CX - 1, y - 14, 4, 3, CX + 1, y - 16, 4, 2); R("#223A85", CX - 5, y - 2, 10, 1);
                    R("#FFD84D", CX - 3, y - 5, 2, 2); R("#FFD84D", CX + 1, y - 8, 2, 2); R("#FFD84D", CX - 1, y - 11, 1, 1); R("#FFD84D", CX + 4, y - 16, 2, 2); break;
                case Outfit.Crown:
                    Blob("#FFD21F", CX - 7, y - 4, 14, 4, CX - 7, y - 8, 2, 4, CX - 4, y - 6, 2, 2, CX - 1, y - 9, 2, 5, CX + 2, y - 6, 2, 2, CX + 5, y - 8, 2, 4); R("#D99A00", CX - 7, y - 1, 14, 1);
                    R("#E5484D", CX - 1, y - 3, 2, 2); R("#4AA8E8", CX - 5, y - 3, 2, 2); R("#4AA8E8", CX + 3, y - 3, 2, 2); break;
            }
        }

        void Buddy(Outfit o, int f)
        {
            const int X = 60; bool a = f % 10 < 5;
            switch (o)
            {
                case Outfit.Christmas:
                    Blob("#8A5A33", X - 1, 48, 3, 3); Blob("#2E8B57", X - 6, 44, 13, 4, X - 4, 40, 9, 4, X - 3, 36, 7, 4, X - 1, 33, 3, 3);
                    Blob("#FFD84D", X - 1, 30, 3, 2);
                    R(a ? "#FFD84D" : "#FF6B6B", X - 4, 45, 2, 2); R(a ? "#FF6B6B" : "#8FD3FF", X + 3, 45, 2, 2); R(a ? "#8FD3FF" : "#FFD84D", X, 41, 2, 2); R(a ? "#FF6B6B" : "#FFD84D", X - 2, 37, 2, 2); break;
                case Outfit.Snowman:
                    Blob("#DCE9F7", X - 5, 43, 11, 7, X - 4, 42, 9, 9); Blob("#DCE9F7", X - 4, 34, 9, 6, X - 3, 33, 7, 8);
                    Blob("#2E3A46", X - 5, 32, 11, 1, X - 3, 27, 7, 5); R("#D93A3F", X - 3, 30, 7, 1);
                    R(Ink, X - 2, 35, 1, 2); R(Ink, X + 2, 35, 1, 2); R("#FF8A2B", X - 3, 37, 4, 1);
                    R("#5C7FD6", X - 4, 40, 9, 2); R(Ink, X, 44, 1, 1); R(Ink, X, 47, 1, 1); break;
                case Outfit.Party:
                    for (int i = 0; i < 24; i++) // confetti drifts down behind Kepit, fluttering as it goes
                    {
                        int y = 9 + (f / 2 + i * 11) % 41, turn = (y / 3 + i) % 2;
                        R(Festive[i % 5], (i * 23 + 3 + (y / 5 + i) % 3) % 64, y, 2, 1 + turn);
                    }
                    Flag(f); break;
                case Outfit.NewYear:
                    { int w = a ? 0 : 1; R(Ink, X + w, 22, 1, 6); Blob("#E0303A", X - 5 + w, 31, 11, 6, X - 4 + w, 29, 9, 10); Blob("#FFD84D", X - 2 + w, 27, 5, 1, X - 2 + w, 40, 5, 1);
                      R("#FF7A6B", X - 2 + w, 29, 1, 10); R("#B01822", X + 2 + w, 29, 1, 10); R("#FFD84D", X + w, 42, 1, 6); } break;
                case Outfit.Raya:
                    { int w = a ? 0 : 1; R("#C9D77E", X + w, 24, 1, 6);
                      for (int i = 0; i < 13; i++) { int h = i < 7 ? i : 12 - i; R(Ink, X - h - 1 + w, 30 + i, h * 2 + 3, 1); }
                      for (int i = 1; i < 12; i++) { int h = (i < 7 ? i : 12 - i) - 1; for (int k = -h; k <= h; k++) R(((k + i + 40) / 2 + (i - k + 40) / 2) % 2 == 0 ? "#6DBB45" : "#C5E07A", X + k + w, 30 + i, 1, 1); }
                      R("#6DBB45", X - 1 + w, 43, 1, 5); R("#C5E07A", X + 1 + w, 43, 1, 6); } break;
                case Outfit.Deepavali:
                    Blob("#B8552B", X - 6, 45, 13, 2, X - 4, 47, 9, 2, X - 2, 49, 5, 1); R("#FFD23E", X - 5, 46, 2, 1); R("#FFD23E", X, 46, 2, 1); R("#FFD23E", X + 4, 46, 2, 1);
                    R("#38FFC83D", X - 3, 34, 7, 11); R("#38FFC83D", X - 4, 36, 9, 7); { int h = f % 3; R("#FF8A2B", X - 1, 39 - h, 3, 5 + h); R("#FFE66D", X, 41 - h, 1, 3 + h); } break;
                case Outfit.Merdeka:
                    R("#8A5A33", X - 7, 24, 1, 27);
                    for (int i = 0; i < 10; i++) R(i % 2 == 0 ? "#D93A3F" : "#FFFFFF", X - 6 + (a ? 0 : i % 4 / 2), 24 + i, 12, 1);
                    R("#22419A", X - 6, 24, 7, 6); R("#FFD23E", X - 5, 25, 1, 4); R("#FFD23E", X - 4, 25, 1, 1); R("#FFD23E", X - 4, 28, 1, 1); R("#FFD23E", X - 2, 26, 2, 2); break;
                case Outfit.Halloween:
                    Blob("#5C8A3A", X, 38, 2, 3); Blob("#F07F22", X - 6, 42, 13, 7, X - 5, 41, 11, 9); R("#C9601A", X - 3, 41, 1, 9); R("#C9601A", X + 3, 41, 1, 9);
                    { string g = a ? "#FFE66D" : "#FFC83D"; R(g, X - 4, 43, 2, 2); R(g, X + 3, 43, 2, 2); R(g, X - 3, 47, 7, 1); R(g, X - 1, 48, 1, 1); R(g, X + 2, 48, 1, 1); } break;
                case Outfit.Birthday:
                    Blob("#FFE3B8", X - 6, 44, 13, 6); Blob("#FF7FA8", X - 6, 42, 13, 3); R("#FF7FA8", X - 4, 45, 2, 1); R("#FF7FA8", X + 2, 45, 2, 2);
                    Blob("#8FD3FF", X, 37, 1, 4); R(a ? "#FF8A2B" : "#FFD84D", X, 33, 1, 3); break;
            }
        }

        static readonly string[] Festive = { "#FF6B6B", "#FFC83D", "#6CC9B8", "#6FB9F0", "#B58CF0" };
        static readonly string[] Letters = {
            "#.#..#..##..##..#.#...#..#.###.#...#...#.#.###..#..##.",
            "#.#.#.#.#.#.#.#.#.#...##.#.#...#...#...#.#.#...#.#.#.#",
            "###.###.##..##...#....#.##.##..#.#.#....#..##..###.##.",
            "#.#.#.#.#...#....#....#..#.#...#.#.#....#..#...#.#.#.#",
            "#.#.#.#.#...#....#....#..#.###..#.#.....#..###.#.#.#.#" };
        /// A long "Happy New Year" flag over Kepit's head, rippling from a pole on the right.
        void Flag(int f)
        {
            R("#8A5A33", 65, 1, 2, 50); R("#FFD84D", 64, 0, 4, 2);
            for (int x = 1, y = 0; x < 65; x++)
            {
                int fork = x < 3 ? 3 : x < 5 ? 1 : 0, i = x - 8; bool ink = false;
                for (int k = 0; k < 5; k++) ink |= i >= 0 && i < Letters[k].Length && Letters[k][i] == '#';
                if (!ink) y = (x + f) / 9 % 2; // ripple between letters, never through one
                R("#4B3FA0", x, y, 1, (7 - fork) / 2); R("#4B3FA0", x, y + (7 + fork) / 2, 1, 7 - (7 + fork) / 2);
                for (int k = 0; k < 5; k++)
                    if (i >= 0 && i < Letters[k].Length && Letters[k][i] == '#') R(i > 19 && i < 38 ? "#FFD84D" : "#FFFFFF", x, y + 1 + k, 1, 1);
            }
        }

        /// Dark bubble, so it reads on light and dark wallpapers without an outline.
        void Bubble(string c, int x, int y, int w, int h) { Blob(c, x, y + 1, w, h - 2, x + 1, y, w - 2, h); }

        void Effects(Mood m, Outfit o, int f)
        {
            int low = o == Outfit.Party ? 4 : 0; // bubbles hang lower, clear of the flag
            if (o == Outfit.Snowman || o == Outfit.Christmas)
                for (int i = 0; i < 7; i++) { int y = (f / 2 + i * 17) % 50; R("#BBD9F2", (i * 29 + 5 + (y / 6) % 2) % W, y, i % 3 == 0 ? 2 : 1, i % 3 == 0 ? 2 : 1); }
            if (m == Mood.Thinking)
            {
                Bubble(Ink, 40, 6 + low, 17, 9); R(Ink, 41, 17 + low, 3, 3); R(Ink, 39, 22 + low, 2, 2);
                for (int i = 0; i < 3; i++) R(f / 3 % 4 > i ? Skin : "#7A5648", 43 + i * 4, 9 + low, 3, 3);
            }
            if (m == Mood.NeedsYou) { Bubble("#E5484D", 42, 5 + low, 9, 12); R("#E5484D", 43, 17 + low, 2, 2); R("#FFFFFF", 45, 7 + low, 3, 5); R("#FFFFFF", 45, 13 + low, 3, 2); }
            if (m == Mood.Sleep)
                for (int i = 0; i < 3; i++)
                {
                    int t = (f / 2 + i * 7) % 21, x = 44 + t / 3, y = 29 - t, z = 3 + i % 2;
                    R("#8C7BC8", x, y, z, 1); for (int k = 1; k < z - 1; k++) R("#8C7BC8", x + z - 1 - k, y + k, 1, 1); R("#8C7BC8", x, y + z - 1, z, 1);
                }
            if (o == Outfit.Headphones && m != Mood.Sleep) // a drifting music note
                { int t = f / 2 % 24, x = 4 + t / 4 % 2, y = 30 - t; if (t < 18) Blob("#4B5FD0", x + 2, y, 1, 5, x, y + 4, 3, 2, x + 3, y, 2, 1, x + 4, y + 1, 1, 1); }
            if (m == Mood.LevelUp)
                for (int i = 0; i < 9; i++)
                {
                    int t = (f + i * 5) % 18, x = (i * 23 + 3) % 62, y = 44 - t * 2 - i % 3 * 3; string c = i % 3 == 0 ? "#FFFFFF" : "#FFD84D";
                    if (t < 14) Blob(c, x + 1, y, 1, 3, x, y + 1, 3, 1); else R(c, x + 1, y + 1, 1, 1);
                }
            if (m == Mood.Done)
            {
                for (int i = 0; i < 16; i++) R(Festive[i % 5], (i * 23 + 5 + f / 3 % 2) % W, (i * 13 + f * 2) % 46, 2, i % 2 + 1);
            }
            if (m == Mood.Dizzy) // stars circling the head, the far ones smaller
                for (int i = 0; i < 4; i++)
                {
                    double a = f * .45 + i * Math.PI / 2; int x = CX + (int)Math.Round(Math.Cos(a) * 14), y = 24 + (int)Math.Round(Math.Sin(a) * 3);
                    if (Math.Sin(a) > 0) Blob("#FFC21F", x - 1, y, 4, 2, x, y - 1, 2, 4); else R("#E0A010", x, y, 2, 2);
                }
            if (m == Mood.Poke || (m == Mood.Snack && Bites(f) > 3))
                foreach (int x in new int[] { 18, 41 }) { int y = 18 - f % 10; Blob("#E5484D", x, y, 2, 2, x + 3, y, 2, 2, x, y + 1, 5, 2, x + 1, y + 3, 3, 1, x + 2, y + 4, 1, 1); }
        }

        /// Outfit for a date. Lunar festivals need real dates, listed here through 2028.
        public static Outfit ForDate(DateTime d)
        {
            int md = d.Month * 100 + d.Day;
            if (Near(d, 7, 3, new DateTime(2027, 2, 6), new DateTime(2028, 1, 26))) return Outfit.NewYear;
            if (Near(d, 3, 10, new DateTime(2027, 3, 10), new DateTime(2028, 2, 27))) return Outfit.Raya;
            if (Near(d, 5, 2, new DateTime(2027, 10, 28), new DateTime(2028, 10, 17))) return Outfit.Deepavali;
            if (md >= 1210 && md <= 1226) return Outfit.Christmas;
            if (md >= 1227 && md <= 1230) return Outfit.Snowman;
            if (md >= 1231 || md <= 105) return Outfit.Party;
            if (md >= 825 && md <= 916) return Outfit.Merdeka;
            if (md >= 1024 && md <= 1031) return Outfit.Halloween;
            return Outfit.None;
        }
        static bool Near(DateTime d, int before, int after, params DateTime[] days)
        {
            foreach (DateTime x in days) if (d.Date >= x.AddDays(-before) && d.Date <= x.AddDays(after)) return true;
            return false;
        }
    }
}
