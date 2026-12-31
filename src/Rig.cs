using System;

namespace MousePals
{
    // Hệ toạ độ của mèo: X = phía trước, Y = lên trên, Z = bên phải mèo. Góc tính bằng radian.
    struct V3
    {
        public float X, Y, Z;
        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static V3 operator +(V3 a, V3 b) { return new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static V3 operator -(V3 a, V3 b) { return new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static V3 operator *(V3 a, float k) { return new V3(a.X * k, a.Y * k, a.Z * k); }
        public static V3 Cross(V3 a, V3 b) { return new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); }
        public static V3 Mix(V3 a, V3 b, float t) { return a + (b - a) * t; }
        public float Length { get { return (float)Math.Sqrt(X * X + Y * Y + Z * Z); } }
    }

    static class M
    {
        public const float Pi = 3.14159265f, Tau = 6.2831853f;
        public static float Clamp(float v, float lo, float hi) { return v < lo ? lo : (v > hi ? hi : v); }
        public static float Clamp01(float v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }
        public static float Smooth(float a, float b, float v) { float t = Clamp01((v - a) / (b - a)); return t * t * (3 - 2 * t); }
        public static float Mix(float a, float b, float t) { return a + (b - a) * t; }
        public static float Sin(float v) { return (float)Math.Sin(v); }
        public static float Cos(float v) { return (float)Math.Cos(v); }
        public static float Frac(float v) { return v - (float)Math.Floor(v); }
        // Góc quy về [-pi, pi]
        public static float Wrap(float a) { a = a - Tau * (float)Math.Floor((a + Pi) / Tau); return a; }
    }

    // Toàn bộ là float để trộn hai tư thế bằng một vòng lặp.
    unsafe struct Pose
    {
        public float HipX, HipY, HipR, ChestX, ChestY, ChestR;
        public float HeadX, HeadY, HeadZ, HeadYaw, HeadPitch, HeadRoll, EarL, EarR;
        public float LfX, LfY, LfZ, RfX, RfY, RfZ, LhX, LhY, LhZ, RhX, RhY, RhZ;
        public float TailX, TailY, TailPitch, TailCurl, TailYaw, TailSway, TailLen;
        public float EyeOpen, EyeHappy, EyeDizzy, Mouth;
        public float Tumble, Roll, Spin, JumpY;
        public float FxSleep, FxHeart, FxStar, FxMeow, FxLoad, FxBuzz, FxTapL, FxTapR;

        public static Pose Lerp(Pose a, Pose b, float t)
        {
            Pose r;
            float* pa = (float*)&a, pb = (float*)&b, pr = (float*)&r;
            int n = sizeof(Pose) / 4;
            for (int i = 0; i < n; i++) pr[i] = pa[i] + (pb[i] - pa[i]) * t;
            return r;
        }
    }

    enum Motion { Idle, Walk, Run, Sit, Loading, LieDown, Sleep, WakeUp, LeftPaw, RightPaw, BothPaws, SpinFall, PurrTurn, Stretch, Meow, Roll }

    class ClipInfo
    {
        public Motion Id; public string Name; public int Frames; public bool Loop;
        public ClipInfo(Motion id, string name, int frames, bool loop) { Id = id; Name = name; Frames = frames; Loop = loop; }
        public float Seconds { get { return Frames / Clips.Fps; } }
    }

    static class Clips
    {
        public const float Fps = 24f;

        public static readonly ClipInfo[] All = {
            new ClipInfo(Motion.Idle, "Đứng yên", 32, true), new ClipInfo(Motion.Walk, "Đi", 16, true),
            new ClipInfo(Motion.Run, "Chạy", 12, true), new ClipInfo(Motion.Sit, "Ngồi", 32, true),
            new ClipInfo(Motion.Loading, "Chờ tải", 32, true), new ClipInfo(Motion.LieDown, "Nằm xuống", 32, false),
            new ClipInfo(Motion.Sleep, "Ngủ", 32, true), new ClipInfo(Motion.WakeUp, "Thức dậy", 24, false),
            new ClipInfo(Motion.LeftPaw, "Chân trái", 12, false), new ClipInfo(Motion.RightPaw, "Chân phải", 12, false),
            new ClipInfo(Motion.BothPaws, "Hai chân", 16, false), new ClipInfo(Motion.SpinFall, "Quay rồi ngã", 56, false),
            new ClipInfo(Motion.PurrTurn, "Mừng và xoay", 40, false), new ClipInfo(Motion.Stretch, "Vươn mình", 24, false),
            new ClipInfo(Motion.Meow, "Kêu", 28, false), new ClipInfo(Motion.Roll, "Cuộn tròn", 16, true)
        };

        public static ClipInfo Info(Motion c) { return All[(int)c]; }

        // ---- Tư thế gốc ----
        public static Pose Stand()
        {
            Pose p = new Pose();
            p.HipX = -0.34f; p.HipY = 0.50f; p.HipR = 0.255f;
            p.ChestX = 0.22f; p.ChestY = 0.52f; p.ChestR = 0.25f;
            p.HeadX = 0.40f; p.HeadY = 0.93f;
            p.LfX = 0.28f; p.LfZ = -0.15f; p.RfX = 0.28f; p.RfZ = 0.15f;
            p.LhX = -0.40f; p.LhZ = -0.16f; p.RhX = -0.40f; p.RhZ = 0.16f;
            p.TailX = -0.52f; p.TailY = 0.62f; p.TailPitch = 0.95f; p.TailCurl = 1.25f; p.TailLen = 0.86f;
            p.EyeOpen = 1; p.EyeHappy = 1;
            return p;
        }

        public static Pose Sitting()
        {
            Pose p = Stand();
            p.HipX = -0.10f; p.HipY = 0.31f; p.HipR = 0.335f;
            p.ChestX = 0.05f; p.ChestY = 0.62f; p.ChestR = 0.225f;
            p.HeadX = 0.12f; p.HeadY = 1.10f;
            p.LfX = 0.22f; p.LfZ = -0.10f; p.RfX = 0.22f; p.RfZ = 0.10f;
            p.LhX = 0.06f; p.LhZ = -0.24f; p.RhX = 0.06f; p.RhZ = 0.24f;
            p.TailX = -0.38f; p.TailY = 0.12f; p.TailPitch = 0.0f; p.TailCurl = 0.25f; p.TailYaw = 0.95f; p.TailSway = 0.45f; p.TailLen = 0.86f;
            return p;
        }

        public static Pose Loaf()
        {
            Pose p = Stand();
            p.HipX = -0.30f; p.HipY = 0.27f; p.HipR = 0.29f;
            p.ChestX = 0.12f; p.ChestY = 0.26f; p.ChestR = 0.26f;
            p.HeadX = 0.36f; p.HeadY = 0.46f;
            p.LfX = 0.34f; p.LfZ = -0.13f; p.RfX = 0.34f; p.RfZ = 0.13f;
            p.LhX = -0.16f; p.LhZ = -0.22f; p.RhX = -0.16f; p.RhZ = 0.22f;
            p.TailX = -0.50f; p.TailY = 0.11f; p.TailPitch = 0; p.TailCurl = 0; p.TailYaw = 0.55f; p.TailSway = 2.5f; p.TailLen = 0.80f;
            return p;
        }

        public static Pose Sleeping()
        {
            Pose p = Loaf();
            p.HeadY = 0.37f; p.HeadX = 0.38f; p.HeadPitch = -0.10f; p.HeadRoll = 0.10f;
            p.EyeOpen = 0; p.EyeHappy = -1; p.EarL = 0.25f; p.EarR = 0.15f;
            return p;
        }

        public static Pose Stretching()
        {
            Pose p = Stand();
            p.HipX = -0.32f; p.HipY = 0.60f;
            p.ChestX = 0.22f; p.ChestY = 0.31f; p.ChestR = 0.235f;
            p.HeadX = 0.40f; p.HeadY = 0.60f; p.HeadPitch = 0.05f;
            p.LfX = 0.66f; p.LfZ = -0.13f; p.RfX = 0.66f; p.RfZ = 0.13f;
            p.TailX = -0.48f; p.TailY = 0.76f; p.TailPitch = 1.25f; p.TailCurl = 0.75f;
            return p;
        }

        static Pose OnBack()
        {
            Pose p = Stand();
            p.HipX = -0.30f; p.HipY = 0.36f; p.ChestX = 0.22f; p.ChestY = 0.36f;
            p.HeadX = 0.58f; p.HeadY = 0.36f; p.HeadPitch = -1.05f;
            p.LfX = 0.24f; p.LfY = -0.12f; p.LfZ = -0.17f; p.RfX = 0.34f; p.RfY = -0.10f; p.RfZ = 0.17f;
            p.LhX = -0.34f; p.LhY = -0.12f; p.LhZ = -0.18f; p.RhX = -0.24f; p.RhY = -0.10f; p.RhZ = 0.18f;
            p.TailX = -0.50f; p.TailY = 0.42f; p.TailPitch = 0.05f; p.TailCurl = -0.15f; p.TailLen = 0.80f;
            p.EyeDizzy = 1; p.FxStar = 1;
            return p;
        }

        public static Pose Ball()
        {
            Pose p = Stand();
            p.HipX = -0.10f; p.HipY = 0.38f; p.HipR = 0.35f;
            p.ChestX = 0.08f; p.ChestY = 0.42f; p.ChestR = 0.33f;
            p.HeadX = 0.14f; p.HeadY = 0.52f;
            p.LfX = 0.20f; p.LfY = 0.16f; p.LfZ = -0.10f; p.RfX = 0.20f; p.RfY = 0.16f; p.RfZ = 0.10f;
            p.LhX = -0.02f; p.LhY = 0.08f; p.LhZ = -0.12f; p.RhX = -0.02f; p.RhY = 0.08f; p.RhZ = 0.12f;
            p.TailX = -0.34f; p.TailY = 0.22f; p.TailPitch = -0.9f; p.TailCurl = -1.6f; p.TailLen = 0.30f;
            p.EarL = 0.9f; p.EarR = 0.9f;
            return p;
        }

        // Chỉ có cái đầu, dùng làm biểu tượng.
        public static Pose HeadOnly()
        {
            Pose p = Stand();
            p.HeadX = 0; p.HeadY = 1; p.HipX = -0.05f; p.HipY = 1.10f; p.ChestX = 0; p.ChestY = 1.10f; p.HipR = p.ChestR = 0.10f;
            p.LfX = p.RfX = p.LhX = p.RhX = -0.05f; p.LfY = p.RfY = p.LhY = p.RhY = 0.95f; p.LfZ = p.LhZ = -0.05f; p.RfZ = p.RhZ = 0.05f;
            p.TailX = 0; p.TailY = 1; p.TailLen = 0.02f;
            return p;
        }

        // Chuỗi tư thế mốc: t0,pose0,t1,pose1...
        static Pose Keys(float u, float[] times, Pose[] poses)
        {
            if (u <= times[0]) return poses[0];
            for (int i = 1; i < times.Length; i++)
                if (u <= times[i]) return Pose.Lerp(poses[i - 1], poses[i], M.Smooth(times[i - 1], times[i], u));
            return poses[poses.Length - 1];
        }

        static void Step(float ph, float stride, float lift, float duty, out float dx, out float dy)
        {
            ph = M.Frac(ph);
            if (ph < duty) { dx = M.Mix(stride, -stride, ph / duty); dy = 0; }
            else { float q = (ph - duty) / (1 - duty); dx = M.Mix(-stride, stride, q * q * (3 - 2 * q)); dy = lift * M.Sin(M.Pi * q); }
        }

        static float Blink(float u, float at) { float d = Math.Abs(u - at); return d > 0.035f ? 1 : d / 0.035f; }

        public static Pose Walking(float ph)
        {
            Pose p = Stand();
            float dx, dy;
            Step(ph, 0.20f, 0.15f, 0.60f, out dx, out dy); p.LhX += dx; p.LhY += dy;
            Step(ph + 0.25f, 0.20f, 0.15f, 0.60f, out dx, out dy); p.LfX += dx; p.LfY += dy;
            Step(ph + 0.50f, 0.20f, 0.15f, 0.60f, out dx, out dy); p.RhX += dx; p.RhY += dy;
            Step(ph + 0.75f, 0.20f, 0.15f, 0.60f, out dx, out dy); p.RfX += dx; p.RfY += dy;
            float b = M.Sin(M.Tau * 2 * ph);
            p.HipY += 0.018f * b; p.ChestY -= 0.018f * b; p.HeadY += 0.022f * M.Sin(M.Tau * 2 * ph + 0.8f);
            p.HeadX += 0.02f; p.HeadRoll = 0.04f * M.Sin(M.Tau * ph);
            p.TailPitch -= 0.12f; p.TailCurl += 0.30f * M.Sin(M.Tau * ph); p.TailSway = 0.45f * M.Sin(M.Tau * ph + 0.6f);
            return p;
        }

        public static Pose Running(float ph)
        {
            Pose p = Stand();
            float dx, dy;
            Step(ph, 0.36f, 0.16f, 0.42f, out dx, out dy); p.LfX += dx + 0.06f; p.LfY += dy;
            Step(ph + 0.09f, 0.36f, 0.16f, 0.42f, out dx, out dy); p.RfX += dx + 0.06f; p.RfY += dy;
            Step(ph + 0.50f, 0.36f, 0.16f, 0.42f, out dx, out dy); p.LhX += dx; p.LhY += dy;
            Step(ph + 0.59f, 0.36f, 0.16f, 0.42f, out dx, out dy); p.RhX += dx; p.RhY += dy;
            float a = M.Sin(M.Tau * ph), c = M.Cos(M.Tau * ph);
            p.ChestY = 0.47f + 0.06f * a; p.HipY = 0.47f - 0.06f * a;
            p.ChestX += 0.05f + 0.05f * c; p.HipX -= 0.05f * c;
            p.HeadX = 0.52f + 0.05f * c; p.HeadY = 0.83f + 0.05f * a; p.HeadPitch = 0.06f * a;
            p.EarL = p.EarR = 0.35f; p.JumpY = 0.06f + 0.06f * M.Sin(M.Tau * ph + 2.2f);
            p.TailX = -0.55f - 0.05f * c; p.TailY = 0.58f - 0.06f * a;
            p.TailPitch = 0.62f + 0.12f * a; p.TailCurl = 0.10f - 0.25f * a; p.TailLen = 0.84f;
            return p;
        }

        // Ôm đồ kéo đi: hai chân trước giữ phía trước, chân sau bước theo.
        public static Pose Dragging(float ph, float moving)
        {
            Pose p = Stretching();
            float dx, dy;
            Step(ph, 0.16f * moving, 0.12f * moving, 0.6f, out dx, out dy); p.LhX += dx; p.LhY += dy;
            Step(ph + 0.5f, 0.16f * moving, 0.12f * moving, 0.6f, out dx, out dy); p.RhX += dx; p.RhY += dy;
            p.HipY += 0.02f * M.Sin(M.Tau * 2 * ph) * moving;
            p.TailSway = 0.4f * M.Sin(M.Tau * ph); p.TailCurl += 0.2f * M.Sin(M.Tau * ph);
            return p;
        }

        static Pose Paw(float u, bool left, bool right)
        {
            Pose p = Stand();
            float raise = M.Smooth(0, 0.18f, u) * (1 - M.Smooth(0.22f, 0.34f, u));
            float hit = M.Smooth(0.22f, 0.34f, u) * (1 - M.Smooth(0.68f, 1, u));
            bool both = left && right;
            float dx = 0.22f * raise + 0.34f * hit, dy = 0.42f * raise;
            if (left) { p.LfX += dx; p.LfY += dy; p.LfZ += 0.04f * hit; }
            if (right) { p.RfX += dx; p.RfY += dy; p.RfZ -= 0.04f * hit; }
            p.ChestY += 0.05f * raise - 0.14f * hit; p.ChestX += 0.05f * hit;
            p.HeadY += 0.06f * raise - 0.22f * hit; p.HeadX += -0.03f * raise + 0.05f * hit; p.HeadPitch = 0.10f * raise - 0.12f * hit;
            p.HipY += 0.05f * hit;
            if (both) { p.JumpY = 0.16f * raise; p.TailPitch -= 0.35f * raise; }
            p.TailSway = 0.35f * M.Sin(u * 8);
            float mark = u < 0.32f ? 0 : M.Clamp01(1 - (u - 0.32f) / 0.45f);
            if (left) p.FxTapL = mark;
            if (right) p.FxTapR = mark;
            return p;
        }

        // u chạy 0..1 trong một clip.
        public static Pose Eval(Motion clip, float u)
        {
            float w = M.Tau * u;
            Pose p;
            switch (clip)
            {
                case Motion.Walk: return Walking(u);
                case Motion.Run: return Running(u);
                case Motion.Sit:
                    p = Sitting();
                    p.ChestR += 0.008f * M.Sin(w); p.HeadY += 0.012f * M.Sin(w); p.HeadYaw = 0.10f * M.Sin(w);
                    p.TailSway += 0.35f * M.Sin(w); p.EyeOpen = Blink(u, 0.7f);
                    return p;
                case Motion.Loading:
                    p = Sitting();
                    p.HeadRoll = 0.14f * M.Sin(w); p.HeadY += 0.02f * M.Sin(2 * w); p.TailSway += 0.6f * M.Sin(w); p.FxLoad = 1;
                    p.EyeOpen = Blink(u, 0.4f);
                    return p;
                case Motion.LieDown:
                    return Keys(u, new float[] { 0, 0.26f, 0.42f, 0.70f, 0.82f, 1 },
                        new Pose[] { Stand(), Sitting(), Sitting(), Loaf(), Loaf(), Sleeping() });
                case Motion.Sleep:
                    p = Sleeping();
                    p.HipR += 0.014f * M.Sin(w); p.ChestR += 0.010f * M.Sin(w); p.HeadY += 0.012f * M.Sin(w); p.FxSleep = 1;
                    return p;
                case Motion.WakeUp:
                {
                    Pose awake = Loaf(), sq = Stretching(), st = Stand();
                    sq.EyeOpen = 0; sq.EyeHappy = -1; st.EyeOpen = 0.1f;
                    return Keys(u, new float[] { 0, 0.14f, 0.26f, 0.46f, 0.66f, 0.84f, 1 },
                        new Pose[] { Sleeping(), awake, awake, sq, sq, st, Stand() });
                }
                case Motion.LeftPaw: return Paw(u, true, false);
                case Motion.RightPaw: return Paw(u, false, true);
                case Motion.BothPaws: return Paw(u, true, true);
                case Motion.SpinFall:
                {
                    Pose dizzy = Walking(u * 6); dizzy.EyeDizzy = 1;
                    float fall = M.Smooth(0.30f, 0.42f, u), up = M.Smooth(0.82f, 0.96f, u);
                    Pose back = OnBack();
                    float k = M.Sin(u * 40) * (1 - up);
                    back.LfX += 0.05f * k; back.RfX -= 0.05f * k; back.LhX -= 0.05f * k; back.RhX += 0.05f * k;
                    p = Pose.Lerp(dizzy, back, fall);
                    p = Pose.Lerp(p, Stand(), up);
                    p.Spin = M.Tau * 2 * M.Smooth(0, 0.36f, u) + 0.6f * fall * (1 - up);
                    p.Roll = 2.75f * fall + (M.Tau - 2.75f) * up;
                    p.JumpY = 0.22f * M.Sin(M.Pi * M.Clamp01((u - 0.28f) / 0.14f)) - 0.08f * fall * (1 - up);
                    p.FxStar = M.Smooth(0.36f, 0.44f, u) * (1 - M.Smooth(0.86f, 1, u));
                    return p;
                }
                case Motion.PurrTurn:
                {
                    p = Walking(u * 3);
                    float on = M.Smooth(0, 0.12f, u) * (1 - M.Smooth(0.88f, 1, u));
                    p.EyeOpen = 1 - on; p.EyeHappy = 1; p.Spin = M.Tau * M.Smooth(0.06f, 0.94f, u);
                    p.HeadPitch = 0.14f * on; p.HeadZ = 0.012f * on * M.Sin(u * 150); p.HeadRoll = 0.08f * M.Sin(w * 2);
                    p.FxHeart = on; p.FxBuzz = on;
                    return p;
                }
                case Motion.Stretch:
                {
                    Pose sq = Stretching(), eyes = Stretching();
                    eyes.EyeOpen = 0; eyes.EyeHappy = -1; eyes.HipY += 0.03f; eyes.LfX += 0.05f; eyes.RfX += 0.05f;
                    return Keys(u, new float[] { 0, 0.25f, 0.50f, 0.72f, 1 }, new Pose[] { Stand(), sq, eyes, eyes, Stand() });
                }
                case Motion.Meow:
                {
                    p = Stand();
                    float on = M.Smooth(0.04f, 0.18f, u) * (1 - M.Smooth(0.72f, 0.92f, u));
                    p.Mouth = on * (0.80f + 0.20f * M.Sin(u * 30)); p.EyeOpen = 1 - on; p.EyeHappy = 1;
                    p.HeadPitch = 0.34f * on; p.HeadY += 0.05f * on; p.HeadX -= 0.02f * on; p.EarL = p.EarR = 0.30f * on;
                    p.TailSway = 0.4f * M.Sin(w); p.FxMeow = on;
                    return p;
                }
                case Motion.Roll:
                    p = Ball(); p.Tumble = w; p.JumpY = 0.02f;
                    return p;
                default:
                    p = Stand();
                    p.HipR += 0.007f * M.Sin(w); p.ChestR += 0.007f * M.Sin(w); p.HeadY += 0.012f * M.Sin(w);
                    p.TailCurl += 0.35f * M.Sin(w); p.TailSway = 0.45f * M.Sin(w + 1.1f); p.EyeOpen = Blink(u, 0.62f);
                    return p;
            }
        }
    }
}
