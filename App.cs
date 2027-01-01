using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace Kepit
{
    public class PetView : FrameworkElement
    {
        public Mood Mood; public Outfit Outfit; public int Frame, LookX, LookY; public double Px = 3; public bool Label = true; public string Note = "", Say = "";
        public int Babies { set { crab.Babies = value; } }
        public int Since { set { crab.Since = value; } }
        readonly Crab crab = new Crab();
        public PetView() { RenderOptions.SetEdgeMode(this, EdgeMode.Aliased); }
        public void Resize(double px) { Px = px; Width = Crab.W * px; Height = Crab.H * px + 20; InvalidateVisual(); }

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

        protected override void OnRender(DrawingContext dc)
        {
            crab.Draw(dc, Px, Mood, Outfit, Frame, LookX, LookY);
            string t = Text(Mood); if (t != "") t += Note; if (Say != "") t = Say;
            if (!Label || t == "") return;
            FormattedText ft = new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), 11.5, Brushes.White); ft.MaxTextWidth = 64 * Px - 16; ft.MaxLineCount = 1; ft.Trimming = TextTrimming.CharacterEllipsis;
            double cx = 32 * Px, y = Crab.H * Px - 4 * Px + 3;
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(225, 23, 52, 61)), null, new Rect(cx - ft.Width / 2 - 8, y, ft.Width + 16, ft.Height + 4), 9, 9);
            dc.DrawText(ft, new Point(cx - ft.Width / 2, y + 2));
        }
    }

    public class Settings
    {
        readonly string path; readonly Dictionary<string, string> v = new Dictionary<string, string>();
        public Settings(string path)
        {
            this.path = path;
            if (File.Exists(path)) foreach (string l in File.ReadAllLines(path)) { int i = l.IndexOf('='); if (i > 0) v[l.Substring(0, i)] = l.Substring(i + 1); }
        }
        public string Get(string k, string d) { string r; return v.TryGetValue(k, out r) ? r : d; }
        public double Num(string k, double d) { double r; return double.TryParse(Get(k, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out r) ? r : d; }
        public void Set(string k, object o)
        {
            v[k] = Convert.ToString(o, CultureInfo.InvariantCulture);
            List<string> l = new List<string>(); foreach (KeyValuePair<string, string> p in v) l.Add(p.Key + "=" + p.Value);
            try { File.WriteAllLines(path, l.ToArray()); } catch (Exception) { /* read-only folder: settings just won't persist */ }
        }
    }

    public class PetWindow : Window
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Edges r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
        struct Edges { public int Left, Top, Right, Bottom; }
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        readonly PetView view = new PetView();
        readonly Monitor monitor = new Monitor(Monitor.DefaultRoot());
        readonly Settings cfg = new Settings(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "kepit.settings.txt"));
        readonly WF.NotifyIcon tray = new WF.NotifyIcon();
        readonly Random rnd = new Random();
        Outfit outfit; bool dragging, wander, sounds, shy, covered; int walkLeft, walkDir = 1, nextWalk = 200;
        readonly Fun fun = new Fun(); readonly Tally tally = new Tally(Tally.DefaultDir()); int babyUntil; Mood heard = Mood.Idle; DateTime hideUntil = DateTime.MinValue; System.Media.SoundPlayer player;

        public PetWindow()
        {
            Title = "Kepit"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
            Topmost = cfg.Get("topmost", "1") == "1"; wander = cfg.Get("wander", "0") == "1"; view.Label = cfg.Get("label", "1") == "1";
            sounds = cfg.Get("sounds", "0") == "1"; shy = cfg.Get("shy", "0") == "1";
            if (!Enum.TryParse(cfg.Get("outfit", "Auto"), out outfit)) outfit = Outfit.Auto;
            view.Resize(Math.Max(2, Math.Min(5, cfg.Num("size", 3))));
            Content = view;
            WindowStartupLocation = WindowStartupLocation.Manual;
            bool firstRun = cfg.Get("x", "") == ""; // WPF fills in Left/Top itself, so remember this now
            Left = cfg.Num("x", 0); Top = cfg.Num("y", 0);
            SourceInitialized += delegate
            {
                IntPtr h = new WindowInteropHelper(this).Handle;
                SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80); // keep out of Alt+Tab
                if (firstRun || !OnScreen()) Home();
            };
            MouseLeftButtonDown += OnLeft;
            MouseRightButtonUp += delegate { ContextMenu m = BuildMenu(); m.PlacementTarget = view; m.IsOpen = true; };
            Closed += delegate { tray.Visible = false; tray.Dispose(); Application.Current.Shutdown(); };

            tray.Icon = MakeIcon(); tray.Text = "Kepit"; tray.Visible = true;
            tray.ContextMenuStrip = new WF.ContextMenuStrip();
            tray.ContextMenuStrip.Items.Add("Bring Kepit back", null, delegate { BringBack(); });
            tray.ContextMenuStrip.Items.Add("Hide for an hour", null, delegate { HideForAnHour(); });
            tray.ContextMenuStrip.Items.Add("Open Claude", null, delegate { OpenClaude(); });
            tray.ContextMenuStrip.Items.Add("Quit", null, delegate { Close(); });

            monitor.Start();
            DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render); timer.Interval = TimeSpan.FromMilliseconds(110); timer.Tick += Tick; timer.Start();
        }

        double Dpi() { PresentationSource p = PresentationSource.FromVisual(this); return p == null ? 1 : p.CompositionTarget.TransformToDevice.M11; }
        WF.Screen MyScreen() { double k = Dpi(); return WF.Screen.FromPoint(new System.Drawing.Point((int)((Left + view.Width / 2) * k), (int)((Top + view.Height / 2) * k))); }
        bool OnScreen()
        {
            double k = Dpi(); System.Drawing.Point p = new System.Drawing.Point((int)((Left + view.Width / 2) * k), (int)((Top + view.Height / 2) * k));
            foreach (WF.Screen s in WF.Screen.AllScreens) if (s.Bounds.Contains(p)) return true;
            return false;
        }
        void Home()
        {
            System.Drawing.Rectangle r = WF.Screen.PrimaryScreen.WorkingArea; double k = Dpi();
            Left = r.Right / k - view.Width - 24; Top = r.Bottom / k - view.Height; SavePos();
        }
        /// A hidden Kepit returns to where it was. One that is already showing must be lost, so it goes to the corner.
        void BringBack()
        {
            bool hidden = !IsVisible; hideUntil = DateTime.MinValue; covered = false; Rest(false);
            if (!hidden || !OnScreen()) Home();
            Activate();
        }
        void HideForAnHour() { hideUntil = DateTime.UtcNow.AddHours(1); Rest(true); }
        void Rest(bool hide) { if (hide && IsVisible) Hide(); else if (!hide && !IsVisible) Show(); }

        /// Whether the window in front fills the whole screen Kepit is on: a video, game or slide show, not just a maximised window.
        bool Covered()
        {
            IntPtr h = GetForegroundWindow(); Edges r; System.Text.StringBuilder name = new System.Text.StringBuilder(64);
            if (h == IntPtr.Zero || h == new WindowInteropHelper(this).Handle || (GetWindowLong(h, -16) & 0xC00000) == 0xC00000 || !GetWindowRect(h, out r)) return false; // has a title bar
            GetClassName(h, name, name.Capacity); string c = name.ToString();
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Windows.UI.Core.CoreWindow" || c == "XamlExplorerHostIslandWindow") return false; // the desktop, Start menu and task view
            System.Drawing.Rectangle b = MyScreen().Bounds;
            return r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom;
        }

        void Play(string name)
        {
            if (name == null || !sounds || !IsVisible) return;
            try { player = new System.Media.SoundPlayer(new MemoryStream(Sounds.Wav(name))); player.Play(); } catch (Exception) { /* no sound device */ }
        }
        void SavePos() { cfg.Set("x", Left); cfg.Set("y", Top); }

        void Tick(object sender, EventArgs e)
        {
            int f = ++view.Frame;
            string note; int babies; Mood m = monitor.Look(out note, out babies), real = m;
            if (f % 9 == 0) covered = shy && Covered();
            if (!dragging) Rest(covered || DateTime.UtcNow < hideUntil);
            bool up = tally.Step(monitor.Finished(), real, IsVisible && !dragging, fun, f, DateTime.Now);
            Play(up ? "level" : Sounds.For(heard, real)); heard = real; view.Say = real == Mood.NeedsYou ? "" : tally.Say(f);
            if (dragging) { m = Mood.Drag; fun.Shake(Left, f); } else m = fun.Mix(real, f, DateTime.Now);
            if (m == Mood.Idle && wander)
            {
                if (walkLeft == 0 && f > nextWalk) { walkLeft = rnd.Next(20, 70); walkDir = rnd.Next(2) == 0 ? -1 : 1; }
                if (walkLeft > 0)
                {
                    System.Drawing.Rectangle r = MyScreen().WorkingArea; double k = Dpi(), x = Left + walkDir * view.Px;
                    if (x < r.Left / k || x + view.Width > r.Right / k) walkDir = -walkDir; else Left = x;
                    if (--walkLeft == 0) { nextWalk = f + rnd.Next(80, 300); SavePos(); }
                    m = Mood.Walk;
                }
            }
            view.Note = m == real ? note : ""; view.Babies = f < babyUntil ? 3 : babies; view.Since = fun.Since;
            view.Mood = m;
            view.Outfit = m == Mood.LevelUp && tally.Wear != Outfit.None ? tally.Wear : outfit == Outfit.Auto || !tally.Has(outfit) ? Crab.ForDate(DateTime.Today) : outfit;
            double d = Dpi(); System.Drawing.Point c = WF.Cursor.Position;
            double dx = c.X / d - (Left + 32 * view.Px), dy = c.Y / d - (Top + 28 * view.Px);
            view.LookX = Math.Abs(dx) < 40 ? 0 : Math.Sign(dx); view.LookY = Math.Abs(dy) < 40 ? 0 : Math.Sign(dy);
            view.InvalidateVisual();
        }

        void OnLeft(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) { OpenClaude(); return; }
            double x = Left, y = Top;
            dragging = true; fun.Grab(x);
            try { DragMove(); } finally { dragging = false; }
            if (Math.Abs(Left - x) + Math.Abs(Top - y) < 3) fun.Start(Mood.Poke, view.Frame, 14); else { SavePos(); fun.Drop(view.Frame); }
        }

        static void OpenClaude()
        {
            foreach (Process p in Process.GetProcessesByName("claude"))
                if (p.MainWindowHandle != IntPtr.Zero)
                {
                    if (IsIconic(p.MainWindowHandle)) ShowWindow(p.MainWindowHandle, 9);
                    SetForegroundWindow(p.MainWindowHandle); return;
                }
            try { Process.Start("claude://"); } catch (Exception) { Process.Start("https://claude.ai"); }
        }

        MenuItem Item(string text, bool on, Action act)
        {
            MenuItem i = new MenuItem(); i.Header = text; i.IsChecked = on; i.Click += delegate { act(); }; return i;
        }

        MenuItem LevelMenu()
        {
            MenuItem l = new MenuItem(); l.Header = "Level " + tally.Level;
            foreach (string s in tally.Lines(DateTime.Now)) { MenuItem i = Item(s, false, delegate { }); i.IsEnabled = false; l.Items.Add(i); }
            return l;
        }

        ContextMenu BuildMenu()
        {
            ContextMenu m = new ContextMenu();
            m.Items.Add(Item("Open Claude", false, OpenClaude));
            m.Items.Add(Item("Give a snack", false, delegate { fun.Start(Mood.Snack, view.Frame, 40); tally.Snack(view.Frame, DateTime.Now); Play("snack"); }));
            m.Items.Add(LevelMenu());
            m.Items.Add(new Separator());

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
            foreach (Mood x in new Mood[] { Mood.Thinking, Mood.Typing, Mood.Hammer, Mood.Cook, Mood.Search, Mood.Surf, Mood.NeedsYou, Mood.Sorting, Mood.Done, Mood.Sleep, Mood.Yawn, Mood.Dizzy, Mood.LevelUp })
            { Mood y = x; a.Items.Add(Item(PetView.Text(y), false, delegate { fun.Start(y, view.Frame, y == Mood.Yawn ? 24 : 55); })); }
            a.Items.Add(Item("baby crabs (subagents)", false, delegate { babyUntil = view.Frame + 55; }));
            m.Items.Add(a);

            MenuItem z = new MenuItem(); z.Header = "Size";
            string[] sn = { "Small", "Medium", "Large", "Extra large" };
            for (int i = 0; i < 4; i++)
            {
                double px = i + 2;
                z.Items.Add(Item(sn[i], view.Px == px, delegate { double h = view.Height, w = view.Width; view.Resize(px); Left += (w - view.Width) / 2; Top += h - view.Height; cfg.Set("size", px); SavePos(); }));
            }
            m.Items.Add(z);
            m.Items.Add(new Separator());
            m.Items.Add(Item("Always on top", Topmost, delegate { Topmost = !Topmost; cfg.Set("topmost", Topmost ? 1 : 0); }));
            m.Items.Add(Item("Walk around when idle", wander, delegate { wander = !wander; walkLeft = 0; nextWalk = view.Frame + 10; cfg.Set("wander", wander ? 1 : 0); }));
            m.Items.Add(Item("Show status text", view.Label, delegate { view.Label = !view.Label; cfg.Set("label", view.Label ? 1 : 0); }));
            m.Items.Add(Item("Sounds", sounds, delegate { sounds = !sounds; cfg.Set("sounds", sounds ? 1 : 0); Play("done"); }));
            m.Items.Add(Item("Hide during full-screen apps", shy, delegate { shy = !shy; cfg.Set("shy", shy ? 1 : 0); }));
            m.Items.Add(Item("Hide for an hour", false, HideForAnHour));
            m.Items.Add(Item("Start with Windows", AutoStart(), delegate { SetAutoStart(!AutoStart()); }));
            m.Items.Add(new Separator());
            m.Items.Add(Item("Quit", false, Close));
            return m;
        }

        static bool AutoStart()
        {
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Kepit") != null;
        }
        static void SetAutoStart(bool on)
        {
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                if (on) k.SetValue("Kepit", "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\""); else k.DeleteValue("Kepit", false);
        }

        static System.Drawing.Icon MakeIcon()
        {
            DrawingVisual v = new DrawingVisual();
            using (DrawingContext dc = v.RenderOpen()) { dc.PushTransform(new TranslateTransform(-3, -8)); new Crab().Draw(dc, 0.62, Mood.Idle, Outfit.None, 5, 0, 0); }
            RenderTargetBitmap b = new RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32); b.Render(v);
            PngBitmapEncoder enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b));
            using (MemoryStream ms = new MemoryStream()) { enc.Save(ms); using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(ms)) return System.Drawing.Icon.FromHandle(bmp.GetHicon()); }
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--sheet") { Sheet(args[1]); return; }
            if (args.Length == 3 && args[0] == "--probe") { File.WriteAllText(args[2], new Monitor(args[1]).Scan(DateTime.UtcNow).ToString()); return; }
            bool first;
            using (Mutex mx = new Mutex(true, "KepitDesktopPet", out first))
            {
                if (!first) return;
                Application app = new Application(); app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                PetWindow w = new PetWindow(); w.Show(); app.Run();
            }
        }

        /// Contact sheet of every mood (rows of frames) and every outfit, for checking the art.
        static void Sheet(string path)
        {
            const double px = 3; double cw = Crab.W * px, ch = Crab.H * px + 24; const int cols = 7;
            List<PetView> cells = new List<PetView>();
            foreach (Mood m in Enum.GetValues(typeof(Mood)))
                foreach (int f in new int[] { 40, 44 }) { PetView v = new PetView(); v.Mood = m; v.Frame = f; cells.Add(v); }
            for (int i = 2; i < 16; i++) { PetView v = new PetView(); v.Outfit = (Outfit)i; v.Frame = 43; cells.Add(v); }
            foreach (Mood m in new Mood[] { Mood.Typing, Mood.Hammer, Mood.Done, Mood.Search, Mood.NeedsYou }) { PetView v = new PetView(); v.Mood = m; v.Outfit = Outfit.Christmas; v.Frame = 42; cells.Add(v); }
            Canvas c = new Canvas(); c.Background = new SolidColorBrush(Color.FromRgb(150, 175, 195));
            c.Width = cw * cols; c.Height = ch * Math.Ceiling(cells.Count / (double)cols);
            for (int i = 0; i < cells.Count; i++) { cells[i].Resize(px); Canvas.SetLeft(cells[i], i % cols * cw); Canvas.SetTop(cells[i], i / cols * ch); c.Children.Add(cells[i]); }
            Size z = new Size(c.Width, c.Height); c.Measure(z); c.Arrange(new Rect(z)); c.UpdateLayout();
            RenderTargetBitmap b = new RenderTargetBitmap((int)z.Width, (int)z.Height, 96, 96, PixelFormats.Pbgra32); b.Render(c);
            PngBitmapEncoder enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b));
            using (FileStream fs = File.Create(path)) enc.Save(fs);
        }
    }
}
