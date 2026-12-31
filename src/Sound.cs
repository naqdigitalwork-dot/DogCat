using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace MousePals
{
    enum Cue { Meow, Purr, Dizzy, Wake, Bark, Pant, Whine, Yip }      // bốn tiếng mèo, rồi bốn tiếng chó theo cùng thứ tự

    // Tiếng gâu là bản thu chó thật; các tiếng còn lại tự tổng hợp bằng công thức.
    // Lớp này không đụng tới loa nên kiểm tra được mà không phát ra tiếng.
    static class Synth
    {
        public const int Rate = 48000;
        struct Formant { public float F, W, A; public Formant(float f, float w, float a) { F = f; W = w; A = a; } }

        public static Cue For(Cue cat, bool dog) { return dog ? cat + 4 : cat; }

        // Tiếng sủa có nhiều bản khác nhau để nghe không lặp như máy; các tiếng khác một bản.
        public static int Count(Cue c) { return c == Cue.Bark ? 4 : 1; }

        public static float[] Make(Cue c, int variant = 0)
        {
            if (c == Cue.Bark)
                switch (variant)
                {
                    case 1: return Woof(2);
                    case 2: return Join(Woof(4), Woof(1), 0.43f);
                    case 3: return Join(Woof(3), Woof(2), 0.40f);
                    default: return Join(Woof(1), Woof(2), 0.38f);
                }
            switch (c)
            {
                case Cue.Meow: return Voice(0.56f, 21, 0.012f, 0, 0, new float[] { 0, 600, 0.18f, 820, 0.42f, 890, 0.72f, 760, 1, 540 }, new float[] { 0, 0.05f, 0.14f, 0.35f, 0.40f, 1, 0.68f, 0.8f, 1, 0.12f });
                case Cue.Dizzy: return Voice(1.15f, 22, 0.05f, 6.5f, 0.35f, new float[] { 0, 640, 0.2f, 720, 0.6f, 560, 1, 330 }, new float[] { 0, 0.1f, 0.2f, 0.9f, 0.55f, 0.7f, 1, 0.1f });
                case Cue.Wake: return Voice(0.34f, 23, 0.02f, 27, 0.75f, new float[] { 0, 430, 0.5f, 560, 1, 840 }, new float[] { 0, 0.05f, 0.6f, 0.2f, 1, 0.55f });
                case Cue.Pant: return Pant(1.75f);
                case Cue.Whine: return Voice(1.10f, 43, 0.045f, 0, 0, new float[] { 0, 820, 0.18f, 1180, 0.55f, 960, 1, 560 }, new float[] { 0, 0.05f, 0.3f, 0.30f, 0.7f, 0.22f, 1, 0.05f });
                case Cue.Yip: return Voice(0.42f, 44, 0.015f, 0, 0, new float[] { 0, 620, 0.45f, 1150, 1, 760 }, new float[] { 0, 0.05f, 0.5f, 0.35f, 1, 0.08f });
                default: return Purr(1.75f);
            }
        }

        // Nội suy qua các mốc (vị trí 0..1, giá trị).
        static float At(float[] k, float u)
        {
            for (int i = 2; i < k.Length; i += 2)
                if (u <= k[i]) { float t = (u - k[i - 2]) / (k[i] - k[i - 2]); t = t * t * (3 - 2 * t); return k[i - 1] + (k[i + 1] - k[i - 1]) * t; }
            return k[k.Length - 1];
        }

        static float Edge(float t, float len, float a, float r) { return M.Clamp01(t / a) * M.Clamp01((len - t) / r); }

        static float[] Level(float[] d, float peak)
        {
            float m = 0; foreach (float v in d) m = Math.Max(m, Math.Abs(v));
            if (m > 0) for (int i = 0; i < d.Length; i++) d[i] *= peak / m;
            return d;
        }

        // Giọng: các hoạ âm của f0 đi qua khuôn miệng mở dần rồi khép lại (m-i-a-o).
        static float[] Voice(float len, int seed, float vibrato, float rollHz, float rollDepth, float[] pitch, float[] mouth, float air = 0.10f, float attack = 0.03f, float release = 0.16f)
        {
            int n = (int)(len * Rate); float[] d = new float[n]; double ph = 0; Random r = new Random(seed); float drift = 0, breath = 0; const int H = 18; float[] amp = new float[H + 1];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, u = t / len, open = At(mouth, u);
                drift += ((float)r.NextDouble() * 2 - 1 - drift) * 0.0009f;
                float f0 = At(pitch, u) * (1 + vibrato * M.Sin(M.Tau * 6.2f * t) + drift * 0.35f); ph += f0 / Rate; if (ph > 1) ph -= 1;
                if (i % 48 == 0)
                {
                    // Khép miệng: tiếng mũi, tối. Mở miệng: sáng dần, cộng hưởng đi từ "i" sang "a" rồi "o".
                    float back = M.Clamp01((u - 0.45f) / 0.5f);
                    Formant[] fs = { new Formant(480 + 760 * open, 260, 1), new Formant(2650 - 1250 * back, 420, 0.15f + 0.75f * open), new Formant(3900 - 500 * back, 700, 0.35f * open) };
                    for (int h = 1; h <= H; h++)
                    {
                        float f = f0 * h, g = 0.03f; if (f > 11000) { amp[h] = 0; continue; }
                        foreach (Formant q in fs) { float x = (f - q.F) / q.W; g += q.A / (1 + x * x); }
                        amp[h] = g * (float)Math.Pow(h, -0.55 - 0.9 * (1 - open));
                    }
                }
                float s = 0; for (int h = 1; h <= H; h++) if (amp[h] > 0) s += amp[h] * (float)Math.Sin(M.Tau * ph * h + h * h * 0.7);
                breath += ((float)r.NextDouble() * 2 - 1 - breath) * 0.45f;
                float roll = rollDepth > 0 ? 1 - rollDepth * (0.5f + 0.5f * M.Sin(M.Tau * rollHz * t)) : 1;
                d[i] = (s + breath * air * open) * roll * (0.35f + 0.65f * open) * Edge(t, len, attack, release);
            }
            return Level(d, 0.80f);
        }

        // Tiếng sủa của chó thật, nhúng sẵn trong exe (nguồn ghi trong HUONG_DAN.md, cắt bằng tools/cat_tieng_gau.py): WAV 48 kHz, một kênh, 16 bit.
        static float[] Woof(int k)
        {
            using (Stream f = typeof(Synth).Assembly.GetManifestResourceStream("gau" + k + ".wav"))
            using (BinaryReader r = new BinaryReader(f))
            {
                r.ReadBytes(12);
                while (true)
                {
                    uint id = r.ReadUInt32(); int size = r.ReadInt32();
                    if (id != 0x61746164) { r.ReadBytes(size + (size & 1)); continue; }      // "data"
                    float[] d = new float[size / 2]; for (int i = 0; i < d.Length; i++) d[i] = r.ReadInt16() / 32768f; return d;
                }
            }
        }

        static float[] Join(float[] a, float[] b, float gap)
        {
            int o = (int)(gap * Rate); float[] d = new float[Math.Max(a.Length, o + b.Length)];
            for (int i = 0; i < a.Length; i++) d[i] += a[i];
            for (int i = 0; i < b.Length; i++) d[o + i] += b[i];
            return Level(d, 0.80f);
        }

        // Thở hổn hển khi mừng: hơi ra và hơi vào thay nhau, khoảng 4 nhịp mỗi giây.
        static float[] Pant(float len)
        {
            int n = (int)(len * Rate); float[] d = new float[n]; Random r = new Random(45); float a = 0, b = 0, c = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, beat = t * 8.4f, u = M.Frac(beat); bool outward = ((int)beat & 1) == 0;
                float w = (float)r.NextDouble() * 2 - 1, cut = outward ? 0.16f : 0.27f;
                a += (w - a) * cut; b += (a - b) * cut; c += (b - c) * 0.055f;
                float puff = M.Smooth(0, 0.22f, u) * (1 - M.Smooth(0.35f, 0.95f, u));
                d[i] = (b - c) * puff * (outward ? 1 : 0.55f) * Edge(t, len, 0.04f, 0.25f);
            }
            return Level(d, 0.55f);
        }

        // Rừ rừ: khoảng 26 nhịp mỗi giây, hít vào nhẹ hơn thở ra.
        static float[] Purr(float len)
        {
            int n = (int)(len * Rate); float[] d = new float[n]; double beat = 0; Random r = new Random(31); float a = 0, b = 0, c = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, u = t / len; bool inhale = u > 0.52f;
                beat += (inhale ? 28.5 : 25.0) / Rate; if (beat > 1) beat -= 1;
                float w = (float)r.NextDouble() * 2 - 1; a += (w - a) * 0.085f; b += (a - b) * 0.085f; c += (b - c) * 0.012f;
                float pulse = (float)Math.Exp(-beat * 5.5) * M.Clamp01((float)beat / 0.05f), dip = 1 - 0.85f * (float)Math.Exp(-Math.Pow((u - 0.52) / 0.035, 2));
                float body = 0.5f * (float)Math.Sin(M.Tau * beat * 5) + 0.35f * (float)Math.Sin(M.Tau * beat * 9 + 1);
                d[i] = ((b - c) * 5.5f + body * 0.55f) * pulse * dip * (inhale ? 0.72f : 1) * Edge(t, len, 0.12f, 0.25f);
            }
            return Level(d, 0.60f);
        }
    }

    // Trộn và phát. Loa chỉ mở khi có tiếng, im vài giây thì đóng lại.
    static class Sound
    {
        [StructLayout(LayoutKind.Sequential, Pack = 2)] struct WAVEFORMATEX { public ushort Tag, Channels; public uint Rate, Bytes; public ushort Align, Bits, Extra; }
        [StructLayout(LayoutKind.Sequential)] struct WAVEHDR { public IntPtr Data; public uint Length, Recorded; public IntPtr User; public uint Flags, Loops; public IntPtr Next, Reserved; }
        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, uint device, ref WAVEFORMATEX f, IntPtr callback, IntPtr inst, uint flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);

        class Voice { public Cue Cue; public float[] Data; public double At, Step; public float Gain; public bool Fade; public float Out = 1; }

        const int Block = 480, Blocks = 5;                 // 5 khối 10 ms: trễ khoảng 50 ms
        static readonly object gate = new object();
        static readonly List<Voice> voices = new List<Voice>();
        static readonly Dictionary<Cue, float[][]> bank = new Dictionary<Cue, float[][]>();
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static readonly Random dice = new Random();
        static Thread thread; static volatile bool failed;
        public static volatile int Played; public static volatile string Problem = "";

        public static float Gain(int level) { return level <= 0 ? 0 : (level == 1 ? 0.22f : (level == 2 ? 0.50f : 0.95f)); }

        // force: 1 là bình thường; mèo kêu to hay nhỏ theo âm lượng máy.
        public static void Play(Cue c, int level, float force)
        {
            float g = Gain(level); if (g <= 0) return;
            lock (gate)
            {
                Warm();
                foreach (Voice o in voices) o.Fade = true;      // chỉ một giọng mèo mỗi lúc
                if (voices.Count > 12) voices.RemoveAt(0);
                Voice v = new Voice(); v.Cue = c; v.Gain = g * M.Clamp(force, 0.3f, 1.3f);
                v.Step = (0.96 + dice.NextDouble() * 0.08) * (c == Cue.Meow || c == Cue.Bark ? 1.14 - 0.14 * force : 1);     // kêu to thì trầm hơn một chút
                voices.Add(v); Played++;
            }
            wake.Set();
        }

        // Tính sẵn các tiếng để tiếng đầu tiên không bị trễ.
        public static void Warm()
        {
            lock (gate)
            {
                if (thread != null) return;
                thread = new Thread(Loop); thread.IsBackground = true; thread.Name = "MousePals tiếng"; thread.Priority = ThreadPriority.AboveNormal; thread.Start();
            }
        }

        public static void Quiet() { lock (gate) foreach (Voice v in voices) v.Fade = true; }

        // Hai lần kêu liền nhau không dùng cùng một bản.
        static int before = -1;
        public static int Pick(Cue c)
        {
            int n = Synth.Count(c); if (n < 2) return 0;
            int k; lock (gate) { k = dice.Next(before < 0 ? n : n - 1); if (before >= 0 && k >= before) k++; before = k; } return k;
        }

        static bool Mix(float[] mix)
        {
            Array.Clear(mix, 0, mix.Length);
            lock (gate)
            {
                foreach (Voice v in voices)
                {
                    if (v.Data == null) v.Data = bank[v.Cue][Pick(v.Cue)];
                    for (int i = 0; i < mix.Length; i++)
                    {
                        int k = (int)v.At; if (k + 1 >= v.Data.Length || v.Out <= 0) { v.At = v.Data.Length; break; }
                        float f = (float)(v.At - k); mix[i] += (v.Data[k] + (v.Data[k + 1] - v.Data[k]) * f) * v.Gain * v.Out;
                        v.At += v.Step; if (v.Fade) v.Out -= 1f / 1400;
                    }
                }
                voices.RemoveAll(delegate(Voice v) { return v.Data != null && v.At + 1 >= v.Data.Length; });
                return voices.Count > 0;
            }
        }

        static void Loop()
        {
            foreach (Cue c in Enum.GetValues(typeof(Cue))) { float[][] all = new float[Synth.Count(c)][]; for (int i = 0; i < all.Length; i++) all[i] = Synth.Make(c, i); bank[c] = all; }      // chỉ luồng này đụng tới bank
            while (true)
            {
                bool any; lock (gate) any = voices.Count > 0;
                if (!any) { wake.WaitOne(); continue; }
                try { Session(); }
                catch (Exception e) { Fail(e.Message); }
            }
        }

        static void Fail(string why)
        {
            lock (gate) voices.Clear();
            if (failed) return;
            failed = true; Problem = "Không phát được tiếng kêu: " + why; Log.Write(Problem);
        }

        static void Session()
        {
            WAVEFORMATEX f = new WAVEFORMATEX(); f.Tag = 1; f.Channels = 1; f.Rate = Synth.Rate; f.Bits = 16; f.Align = 2; f.Bytes = Synth.Rate * 2;
            int size = Marshal.SizeOf(typeof(WAVEHDR)), done = 0; IntPtr h; float[] mix = new float[Block]; short[] pcm = new short[Block];
            using (AutoResetEvent ready = new AutoResetEvent(false))
            {
                int err = waveOutOpen(out h, 0xFFFFFFFF, ref f, ready.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000);
                if (err != 0) { Fail("máy không có loa hoặc loa đang bận (mã " + err + ")"); return; }
                failed = false; Problem = "";
                IntPtr mem = Marshal.AllocHGlobal(Blocks * (size + Block * 2)); IntPtr[] hdr = new IntPtr[Blocks];
                try
                {
                    for (int i = 0; i < Blocks; i++)
                    {
                        hdr[i] = IntPtr.Add(mem, i * size); WAVEHDR w = new WAVEHDR(); w.Data = IntPtr.Add(mem, Blocks * size + i * Block * 2); w.Length = Block * 2;
                        Marshal.StructureToPtr(w, hdr[i], false); err = waveOutPrepareHeader(h, hdr[i], size); if (err != 0) { Fail("mã " + err); return; }
                    }
                    int flags = Marshal.OffsetOf(typeof(WAVEHDR), "Flags").ToInt32(), quiet = 0; bool[] sent = new bool[Blocks];
                    while (quiet < 300)          // im 3 giây thì đóng loa
                    {
                        int i = done % Blocks;
                        if (sent[i] && (Marshal.ReadInt32(hdr[i], flags) & 1) == 0) { if (!ready.WaitOne(1000)) { Fail("loa ngừng nhận tiếng"); return; } continue; }
                        quiet = Mix(mix) ? 0 : quiet + 1;
                        for (int k = 0; k < Block; k++) { float v = mix[k]; if (v > 0.8f || v < -0.8f) v = Math.Sign(v) * (0.8f + 0.2f * (float)Math.Tanh((Math.Abs(v) - 0.8f) / 0.2f)); pcm[k] = (short)(v * 32000); }
                        Marshal.Copy(pcm, 0, IntPtr.Add(mem, Blocks * size + i * Block * 2), Block);
                        err = waveOutWrite(h, hdr[i], size); if (err != 0) { Fail("mã " + err); return; }      // rút loa giữa chừng
                        sent[i] = true; done++;
                    }
                }
                finally
                {
                    waveOutReset(h); foreach (IntPtr p in hdr) if (p != IntPtr.Zero) waveOutUnprepareHeader(h, p, size);
                    waveOutClose(h); Marshal.FreeHGlobal(mem);
                }
            }
        }
    }
}
