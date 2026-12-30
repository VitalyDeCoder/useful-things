// Окно-виджет, меню, портативные настройки (файл рядом с программой).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("Спиральные часы")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace SpiralClock
{
    public class ClockWindow : Window
    {
        readonly ClockFace face = new ClockFace();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
        readonly Stopwatch run = Stopwatch.StartNew();
        readonly Dictionary<string, string> cfg = new Dictionary<string, string>();
        readonly string cfgPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "настройки.ini");
        bool ru = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru"; // язык меню; подпись эпохи всегда английская
        string L(string r, string e) { return ru ? r : e; }
        static string EnTitle(Theme t) { return t.En + " · " + (t.EnEra != "" ? t.EnEra : t.Era); }
        int style; string layer = "desktop"; bool autoStyle, eco; int autoHour = -1;
        double lastH = -1, springAt = -10, captionAt = -10, captionFor = 2.2, demoAt = -1; DateTime demoFrom;
        IntPtr hwnd;

        public ClockWindow()
        {
            Title = "Спиральные часы"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Content = face;
            bool first = !File.Exists(cfgPath); Load();
            double size = Math.Max(180, Math.Min(1200, Num("размер", 420))); Width = Height = size;
            var wa = SystemParameters.WorkArea;
            Left = Num("x", wa.Right - size - 30); Top = Num("y", wa.Top + 30);
            // монитор могли отключить — возвращаем часы в видимую область
            double vx = SystemParameters.VirtualScreenLeft, vy = SystemParameters.VirtualScreenTop;
            Left = Math.Max(vx - size / 2, Math.Min(Left, vx + SystemParameters.VirtualScreenWidth - size / 2));
            Top = Math.Max(vy - size / 2, Math.Min(Top, vy + SystemParameters.VirtualScreenHeight - size / 2));
            style = ((int)Num("стиль", 0) % Themes.All.Length + Themes.All.Length) % Themes.All.Length;
            layer = Str("слой", "desktop"); ru = Str("язык", ru ? "ru" : "en") == "ru"; face.ShowSeconds = Num("секунды", 1) == 1; face.Arabic = Num("арабские", 0) == 1;
            autoStyle = Num("автостиль", 0) == 1; eco = Num("эконом", 0) == 1; Opacity = Math.Max(0.3, Math.Min(1, Num("прозрачность", 1)));
            face.Theme = Themes.All[style];
            if (first) Say(L("Двойной клик — эпоха, колесо — размер", "Double-click: era, wheel: size"), 7);

            timer.Tick += delegate { Tick(); };
            SourceInitialized += delegate
            {
                hwnd = new WindowInteropHelper(this).Handle; HwndSource.FromHwnd(hwnd).AddHook(Hook);
                SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | 0x80); // не показывать в Alt+Tab
                ApplyLayer(); Tick(); timer.Start();
            };
            MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { SetStyle(style + 1); return; } if (e.ButtonState == MouseButtonState.Pressed) { DragMove(); Save(); } };
            MouseWheel += (s, e) => Resize(Width * (e.Delta > 0 ? 1.06 : 1 / 1.06));
            KeyDown += (s, e) => { if (e.Key == Key.Right) SetStyle(style + 1); else if (e.Key == Key.Left) SetStyle(style - 1); };
            MouseRightButtonUp += (s, e) => { var m = Menu(); m.PlacementTarget = this; m.IsOpen = true; };
            Closing += delegate { Save(); };
        }

        void Tick()
        {
            double t = run.Elapsed.TotalSeconds; DateTime now = DateTime.Now;
            if (demoAt >= 0)
            {   // сутки за 30 секунд
                double f = (t - demoAt) / 30; if (f >= 1.06) demoAt = -1; else now = demoFrom.AddDays(f);
            }
            double h = now.TimeOfDay.TotalHours;
            if (lastH - h > 12) springAt = t; lastH = h;
            if (autoStyle && demoAt < 0 && now.Hour != autoHour) { if (autoHour >= 0) SetStyle(style + 1); autoHour = now.Hour; }
            face.Now = now; face.Clock = t; face.Spring = Math.Min(1, (t - springAt) / 1.6);
            double c = t - captionAt; face.CaptionAlpha = Math.Max(0, Math.Min(1, Math.Min(c / 0.2, (captionFor - c) / 0.5)));
            bool lively = demoAt >= 0 || face.Spring < 1 || face.CaptionAlpha > 0;
            int ms = lively ? 25 : eco ? (face.ShowSeconds ? 1000 : 5000) : (face.ShowSeconds || face.Theme.Animated) ? 100 : 1000;
            if (ms >= 1000) ms = ms - DateTime.Now.Millisecond + 5; // попадаем в начало секунды
            timer.Interval = TimeSpan.FromMilliseconds(ms);
            face.InvalidateVisual();
        }
        void Kick() { Tick(); timer.Stop(); timer.Start(); }
        void Say(string s, double sec) { face.Caption = s; captionAt = run.Elapsed.TotalSeconds; captionFor = sec; }
        void SetStyle(int i)
        {
            style = (i + Themes.All.Length) % Themes.All.Length; face.Theme = Themes.All[style];
            Say(EnTitle(face.Theme), 2.2); Save(); Dispatcher.BeginInvoke(new Action(Kick));
        }
        void Resize(double s)
        {
            s = Math.Max(180, Math.Min(1200, s)); double cx = Left + Width / 2, cy = Top + Height / 2;
            Width = Height = s; Left = cx - s / 2; Top = cy - s / 2; Save();
        }

        // ── меню
        static MenuItem Item(string t, bool check, Action a) { var m = new MenuItem { Header = t, IsChecked = check }; if (a != null) m.Click += delegate { a(); }; return m; }
        ContextMenu Menu()
        {
            var m = new ContextMenu(); var st = Item(L("Эпоха и стиль", "Era and style"), false, null);
            for (int i = 0; i < Themes.All.Length; i++) { int k = i; st.Items.Add(Item(ru ? Themes.All[i].Name + " · " + Themes.All[i].Era : EnTitle(Themes.All[i]), i == style, () => SetStyle(k))); }
            st.Items.Add(new Separator()); st.Items.Add(Item(L("Менять каждый час", "Change every hour"), autoStyle, () => { autoStyle = !autoStyle; autoHour = -1; Save(); })); m.Items.Add(st);
            m.Items.Add(Item(L("Арабские цифры в любом стиле", "Arabic numerals in every style"), face.Arabic, () => { face.Arabic = !face.Arabic; Save(); }));
            m.Items.Add(Item(L("Секундная стрелка", "Second hand"), face.ShowSeconds, () => { face.ShowSeconds = !face.ShowSeconds; Save(); Kick(); }));
            m.Items.Add(Item(L("Прожить сутки за 30 секунд", "Live a day in 30 seconds"), demoAt >= 0, () => { if (demoAt >= 0) demoAt = -1; else { demoAt = run.Elapsed.TotalSeconds; demoFrom = DateTime.Today; } Kick(); }));
            m.Items.Add(new Separator());
            var sz = Item(L("Размер", "Size"), false, null); foreach (int s in new[] { 260, 340, 420, 560, 760 }) { int k = s; sz.Items.Add(Item(s + L(" пикс.", " px"), Math.Abs(Width - s) < 5, () => Resize(k))); } m.Items.Add(sz);
            var op = Item(L("Непрозрачность", "Opacity"), false, null); foreach (int s in new[] { 100, 85, 70, 50 }) { int k = s; op.Items.Add(Item(s + " %", Math.Abs(Opacity * 100 - s) < 2, () => { Opacity = k / 100.0; Save(); })); } m.Items.Add(op);
            var ly = Item(L("Расположение", "Placement"), false, null);
            foreach (var p in new[] { new[] { "desktop", L("На рабочем столе, под окнами", "On the desktop, below windows") }, new[] { "normal", L("Как обычное окно", "Like a normal window") }, new[] { "top", L("Поверх всех окон", "Always on top") } }) { var q = p; ly.Items.Add(Item(p[1], layer == p[0], () => { layer = q[0]; ApplyLayer(); Save(); })); }
            m.Items.Add(ly); m.Items.Add(Item(L("Экономный режим (1 кадр в секунду)", "Power saving (1 frame per second)"), eco, () => { eco = !eco; Save(); Kick(); }));
            m.Items.Add(Item(L("Запускать вместе с Windows", "Start with Windows"), Autostart.On, () => { try { Autostart.Set(!Autostart.On); Say(Autostart.On ? L("Автозапуск включён", "Autostart is on") : L("Автозапуск выключен", "Autostart is off"), 2.5); } catch { Say(L("Не удалось изменить автозапуск", "Could not change autostart"), 4); } Kick(); }));
            var lg = Item("Язык / Language", false, null); lg.Items.Add(Item("Русский", ru, () => { ru = true; Save(); })); lg.Items.Add(Item("English", !ru, () => { ru = false; Save(); })); m.Items.Add(lg);
            m.Items.Add(new Separator()); m.Items.Add(Item(L("Закрыть часы", "Close the clock"), false, Close)); return m;
        }

        // ── портативные настройки
        void Load() { try { foreach (var l in File.ReadAllLines(cfgPath)) { int i = l.IndexOf('='); if (i > 0) cfg[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim(); } } catch { } }
        string Str(string k, string d) { string v; return cfg.TryGetValue(k, out v) ? v : d; }
        double Num(string k, double d) { double v; return double.TryParse(Str(k, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v) ? v : d; }
        void Save()
        {
            var b = new StringBuilder(); Action<string, object> w = (k, v) => b.AppendLine(k + "=" + Convert.ToString(v, CultureInfo.InvariantCulture));
            w("стиль", style); w("x", Math.Round(Left)); w("y", Math.Round(Top)); w("размер", Math.Round(Width)); w("прозрачность", Opacity); w("слой", layer);
            w("язык", ru ? "ru" : "en"); w("секунды", face.ShowSeconds ? 1 : 0); w("арабские", face.Arabic ? 1 : 0); w("автостиль", autoStyle ? 1 : 0); w("эконом", eco ? 1 : 0);
            try { File.WriteAllText(cfgPath, b.ToString(), Encoding.UTF8); } catch { } // носитель только для чтения — работаем без сохранения
        }

        // ── слой окна
        [StructLayout(LayoutKind.Sequential)] struct WPOS { public IntPtr hwnd, after; public int x, y, cx, cy, flags; }
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")] static extern IntPtr SetOwner(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x46 && layer == "desktop")
            {   // WM_WINDOWPOSCHANGING: держимся ниже остальных окон
                var p = (WPOS)Marshal.PtrToStructure(l, typeof(WPOS)); p.after = new IntPtr(1); p.flags &= ~4; Marshal.StructureToPtr(p, l, false);
            }
            return IntPtr.Zero;
        }
        void ApplyLayer()
        {
            Topmost = layer == "top";
            SetOwner(hwnd, -8, layer == "desktop" ? FindWindow("Progman", null) : IntPtr.Zero); // владелец — рабочий стол, чтобы «Свернуть все» не прятало часы
            if (layer == "desktop") SetWindowPos(hwnd, new IntPtr(1), 0, 0, 0, 0, 0x13);
        }
    }

    // Автозапуск: единственный след вне папки — ярлык в «Автозагрузке». Реестр не используется.
    static class Autostart
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, IntPtr fd, uint fl);
            void GetIDList(out IntPtr p); void SetIDList(IntPtr p);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r); void Resolve(IntPtr h, uint f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
        }
        static string Lnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Спиральные часы.lnk"); } }
        public static bool On { get { return File.Exists(Lnk); } }
        public static void Set(bool on)
        {
            if (!on) { File.Delete(Lnk); return; }
            string exe = Assembly.GetExecutingAssembly().Location; var l = (IShellLinkW)new ShellLink();
            l.SetPath(exe); l.SetWorkingDirectory(Path.GetDirectoryName(exe)); l.SetDescription("Спиральные часы");
            ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Save(Lnk, true);
        }
        // папку перенесли — старый путь не существует, направляем ярлык на новое место
        public static void Repair()
        {
            try
            {
                if (!On) return; var l = (IShellLinkW)new ShellLink(); ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Load(Lnk, 0);
                var p = new StringBuilder(1024); l.GetPath(p, p.Capacity, IntPtr.Zero, 4); if (!File.Exists(p.ToString())) Set(true);
            }
            catch { }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] a)
        {
            if (a.Length > 0 && a[0] == "--sheet") { Sheet(a[1], double.Parse(a[2], CultureInfo.InvariantCulture), int.Parse(a[3]), a.Length > 4 ? int.Parse(a[4]) : -1); return; }
            if (a.Length > 0 && a[0] == "--check") { Check(a[1]); return; }
            if (a.Length > 1 && a[0] == "--autostart") { Autostart.Set(a[1] == "on"); return; }
            Autostart.Repair();
            bool fresh; using (var m = new Mutex(true, "SpiralClock.Portable", out fresh)) { if (fresh) new Application().Run(new ClockWindow()); }
        }
        // проверка: ни в одном стиле цифры не накладываются
        static void Check(string path)
        {
            var b = new StringBuilder(); foreach (var t in Themes.All) foreach (var ar in new[] { false, true }) { string p; double g = t.MinGap(ar, out p); b.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0} {1:0.00} {2} {3} arabic={4}", g > 0 ? "OK" : "FAIL", g, p, t.Name, ar)); }
            File.WriteAllText(path, b.ToString(), Encoding.UTF8);
        }
        static void Sheet(string path, double hour, int px, int only)
        {
            var v = new DrawingVisual(); int n = only >= 0 ? 1 : Themes.All.Length, cols = Math.Min(n, 5), rows = (n + cols - 1) / cols; var now = DateTime.Today.AddHours(hour);
            using (var dc = v.RenderOpen()) { if (px != 256) dc.DrawRectangle(G.B("#5C7285"), null, new Rect(0, 0, cols * px, rows * px)); for (int i = 0; i < n; i++) dc.DrawImage(ClockFace.Shot(Themes.All[only >= 0 ? only : i], now, px, false, true), new Rect(i % cols * px, i / cols * px, px, px)); }
            var r = new RenderTargetBitmap(cols * px, rows * px, 96, 96, PixelFormats.Pbgra32); r.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var f = File.Create(path)) e.Save(f);
        }
    }
}
