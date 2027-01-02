using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
#if CROSS
using System.Text.Json;
#else
using System.Web.Script.Serialization;
#endif

namespace Kepit
{
    public enum Mood { Idle, Sleep, Thinking, Typing, Hammer, Search, NeedsYou, Done, Drag, Poke, Walk, Sorting, Surf, Cook, Snack, Dizzy, Yawn, LevelUp }

    /// Read-only watcher over Claude Code's local session logs. Only the event kind,
    /// tool name, time and whether a command is a build are used; nothing is sent anywhere.
    public class Monitor
    {
        class Track { public long Length = -1; public Mood Mood = Mood.Idle; public DateTime At = DateTime.MinValue, Cheer = DateTime.MinValue, Packed = DateTime.MinValue, Start = DateTime.MinValue; public bool Side; public string Project = "";
            public string Cwd = "", Named = ""; public bool Resting = true, Typed, Stopped; public long Next; public DateTime Last = DateTime.MinValue, StoppedAt = DateTime.MinValue; public double Work; public Mood Doing;
            public List<KeyValuePair<string, Mood>> Open = new List<KeyValuePair<string, Mood>>(); } // tools without a result yet, oldest first

        readonly string root;
        readonly Dictionary<string, Track> tracks = new Dictionary<string, Track>();
        readonly object gate = new object();
        Mood mood = Mood.Idle; string note = ""; int babies;
        DateTime lastActivity = DateTime.UtcNow;
        Thread thread;

        readonly DateTime from; readonly HashSet<long> counted = new HashSet<long>(); List<int> finished = new List<int>();
        public Monitor(string root) : this(root, DateTime.UtcNow) { }
        public Monitor(string root, DateTime from) { this.root = root; this.from = from; }

        /// Tasks that finished since the last call, as seconds of work. Those from before Kepit started don't count.
        public List<int> Finished() { lock (gate) { List<int> l = finished; finished = new List<int>(); return l; } }

        public static string DefaultRoot()
        {
            string cfg = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
            if (string.IsNullOrEmpty(cfg))
                cfg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
            return Path.Combine(cfg, "projects");
        }

        /// The current mood, a note for the label (time taken, project name) and how many subagents are busy.
        public Mood Look(out string note, out int babies) { lock (gate) { note = this.note; babies = this.babies; return mood; } }

        public void Start()
        {
            thread = new Thread(delegate()
            {
                while (true)
                {
                    try { Scan(DateTime.UtcNow); } catch (Exception) { /* a log vanished or is locked: retry next pass */ }
                    Thread.Sleep(1000);
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        public Mood Scan(DateTime now)
        {
            HashSet<string> seen = new HashSet<string>();
            if (Directory.Exists(root))
            {
                List<FileInfo> logs = new List<FileInfo>(); FindLogs(new DirectoryInfo(root), logs);
                foreach (FileInfo fi in logs)
                {
                    if (now - fi.LastWriteTimeUtc > TimeSpan.FromMinutes(40)) continue;
                    seen.Add(fi.FullName);
                    Track t;
                    if (!tracks.TryGetValue(fi.FullName, out t)) { t = new Track(); tracks[fi.FullName] = t; }
                    try
                    {
                        if (t.Length == fi.Length) continue;
                        DateTime before = t.At;
                        Follow(fi, t); ReadTail(fi, t); t.Length = fi.Length;
                        if (t.Cwd != t.Named) { t.Project = ProjectName(t.Cwd); t.Named = t.Cwd; }
                        if (t.Mood == Mood.Done && !t.Side && t.At != before && (now - t.At).TotalSeconds < 10) t.Cheer = now;
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            // Forget logs that are old or deleted, so they can't hold a mood.
            foreach (string gone in new List<string>(tracks.Keys)) if (!seen.Contains(gone)) tracks.Remove(gone);

            Mood best = Mood.Idle; Track win = null; int bestRank = 0, busy = 0, sessions = 0; DateTime bestAt = DateTime.MinValue, newest = DateTime.MinValue;
            foreach (KeyValuePair<string, Track> p in tracks)
            {
                Track t = p.Value, parent = t.Side ? Parent(p.Key) : null;
                if (t.At > newest) newest = t.At;
                // Interrupting a session stops its subagents too, unless one logs something afterwards.
                Mood m = parent != null && t.At <= parent.StoppedAt ? Mood.Idle : Effective(t, now);
                if (!t.Side) sessions++; else if (m != Mood.Idle) busy++;
                int rank = m == Mood.NeedsYou ? 3 : m == Mood.Idle ? 0 : m == Mood.Done ? 1 : 2;
                if (rank > bestRank || (rank == bestRank && t.At > bestAt)) { best = m; bestRank = rank; bestAt = t.At; win = t; }
            }
            // Claude Code logs compacting only once it is over, so sort papers for 8 seconds from then.
            if (bestRank < 3)
                foreach (Track t in tracks.Values)
                    if ((now - t.Packed).TotalSeconds < 8) { best = Mood.Sorting; bestRank = 2; win = t; }
            // One session finished while another works: celebrate for 3 seconds, then back to work.
            if (bestRank == 2)
                foreach (Track t in tracks.Values)
                    if (t.Mood == Mood.Done && (now - t.Cheer).TotalSeconds < 3) { best = Mood.Done; win = t; }
            string say = win == null ? "" : Note(best, win, sessions, now);
            lock (gate)
            {
                note = say; babies = busy;
                if (newest > lastActivity) lastActivity = newest;
                if (best != Mood.Idle) lastActivity = now;
                mood = best == Mood.Idle && now - lastActivity > TimeSpan.FromMinutes(5) ? Mood.Sleep : best;
                return mood;
            }
        }

        /// "needs you!" and "all done!" name the project when several sessions are open. Times show from one minute.
        string Note(Mood m, Track t, int sessions, DateTime now)
        {
            if (m == Mood.Sorting) return "";
            if (t.Side) // a subagent: use the clock and project of the session it works for
                foreach (KeyValuePair<string, Track> p in tracks)
                    if (p.Value == t)
                    {
                        Track parent = Parent(p.Key);
                        if (parent != null && parent.Mood != Mood.Done && parent.Mood != Mood.Idle) t = parent;
                        break;
                    }
            string name = (m == Mood.NeedsYou || m == Mood.Done) && sessions > 1 && t.Project != "" ? " \u00b7 " + t.Project : "";
            if (m == Mood.NeedsYou || t.Start == DateTime.MinValue) return name;
            int min = (int)((m == Mood.Done ? t.At : now) - t.Start).TotalMinutes;
            string time = min < 1 ? "" : min < 60 ? min + "m" : min / 60 + "h" + (min % 60 > 0 ? " " + min % 60 + "m" : "");
            return time == "" ? name : (m == Mood.Done ? " " : " \u00b7 ") + time + name;
        }

        /// The session a subagent's log belongs to, or null.
        Track Parent(string path)
        {
            int cut = path.IndexOf(Subagents, StringComparison.Ordinal); Track t;
            return cut > 0 && tracks.TryGetValue(path.Substring(0, cut) + ".jsonl", out t) ? t : null;
        }

        /// Names the Git repository around a folder, since Claude often moves into a subfolder. Otherwise the folder itself.
        static string ProjectName(string cwd)
        {
            string near = null;
            try
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (Path.IsPathRooted(cwd))
                    for (DirectoryInfo d = new DirectoryInfo(cwd); d != null && !string.Equals(d.FullName, home, Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal); d = d.Parent)
                    {
                        string git = Path.Combine(d.FullName, ".git");
                        if (Directory.Exists(git)) return d.Name;
                        if (near == null && File.Exists(git)) near = d.Name; // a worktree: prefer the repository if it is further up
                    }
            }
            catch (Exception) { /* not a path on this machine */ }
            if (near != null) return near;
            string[] parts = cwd.TrimEnd('/', '\\').Split('/', '\\'); return parts[parts.Length - 1];
        }

        /// Collects logs one folder at a time, so a folder that can't be opened doesn't hide the rest.
        static void FindLogs(DirectoryInfo dir, List<FileInfo> found)
        {
            try
            {
                found.AddRange(dir.GetFiles("*.jsonl"));
                foreach (DirectoryInfo d in dir.GetDirectories()) FindLogs(d, found);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static readonly string Subagents = Path.DirectorySeparatorChar + "subagents" + Path.DirectorySeparatorChar;

        static Mood Effective(Track t, DateTime now)
        {
            double age = (now - t.At).TotalSeconds;
            switch (t.Mood)
            {
                case Mood.Done: return !t.Side && age < 10 ? Mood.Done : Mood.Idle;
                case Mood.NeedsYou: return age < 1800 ? Mood.NeedsYou : Mood.Idle;
                case Mood.Thinking: return age < 300 ? Mood.Thinking : Mood.Idle;
                // File edits are near-instant, so a long-pending one is most likely an approval prompt.
                case Mood.Typing: return age < 25 ? Mood.Typing : age < 1800 ? Mood.NeedsYou : Mood.Idle;
                // Long commands log nothing until they finish. Logs this old are dropped anyway.
                case Mood.Hammer: case Mood.Search: case Mood.Surf:
                case Mood.Cook: return age < 2400 ? t.Mood : Mood.Idle;
            }
            return Mood.Idle;
        }

        static string Tail(FileInfo fi, long size, out bool whole)
        {
            using (FileStream fs = new FileStream(fi.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long start = Math.Max(0, fs.Length - size);
                whole = start == 0;
                fs.Seek(start, SeekOrigin.Begin);
                byte[] buf = new byte[fs.Length - start];
                int n = 0, r;
                while (n < buf.Length && (r = fs.Read(buf, n, buf.Length - n)) > 0) n += r;
                return Encoding.UTF8.GetString(buf, 0, n);
            }
        }

        /// Reads every whole line added since the last pass, up to 4 MB. ReadTail sees only the newest event, which misses
        /// where a task began, a task that ended just before another, and the compacting marker (a few hundred KB of context follows it).
        void Follow(FileInfo fi, Track t)
        {
            bool side = fi.FullName.Contains(Subagents); const string mark = "\"compact_boundary\""; const int most = 4 * 1024 * 1024;
            string text; bool cut;
            using (FileStream fs = new FileStream(fi.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (fs.Length < t.Next) { t.Next = 0; t.Resting = true; t.Open.Clear(); } // rewritten
                long start = Math.Max(t.Next, fs.Length - most);
                cut = start > t.Next;
                fs.Seek(start, SeekOrigin.Begin);
                byte[] buf = new byte[fs.Length - start];
                int n = 0, r;
                while (n < buf.Length && (r = fs.Read(buf, n, buf.Length - n)) > 0) n += r;
                while (n > 0 && buf[n - 1] != (byte)'\n') n--; // leave a half-written line for next time
                if (n == 0) return;
                text = Encoding.UTF8.GetString(buf, 0, n); t.Next = start + n;
            }
            string[] lines = text.Split('\n'); Track step = new Track(); step.Open = t.Open;
            for (int i = cut ? 1 : 0; i < lines.Length; i++)
            {
                if (lines[i].IndexOf(mark, StringComparison.Ordinal) >= 0)
                {
                    IDictionary<string, object> o = null; DateTime at;
                    try { o = Parse(lines[i]) as IDictionary<string, object>; } catch (Exception) { /* not a whole line */ }
                    if (Get(o, "type") as string == "system" && Get(o, "subtype") as string == "compact_boundary" && When(o, out at) && at > t.Packed) t.Packed = at;
                }
                if (!Classify(lines[i], step)) continue;
                bool rest = step.Mood == Mood.Done || step.Mood == Mood.Idle;
                if (!t.Resting)
                {
                    // Time spent waiting for you isn't work. A long gap after a file edit is an approval prompt, as in Effective.
                    double gap = Math.Max(0, (step.At - t.Last).TotalSeconds);
                    t.Work += t.Doing == Mood.NeedsYou ? 0 : Math.Min(gap, t.Doing == Mood.Typing ? 25 : 2400);
                    // Logs can be read again or copied into a new session, so each ending counts once, by its time.
                    if (step.Mood == Mood.Done && !side && !step.Side && step.At > from && counted.Add(step.At.Ticks)) lock (gate) finished.Add((int)t.Work);
                }
                // A task starts after a rest, or when someone types again after a long silence.
                if (!rest && (t.Resting || (step.Typed && step.At - t.Last > TimeSpan.FromMinutes(30)))) { t.Start = step.At; t.Work = 0; }
                if (step.Stopped) t.StoppedAt = step.At;
                t.Resting = rest; t.Last = step.At; t.Doing = step.Mood;
            }
        }

        static bool When(IDictionary<string, object> o, out DateTime at)
        {
            return DateTime.TryParse(Get(o, "timestamp") as string, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out at);
        }

        static void ReadTail(FileInfo fi, Track t)
        {
            foreach (int size in new int[] { 128 * 1024, 4 * 1024 * 1024 })
            {
                bool whole; string text = Tail(fi, size, out whole);
                string[] lines = text.Split('\n');
                for (int i = lines.Length - 1; i >= (whole ? 0 : 1); i--)
                    if (Classify(lines[i], t))
                    {
                        if (fi.FullName.Contains(Subagents)) t.Side = true;
                        // A subagent's last step hands its report back, and is followed only by a receipt.
                        for (int k = i; t.Side && k >= Math.Max(0, i - 3); k--)
                            if (lines[k].IndexOf("\"type\":\"assistant\"", StringComparison.Ordinal) >= 0) { if (lines[k].IndexOf("\"name\":\"SubagentHandback\"", StringComparison.Ordinal) >= 0) t.Mood = Mood.Done; break; }
                        return;
                    }
                if (whole) return;
            }
        }

        static object Get(IDictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) ? v : null; }

#if CROSS
        static object Parse(string line) { using (JsonDocument d = JsonDocument.Parse(line)) return Plain(d.RootElement); }
        static object Plain(JsonElement e)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Object:
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    foreach (JsonProperty p in e.EnumerateObject()) d[p.Name] = Plain(p.Value);
                    return d;
                case JsonValueKind.Array:
                    List<object> l = new List<object>(); foreach (JsonElement x in e.EnumerateArray()) l.Add(Plain(x));
                    return l.ToArray();
                case JsonValueKind.String: return e.GetString();
                case JsonValueKind.True: return true;
                case JsonValueKind.False: return false;
            }
            return null; // numbers are never used
        }
#else
        static object Parse(string line)
        {
            JavaScriptSerializer js = new JavaScriptSerializer(); js.MaxJsonLength = int.MaxValue;
            return js.DeserializeObject(line);
        }
#endif

        static bool Classify(string line, Track t)
        {
            if (line.IndexOf("\"type\":\"assistant\"", StringComparison.Ordinal) < 0 &&
                line.IndexOf("\"type\":\"user\"", StringComparison.Ordinal) < 0) return false;
            IDictionary<string, object> o;
            try
            {
                o = Parse(line) as IDictionary<string, object>;
            }
            catch (Exception) { return false; } // half-written line
            string type = Get(o, "type") as string;
            if (type != "assistant" && type != "user") return false;
            if (true.Equals(Get(o, "isMeta")) || true.Equals(Get(o, "isCompactSummary"))) return false; // not typed by anyone
            DateTime at;
            if (!When(o, out at)) return false;

            IDictionary<string, object> msg = Get(o, "message") as IDictionary<string, object>;
            object content = Get(msg, "content");
            string kind = "text", name = "", command = "", body = content as string ?? "";
            IEnumerable blocks = content as object[];
            if (blocks != null)
                foreach (object b in blocks)
                {
                    IDictionary<string, object> d = b as IDictionary<string, object>;
                    kind = Get(d, "type") as string ?? "";
                    if (kind == "tool_use") { name = Get(d, "name") as string ?? ""; command = Get(Get(d, "input") as IDictionary<string, object>, "command") as string ?? ""; }
                    string id = Get(d, kind == "tool_use" ? "id" : "tool_use_id") as string;
                    if (id != null) t.Open.RemoveAll(delegate(KeyValuePair<string, Mood> x) { return x.Key == id; });
                    if (id != null && kind == "tool_use") t.Open.Add(new KeyValuePair<string, Mood>(id, ForTool(name, command)));
                    if (kind == "text") body = Get(d, "text") as string ?? "";
                }

            Mood m;
            if (type == "user")
                m = body.StartsWith("[Request interrupted") || body.StartsWith("<local-command") || body.StartsWith("<command-name>") ? Mood.Idle : Mood.Thinking; // a skill starts with <command-message> and gives Claude work
            else if (true.Equals(Get(o, "isApiErrorMessage")) || Get(msg, "model") as string == "<synthetic>") m = Mood.Idle; // an error or filler from Claude Code, not a finished task
            else if (kind == "tool_use") m = ForTool(name, command);
            else if (kind == "text")
            {
                string stop = Get(msg, "stop_reason") as string;
                m = stop == null || stop == "tool_use" ? Mood.Thinking : Mood.Done;
            }
            else m = Mood.Thinking;
            string cwd = Get(o, "cwd") as string;
            if (!string.IsNullOrEmpty(cwd)) t.Cwd = cwd;
            t.Typed = type == "user" && kind == "text"; t.Stopped = t.Typed && body.StartsWith("[Request interrupted", StringComparison.Ordinal);
            // Claude can run several tools at once, and runs edits in turn, so show the oldest one left. A question always comes first.
            if (t.Typed || m == Mood.Done || m == Mood.Idle) t.Open.Clear();
            else if (t.Open.Count > 0) m = t.Open.Exists(delegate(KeyValuePair<string, Mood> x) { return x.Value == Mood.NeedsYou; }) ? Mood.NeedsYou : t.Open[0].Value;
            t.Mood = m; t.At = at; t.Side = true.Equals(Get(o, "isSidechain"));
            return true;
        }

        /// A build tool at the start of a command, so that "echo make" or a commit message doesn't count.
        static readonly Regex Build = new Regex(@"(?:^|[;&|(\r\n])\s*(?:(?:bash|sh|pwsh|python3?|cmd(?:\.exe)?\s+/c)\s+)?[""']?(?:[^\s""';&|]*[\\/])?(?:"
            + @"(?:npm|pnpm|yarn|bun)(?:\s+run)?\s+build\b|(?:npx\s+)?(?:dotnet|cargo|go|docker|docker\s+compose|swift|flutter|next|vite)\s+(?:build|publish)\b|cmake\s+--build\b"
            + @"|(?:npx\s+)?(?:msbuild|xcodebuild|gradlew?|mvnw?|ninja|csc|tsc|webpack|pyinstaller)(?:\.\w+)?(?=[""'\s;&|]|$)|make(?:\s+-.*|\s+[\w-]+)?\s*(?:$|[;&|\r\n])|build\.(?:cmd|bat|sh|ps1|py)\b)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static Mood ForTool(string n, string command)
        {
            switch (n)
            {
                case "AskUserQuestion": case "ExitPlanMode": return Mood.NeedsYou;
                case "Edit": case "Write": case "NotebookEdit": case "MultiEdit": return Mood.Typing;
                case "Read": case "Grep": case "Glob": case "ToolSearch": return Mood.Search;
                case "WebSearch": case "WebFetch": return Mood.Surf;
                case "Bash": case "PowerShell": return Build.IsMatch(command.Length > 4000 ? command.Substring(0, 4000) : command) ? Mood.Cook : Mood.Hammer;
            }
            string l = n.ToLowerInvariant();
            if (l.Contains("search") || l.Contains("read") || l.Contains("list") || l.Contains("fetch")) return Mood.Search;
            return Mood.Hammer;
        }
    }
}
