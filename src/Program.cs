using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("MousePals")]
[assembly: AssemblyProduct("MousePals")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]
[assembly: AssemblyCompany("ChuVanQuay")]
[assembly: TargetFramework(".NETFramework,Version=v4.7.2", FrameworkDisplayName = ".NET Framework 4.7.2")]

namespace MousePals
{
    static class Program
    {
        const int HotkeyId = 0x4D43;
        static Settings cfg; static Overlay overlay; static MainWindow window; static Forms.NotifyIcon tray; static Application app;
        static TrayMenu menu; static UpdateDesk desk; static bool testing, tipIsNews;

        [STAThread]
        static int Main(string[] args)
        {
            bool quiet = false, leave = false, renewed = false, renamed = false; string shots = null;
            foreach (string a in args)
            {
                if (a == "--an") quiet = true;
                else if (a == "--thoat") leave = true;
                else if (a == "--da-cap-nhat") quiet = renewed = true;      // bộ cài mở lại app sau khi cập nhật
                else if (a == "--doi-ten") quiet = renewed = renamed = true;      // như trên, nhưng vừa chuyển từ DogCat sang
                else if (a.StartsWith("--nguon=")) Updater.UseLocal(a.Substring(8));
                else if (a.StartsWith("--data=")) Settings.Dir = Path.GetFullPath(a.Substring(7));
                else if (a.StartsWith("--chup=")) { shots = Path.GetFullPath(a.Substring(7)); testing = true; }
            }
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { SystemCursor.Restore(); Log.Write("Lỗi: " + e.ExceptionObject); };
            AppDomain.CurrentDomain.ProcessExit += delegate { if (SystemCursor.Hidden) SystemCursor.Restore(); };

            bool first; string tag = testing ? "MousePals.Thu" : "MousePals";
            using (Mutex one = new Mutex(true, tag + ".Mot", out first))
            using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, tag + ".Hien"))
            using (EventWaitHandle end = new EventWaitHandle(false, EventResetMode.AutoReset, tag + ".Thoat"))
            {
                if (!first) { (leave ? end : show).Set(); return 0; }
                if (leave) return 0;
                if (!testing) { LeaveOld(); Autostart.Adopt(); }
                cfg = testing ? new Settings() : Settings.Load();
                if (testing) { cfg.HideArrow = false; cfg.Sound = 0; }
                app = new Application(); app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Log.Write("Lỗi giao diện: " + e.Exception); e.Handled = !testing; };
                app.SessionEnding += delegate { Quit(); };
                overlay = new Overlay(cfg); overlay.Start();
                window = new MainWindow(overlay, cfg); window.Changed = Change;
                IntPtr h = new WindowInteropHelper(window).EnsureHandle();
                HwndSource.FromHwnd(h).AddHook(Hook); overlay.Home = h;
                bool hot = !testing && Native.RegisterHotKey(h, HotkeyId, 0x4003, 0x4D);       // Ctrl+Alt+M
                window.SetHotkeyNote(hot || testing ? "Ctrl + Alt + M: bật hoặc tắt. Đóng cửa sổ thì MousePals vẫn chạy." : "Phím Ctrl + Alt + M đang bị phần mềm khác dùng. Bật tắt ở đây hoặc ở khay hệ thống.");
                menu = new TrayMenu(window.Looks); menu.Changed = Change; menu.OpenApp = ShowWindow; menu.Leave = Quit; SyncTray();
                desk = new UpdateDesk(delegate(Action a) { app.Dispatcher.BeginInvoke(a); }, AppDomain.CurrentDomain.BaseDirectory); desk.Changed = ShowUpdate; menu.Renew = window.Renew = desk.Press; ShowUpdate();
                if (!testing) BuildTray();
                if (renewed && tray != null) tray.ShowBalloonTip(renamed ? 8000 : 5000, renamed ? "DogCat giờ tên là MousePals" : "MousePals đã lên bản " + Updater.Current, renamed ? "Vẫn là app đó, bản " + Updater.Current + ". Cài đặt của bạn được giữ nguyên." : "Cài đặt của bạn được giữ nguyên.", Forms.ToolTipIcon.None);
                DispatcherTimer watch = new DispatcherTimer(); watch.Interval = TimeSpan.FromSeconds(1);
                watch.Tick += delegate { if (overlay.Stalled && SystemCursor.Hidden) { SystemCursor.Restore(); Log.Write("Luồng mèo bị treo, đã trả lại mũi tên."); } if (!testing) desk.Tick(cfg.AskUpdate); };
                watch.Start();
                RegisteredWaitHandle rw = ThreadPool.RegisterWaitForSingleObject(show, delegate { app.Dispatcher.BeginInvoke(new Action(ShowWindow)); }, null, -1, false);
                RegisteredWaitHandle re = ThreadPool.RegisterWaitForSingleObject(end, delegate { app.Dispatcher.BeginInvoke(new Action(Quit)); }, null, -1, true);
                if (testing) app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate { ScreenTest.Run(shots, window, menu, overlay, desk, Quit); }));
                if (!quiet) ShowWindow();
                try { app.Run(); }
                finally { rw.Unregister(null); re.Unregister(null); if (hot) Native.UnregisterHotKey(h, HotkeyId); if (tray != null) tray.Dispose(); overlay.Stop(); }
            }
            return 0;
        }

        // Trước bản 1.2.0 app tên là DogCat. Bản đó còn chạy thì nhờ nó thoát, nếu không hai bên giành nhau con trỏ.
        static void LeaveOld()
        {
            try
            {
                using (EventWaitHandle e = EventWaitHandle.OpenExisting("DogCat.Thoat")) e.Set();
                for (int i = 0; i < 50; i++) { Mutex m; if (!Mutex.TryOpenExisting("DogCat.Mot", out m)) return; m.Dispose(); Thread.Sleep(100); }
            }
            catch (WaitHandleCannotBeOpenedException) { } catch (UnauthorizedAccessException) { }
        }

        static void ShowWindow()
        {
            window.Show(); if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
        }

        static IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done)
        {
            if (msg == 0x312 && w.ToInt32() == HotkeyId) { Settings c = cfg.Copy(); c.On = !c.On; Change(c); done = true; }
            if (overlay.HomeMessage(h, msg, l)) { done = true; return (IntPtr)1; }
            return IntPtr.Zero;
        }

        static void Change(Settings c)
        {
            cfg = c; overlay.Cfg = c; if (!testing) c.Save(); window.Apply(c); SyncTray();
        }

        static void Quit()
        {
            overlay.Stop(); window.ReallyClose = true; if (tray != null) tray.Visible = false; app.Shutdown();
        }

        static void BuildTray()
        {
            tray = new Forms.NotifyIcon(); tray.Icon = new System.Drawing.Icon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets\\app.ico"), Forms.SystemInformation.SmallIconSize); tray.Text = "MousePals";
            tray.MouseUp += delegate(object o, Forms.MouseEventArgs e) { if (e.Button == Forms.MouseButtons.Right) menu.Toggle(Forms.Cursor.Position); };
            tray.DoubleClick += delegate { ShowWindow(); };
            tray.BalloonTipClicked += delegate { if (tipIsNews) menu.Popup(Forms.Cursor.Position, false); };
            tray.Visible = true;
            window.IsVisibleChanged += delegate
            {
                if (window.IsVisible || window.ReallyClose || cfg.TrayTip) return;
                tipIsNews = false; tray.ShowBalloonTip(5000, "MousePals vẫn đang chạy", "Mở lại hoặc thoát ở biểu tượng MousePals cạnh đồng hồ.", Forms.ToolTipIcon.None);
                Settings c = cfg.Copy(); c.TrayTip = true; Change(c);
            };
        }

        static void SyncTray() { menu.Sync(cfg); }

        // Mỗi bản mới chỉ báo bằng thông báo của Windows một lần, sau đó chỉ còn khung ở bảng cạnh đồng hồ.
        static void ShowUpdate()
        {
            menu.ShowUpdate(desk); window.ShowUpdate(desk); if (testing || tray == null || desk.Stage != UpdateStage.Found || cfg.Told == desk.New.Number.ToString()) return;
            if (!desk.Asked) { tipIsNews = true; tray.ShowBalloonTip(8000, "MousePals có bản " + desk.New.Number, "Bấm vào đây, hoặc bấm phải vào biểu tượng cạnh đồng hồ, rồi chọn " + desk.Button + ".", Forms.ToolTipIcon.None); }
            Settings c = cfg.Copy(); c.Told = desk.New.Number.ToString(); Change(c);
        }
    }

    // --chup=<thư mục>: mở cửa sổ thật, chụp từng trang rồi tự thoát. Không ẩn mũi tên, không ghi cài đặt.
    static class ScreenTest
    {
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);

        static void Shot(Window w, string file)
        {
            IntPtr h = new WindowInteropHelper(w).Handle; Native.RECT r; Native.GetWindowRect(h, out r);
            using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(r.Right - r.Left, r.Bottom - r.Top))
            {
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); }
                b.Save(file, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        public static void Run(string dir, MainWindow w, TrayMenu m, Overlay o, UpdateDesk d, Action quit)
        {
            Directory.CreateDirectory(dir);
            Settings basic = o.Cfg.Copy();
            Queue<KeyValuePair<string, Action>> q = new Queue<KeyValuePair<string, Action>>();
            Action<string, Action> add = delegate(string n, Action a) { q.Enqueue(new KeyValuePair<string, Action>(n, a)); };
            add("1-sanchoi", delegate { w.OpenTab(0); o.Do(delegate(CatActor a) { a.Demo(Act.ShakeHard); }); });
            add("2-khunghinh", delegate { w.OpenTab(1); });
            add("3-khunghinh-thucday", delegate { w.OpenDetail(Motion.WakeUp); });
            add("4-coche", delegate { w.OpenTab(2); w.MechDemo(Motion.PurrTurn, 13, true, 3); });
            add("5-coche-chohong", delegate { Settings c = basic.Copy(); c.Coat = Coat.DogPink; w.Changed(c); w.MechDemo(Motion.Meow, 12, false, 3); });
            add("6-caidat", delegate { w.OpenTab(3); });
            add("7-caidat-130", delegate { Settings c = basic.Copy(); c.Coat = Coat.DogBlack; c.FontScale = 130; w.Changed(c); });
            add("8-sanchoi-130", delegate { w.OpenTab(0); });
            add("9-sanchoi-chohong", delegate { Settings c = basic.Copy(); c.Coat = Coat.DogPink; w.Changed(c); });
            add("10-khunghinh-choden", delegate { Settings c = basic.Copy(); c.Coat = Coat.DogBlack; w.Changed(c); w.OpenTab(1); });
            add("11-sanchoi-meocam", delegate { w.OpenTab(0); Settings c = basic.Copy(); c.Coat = Coat.Orange; w.Changed(c); });
            System.Drawing.Point far = new System.Drawing.Point(-9000, -9000);      // ngoài màn hình, chỉ để chụp
            add("menu-1", delegate { w.Changed(basic.Copy()); m.Popup(far, true); });
            add("menu-2-bam", delegate { m.Press("Pet3"); m.Press("Toy"); m.Press("Voice"); m.Press("Power"); });
            add("menu-3-130", delegate { Settings c = o.Cfg.Copy(); c.FontScale = 130; w.Changed(c); });
            add("menu-4-goc", delegate
            {
                // Bật bảng ở bốn góc và giữa màn hình chính, ghi lại vị trí để biết có tràn khỏi vùng làm việc không.
                System.Drawing.Rectangle b = System.Windows.Forms.Screen.PrimaryScreen.Bounds, area = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea; List<string> lines = new List<string>(); w.Changed(basic.Copy());
                foreach (System.Drawing.Point p in new System.Drawing.Point[] { new System.Drawing.Point(b.Left, b.Top), new System.Drawing.Point(b.Right - 1, b.Top), new System.Drawing.Point(b.Left, b.Bottom - 1), new System.Drawing.Point(b.Left + b.Width / 2, b.Top + b.Height / 2), new System.Drawing.Point(b.Right - 1, b.Bottom - 1) })
                {
                    m.Popup(p, true); Native.RECT r; Native.GetWindowRect(new WindowInteropHelper(m).Handle, out r);
                    lines.Add((r.Left >= area.Left && r.Top >= area.Top && r.Right <= area.Right && r.Bottom <= area.Bottom ? "dat " : "HONG ") + p + " -> " + r.Left + "," + r.Top + "," + r.Right + "," + r.Bottom + " trong " + area);
                }
                File.WriteAllLines(Path.Combine(dir, "menu.txt"), lines.ToArray());
            });
            Release fake = new Release(); fake.Number = new Version(9, 9, 9);
            add("menu-5-banmoi", delegate { m.Popup(far, true); d.Pretend(UpdateStage.Found, fake, 0, ""); });
            add("menu-6-dangtai", delegate { d.Pretend(UpdateStage.Loading, fake, 45, ""); });
            add("menu-7-loi-130", delegate { Settings c = basic.Copy(); c.FontScale = 130; w.Changed(c); d.Pretend(UpdateStage.Failed, fake, 0, "Không kết nối được GitHub. Xem lại mạng rồi thử lại."); });
            add("12-caidat-banmoi", delegate { w.Changed(basic.Copy()); d.Pretend(UpdateStage.Found, fake, 0, ""); w.OpenTab(3); w.ScrollSettings(); });
            add("13-caidat-moinhat", delegate { d.Pretend(UpdateStage.Latest, null, 0, ""); });
            string pending = null; DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Background); t.Interval = TimeSpan.FromMilliseconds(1100);
            t.Tick += delegate
            {
                if (pending != null) Shot(pending.StartsWith("menu") ? (Window)m : w, Path.Combine(dir, pending + ".png"));
                if (q.Count == 0) { t.Stop(); m.Done(); quit(); return; }
                KeyValuePair<string, Action> n = q.Dequeue(); pending = n.Key; n.Value();
            };
            t.Start();
        }
    }
}
