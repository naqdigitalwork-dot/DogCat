using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace MousePals
{
    // Vùng ảnh 32 bit alpha nhân sẵn, dùng chung cho cửa sổ trong suốt, WPF và GDI+.
    unsafe sealed class Surface : IDisposable
    {
        public readonly int W, H;
        public int* Px { get; private set; }
        public IntPtr Dc { get; private set; }
        public Graphics G { get; private set; }
        public Bitmap Bmp { get; private set; }
        IntPtr dib, old;

        public Surface(int w, int h)
        {
            if (w < 1 || h < 1 || w > 8192 || h > 8192) throw new ArgumentOutOfRangeException("w", "Kích thước ảnh không hợp lệ: " + w + "x" + h);
            W = w; H = h;
            Native.BITMAPINFOHEADER bi = new Native.BITMAPINFOHEADER();
            bi.biSize = 40; bi.biWidth = w; bi.biHeight = -h; bi.biPlanes = 1; bi.biBitCount = 32;
            IntPtr bits;
            Dc = Native.CreateCompatibleDC(IntPtr.Zero);
            dib = Native.CreateDIBSection(Dc, ref bi, 0, out bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero) { Native.DeleteDC(Dc); throw new OutOfMemoryException("CreateDIBSection thất bại"); }
            old = Native.SelectObject(Dc, dib);
            Px = (int*)bits;
            Bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
            G = Graphics.FromImage(Bmp);
            G.SmoothingMode = SmoothingMode.AntiAlias;
            G.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public void Clear()
        {
            int n = W * H;
            for (int i = 0; i < n; i++) Px[i] = 0;
        }

        public void Dispose()
        {
            if (Dc == IntPtr.Zero) return;
            G.Dispose(); Bmp.Dispose();
            Native.SelectObject(Dc, old); Native.DeleteObject(dib); Native.DeleteDC(Dc);
            Dc = IntPtr.Zero; Px = null;
        }
    }
}
