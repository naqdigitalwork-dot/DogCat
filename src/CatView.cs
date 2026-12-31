using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MousePals
{
    // Ô vẽ mèo trong cửa sổ, luôn vẽ đúng số điểm ảnh thật nên không bị nhoè.
    class CatView : FrameworkElement
    {
        static readonly CatRenderer renderer = new CatRenderer();
        static readonly Dictionary<long, Surface> pool = new Dictionary<long, Surface>();
        public static double TextScale = 1;

        public Motion Motion; public float U, Unit = 44, Heading = 2.356f, SpotAlpha; public float GroundFromBottom = 0.24f, ShiftX = 0.03f; public bool Bones, Disc; public Coat Coat;
        WriteableBitmap wb; double sx = 1;

        public CatView() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor); SnapsToDevicePixels = true; UseLayoutRounding = true; IsHitTestVisible = false; }

        protected override void OnRenderSizeChanged(SizeChangedInfo i) { base.OnRenderSizeChanged(i); Redraw(); }
        protected override void OnDpiChanged(DpiScale a, DpiScale b) { base.OnDpiChanged(a, b); Redraw(); }

        public void Redraw()
        {
            PresentationSource src = PresentationSource.FromVisual(this);
            sx = (src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M11 : 1) * TextScale;
            int w = (int)Math.Round(ActualWidth * sx), h = (int)Math.Round(ActualHeight * sx);
            if (w < 8 || h < 8) return;
            Surface s = Get(w, h);
            s.Clear();
            float unit = (float)(Unit * sx), ox = w * (0.5f + ShiftX), oy = h * (1 - GroundFromBottom);
            if (Disc) { ox = w * 0.5f; Fx.Disc(s.G, ox, oy, unit, Heading); }
            if (SpotAlpha > 0) Fx.Spot(s.G, ox, oy, unit, SpotAlpha);
            float time = U * Clips.Info(Motion).Seconds;
            Pose p = Clips.Eval(Motion, U);
            if (Disc || SpotAlpha > 0) { s.G.Flush(System.Drawing.Drawing2D.FlushIntention.Sync); Under(s, p, unit, ox, oy, time); }
            else { CatLayout lay = renderer.Render(s, p, Heading, Coat, unit, ox, oy, time, true, null); Finish(s, lay, p, time); }
            if (wb == null || wb.PixelWidth != w || wb.PixelHeight != h) wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null);
            unsafe { wb.WritePixels(new Int32Rect(0, 0, w, h), (IntPtr)s.Px, w * h * 4, w * 4); }
            InvalidateVisual();
        }

        void Finish(Surface s, CatLayout lay, Pose p, float time)
        {
            Fx.Draw(s.G, lay, p, time, 1, Coat);
            if (Bones) Fx.Bones(s.G, lay);
            s.G.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
        }

        // Bộ vẽ mèo ghi đè cả ảnh, nên khi có nền thì vẽ mèo riêng rồi chồng lên.
        void Under(Surface back, Pose p, float unit, float ox, float oy, float time)
        {
            Surface top = Get(-back.W, back.H);
            top.Clear();
            CatLayout lay = renderer.Render(top, p, Heading, Coat, unit, ox, oy, time, true, null);
            Finish(top, lay, p, time);
            back.G.DrawImageUnscaled(top.Bmp, 0, 0);
            back.G.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
        }

        // Dùng chung vùng nhớ theo kích thước; bề rộng âm là lớp trên.
        static Surface Get(int w, int h)
        {
            long key = ((long)w << 32) ^ (uint)h; Surface s;
            if (pool.TryGetValue(key, out s)) return s;
            if (pool.Count > 24) { foreach (KeyValuePair<long, Surface> k in new List<KeyValuePair<long, Surface>>(pool)) if (Math.Abs((int)(k.Key >> 32)) != Math.Abs(w)) { k.Value.Dispose(); pool.Remove(k.Key); } }
            s = new Surface(Math.Abs(w), h); pool[key] = s;
            return s;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (wb != null) dc.DrawImage(wb, new Rect(0, 0, wb.PixelWidth / sx, wb.PixelHeight / sx));
        }
    }
}
