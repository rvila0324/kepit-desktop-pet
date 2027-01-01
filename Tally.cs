using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Kepit
{
    /// Points, levels, unlocked hats and the daily recap. Saves a handful of numbers on this computer; they are overwritten, never added to.
    /// A task of a minute or more earns 10 points. The first three snacks of a day earn 2 each.
    public class Tally
    {
        public static readonly Outfit[] Hats = { Outfit.Headphones, Outfit.Straw, Outfit.Pirate, Outfit.Wizard, Outfit.Crown };
        public static readonly string[] HatNames = { "Headphones", "Straw hat", "Pirate hat", "Wizard hat", "Crown" };
        const int Most = 100000000, SnacksThatCount = 3;

        readonly string path; int points, tasks, seconds, snacks; string day = "";
        string recap, say = ""; int sayUntil, risen;
        public Outfit Wear = Outfit.None; // the new hat, for the level-up celebration

        public Tally(string dir)
        {
            path = Path.Combine(dir, "progress.txt");
            try
            {
                if (File.Exists(path)) foreach (string l in File.ReadAllLines(path))
                {
                    int i = l.IndexOf('='), n; if (i < 1) continue;
                    string k = l.Substring(0, i), v = l.Substring(i + 1);
                    if (k == "day") day = v;
                    if (!int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) continue;
                    n = Math.Max(0, Math.Min(Most, n));
                    if (k == "points") points = n; else if (k == "tasks") tasks = n; else if (k == "seconds") seconds = n; else if (k == "snacks") snacks = n;
                }
            }
            catch (Exception) { /* not readable: start from nothing */ }
        }

        /// KEPIT_HOME, or the usual settings folder, so that progress survives replacing Kepit with a new version.
        public static string DefaultDir()
        {
            string d = Environment.GetEnvironmentVariable("KEPIT_HOME");
            return string.IsNullOrEmpty(d) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Kepit") : d;
        }

        void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string half = path + ".new"; // written whole first, so a crash can't lose a level
                File.WriteAllLines(half, new string[] { "points=" + points, "day=" + day, "tasks=" + tasks, "seconds=" + seconds, "snacks=" + snacks });
                if (File.Exists(path)) File.Replace(half, path, null); else File.Move(half, path);
            }
            catch (Exception) { /* folder not writable: progress lasts until Kepit quits */ }
        }

        static int PointsFor(int level) { return 25 * level * (level - 1); } // 0, 50, 150, 300, 500, 750 ...
        public int Level { get { int n = 1; while (points >= PointsFor(n + 1)) n++; return n; } }
        /// The level that unlocks an outfit. Everything but the five earned hats is free.
        public static int Needs(Outfit o) { return Array.IndexOf(Hats, o) + 2; }
        public bool Has(Outfit o) { return Array.IndexOf(Hats, o) < 0 || Level >= Needs(o); }

        static string Name(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        static string Sum(int tasks, int seconds)
        {
            int min = seconds / 60;
            return tasks + (tasks == 1 ? " task" : " tasks") + (min < 1 ? "" : min < 60 ? ", " + min + "m" : ", " + min / 60 + "h" + (min % 60 > 0 ? " " + min % 60 + "m" : ""));
        }
        void NewDay(DateTime local)
        {
            if (day == Name(local)) return;
            if (tasks > 0) recap = (day == Name(local.AddDays(-1)) ? "yesterday: " : "last time: ") + Sum(tasks, seconds);
            day = Name(local); tasks = seconds = snacks = 0;
        }
        void Earn(int n) { int was = Level; points = Math.Min(Most, points + n); if (Level > was) risen = Level; }

        public void Task(int took, DateTime local)
        {
            NewDay(local); tasks++; seconds = Math.Min(Most, seconds + took);
            if (took >= 60) Earn(10);
            Save();
        }
        public void Snack(int f, DateTime local)
        {
            NewDay(local);
            if (snacks < SnacksThatCount) { snacks++; Earn(2); Save(); Speak("yum! +2", f, 40); } else Speak("so full!", f, 40);
        }

        void Speak(string s, int f, int frames) { say = s; sayUntil = f + frames; }
        /// Words that replace the status label for a moment, or "".
        public string Say(int f) { return f < sayUntil ? say : ""; }

        /// Call every frame. Counts finished tasks, then shows a level-up or the recap once Kepit is free. True when a level-up begins.
        public bool Step(List<int> finished, Mood real, bool free, Fun fun, int f, DateTime local)
        {
            foreach (int took in finished) Task(took, local);
            if (!free || real == Mood.NeedsYou || f < sayUntil) return false;
            if (risen > 0)
            {
                int i = risen - 2; Wear = i < Hats.Length ? Hats[i] : Hats[Hats.Length - 1];
                Speak("level " + risen + (i < Hats.Length ? "! " + HatNames[i].ToLowerInvariant() : "!"), f, 55); fun.Start(Mood.LevelUp, f, 55); risen = 0; return true;
            }
            if (real == Mood.Idle || real == Mood.Sleep || real == Mood.Done) return false;
            if (day != "" && day != Name(local)) { NewDay(local); Save(); } // the first work of a new day
            if (recap != null) { Speak(recap, f, 70); recap = null; }
            return false;
        }

        /// Lines for the menu.
        public string[] Lines(DateTime local)
        {
            int next = Level + 1; bool today = day == Name(local); List<string> l = new List<string>();
            l.Add(points + " points, " + (PointsFor(next) - points) + " to level " + next);
            l.Add(next - 2 < Hats.Length ? "Next hat: " + HatNames[next - 2] : "Every hat unlocked!");
            l.Add("Today: " + (today ? Sum(tasks, seconds) : "0 tasks"));
            l.Add("Snacks that count today: " + (today ? snacks : 0) + " of " + SnacksThatCount);
            return l.ToArray();
        }
    }
}
