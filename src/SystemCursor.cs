using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace MousePals
{
    enum Glyph { Dot, Hand, IBeam, We, Ns, Nwse, Nesw, All, No, Cross, Wait, Custom }

    // Thay con trỏ hệ thống bằng con trỏ trong suốt (Hide), hoặc bằng chính hình con mèo (Paint).
    // Trình quay một cửa sổ chỉ ghi cửa sổ đó và con trỏ, nên mèo phải là con trỏ thật mới vào được video. Windows giữ thay đổi này cả khi app chết,
    // nên luôn có MousePalsCanh.exe đứng ngoài để trả lại con trỏ.
    static class SystemCursor
    {
        static readonly uint[] Ids = { 32512, 32513, 32514, 32515, 32516, 32642, 32643, 32644, 32645, 32646, 32648, 32649, 32650, 32651, 32671, 32672 };
        static readonly Dictionary<long, Glyph> known = new Dictionary<long, Glyph>();
        static readonly Dictionary<long, uint> idOf = new Dictionary<long, uint>();
        static readonly object gate = new object();
        static IntPtr color, mask; static unsafe int* bits; static int cw, ch;
        static Process guard;
        static volatile bool hidden;

        public static bool Hidden { get { return hidden; } }
        public static string Problem { get; private set; }

        static Glyph Kind(uint id)
        {
            switch (id)
            {
                case 32513: return Glyph.IBeam;
                case 32514: case 32650: return Glyph.Wait;
                case 32515: return Glyph.Cross;
                case 32642: return Glyph.Nwse;
                case 32643: return Glyph.Nesw;
                case 32644: return Glyph.We;
                case 32645: return Glyph.Ns;
                case 32646: return Glyph.All;
                case 32648: return Glyph.No;
                case 32649: return Glyph.Hand;
                default: return Glyph.Dot;
            }
        }

        static void Learn()
        {
            lock (known)
                foreach (uint id in Ids)
                {
                    IntPtr h = Native.LoadCursor(IntPtr.Zero, (IntPtr)(int)id);
                    if (h != IntPtr.Zero) { known[h.ToInt64()] = Kind(id); idOf[h.ToInt64()] = id; }
                }
        }

        // Xbox Game Bar chỉ lấy lại hình khi mã con trỏ (HCURSOR) đổi, mà SetSystemCursor giữ nguyên mã.
        // Trong cửa sổ của chính MousePals thì đổi được mã: mỗi hình một con trỏ mới. Giữ lại vài cái cuối vì trình quay có thể đang đọc.
        const int Keep = 6;
        static readonly Queue<IntPtr> frames = new Queue<IntPtr>();
        static bool IsFrame(IntPtr c) { foreach (IntPtr f in frames) if (f == c) return true; return false; }

        // Gọi ngay sau Paint, dùng lại đúng hình vừa vẽ.
        public static IntPtr NewFrame(int hotX, int hotY)
        {
            lock (gate)
            {
                if (!hidden || color == IntPtr.Zero) return IntPtr.Zero;
                Native.ICONINFO ii = new Native.ICONINFO(); ii.xHotspot = hotX; ii.yHotspot = hotY; ii.hbmMask = mask; ii.hbmColor = color;
                IntPtr c = Native.CreateIconIndirect(ref ii); if (c == IntPtr.Zero) return c;
                lock (known) { frames.Enqueue(c); while (frames.Count > Keep) Native.DestroyCursor(frames.Dequeue()); }
                return c;
            }
        }

        public static Glyph Identify(IntPtr cursor)
        {
            lock (known)
            {
                if (IsFrame(cursor)) return Glyph.Dot;
                if (known.Count == 0) Learn();
                Glyph g;
                return known.TryGetValue(cursor.ToInt64(), out g) ? g : Glyph.Custom;
            }
        }

        // 0 nếu app đang dùng con trỏ riêng của nó.
        public static uint IdOf(IntPtr cursor) { lock (known) { uint id; if (IsFrame(cursor)) return 32512; return idOf.TryGetValue(cursor.ToInt64(), out id) ? id : 0; } }

        static bool StartGuard()
        {
            if (guard != null && !guard.HasExited) return true;
            string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MousePalsCanh.exe");
            if (!File.Exists(exe)) { Problem = "Thiếu MousePalsCanh.exe nên không ẩn mũi tên Windows."; return false; }
            try
            {
                ProcessStartInfo si = new ProcessStartInfo(exe, Process.GetCurrentProcess().Id.ToString());
                si.UseShellExecute = false; si.CreateNoWindow = true;
                guard = Process.Start(si);
                return guard != null;
            }
            catch (Exception e) { Problem = "Không chạy được MousePalsCanh.exe: " + e.Message; return false; }
        }

        public static bool Hide()
        {
            lock (gate)
            {
                if (hidden) return true;
                if (!StartGuard()) return false;
                Learn();
                hidden = true;
                if (!Blank()) { Restore(); Problem = "Windows không cho thay con trỏ."; return false; }
                Learn();
                Problem = null;
                return true;
            }
        }

        // Đưa về trong suốt; dùng khi chuyển từ "mèo là con trỏ" sang "mèo là cửa sổ riêng".
        public static bool Blank()
        {
            lock (gate)
            {
                if (!hidden) return false;
                byte[] and = new byte[128], xor = new byte[128]; int ok = 0;
                for (int i = 0; i < and.Length; i++) and[i] = 0xFF;
                foreach (uint id in Ids)
                {
                    IntPtr c = Native.CreateCursor(IntPtr.Zero, 0, 0, 32, 32, and, xor);
                    if (c == IntPtr.Zero) continue;
                    if (Native.SetSystemCursor(c, id)) ok++; else Native.DestroyCursor(c);
                }
                return ok > 0;
            }
        }

        // Vẽ hình lên con trỏ. main là con trỏ đang hiện; extra là con trỏ khác cập nhật kèm (0: không); all: cập nhật tất cả.
        public static unsafe bool Paint(Surface s, int hotX, int hotY, uint main, uint extra, bool all)
        {
            lock (gate)
            {
                if (!hidden) return false;
                if (cw != s.W || ch != s.H)
                {
                    FreeBits();
                    Native.BITMAPINFOHEADER bi = new Native.BITMAPINFOHEADER(); bi.biSize = 40; bi.biWidth = s.W; bi.biHeight = -s.H; bi.biPlanes = 1; bi.biBitCount = 32;
                    IntPtr p; color = Native.CreateDIBSection(IntPtr.Zero, ref bi, 0, out p, IntPtr.Zero, 0); bits = (int*)p;
                    mask = Native.CreateBitmap(s.W, s.H, 1, 1, new byte[(s.W + 15) / 16 * 2 * s.H]);
                    if (color == IntPtr.Zero || mask == IntPtr.Zero) { FreeBits(); return false; }
                    cw = s.W; ch = s.H;
                }
                int n = cw * ch; int* src = s.Px;
                for (int i = 0; i < n; i++)          // con trỏ cần màu chưa nhân alpha
                {
                    int q = src[i], a = (q >> 24) & 255;
                    bits[i] = a == 0 || a == 255 ? q : (a << 24) | Math.Min(255, ((q >> 16) & 255) * 255 / a) << 16 | Math.Min(255, ((q >> 8) & 255) * 255 / a) << 8 | Math.Min(255, (q & 255) * 255 / a);
                }
                if (!all) { bool ok = Put(hotX, hotY, main); if (extra != 0 && extra != main) Put(hotX, hotY, extra); return ok; }
                bool good = true; foreach (uint id in Ids) good &= Put(hotX, hotY, id);
                return good;
            }
        }

        static bool Put(int hotX, int hotY, uint id)
        {
            Native.ICONINFO ii = new Native.ICONINFO(); ii.xHotspot = hotX; ii.yHotspot = hotY; ii.hbmMask = mask; ii.hbmColor = color;
            IntPtr c = Native.CreateIconIndirect(ref ii); if (c == IntPtr.Zero) return false;
            if (Native.SetSystemCursor(c, id)) return true;       // thành công thì Windows tự giữ và huỷ con trỏ này
            Native.DestroyCursor(c); return false;
        }

        static unsafe void FreeBits()
        {
            if (color != IntPtr.Zero) Native.DeleteObject(color); if (mask != IntPtr.Zero) Native.DeleteObject(mask);
            color = mask = IntPtr.Zero; bits = null; cw = ch = 0;
        }

        public static void Restore()
        {
            lock (gate)
            {
                Native.SystemParametersInfo(Native.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
                hidden = false;
                Learn();
            }
        }
    }
}
