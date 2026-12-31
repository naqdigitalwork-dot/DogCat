using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MousePals
{
    // Cửa sổ trong suốt theo từng điểm ảnh, luôn nằm trên cùng.
    sealed class LayeredWindow : IDisposable
    {
        const string Cls = "MousePalsLayered";
        static readonly Native.WndProc proc = Dispatch;
        static readonly Dictionary<IntPtr, LayeredWindow> map = new Dictionary<IntPtr, LayeredWindow>();
        static bool registered;
        public IntPtr Handle { get; private set; }
        public Func<uint, IntPtr, IntPtr, bool> OnMessage;
        public int X, Y; public bool Visible { get; private set; }

        public LayeredWindow(string title, bool clickThrough)
        {
            if (!registered)
            {
                Native.WNDCLASSEX c = new Native.WNDCLASSEX();
                c.cbSize = Marshal.SizeOf(typeof(Native.WNDCLASSEX)); c.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(proc);
                c.hInstance = Native.GetModuleHandle(null); c.lpszClassName = Cls; c.hCursor = Native.LoadCursor(IntPtr.Zero, (IntPtr)32512);
                if (Native.RegisterClassEx(ref c) == 0) throw new Win32Exception();
                registered = true;
            }
            int ex = 0x80000 | 0x8 | 0x80 | 0x08000000 | (clickThrough ? 0x20 : 0);   // LAYERED TOPMOST TOOLWINDOW NOACTIVATE TRANSPARENT
            Handle = Native.CreateWindowEx(ex, Cls, title, 0x80000000, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, Native.GetModuleHandle(null), IntPtr.Zero);
            if (Handle == IntPtr.Zero) throw new Win32Exception();
            map[Handle] = this;
        }

        static IntPtr Dispatch(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            LayeredWindow lw;
            if (map.TryGetValue(h, out lw) && lw.OnMessage != null && lw.OnMessage(m, w, l)) return IntPtr.Zero;
            return Native.DefWindowProc(h, m, w, l);
        }

        public bool Present(Surface s, int x, int y)
        {
            s.G.Flush(FlushIntention.Sync);
            Native.POINT dst = new Native.POINT(x, y), src = new Native.POINT(0, 0); Native.SIZE size = new Native.SIZE(s.W, s.H);
            Native.BLENDFUNCTION b = new Native.BLENDFUNCTION(); b.Alpha = 255; b.Format = 1;
            X = x; Y = y;
            return Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref dst, ref size, s.Dc, ref src, 0, ref b, 2);
        }

        public void Move(int x, int y)
        {
            if (x == X && y == Y) return;
            X = x; Y = y;
            Native.SetWindowPos(Handle, IntPtr.Zero, x, y, 0, 0, 0x1 | 0x4 | 0x10 | 0x200 | 0x400);
        }

        public void Show(bool on)
        {
            if (on == Visible) return;
            Visible = on; Native.ShowWindow(Handle, on ? 4 : 0);
        }

        public void ToTop() { Native.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x200 | 0x400); }

        // Có cửa sổ nào đang hiện nằm trên và chạm vào mình không.
        public bool Covered()
        {
            Native.RECT me, r; Native.GetWindowRect(Handle, out me);
            IntPtr h = Handle;
            for (int i = 0; i < 24; i++)
            {
                h = Native.GetWindow(h, 3);
                if (h == IntPtr.Zero) return false;
                if (Native.IsWindowVisible(h) && Native.GetWindowRect(h, out r) && r.Left < me.Right && r.Right > me.Left && r.Top < me.Bottom && r.Bottom > me.Top) return true;
            }
            return false;
        }

        public void Dispose()
        {
            if (Handle == IntPtr.Zero) return;
            map.Remove(Handle); Native.DestroyWindow(Handle); Handle = IntPtr.Zero;
        }
    }

    // Đồ chơi: cuộn len của mèo hoặc khúc xương của chó. Cầm kéo được, thả ra thì lăn (xương thì văng xoay) và nảy ở mép màn hình.
    sealed class Yarn : IDisposable
    {
        readonly LayeredWindow win; Surface surf;
        float x, y, vx, vy, angle, dir = 0.4f, scale = 1; bool held, dirty = true; float gx, gy; double downAt; float travelled;
        float lastX, lastY; readonly Func<double> clock;
        public float R { get { return 21 * scale * Size; } }
        public float Size = 1;
        bool bone;
        public bool Bone { get { return bone; } set { if (bone == value) return; bone = value; angle = bone ? -0.45f : 0; dirty = true; } }
        public float Angle { get { return angle; } }
        public IntPtr Handle { get { return win.Handle; } }
        public float Reach { get { return bone ? R * 1.55f : R; } }      // từ tâm tới chỗ chạm mép màn hình
        public bool Held { get { return held; } }
        public bool Moving { get { return held || Math.Abs(vx) + Math.Abs(vy) > 4; } }
        public PointF Center { get { return new PointF(x, y); } }

        public Yarn(Func<double> clock)
        {
            this.clock = clock;
            win = new LayeredWindow("MousePals đồ chơi", false);
            win.OnMessage = OnMessage;
        }

        bool OnMessage(uint m, IntPtr w, IntPtr l)
        {
            if (m == 0x21) return false;
            if (m == 0x201)
            {
                Native.POINT p; Native.GetCursorPos(out p);
                held = true; gx = x - p.X; gy = y - p.Y; vx = vy = 0; downAt = clock(); travelled = 0; lastX = x; lastY = y;
                Native.SetCapture(win.Handle); return true;
            }
            if (m == 0x202 || m == 0x215)
            {
                if (!held) return true;
                held = false; if (m == 0x202) Native.ReleaseCapture();
                // Bấm nhanh không kéo: con vật tát cho văng đi.
                if (travelled < 6 * scale && clock() - downAt < 0.35) { float a = dir + 0.5f; vx = M.Cos(a) * 760 * scale; vy = M.Sin(a) * 520 * scale; }
                return true;
            }
            return false;
        }

        public void Place(float px, float py, float s) { x = px; y = py; vx = vy = 0; scale = s; dirty = true; }

        public void Step(float dt, float cursorX, float cursorY, float s, bool visible)
        {
            if (Math.Abs(s - scale) > 0.01f) { scale = s; dirty = true; }
            win.Show(visible);
            if (!visible) { held = false; return; }
            float ox = x, oy = y;
            if (held)
            {
                x = cursorX + gx; y = cursorY + gy;
                float k = 1 - (float)Math.Exp(-dt * 18);
                vx += ((x - ox) / dt - vx) * k; vy += ((y - oy) / dt - vy) * k;
                travelled += Math.Abs(x - ox) + Math.Abs(y - oy);
            }
            else if (Moving)
            {
                x += vx * dt; y += vy * dt;
                float f = (float)Math.Exp(-dt * 1.7f); vx *= f; vy *= f;
                Native.MONITORINFO mi = new Native.MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
                IntPtr mon = Native.MonitorFromPoint(new Native.POINT((int)x, (int)y), 2);
                if (Native.GetMonitorInfo(mon, ref mi))
                {
                    float e = Reach;
                    if (x < mi.rcWork.Left + e) { x = mi.rcWork.Left + e; vx = Math.Abs(vx) * 0.7f; }
                    if (x > mi.rcWork.Right - e) { x = mi.rcWork.Right - e; vx = -Math.Abs(vx) * 0.7f; }
                    if (y < mi.rcWork.Top + e) { y = mi.rcWork.Top + e; vy = Math.Abs(vy) * 0.7f; }
                    if (y > mi.rcWork.Bottom - e) { y = mi.rcWork.Bottom - e; vy = -Math.Abs(vy) * 0.7f; }
                }
            }
            float dx = x - ox, dy = y - oy, d = (float)Math.Sqrt(dx * dx + dy * dy);
            if (bone && held)
            {
                // Đang ngậm kéo: xương đung đưa theo tay chứ không lăn tròn.
                float tilt = M.Clamp(vx * 0.0011f / scale, -0.9f, 0.9f) - 0.45f, turn = M.Wrap(tilt - angle) * (1 - (float)Math.Exp(-dt * 9));
                if (Math.Abs(turn) > 0.002f) { angle += turn; dirty = true; }
            }
            if (d > 0.01f)
            {
                if (!bone) angle += (dx >= 0 ? 1 : -1) * d / R; else if (!held) angle += (dx >= 0 ? 1 : -1) * d / R * 0.42f;
                float want = (float)Math.Atan2(dy, dx); dir += M.Wrap(want - dir) * Math.Min(1, d / (R * 2));
                dirty = true;
            }
            Draw();
        }

        void Draw()
        {
            int size = (int)(R * 5.2f) + 8;
            if (surf == null || surf.W != size) { if (surf != null) surf.Dispose(); surf = new Surface(size, size); dirty = true; }
            int wx = (int)Math.Round(x - size / 2f), wy = (int)Math.Round(y - size / 2f);
            if (dirty) { surf.Clear(); if (bone) PaintBone(surf.G, size / 2f, size / 2f, R, angle); else Paint(surf.G, size / 2f, size / 2f, R, angle, dir); win.Present(surf, wx, wy); dirty = false; }
            else win.Move(wx, wy);
        }

        public static void PaintBone(Graphics g, float cx, float cy, float r, float angle)
        {
            Color paper = Color.FromArgb(246, 245, 240), ivory = Color.FromArgb(255, 243, 216), line = Color.FromArgb(150, 112, 66), shade = Color.FromArgb(236, 212, 168);
            using (GraphicsPath p = new GraphicsPath(FillMode.Winding))
            {
                Fx.Bone(p, cx, cy, r * 0.98f, r * 0.47f, r * 0.31f, r * 0.36f, angle);
                // Bóng đổ luôn nằm phía dưới bên phải, không xoay theo xương.
                using (GraphicsPath sh = (GraphicsPath)p.Clone()) using (Matrix drop = new Matrix())
                {
                    drop.Translate(r * 0.20f, r * 0.34f); sh.Transform(drop);
                    for (int i = 0; i < 4; i++) using (Pen soft = new Pen(Color.FromArgb(11, 0, 0, 0), r * (0.10f + 0.16f * i))) { soft.LineJoin = LineJoin.Round; g.DrawPath(soft, sh); }
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(40, 0, 0, 0))) g.FillPath(b, sh);
                }
                using (Pen a = new Pen(paper, r * 0.46f)) { a.LineJoin = LineJoin.Round; g.DrawPath(a, p); }
                using (Pen b = new Pen(line, r * 0.20f)) { b.LineJoin = LineJoin.Round; g.DrawPath(b, p); }
                using (SolidBrush b = new SolidBrush(shade)) g.FillPath(b, p);
                // Mặt sáng: cùng hình đó nhích lên trên, cắt trong thân xương.
                GraphicsState st = g.Save(); g.SetClip(p);
                using (Matrix lift = new Matrix()) { lift.Translate(-r * 0.05f, -r * 0.13f); p.Transform(lift); }
                using (SolidBrush b = new SolidBrush(ivory)) g.FillPath(b, p);
                g.Restore(st);
            }
        }

        public static void Paint(Graphics g, float cx, float cy, float r, float angle, float dir)
        {
            Color paper = Color.FromArgb(246, 245, 240), wool = Color.FromArgb(221, 166, 40), dark = Color.FromArgb(160, 112, 14);
            using (GraphicsPath sh = new GraphicsPath())
            {
                sh.AddEllipse(cx - r * 0.75f, cy + r * 0.45f, r * 2.3f, r * 0.85f);
                using (PathGradientBrush pb = new PathGradientBrush(sh)) { pb.CenterColor = Color.FromArgb(80, 0, 0, 0); pb.SurroundColors = new Color[] { Color.FromArgb(0, 0, 0, 0) }; g.FillPath(pb, sh); }
            }
            // Đầu sợi kéo lê ngược hướng lăn, nằm trên nền.
            float bx = -M.Cos(dir), by = -M.Sin(dir) * 0.55f; PointF[] t = new PointF[9];
            for (int i = 0; i < 9; i++) { float f = i / 8f, w = M.Sin(f * 9) * 0.16f * r * f; t[i] = new PointF(cx + (bx * (0.7f + 1.5f * f)) * r - by * w * 2, cy + r * 0.72f + by * 1.3f * f * r + (Math.Abs(bx) * w)); }
            using (Pen a = new Pen(paper, r * 0.30f)) using (Pen b = new Pen(wool, r * 0.13f))
            {
                a.StartCap = a.EndCap = b.StartCap = b.EndCap = LineCap.Round; a.LineJoin = b.LineJoin = LineJoin.Round;
                g.DrawCurve(a, t); g.DrawCurve(b, t);
            }
            using (SolidBrush p = new SolidBrush(paper)) g.FillEllipse(p, cx - r * 1.14f, cy - r * 1.14f, r * 2.28f, r * 2.28f);
            using (SolidBrush b = new SolidBrush(wool)) g.FillEllipse(b, cx - r, cy - r, 2 * r, 2 * r);
            GraphicsState st = g.Save();
            using (GraphicsPath clip = new GraphicsPath())
            {
                clip.AddEllipse(cx - r * 0.97f, cy - r * 0.97f, r * 1.94f, r * 1.94f); g.SetClip(clip);
                g.TranslateTransform(cx, cy); g.RotateTransform(angle * 180 / M.Pi % 360);
                using (Pen pen = new Pen(dark, Math.Max(1, r * 0.055f)))
                {
                    for (int i = -3; i <= 3; i++) g.DrawArc(pen, -r * 1.6f + i * r * 0.24f, -r * 1.5f, r * 2.6f, r * 3.0f, -60, 120);
                    using (GraphicsPath lens = new GraphicsPath())
                    {
                        lens.AddEllipse(-r * 1.25f, -r * 0.35f, r * 1.7f, r * 1.5f);
                        using (SolidBrush b = new SolidBrush(wool)) g.FillPath(b, lens);
                        g.DrawPath(pen, lens); g.SetClip(lens, CombineMode.Intersect);
                        for (int i = 0; i < 6; i++) g.DrawArc(pen, -r * 1.9f, -r * 0.9f + i * r * 0.26f, r * 3f, r * 1.8f, 20, 140);
                    }
                }
            }
            g.Restore(st);
        }

        public void ToTop() { if (win.Visible) win.ToTop(); }
        public void Dispose() { win.Dispose(); if (surf != null) surf.Dispose(); }
    }
}
