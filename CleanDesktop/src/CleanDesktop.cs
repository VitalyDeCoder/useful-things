// Чистый стол — прячет значки на втором и следующих рабочих столах Windows, на первом возвращает.
// Файлы не трогает: скрывается только окно со значками. Сетью и правами администратора не пользуется.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Чистый стол")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace CleanDesktop
{
    // Какие рабочие столы есть и какой открыт сейчас. Только чтение: это записывает сама Windows.
    static class Desktops
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";

        static List<Guid> Guids(object value)
        {
            var list = new List<Guid>(); var b = value as byte[];
            if (b != null) for (int i = 0; i + 16 <= b.Length; i += 16) { var g = new byte[16]; Array.Copy(b, i, g, 0, 16); list.Add(new Guid(g)); }
            return list;
        }
        public static List<Guid> Read(out Guid current)
        {
            current = Guid.Empty;
            using (var k = Registry.CurrentUser.OpenSubKey(Key))
            {
                if (k == null) return new List<Guid>();
                var cur = Guids(k.GetValue("CurrentVirtualDesktop"));
                if (cur.Count == 0) // старые сборки Windows 10 хранят открытый стол отдельно для каждого сеанса
                    using (var s = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\SessionInfo\" + Process.GetCurrentProcess().SessionId + @"\VirtualDesktops"))
                        if (s != null) cur = Guids(s.GetValue("CurrentVirtualDesktop"));
                if (cur.Count > 0) current = cur[0];
                return Guids(k.GetValue("VirtualDesktopIDs"));
            }
        }
        public static string Name(Guid id)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Key + @"\Desktops\" + id.ToString("B").ToUpperInvariant()))
                return k == null ? "" : (k.GetValue("Name") as string ?? "").Trim();
        }

        [DllImport("advapi32.dll")] static extern int RegNotifyChangeKeyValue(Microsoft.Win32.SafeHandles.SafeRegistryHandle k, bool tree, uint filter, IntPtr ev, bool async);
        // Windows сама будит нас при переключении стола, постоянно опрашивать ничего не нужно
        public static void Watch(Action changed)
        {
            var t = new Thread(() =>
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Key))
                    while (k != null && RegNotifyChangeKeyValue(k.Handle, false, 4, IntPtr.Zero, false) == 0) changed();
            });
            t.IsBackground = true; t.Start();
        }
    }

    // Окно со значками рабочего стола
    static class Icons
    {
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc e, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);

        static IntPtr Inside(IntPtr h)
        {
            var view = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
            return view == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(view, IntPtr.Zero, "SysListView32", null);
        }
        static IntPtr Find()
        {
            var list = Inside(FindWindow("Progman", null));
            if (list == IntPtr.Zero) // с живыми обоями и слайд-шоу значки лежат в другом окне Проводника
                EnumWindows((h, l) =>
                {
                    var c = new StringBuilder(32); GetClassName(h, c, 32);
                    if (c.ToString() == "WorkerW") list = Inside(h);
                    return list == IntPtr.Zero;
                }, IntPtr.Zero);
            return list;
        }
        // Человек сам отключил значки: «Вид → Отображать значки рабочего стола». Тогда не вмешиваемся.
        static bool OffByUser
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"))
                    return k != null && Convert.ToInt32(k.GetValue("HideIcons", 0)) == 1;
            }
        }
        public static void Show(bool show)
        {
            var list = Find();
            if (list == IntPtr.Zero || OffByUser || IsWindowVisible(list) == show) return;
            ShowWindowAsync(list, show ? 8 : 0); // SW_SHOWNA / SW_HIDE: фокус не забираем
        }
    }

    // Автозапуск: единственный след вне папки — ярлык в «Автозагрузке». Включается только из меню.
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
        static string Lnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "CleanDesktop.lnk"); } }
        public static bool On { get { return File.Exists(Lnk); } }
        public static void Set(bool on)
        {
            if (!on) { File.Delete(Lnk); return; }
            string exe = Assembly.GetExecutingAssembly().Location; var l = (IShellLinkW)new ShellLink();
            l.SetPath(exe); l.SetWorkingDirectory(Path.GetDirectoryName(exe)); l.SetDescription("CleanDesktop");
            ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Save(Lnk, true);
        }
        // папку перенесли — направляем ярлык на новое место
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

    class Tray : ApplicationContext
    {
        readonly string cfgPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Control ui = new Control();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 1000 };
        readonly Dictionary<Guid, bool> chosen = new Dictionary<Guid, bool>(); // стол → прятать ли значки; нет в списке — по умолчанию
        readonly Icon full = Art.Make(SystemInformation.SmallIconSize.Width, true), empty = Art.Make(SystemInformation.SmallIconSize.Width, false);
        bool ru = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";
        bool peek; Guid last;
        string L(string r, string e) { return ru ? r : e; }

        public Tray()
        {
            bool first = !File.Exists(cfgPath); Load(); var h = ui.Handle; // окно нужно, чтобы принимать сигнал из другого потока
            tray.ContextMenu = new ContextMenu(); tray.ContextMenu.Popup += delegate { Fill(); }; Fill();
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) { peek = !peek; Apply(); } };
            tray.Visible = true;
            timer.Tick += delegate { Apply(); }; timer.Start(); // подстраховка: перезапуск Проводника, смена монитора
            Desktops.Watch(() => { try { ui.BeginInvoke(new Action(Apply)); } catch (InvalidOperationException) { } });
            Apply();
            if (first)
            {
                Save();
                tray.ShowBalloonTip(8000, L("Чистый стол", "Clean Desktop"), L("Значки остаются на первом столе и прячутся на остальных. Меню — правой кнопкой по этому значку.",
                    "Icons stay on the first desktop and hide on the others. Right-click this icon for the menu."), ToolTipIcon.None);
            }
        }

        bool IsClean(Guid id, List<Guid> all) { bool v; return chosen.TryGetValue(id, out v) ? v : all.IndexOf(id) > 0; }

        void Apply()
        {
            Guid cur; var all = Desktops.Read(out cur);
            if (cur != last) { last = cur; peek = false; }
            bool hide = IsClean(cur, all) != peek; // щелчок по значку в трее временно меняет вид до следующего переключения
            Icons.Show(!hide);
            var icon = hide ? empty : full; if (tray.Icon != icon) tray.Icon = icon;
            string tip = hide ? L("Чистый стол: значки спрятаны", "Clean Desktop: icons hidden") : L("Чистый стол: значки на месте", "Clean Desktop: icons shown");
            if (tray.Text != tip) tray.Text = tip;
        }

        static MenuItem Item(string text, bool check, Action a) { return new MenuItem(text, delegate { a(); }) { Checked = check }; }
        void Fill()
        {
            var m = tray.ContextMenu.MenuItems; m.Clear(); Guid cur; var all = Desktops.Read(out cur);
            m.Add(new MenuItem(L("Прятать значки на столах:", "Hide icons on desktops:")) { Enabled = false });
            for (int i = 0; i < all.Count; i++)
            {
                var id = all[i]; string name = Desktops.Name(id); if (name == "") name = L("Рабочий стол ", "Desktop ") + (i + 1);
                m.Add(Item(name.Replace("&", "&&"), IsClean(id, all), () => { chosen[id] = !IsClean(id, all); peek = false; Save(); Apply(); }));
            }
            if (all.Count < 2) m.Add(new MenuItem(L("Второй стол: Win+Ctrl+D", "Second desktop: Win+Ctrl+D")) { Enabled = false });
            m.Add("-");
            m.Add(Item(L("Запускать вместе с Windows", "Start with Windows"), Autostart.On, () =>
            {
                try { Autostart.Set(!Autostart.On); }
                catch (Exception e) { MessageBox.Show(e.Message, L("Чистый стол", "Clean Desktop")); }
            }));
            var lang = new MenuItem("Язык / Language"); lang.MenuItems.Add(Item("Русский", ru, () => { ru = true; Save(); Apply(); })); lang.MenuItems.Add(Item("English", !ru, () => { ru = false; Save(); Apply(); })); m.Add(lang);
            m.Add("-"); m.Add(Item(L("Выход (вернуть значки)", "Exit (bring icons back)"), false, ExitThread));
        }

        void Load()
        {
            try
            {
                foreach (var line in File.ReadAllLines(cfgPath))
                {
                    int i = line.IndexOf('='); if (i < 0) continue; string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim(); Guid id;
                    if (k == "language") ru = v == "ru"; else if (Guid.TryParse(k, out id)) chosen[id] = v == "hide";
                }
            }
            catch { }
        }
        void Save()
        {
            var b = new StringBuilder("language=" + (ru ? "ru" : "en") + "\r\n"); foreach (var p in chosen) b.AppendLine(p.Key + "=" + (p.Value ? "hide" : "show"));
            try { File.WriteAllText(cfgPath, b.ToString(), Encoding.UTF8); } catch { } // носитель только для чтения — работаем без сохранения
        }
        protected override void ExitThreadCore() { timer.Stop(); tray.Visible = false; Icons.Show(true); base.ExitThreadCore(); }
    }

    // Значок: монитор со значками или пустой
    static class Art
    {
        static Bitmap Draw(int n, bool icons)
        {
            var b = new Bitmap(n, n, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.ScaleTransform(n / 32f, n / 32f);
                using (var p = new GraphicsPath())
                {
                    p.AddArc(1, 3, 6, 6, 180, 90); p.AddArc(25, 3, 6, 6, 270, 90); p.AddArc(25, 18, 6, 6, 0, 90); p.AddArc(1, 18, 6, 6, 90, 90); p.CloseFigure();
                    using (var f = new LinearGradientBrush(new Point(0, 3), new Point(0, 24), Color.FromArgb(72, 160, 255), Color.FromArgb(30, 98, 232))) g.FillPath(f, p);
                }
                using (var s = new SolidBrush(Color.FromArgb(140, 156, 178))) { g.FillRectangle(s, 13, 24, 6, 3); g.FillRectangle(s, 9, 27, 14, 2.5f); }
                if (icons) for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++) g.FillRectangle(Brushes.White, 5.5f + x * 6.5f, 7f + y * 6.5f, 4.5f, 4.5f);
            }
            return b;
        }
        public static Icon Make(int n, bool icons) { return new Icon(new MemoryStream(File(new[] { n }, icons))); }
        public static byte[] File(int[] sizes, bool icons)
        {
            var pics = new List<byte[]>(); foreach (int n in sizes) using (var b = Draw(n, icons)) using (var m = new MemoryStream()) { b.Save(m, ImageFormat.Png); pics.Add(m.ToArray()); }
            var o = new MemoryStream(); var w = new BinaryWriter(o); w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int at = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) { w.Write((byte)(sizes[i] % 256)); w.Write((byte)(sizes[i] % 256)); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(pics[i].Length); w.Write(at); at += pics[i].Length; }
            foreach (var p in pics) w.Write(p); w.Flush(); return o.ToArray();
        }
    }

    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [STAThread]
        static void Main(string[] a)
        {
            if (a.Length == 2 && a[0] == "--icon") { File.WriteAllBytes(a[1], Art.File(new[] { 16, 24, 32, 48, 256 }, true)); return; }
            SetProcessDPIAware(); bool fresh;
            using (var m = new Mutex(true, @"Local\CleanDesktop.Portable", out fresh))
            {
                if (!fresh)
                {
                    bool ru = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";
                    MessageBox.Show(ru ? "Программа уже работает. Её значок — возле часов Windows, под стрелкой ^." : "Already running. Its icon is near the Windows clock, under the ^ arrow.", ru ? "Чистый стол" : "Clean Desktop");
                    return;
                }
                Autostart.Repair();
                AppDomain.CurrentDomain.UnhandledException += delegate { Icons.Show(true); }; // даже при сбое значки не должны пропасть
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                Application.Run(new Tray());
            }
        }
    }
}
