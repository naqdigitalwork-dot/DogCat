using System; using System.Drawing; using System.Drawing.Imaging; using System.IO;
namespace MousePals {
    // Vẽ assets\app.ico từ logo của app (Fx.Logo): mèo đen và chó hồng.
    static class TaoIcon {
        static void Main(string[] a) {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 }; byte[][] png = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++) using (Surface s = Fx.Logo(sizes[i])) using (MemoryStream m = new MemoryStream()) {
                if (sizes[i] == 256) { using (Bitmap c = new Bitmap(s.Bmp)) c.Save(m, ImageFormat.Png); }
                else Dib(s, m);
                png[i] = m.ToArray();
            }
            using (BinaryWriter w = new BinaryWriter(File.Create(a[0]))) {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int at = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++) { w.Write((byte)(sizes[i] % 256)); w.Write((byte)(sizes[i] % 256)); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(png[i].Length); w.Write(at); at += png[i].Length; }
                foreach (byte[] p in png) w.Write(p);
            }
        }
        static unsafe void Dib(Surface s, MemoryStream m) {
            BinaryWriter w = new BinaryWriter(m); int n = s.W, mask = ((n + 31) / 32) * 4;
            w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(n * n * 4 + mask * n); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            for (int y = n - 1; y >= 0; y--) for (int x = 0; x < n; x++) {
                int p = s.Px[y * n + x], A = (p >> 24) & 255; if (A == 0) { w.Write(0); continue; }
                int r = Math.Min(255, ((p >> 16) & 255) * 255 / A), g = Math.Min(255, ((p >> 8) & 255) * 255 / A), b = Math.Min(255, (p & 255) * 255 / A);
                w.Write((A << 24) | (r << 16) | (g << 8) | b);
            }
            w.Write(new byte[mask * n]); w.Flush();
        }
    }
}
