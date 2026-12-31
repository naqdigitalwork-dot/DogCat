using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace MousePals
{
    // Con mèo trên màn hình: chạy ở luồng riêng, bám theo con trỏ thật.
    sealed class Overlay
    {
        public volatile Settings Cfg;
        public volatile int Active;
        public volatile string Status = "";
        public volatile bool Running;
        public double AvgRenderMs; public int Frames; public string LastState = "";
        public IntPtr Home;                               // cửa sổ MousePals: nơi đổi được mã con trỏ theo từng hình
        public volatile bool AsCursor;                    // mèo đang là chính con trỏ Windows
        public Native.POINT LastCursor; public int HotX, HotY;
        public Func<double, Native.POINT> Script = null;   // chỉ dùng khi tự kiểm tra: toạ độ giả thay cho chuột thật

        readonly ConcurrentQueue<Action<CatActor>> jobs = new ConcurrentQueue<Action<CatActor>>();
        readonly Stopwatch watch = Stopwatch.StartNew();
        readonly Thread thread; volatile bool stop; double lastTick; PointF? yarnAt; readonly object gate = new object();
        LayeredWindow win; Yarn yarn; MouseHook hook;

        public Overlay(Settings s) { Cfg = s; thread = new Thread(Guarded); thread.IsBackground = true; thread.Name = "MousePals mèo"; thread.Priority = ThreadPriority.AboveNormal; }

        public void Start() { lastTick = Now; thread.Start(); }
        public void Stop() { stop = true; if (thread.IsAlive) thread.Join(2500); SystemCursor.Restore(); }
        public double Now { get { return watch.Elapsed.TotalSeconds; } }
        public bool Stalled { get { return thread.IsAlive && Now - lastTick > 2.5; } }
        public void Do(Action<CatActor> job) { jobs.Enqueue(job); if (hook != null) hook.Signal.Set(); }
        public void PlaceYarn(float x, float y) { lock (gate) yarnAt = new PointF(x, y); }

        void Guarded()
        {
            try { Run(); }
            catch (Exception e) { Status = "MousePals gặp lỗi và đã dừng: " + e.Message; Log.Write(e.ToString()); }
            finally
            {
                Running = false; SystemCursor.Restore();
                if (hook != null) hook.Dispose();
                if (yarn != null) yarn.Dispose();
                if (win != null) win.Dispose();
            }
        }

        static bool OnNormalDesktop()
        {
            IntPtr d = Native.OpenInputDesktop(0, false, 1);
            if (d == IntPtr.Zero) return false;         // màn khoá hoặc bảng hỏi quyền quản trị
            StringBuilder s = new StringBuilder(64); int need;
            bool ok = Native.GetUserObjectInformation(d, 2, s, 128, out need) && s.ToString() == "Default";
            Native.CloseDesktop(d);
            return ok;
        }

        // Menu Start, tìm kiếm, trung tâm thông báo nằm ở lớp mà cửa sổ thường không đè lên được.
        static bool AboveUs(Native.POINT p)
        {
            IntPtr h = Native.WindowFromPoint(p);
            if (h == IntPtr.Zero) return false;
            IntPtr root = Native.GetAncestor(h, 2); uint band;
            try { return Native.GetWindowBand(root == IntPtr.Zero ? h : root, out band) && band > 1; }
            catch (EntryPointNotFoundException) { return false; }
        }

        bool AtHome(Native.POINT p) { IntPtr h = Home; return h != IntPtr.Zero && Native.GetAncestor(Native.WindowFromPoint(p), 2) == h; }

        // Phía cửa sổ MousePals: nhận con trỏ mới và đặt nó, nếu chuột vẫn còn ở trên cửa sổ.
        IntPtr current;
        public bool HomeMessage(IntPtr h, int msg, IntPtr l)
        {
            if (msg == Native.WM_FRAME)
            {
                current = l; Native.POINT p;
                if (Native.GetCursorPos(out p) && AtHome(p)) Native.SetCursor(l != IntPtr.Zero ? l : Native.LoadCursor(IntPtr.Zero, (IntPtr)32512));
                return true;
            }
            if (msg == Native.WM_SETCURSOR && current != IntPtr.Zero && (l.ToInt64() & 0xFFFF) == 1) { Native.SetCursor(current); return true; }
            return false;
        }

        static float ScaleAt(Native.POINT p)
        {
            uint x, y; IntPtr m = Native.MonitorFromPoint(p, 2);
            return Native.GetDpiForMonitor(m, 0, out x, out y) == 0 && x >= 48 ? x / 96f : 1;
        }

        // Ba con trỏ hay gặp nhất, cập nhật luân phiên để lúc đổi con trỏ không thấy dáng mèo cũ.
        static readonly uint[] Common = { 32512, 32649, 32513 };

        void Run()
        {
            win = new LayeredWindow("MousePals", true); yarn = new Yarn(delegate { return Now; }); hook = new MouseHook();
            CatRenderer ren = new CatRenderer(); CatActor cat = new CatActor(); bool shown = false; CatLayout lay = new CatLayout(); Surface surf = null;
            IntPtr[] wait = { hook.Signal.SafeWaitHandle.DangerousGetHandle() };
            Volume.Changed += delegate(float v) { Do(delegate(CatActor a) { a.VolumeChanged(v); }); };
            Volume.Start();
            cat.Heard = delegate(Cue c, float force) { if (shown) Sound.Play(Synth.For(c, Pets.IsDog(Cfg.Coat)), Cfg.Sound, force); };      // không hiện thì không kêu
            Sound.Warm();
            if (!hook.Ok) { Status = "Không nghe được nút chuột, con vật chỉ đi theo con trỏ."; Log.Write(Status); }

            double last = Now, lastRender = -1, lastFast = -1, lastFull = -1, lastTop = -1, lastMove = -9;
            bool desk = true, above = false, full = false, hideFailed = false, painted = false, real = false, paintFailed = false; IntPtr home = IntPtr.Zero; int turn = 0; float scale = 1; int hotX = 0, hotY = 0;
            Native.POINT pos = new Native.POINT(), prev = new Native.POINT(int.MinValue, 0); Glyph glyph = Glyph.Dot, drawn = Glyph.Dot;
            bool yarnPlaced = false; Running = true;

            while (!stop)
            {
                Native.MSG m;
                while (Native.PeekMessage(out m, IntPtr.Zero, 0, 0, 1)) { Native.TranslateMessage(ref m); Native.DispatchMessage(ref m); }
                double now = Now; float dt = (float)(now - last); last = now; lastTick = now;
                Settings cfg = Cfg;

                Native.CURSORINFO ci = new Native.CURSORINFO(); ci.cbSize = Marshal.SizeOf(typeof(Native.CURSORINFO));
                bool got = Native.GetCursorInfo(ref ci);
                if (got) pos = ci.pt;
                if (Script != null) { pos = Script(now); got = true; ci.flags = 1; }
                bool moved = pos.X != prev.X || pos.Y != prev.Y;
                if (moved) { lastMove = now; prev = pos; }

                if (now - lastFast > 0.06) { lastFast = now; desk = OnNormalDesktop(); above = desk && AboveUs(pos); if (moved) scale = ScaleAt(pos); }
                if (now - lastFull > 0.5) { lastFull = now; int st; full = Native.SHQueryUserNotificationState(out st) == 0 && (st == 2 || st == 3 || st == 4); }

                bool inVideo = cfg.InVideo && cfg.HideArrow && Script == null && !paintFailed;
                if (!cfg.InVideo) paintFailed = false;
                // Con trỏ thật thì hiện được cả trên menu Start; cửa sổ riêng thì không.
                bool allow = cfg.On && got && desk && (inVideo || !above) && !(cfg.HideFull && full);
                bool hide = allow && cfg.HideArrow;
                if (!cfg.HideArrow) hideFailed = false;
                if (!SystemCursor.Hidden) painted = false;
                if (hide && !SystemCursor.Hidden && !hideFailed)
                {
                    if (!SystemCursor.Hide()) { hideFailed = true; Status = SystemCursor.Problem; Log.Write(Status); }
                }
                else if (!hide && SystemCursor.Hidden) SystemCursor.Restore();

                bool show = allow && ci.flags == 1;      // app đang giấu con trỏ (game, đang gõ chữ) thì mèo cũng ẩn
                glyph = got && Script == null ? SystemCursor.Identify(ci.hCursor) : Glyph.Dot;
                uint curId = SystemCursor.IdOf(ci.hCursor); bool wasReal = real;
                real = show && inVideo && SystemCursor.Hidden && curId != 0;      // app dùng con trỏ riêng thì mèo đi cạnh bằng cửa sổ như cũ
                if (painted && !inVideo && SystemCursor.Hidden) { SystemCursor.Blank(); painted = false; }
                cat.Busy = glyph == Glyph.Wait; cat.RestAfter = cfg.RestAfter;

                MouseEvent e;
                while (hook.Events.TryDequeue(out e))
                    if (show) { if (e.Kind == 0) cat.Press(e.Data); else if (e.Kind == 1) cat.Release(e.Data); else cat.Wheel(e.Data); }
                    else if (e.Kind == 1) cat.Release(e.Data);
                Action<CatActor> job;
                while (jobs.TryDequeue(out job)) job(cat);

                float U = cfg.Size * scale;
                if (show && !shown) cat.Teleport(pos.X, pos.Y);
                cat.TwoSided = cfg.Place == Stand.Side; cat.Leash = cfg.Place == Stand.Feet && Pets.IsDog(cfg.Coat); cat.Step(dt, pos.X, pos.Y, U, scale);
                Active = show ? (int)cat.Active : 0; LastState = cat.StateName;

                yarn.Bone = Pets.IsDog(cfg.Coat); yarn.Size = cfg.Size / (float)Settings.DefaultSize;
                lock (gate) if (yarnAt.HasValue) { yarn.Place(yarnAt.Value.X, yarnAt.Value.Y, scale); yarnAt = null; yarnPlaced = true; }
                if (cfg.Yarn && !yarnPlaced) { yarn.Place(pos.X + 170 * scale, pos.Y + 60 * scale, scale); yarnPlaced = true; }
                if (!cfg.Yarn) yarnPlaced = false;
                yarn.Step(Math.Max(dt, 0.001f), pos.X, pos.Y, scale, cfg.Yarn && desk && !(cfg.HideFull && full));

                if (show)
                {
                    double every = cat.Calm ? (cat.Asleep ? 0.085 : 0.05) : 0.030;
                    int w, h; float ox, oy; bool side = cfg.Place == Stand.Side; PointF anchor = Stand.Anchor(ren, cfg.Place, cat.Pose, cat.Heading, cfg.Coat, U, cat.Time);
                    Stand.Lay(cfg.Place, Pets.IsDog(cfg.Coat), U, scale, cat.Heading, anchor, out w, out h, out hotX, out hotY, out ox, out oy);
                    if (surf == null || surf.W != w || surf.H != h) { if (surf != null) surf.Dispose(); surf = new Surface(w, h); lastRender = -1; }
                    if (now - lastRender >= every || glyph != drawn || !shown || real != wasReal)
                    {
                        double t0 = Now;
                        surf.Clear();
                        Pose pose = cat.Pose; if (side && cat.Holding) pose.HeadYaw = pose.HeadRoll = 0;      // đang ngậm thì giữ đầu yên cho dễ nhắm
                        ren.Render(surf, pose, cat.Heading, cfg.Coat, U, ox, oy, cat.Time, true, lay);
                        Fx.Draw(surf.G, lay, cat.Pose, cat.Time, cat.MeowSize, cfg.Coat);
                        bool plain = glyph == Glyph.Dot || glyph == Glyph.Hand || glyph == Glyph.Wait;
                        if (SystemCursor.Hidden && (cfg.ShowDot || cfg.Place == Stand.Side || !plain) || Script != null) Fx.Pointer(surf.G, glyph, hotX + 0.5f, hotY + 0.5f, scale, Pets.IsDog(cfg.Coat), Stand.Angle(cfg.Place, Pets.IsDog(cfg.Coat), cat.Heading));
                        if (real)
                        {
                            surf.G.Flush(System.Drawing.Drawing2D.FlushIntention.Sync); turn++;
                            if (SystemCursor.Paint(surf, hotX, hotY, curId, turn % 4 == 0 ? Common[turn / 4 % 3] : 0, !painted))
                            {
                                painted = true;
                                IntPtr here = curId == 32512 && AtHome(pos) ? Home : IntPtr.Zero;
                                if (here != IntPtr.Zero) Native.PostMessage(here, Native.WM_FRAME, IntPtr.Zero, SystemCursor.NewFrame(hotX, hotY));
                                else if (home != IntPtr.Zero) Native.PostMessage(home, Native.WM_FRAME, IntPtr.Zero, IntPtr.Zero);
                                home = here;
                            }
                            else if (SystemCursor.Hidden) { paintFailed = true; real = false; Log.Write("Không đặt được mèo làm con trỏ, chuyển sang cửa sổ riêng."); }
                        }
                        if (!real) win.Present(surf, pos.X - hotX, pos.Y - hotY);
                        lastRender = now; drawn = glyph; Frames++; AvgRenderMs += ((Now - t0) * 1000 - AvgRenderMs) * 0.05;
                    }
                    else if (!real) win.Move(pos.X - hotX, pos.Y - hotY);
                    LastCursor = pos; HotX = real ? pos.X : win.X + hotX; HotY = real ? pos.Y : win.Y + hotY;
                    if (!real && now - lastTop > 0.06 && win.Covered()) { win.ToTop(); lastTop = now; }
                }
                if (home != IntPtr.Zero && !real) { Native.PostMessage(home, Native.WM_FRAME, IntPtr.Zero, IntPtr.Zero); home = IntPtr.Zero; }
                win.Show(show && !real); shown = show; AsCursor = real;

                bool busyLoop = show && (!cat.Calm || now - lastMove < 0.25) || cfg.Yarn && yarn.Moving;
                if (busyLoop)
                {
                    double t = Now; Native.DwmFlush();
                    if (Now - t < 0.002) Thread.Sleep(6);         // màn hình tắt thì DwmFlush trả về ngay
                }
                else Native.MsgWaitForMultipleObjectsEx(show ? 1u : 0u, wait, show ? 45u : 90u, 0x4FF, 4);
            }
            if (surf != null) surf.Dispose();
        }
    }
}
