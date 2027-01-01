using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.Themes.Fluent;

namespace Kepit
{
    public class PetView : Control
    {
        public Mood Mood; public Outfit Outfit; public int Frame, LookX, LookY; public double Px = 3; public bool Label = true; public string Note = "", Say = "";
        public int Babies { set { crab.Babies = value; } }
        public int Since { set { crab.Since = value; } }
        readonly Crab crab = new Crab();
        public PetView() { RenderOptions.SetEdgeMode(this, EdgeMode.Aliased); }
        public void Resize(double px) { Px = px; Width = Crab.W * px; Height = Crab.H * px + 20; InvalidateVisual(); }

        int drawn;
        /// Redraws only if the picture has changed. Mood also decides the status text.
        public void Refresh()
        {
            int now = HashCode.Combine(crab.Signature(Mood, Outfit, Frame, LookX, LookY), Mood, Label, Note, Say);
            if (now != drawn) { drawn = now; InvalidateVisual(); }
        }

        public static string Text(Mood m)
        {
            switch (m)
            {
                case Mood.Thinking: return "thinking...";
                case Mood.Typing: return "typing code";
                case Mood.Hammer: return "running stuff";
                case Mood.Search: return "looking around";
                case Mood.NeedsYou: return "needs you!";
                case Mood.Done: return "all done!";
                case Mood.Sleep: return "sleeping";
                case Mood.Sorting: return "tidying up";
                case Mood.Surf: return "surfing the web";
                case Mood.Cook: return "cooking a build";
                case Mood.Snack: return "yum!";
                case Mood.Dizzy: return "whoa...";
                case Mood.Yawn: return "so late...";
                case Mood.LevelUp: return "level up!";
            }
            return "";
        }

        public override void Render(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size)); // so the whole pet can be grabbed
            crab.Draw(dc, Px, Mood, Outfit, Frame, LookX, LookY);
            string t = Text(Mood); if (t != "") t += Note; if (Say != "") t = Say;
            if (!Label || t == "") return;
            FormattedText ft = new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("fonts:Inter#Inter", FontStyle.Normal, FontWeight.SemiBold), 11, Brushes.White) { MaxTextWidth = 64 * Px - 16, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            double cx = 32 * Px, y = Crab.H * Px - 4 * Px + 3;
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(225, 23, 52, 61)), null, new Rect(cx - ft.Width / 2 - 8, y, ft.Width + 16, ft.Height + 5), 9, 9);
            dc.DrawText(ft, new Point(cx - ft.Width / 2, y + 2));
        }
    }

    public class Settings
    {
        public readonly string Dir; readonly string path; readonly Dictionary<string, string> v = new Dictionary<string, string>();
        public Settings()
        {
            Dir = Environment.GetEnvironmentVariable("KEPIT_HOME");
            if (string.IsNullOrEmpty(Dir)) Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "Kepit");
            Directory.CreateDirectory(Dir); path = Path.Combine(Dir, "settings.txt");
            if (File.Exists(path)) foreach (string l in File.ReadAllLines(path)) { int i = l.IndexOf('='); if (i > 0) v[l.Substring(0, i)] = l.Substring(i + 1); }
        }
        public string Get(string k, string d) { string r; return v.TryGetValue(k, out r) ? r : d; }
        public int Num(string k, int d) { int r; return int.TryParse(Get(k, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out r) ? r : d; }
        public void Set(string k, object o)
        {
            v[k] = Convert.ToString(o, CultureInfo.InvariantCulture);
            List<string> l = new List<string>(); foreach (KeyValuePair<string, string> p in v) l.Add(p.Key + "=" + p.Value);
            try { File.WriteAllLines(path, l); } catch (Exception) { /* read-only folder: settings just won't persist */ }
        }
    }

    /// Start at login: a LaunchAgent on macOS, an autostart entry on Linux.
    public static class AutoStart
    {
        static string Home { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        static string FilePath
        {
            get
            {
                if (OperatingSystem.IsMacOS()) return Path.Combine(Home, "Library", "LaunchAgents", "io.github.rvila0324.kepit.plist");
                string cfg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"); if (string.IsNullOrEmpty(cfg)) cfg = Path.Combine(Home, ".config");
                return Path.Combine(cfg, "autostart", "kepit.desktop");
            }
        }
        public static bool Supported { get { return OperatingSystem.IsMacOS() || OperatingSystem.IsLinux(); } }
        public static bool On { get { return File.Exists(FilePath); } }
        public static string Entry(bool mac, string exe)
        {
            if (mac)
                return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n<plist version=\"1.0\"><dict>\n<key>Label</key><string>io.github.rvila0324.kepit</string>\n<key>ProgramArguments</key><array><string>" + SecurityElement.Escape(exe) + "</string></array>\n<key>RunAtLoad</key><true/>\n</dict></plist>\n";
            string q = exe.Replace("\\", "\\\\\\\\").Replace("\"", "\\\\\"").Replace("`", "\\\\`").Replace("$", "\\\\$").Replace("%", "%%");
            return "[Desktop Entry]\nType=Application\nName=Kepit\nComment=Desktop crab\nExec=\"" + q + "\"\nTerminal=false\n";
        }
        /// The program a login entry starts, or null if it isn't one Kepit wrote. The reverse of Entry.
        public static string Target(bool mac, string entry)
        {
            Match m = Regex.Match(entry, mac ? "<key>ProgramArguments</key><array><string>(.*?)</string></array>" : "^Exec=\"(.*)\"$", RegexOptions.Multiline);
            if (!m.Success) return null;
            if (mac) return WebUtility.HtmlDecode(m.Groups[1].Value);
            return Regex.Replace(m.Groups[1].Value, @"\\\\\\\\|\\\\([""`$])|%%", delegate(Match x) { return x.Groups[1].Success ? x.Groups[1].Value : x.Value == "%%" ? "%" : "\\"; });
        }
        /// If Kepit was moved, point the login entry at this copy. An entry that still works is left alone.
        public static void Repair()
        {
            try
            {
                if (!Supported || !On) return;
                string exe = Target(OperatingSystem.IsMacOS(), File.ReadAllText(FilePath));
                if (exe != null && !File.Exists(exe)) Set(true);
            }
            catch (Exception) { /* folder not readable or writable */ }
        }
        public static void Set(bool on)
        {
            if (!on) { File.Delete(FilePath); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)); File.WriteAllText(FilePath, Entry(OperatingSystem.IsMacOS(), Environment.ProcessPath));
        }
    }

    public class PetWindow : Window
    {
        readonly PetView view = new PetView();
        readonly Monitor monitor = new Monitor(Monitor.DefaultRoot());
        readonly Settings cfg; readonly Random rnd = new Random();
        Outfit outfit; bool pressed, dragging, wander, settle, sounds; PixelPoint grab, start, spot;
        int walkLeft, walkDir = 1, nextWalk = 200, babyUntil; readonly Fun fun = new Fun(); readonly Tally tally; Mood heard = Mood.Idle; DateTime hideUntil = DateTime.MinValue;
        public int Frames { get { return view.Frame; } }

        public PetWindow(Settings cfg)
        {
            this.cfg = cfg; tally = new Tally(cfg.Dir);
            Title = "Kepit"; WindowDecorations = WindowDecorations.None; CanResize = false; ShowInTaskbar = false; ShowActivated = false;
            TransparencyLevelHint = new WindowTransparencyLevel[] { WindowTransparencyLevel.Transparent }; Background = Brushes.Transparent;
            SizeToContent = SizeToContent.WidthAndHeight; WindowStartupLocation = WindowStartupLocation.Manual; Icon = Program.MakeIcon(64);
            Topmost = cfg.Get("topmost", "1") == "1"; wander = cfg.Get("wander", "0") == "1"; view.Label = cfg.Get("label", "1") == "1"; sounds = cfg.Get("sounds", "0") == "1";
            if (!Enum.TryParse(cfg.Get("outfit", "Auto"), out outfit)) outfit = Outfit.Auto;
            view.Resize(Math.Max(2, Math.Min(5, cfg.Num("size", 3)))); Content = view;
            bool firstRun = cfg.Get("x", "") == "";
            Place(new PixelPoint(cfg.Num("x", 0), cfg.Num("y", 0)));
            Opened += delegate { if (firstRun || Screens.ScreenFromPoint(Middle()) == null) Home(); firstRun = false; }; // also runs after hiding
            // A window manager may refuse a move that would put the old, larger window off the screen, so ask again once it has shrunk.
            Resized += delegate { if (settle) { settle = false; Place(spot); } };
            view.PointerPressed += Down; view.PointerMoved += Move; view.PointerReleased += Up;
            view.PointerCaptureLost += delegate { if (pressed) EndDrag(); }; // interrupted: no release event is coming
            view.PointerExited += delegate { view.LookX = view.LookY = 0; };
            monitor.Start();
            DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render); timer.Interval = TimeSpan.FromMilliseconds(110); timer.Tick += delegate { Tick(); }; timer.Start();
        }

        // Window positions are pixels on Windows and Linux but points on macOS; DesktopScaling covers both.
        int Wide { get { return (int)(view.Width * DesktopScaling); } }
        int High { get { return (int)(view.Height * DesktopScaling); } }
        PixelPoint Middle() { return new PixelPoint(Position.X + Wide / 2, Position.Y + High / 2); }
        public void Home()
        {
            Avalonia.Platform.Screen s = Main(); if (s == null) return;
            Place(new PixelPoint(s.WorkingArea.Right - Wide - 24, s.WorkingArea.Bottom - High)); SavePos();
        }
        // On X11, Position keeps its old value until the window manager confirms the move, so remember and save the target instead.
        void Place(PixelPoint p) { spot = p; Position = p; }
        void SavePos() { cfg.Set("x", spot.X); cfg.Set("y", spot.Y); }
        /// Grows or shrinks around the feet, staying on the screen.
        void ChangeSize(int px)
        {
            int w = Wide, h = High; PixelPoint p = Position; Avalonia.Platform.Screen s = Screens.ScreenFromPoint(Middle());
            view.Resize(px); cfg.Set("size", px);
            int x = p.X + (w - Wide) / 2, y = p.Y + h - High;
            if (s != null) { x = Math.Max(s.WorkingArea.X, Math.Min(x, s.WorkingArea.Right - Wide)); y = Math.Max(s.WorkingArea.Y, Math.Min(y, s.WorkingArea.Bottom - High)); }
            Place(new PixelPoint(x, y)); SavePos(); settle = true;
        }

        public void HideForAnHour() { hideUntil = DateTime.UtcNow.AddHours(1); Rest(true); }
        /// A hidden Kepit returns to where it was. One that is already showing must be lost, so it goes to the corner.
        public void BringBack()
        {
            bool hidden = !IsVisible; hideUntil = DateTime.MinValue; Rest(false);
            if (!hidden) Home(); // Rest also does this if its screen went away
        }
        Avalonia.Platform.Screen Main() { return Screens.Primary ?? (Screens.All.Count > 0 ? Screens.All[0] : null); } // some Linux desktops have no primary screen
        public PixelPoint MoveAway() { PixelRect a = Main().WorkingArea; Place(new PixelPoint(a.X + 120, a.Y + 90)); return spot; } // for the automated check
        void Rest(bool hide)
        {
            if (hide && IsVisible) { File.Delete(Program.WakeFile); Hide(); }
            else if (!hide && !IsVisible)
            {
                PixelPoint p = spot;
                // X11 window managers forget these when a window hides, so set them again before it returns.
                if (OperatingSystem.IsLinux()) { bool top = Topmost; Topmost = !top; Topmost = top; ShowInTaskbar = true; ShowInTaskbar = false; }
                Show(); Place(p); // a window manager may put a returning window elsewhere
                if (Screens.ScreenFromPoint(new PixelPoint(p.X + Wide / 2, p.Y + High / 2)) == null) Home(); // its screen went away
            }
        }

        void Play(string name)
        {
            if (name == null || !sounds || !IsVisible) return;
            System.Threading.Tasks.Task.Run(delegate
            {
                try
                {
                    string wav = Path.Combine(cfg.Dir, name + ".wav"); if (!File.Exists(wav)) File.WriteAllBytes(wav, Sounds.Wav(name));
                    if (OperatingSystem.IsMacOS()) Run("afplay", wav);
                    else if (OperatingSystem.IsLinux() && !Run("pw-play", wav) && !Run("paplay", wav)) Run("aplay", "-q", wav);
                }
                catch (Exception) { /* folder not writable */ }
            });
        }

        void Tick()
        {
            int f = ++view.Frame; string note; int babies; Mood m = monitor.Look(out note, out babies), real = m;
            if (!IsVisible && f % 9 == 0 && File.Exists(Program.WakeFile)) hideUntil = DateTime.MinValue; // Kepit was opened again
            if (!pressed) Rest(DateTime.UtcNow < hideUntil);
            bool up = tally.Step(monitor.Finished(), real, IsVisible && !dragging, fun, f, DateTime.Now);
            Play(up ? "level" : Sounds.For(heard, real)); heard = real; view.Say = real == Mood.NeedsYou ? "" : tally.Say(f);
            if (dragging) { m = Mood.Drag; fun.Shake(spot.X / DesktopScaling, f); } else m = fun.Mix(real, f, DateTime.Now);
            if (m == Mood.Idle && wander)
            {
                if (walkLeft == 0 && f > nextWalk) { walkLeft = rnd.Next(20, 70); walkDir = rnd.Next(2) == 0 ? -1 : 1; }
                Avalonia.Platform.Screen s = Screens.ScreenFromPoint(Middle());
                if (walkLeft > 0 && s != null)
                {
                    int x = Position.X + walkDir * (int)(view.Px * DesktopScaling);
                    if (x < s.WorkingArea.X || x + Wide > s.WorkingArea.Right) walkDir = -walkDir; else Place(new PixelPoint(x, Position.Y));
                    if (--walkLeft == 0) { nextWalk = f + rnd.Next(80, 300); SavePos(); }
                    m = Mood.Walk;
                }
            }
            view.Note = m == real ? note : ""; view.Babies = f < babyUntil ? 3 : babies; view.Since = fun.Since;
            view.Mood = m; view.Outfit = m == Mood.LevelUp && tally.Wear != Outfit.None ? tally.Wear : outfit == Outfit.Auto || !tally.Has(outfit) ? Crab.ForDate(DateTime.Today) : outfit;
            view.Refresh();
        }

        void Down(object sender, PointerPressedEventArgs e)
        {
            PointerPointProperties p = e.GetCurrentPoint(view).Properties;
            if (p.IsRightButtonPressed) { ContextMenu m = BuildMenu(); m.Open(view); return; }
            if (!p.IsLeftButtonPressed) return;
            if (e.ClickCount == 2) { OpenClaude(); return; }
            pressed = true; start = Position; grab = view.PointToScreen(e.GetPosition(view)); e.Pointer.Capture(view);
        }
        void Move(object sender, PointerEventArgs e)
        {
            Point p = e.GetPosition(view);
            view.LookX = Math.Sign((int)((p.X - 32 * view.Px) / 20)); view.LookY = Math.Sign((int)((p.Y - 38 * view.Px) / 20));
            if (!pressed) return;
            PixelPoint now = view.PointToScreen(p); int dx = now.X - grab.X, dy = now.Y - grab.Y;
            if (!dragging && Math.Abs(dx) + Math.Abs(dy) < 5) return;
            if (!dragging) fun.Grab(start.X / DesktopScaling);
            dragging = true; settle = false; Place(new PixelPoint(start.X + dx, start.Y + dy));
        }
        void Up(object sender, PointerReleasedEventArgs e)
        {
            if (!pressed) return;
            if (!dragging) fun.Start(Mood.Poke, view.Frame, 14);
            EndDrag(); e.Pointer.Capture(null);
        }
        void EndDrag() { pressed = false; if (dragging) { dragging = false; SavePos(); fun.Drop(view.Frame); } }

        static bool Run(string file, params string[] args)
        {
            try
            {
                // Discard messages through the shell. A pipe would close under an app that is still starting, and break its logging.
                ProcessStartInfo i = new ProcessStartInfo("/bin/sh"); i.UseShellExecute = false;
                i.ArgumentList.Add("-c"); i.ArgumentList.Add("exec \"$0\" \"$@\" >/dev/null 2>&1"); i.ArgumentList.Add(file); foreach (string a in args) i.ArgumentList.Add(a);
                using (Process p = Process.Start(i)) return p.WaitForExit(4000) && p.ExitCode == 0;
            }
            catch (Exception) { return false; }
        }
        public static void OpenClaude()
        {
            System.Threading.Tasks.Task.Run(delegate
            {
                if (OperatingSystem.IsMacOS()) { if (!Run("open", "-a", "Claude")) Run("open", "https://claude.ai"); }
                else if (OperatingSystem.IsLinux()) { if (!Run("gtk-launch", "com.anthropic.Claude") && !Run("gtk-launch", "claude-desktop")) Run("xdg-open", "https://claude.ai"); }
                else try { Process.Start(new ProcessStartInfo("https://claude.ai") { UseShellExecute = true }); } catch (Exception) { /* no browser */ }
            });
        }

        MenuItem Item(string text, bool on, Action act)
        {
            MenuItem i = new MenuItem(); i.Header = text; if (on) { i.ToggleType = MenuItemToggleType.CheckBox; i.IsChecked = true; }
            i.Click += delegate { act(); }; return i;
        }

        MenuItem LevelMenu()
        {
            MenuItem l = new MenuItem(); l.Header = "Level " + tally.Level;
            foreach (string s in tally.Lines(DateTime.Now)) { MenuItem i = Item(s, false, delegate { }); i.IsEnabled = false; l.Items.Add(i); }
            return l;
        }

        public ContextMenu BuildMenu()
        {
            ContextMenu m = new ContextMenu();
            m.Items.Add(Item("Open Claude", false, OpenClaude));
            m.Items.Add(Item("Give a snack", false, delegate { fun.Start(Mood.Snack, view.Frame, 40); tally.Snack(view.Frame, DateTime.Now); Play("snack"); })); m.Items.Add(LevelMenu()); m.Items.Add(new Separator());
            MenuItem o = new MenuItem(); o.Header = "Outfit";
            string[] names = { "Auto (by date)", "None", "Christmas", "Snowman", "Happy New Year", "Chinese New Year", "Hari Raya", "Deepavali", "Merdeka", "Halloween", "Birthday" };
            for (int i = 0; i < names.Length; i++) { Outfit x = (Outfit)i; o.Items.Add(Item(names[i], outfit == x, delegate { outfit = x; cfg.Set("outfit", x); })); }
            o.Items.Add(new Separator());
            for (int i = 0; i < Tally.Hats.Length; i++)
            {
                Outfit x = Tally.Hats[i]; bool mine = tally.Has(x);
                MenuItem hat = Item(Tally.HatNames[i] + (mine ? "" : " (level " + Tally.Needs(x) + ")"), mine && outfit == x, delegate { outfit = x; cfg.Set("outfit", x); }); hat.IsEnabled = mine; o.Items.Add(hat);
            }
            m.Items.Add(o);
            MenuItem a = new MenuItem(); a.Header = "Preview animation";
            foreach (Mood y in new Mood[] { Mood.Thinking, Mood.Typing, Mood.Hammer, Mood.Cook, Mood.Search, Mood.Surf, Mood.NeedsYou, Mood.Sorting, Mood.Done, Mood.Sleep, Mood.Yawn, Mood.Dizzy, Mood.LevelUp })
                a.Items.Add(Item(PetView.Text(y), false, delegate { fun.Start(y, view.Frame, y == Mood.Yawn ? 24 : 55); }));
            a.Items.Add(Item("baby crabs (subagents)", false, delegate { babyUntil = view.Frame + 55; }));
            m.Items.Add(a);
            MenuItem z = new MenuItem(); z.Header = "Size"; string[] sn = { "Small", "Medium", "Large", "Extra large" };
            for (int i = 0; i < 4; i++)
            {
                int px = i + 2;
                z.Items.Add(Item(sn[i], view.Px == px, delegate { ChangeSize(px); }));
            }
            m.Items.Add(z); m.Items.Add(new Separator());
            m.Items.Add(Item("Always on top", Topmost, delegate { Topmost = !Topmost; cfg.Set("topmost", Topmost ? 1 : 0); }));
            m.Items.Add(Item("Walk around when idle", wander, delegate { wander = !wander; walkLeft = 0; nextWalk = view.Frame + 10; cfg.Set("wander", wander ? 1 : 0); }));
            m.Items.Add(Item("Show status text", view.Label, delegate { view.Label = !view.Label; cfg.Set("label", view.Label ? 1 : 0); }));
            m.Items.Add(Item("Sounds", sounds, delegate { sounds = !sounds; cfg.Set("sounds", sounds ? 1 : 0); Play("done"); }));
            m.Items.Add(Item("Hide for an hour", false, HideForAnHour));
            if (AutoStart.Supported) m.Items.Add(Item("Start at login", AutoStart.On, delegate { try { AutoStart.Set(!AutoStart.On); } catch (Exception) { /* folder not writable */ } }));
            m.Items.Add(new Separator()); m.Items.Add(Item("Quit", false, Close));
            return m;
        }
    }

    public class KepitApp : Application
    {
        public override void Initialize() { Styles.Add(new FluentTheme()); }
        public override void OnFrameworkInitializationCompleted()
        {
            IClassicDesktopStyleApplicationLifetime life = ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
            if (life != null)
            {
                PetWindow w = new PetWindow(Program.Cfg); life.MainWindow = w; life.ShutdownMode = ShutdownMode.OnMainWindowClose;
                try
                {
                    NativeMenu m = new NativeMenu();
                    m.Items.Add(TrayItem("Bring Kepit back", w.BringBack)); m.Items.Add(TrayItem("Hide for an hour", w.HideForAnHour)); m.Items.Add(TrayItem("Open Claude", PetWindow.OpenClaude)); m.Items.Add(TrayItem("Quit", w.Close));
                    TrayIcon t = new TrayIcon(); t.Icon = Program.MakeIcon(64); t.ToolTipText = "Kepit"; t.Menu = m; t.IsVisible = true;
                    TrayIcons all = new TrayIcons(); all.Add(t); TrayIcon.SetIcons(this, all);
                }
                catch (Exception) { /* some Linux desktops have no tray; right-click still works */ }
                if (Program.SmokeFile != null) DispatcherTimer.RunOnce(delegate { Program.Smoke(w); }, TimeSpan.FromSeconds(6));
            }
            base.OnFrameworkInitializationCompleted();
        }
        static NativeMenuItem TrayItem(string text, Action act) { NativeMenuItem i = new NativeMenuItem(text); i.Click += delegate { act(); }; return i; }
    }

    public static class Program
    {
        public static Settings Cfg; public static string SmokeFile; static int smokeWaits;
        public static string WakeFile { get { return Path.Combine(Cfg.Dir, "wake"); } } // a second copy leaves this to bring back a hidden Kepit

        static AppBuilder Build()
        {
            // On Linux, draw without the graphics card: the window is tiny, and loading a driver costs about 35 MB of memory.
            return AppBuilder.Configure<KepitApp>().UsePlatformDetect().WithInterFont().With(new X11PlatformOptions { RenderingMode = new X11RenderingMode[] { X11RenderingMode.Software } }).With(new MacOSPlatformOptions { ShowInDock = false });
        }

        [STAThread]
        public static void Main(string[] a)
        {
            if (a.Length == 3 && a[0] == "--state") { Monitor m = new Monitor(a[1]); m.Scan(DateTime.UtcNow); string note; int babies; Mood mood = m.Look(out note, out babies); File.WriteAllText(a[2], mood + "|" + babies + "|" + note); return; }
            if (a.Length == 3 && a[0] == "--tasks") { Monitor m = new Monitor(a[1], DateTime.UtcNow.AddHours(-1)); m.Scan(DateTime.UtcNow); File.WriteAllText(a[2], string.Join(",", m.Finished())); return; }
            if (a.Length == 3 && a[0] == "--probe") { File.WriteAllText(a[2], new Monitor(a[1]).Scan(DateTime.UtcNow).ToString()); return; }
            if (a.Length == 2 && a[0] == "--sheet") { Build().SetupWithoutStarting(); Sheet(a[1]); return; }
            if (a.Length == 2 && a[0] == "--icon") { Build().SetupWithoutStarting(); using (RenderTargetBitmap b = Picture(1024)) b.Save(a[1]); return; }
            if (a.Length == 2 && a[0] == "--smoke") SmokeFile = a[1];
            Cfg = new Settings();
            FileStream one; // held open so a second copy exits
            try { one = new FileStream(Path.Combine(Cfg.Dir, "lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); } catch (IOException) { try { File.WriteAllText(WakeFile, ""); } catch (Exception) { /* folder not writable */ } return; }
            AutoStart.Repair();
            using (one) Build().StartWithClassicDesktopLifetime(new string[0]);
        }

        /// Kepit's face on a square, for the tray, window and app icon.
        static RenderTargetBitmap Picture(int size)
        {
            RenderTargetBitmap b = new RenderTargetBitmap(new PixelSize(size, size)); double k = size / 48.0;
            using (DrawingContext dc = b.CreateDrawingContext()) using (dc.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased })) using (dc.PushTransform(Matrix.CreateTranslation(-7 * k, -15 * k))) new Crab().Draw(dc, k, Mood.Idle, Outfit.None, 5, 0, 0);
            return b;
        }
        public static WindowIcon MakeIcon(int size) { using (MemoryStream ms = new MemoryStream()) { using (RenderTargetBitmap b = Picture(size)) b.Save(ms); ms.Position = 0; return new WindowIcon(ms); } }

        static void Sheet(string path)
        {
            const double px = 3; const int cols = 6; double cw = Crab.W * px, ch = Crab.H * px + 24; List<PetView> cells = new List<PetView>();
            foreach (Mood m in Enum.GetValues<Mood>()) cells.Add(new PetView { Mood = m, Frame = 42 });
            for (int i = 2; i < 16; i++) cells.Add(new PetView { Outfit = (Outfit)i, Frame = 43 });
            Canvas c = new Canvas { Background = new SolidColorBrush(Color.FromRgb(150, 175, 195)), Width = cw * cols, Height = ch * Math.Ceiling(cells.Count / (double)cols) };
            for (int i = 0; i < cells.Count; i++) { cells[i].Resize(px); Canvas.SetLeft(cells[i], i % cols * cw); Canvas.SetTop(cells[i], i / cols * ch); c.Children.Add(cells[i]); }
            Size z = new Size(c.Width, c.Height); c.Measure(z); c.Arrange(new Rect(z));
            using (RenderTargetBitmap b = new RenderTargetBitmap(new PixelSize((int)z.Width, (int)z.Height))) { b.Render(c); b.Save(path); }
        }

        /// Automated check: the real window ran, animated, has a menu, and can write a login entry. Then quit.
        public static void Smoke(PetWindow w) { Try(w, delegate { Steps(w); }); }
        /// An error here would otherwise leave no trace in the build.
        static void Try(PetWindow w, Action act) { try { act(); } catch (Exception e) { File.WriteAllText(SmokeFile, "FAIL " + e + "\n"); w.Close(); } }
        static void Later(PetWindow w, double s, Action act) { DispatcherTimer.RunOnce(delegate { Try(w, act); }, TimeSpan.FromSeconds(s)); }
        static void Steps(PetWindow w)
        {
            // Slow machines get up to 36 seconds in all; a stuck Kepit still fails.
            if (w.Frames <= 20 && smokeWaits++ < 30) { DispatcherTimer.RunOnce(delegate { Smoke(w); }, TimeSpan.FromSeconds(1)); return; }
            PixelPoint corner = w.Position, was = w.MoveAway(); bool hid = false;
            Later(w, 1, w.HideForAnHour);
            Later(w, 2.5, delegate { hid = !w.IsVisible; w.BringBack(); });
            Later(w, 4.5, delegate { PixelPoint back = w.Position; w.BringBack(); Later(w, 1.5, delegate { Report(w, hid && w.IsVisible && back == was && w.Position == corner, "hidden=" + hid + " left=" + was + " back=" + back + " corner=" + corner); }); });
        }
        /// What the window manager says about the window, or null without xprop.
        static string X11State(PetWindow w)
        {
            try
            {
                ProcessStartInfo i = new ProcessStartInfo("xprop") { RedirectStandardOutput = true, UseShellExecute = false };
                foreach (string a in new string[] { "-id", w.TryGetPlatformHandle().Handle.ToString(), "_NET_WM_STATE" }) i.ArgumentList.Add(a);
                using (Process p = Process.Start(i)) return p.StandardOutput.ReadToEnd().Trim();
            }
            catch (System.ComponentModel.Win32Exception) { return null; }
        }
        static void Report(PetWindow w, bool hides, string how)
        {
            if (OperatingSystem.IsLinux())
            {
                string state = X11State(w); how += "\n" + (state ?? "on top: not checked, xprop is missing");
                if (state != null) hides &= state.Contains("_STATE_ABOVE") && state.Contains("_SKIP_TASKBAR");
            }
            string r = how + "\nframes=" + w.Frames + "\nposition=" + w.Position + "\nsize=" + w.Bounds.Size + "\nscreens=" + w.Screens.All.Count + "\ntransparency=" + w.ActualTransparencyLevel + "\nmenu=" + w.BuildMenu().Items.Count + "\n";
            if (AutoStart.Supported && Environment.GetEnvironmentVariable("CI") == "true") { AutoStart.Set(true); r += "autostart on=" + AutoStart.On; AutoStart.Set(false); r += " off=" + !AutoStart.On + "\n"; }
            File.WriteAllText(SmokeFile, r + (hides && w.Frames > 20 && w.Bounds.Width > 100 ? "PASS" : "FAIL") + "\n"); w.Close();
        }
    }
}
