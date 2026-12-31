using System;
using System.Drawing;
using System.Threading.Tasks;

namespace MousePals
{
    enum Coat { Black, Orange, DogBlack, DogPink }

    static class Pets
    {
        public const int Count = 4;
        public static bool IsDog(Coat c) { return c >= Coat.DogBlack; }
        public static bool Dark(Coat c) { return c == Coat.Black || c == Coat.DogBlack; }
        public static string Toy(Coat c, bool title) { return IsDog(c) ? (title ? "Khúc xương" : "khúc xương") : (title ? "Cuộn len" : "cuộn len"); }
        public static string Mark(Coat c) { return IsDog(c) ? "Khúc xương chỉ điểm bấm" : "Chấm vàng chỉ điểm bấm"; }
        public static string Name(Coat c) { return new string[] { "Mèo đen", "Mèo cam", "Chó đen", "Chó hồng" }[(int)c]; }
    }

    // Vị trí các bộ phận trên ảnh sau khi vẽ, dùng cho hiệu ứng và chế độ xem xương.
    class CatLayout
    {
        public float S;
        public PointF Head, EarTop, Forehead, Mouth, PawL, PawR, Body, Origin;
        public float ForeheadFacing;
        public PointF Hip, Mid, Chest, Neck;
        public PointF[] Ear = new PointF[4];         // gốc trái, chóp trái, gốc phải, chóp phải
        public PointF[] Legs = new PointF[16];       // LF, RF, LH, RH: vai, gối, cổ chân, mũi chân
        public PointF[] Tail = new PointF[CatRenderer.TailPoints];
    }

    // Vẽ mèo bằng trường khoảng cách: mỗi khúc xương là một viên thuốc 3D chiếu xuống 2D,
    // các khúc hoà vào nhau ở khớp, viền trắng là dải khoảng cách bên ngoài.
    unsafe sealed class CatRenderer
    {
        public const int TailPoints = 13;
        public const float CamPitch = 0.40f;
        public static readonly float Cp = (float)Math.Cos(CamPitch), Sp = (float)Math.Sin(CamPitch);
        const int SS = 2, Body = 0, Head = 1, Tail = 2, Leg0 = 3, Snout = 7, Nose = 8, EarL = 9, EarR = 10, Tongue = 11;
        const float Outline = 0.060f, HeadR = 0.345f, Far = 1e6f;

        struct Cap
        {
            public float Ax, Ay, Az, Dx, Dy, Dz, Inv, Ra, Dr, K, U0, Du;
            public int X0, X1, Y0, Y1; public byte G;
        }
        struct Blob { public float Ax, Ay, Dx, Dy, Inv, Ra, Dr, Alpha; public float X0, X1, Y0, Y1; }

        readonly Cap[] caps = new Cap[48];
        readonly Blob[] blobs = new Blob[48];
        int n, nb;
        float[] dist = new float[0], depth = new float[0];
        byte[] part = new byte[0];
        float[] shadow = new float[0];
        int sw, sh, shw, shh;

        // Trạng thái của lượt vẽ hiện tại
        float S, ox, oy, sinH, cosH, sinT, cosT, sinR, cosR, jump;
        const float TumbleY = 0.40f, RollY = 0.36f;
        V3 hf, hu, hr; float hx, hy, hR;   // khung đầu trong hệ thế giới, tâm và bán kính đầu theo điểm ảnh SS
        Pose P; bool dog, orange, dark; float clock;

        V3 Dir(V3 v)
        {
            float x = v.X * cosT + v.Y * sinT, y = -v.X * sinT + v.Y * cosT, z = v.Z;
            float y2 = y * cosR - z * sinR, z2 = y * sinR + z * cosR;
            return new V3(x * cosH - z2 * sinH, y2, x * sinH + z2 * cosH);
        }

        V3 World(V3 p)
        {
            float x = p.X, y = p.Y - TumbleY;
            float x1 = x * cosT + y * sinT, y1 = -x * sinT + y * cosT + TumbleY - RollY;
            float y2 = y1 * cosR - p.Z * sinR + RollY + jump, z2 = y1 * sinR + p.Z * cosR;
            return new V3(x1 * cosH - z2 * sinH, y2, x1 * sinH + z2 * cosH);
        }

        PointF Screen(V3 w) { return new PointF(ox + w.X * S, oy + (-w.Y * Cp + w.Z * Sp) * S); }

        void Add(V3 a, V3 b, float ra, float rb, int g, float k, float u0, float u1, float shade)
        {
            V3 wa = World(a), wb = World(b);
            float s = S * SS;
            PointF pa = Screen(wa), pb = Screen(wb);
            Cap c = new Cap();
            c.Ax = pa.X * SS; c.Ay = pa.Y * SS; c.Az = (wa.Z * Cp + wa.Y * Sp) * s;
            c.Dx = pb.X * SS - c.Ax; c.Dy = pb.Y * SS - c.Ay; c.Dz = (wb.Z * Cp + wb.Y * Sp) * s - c.Az;
            float l2 = c.Dx * c.Dx + c.Dy * c.Dy; c.Inv = l2 > 1e-4f ? 1 / l2 : 0;
            c.Ra = ra * s; c.Dr = (rb - ra) * s; c.K = k * s; c.G = (byte)g; c.U0 = u0; c.Du = u1 - u0;
            float pad = Math.Max(ra, rb) * s + Outline * s + c.K * 0.5f + 2;
            c.X0 = Math.Max(0, (int)(Math.Min(c.Ax, c.Ax + c.Dx) - pad)); c.X1 = Math.Min(sw - 1, (int)(Math.Max(c.Ax, c.Ax + c.Dx) + pad));
            c.Y0 = Math.Max(0, (int)(Math.Min(c.Ay, c.Ay + c.Dy) - pad)); c.Y1 = Math.Min(sh - 1, (int)(Math.Max(c.Ay, c.Ay + c.Dy) + pad));
            caps[n++] = c;
            if (shade <= 0) return;
            // Bóng đổ xuống nền, lệch sang phải theo độ cao.
            Blob q = new Blob();
            float ha = Math.Max(0, wa.Y), hb = Math.Max(0, wb.Y);
            q.Ax = wa.X + ha * 0.42f; q.Ay = wa.Z + ha * 0.06f;
            q.Dx = wb.X + hb * 0.42f - q.Ax; q.Dy = wb.Z + hb * 0.06f - q.Ay;
            l2 = q.Dx * q.Dx + q.Dy * q.Dy; q.Inv = l2 > 1e-6f ? 1 / l2 : 0;
            q.Ra = ra; q.Dr = rb - ra; q.Alpha = shade * (float)Math.Exp(-0.95f * Math.Min(ha, hb));
            float m = Math.Max(ra, rb) + 0.14f;
            q.X0 = Math.Min(q.Ax, q.Ax + q.Dx) - m; q.X1 = Math.Max(q.Ax, q.Ax + q.Dx) + m;
            q.Y0 = Math.Min(q.Ay, q.Ay + q.Dy) - m; q.Y1 = Math.Max(q.Ay, q.Ay + q.Dy) + m;
            blobs[nb++] = q;
        }

        void Leg(CatLayout lay, int i, V3 joint, V3 paw, float bend)
        {
            V3 ankle = new V3(paw.X, paw.Y + 0.10f, paw.Z);
            float slack = M.Clamp(0.42f - (joint - ankle).Length, 0, 0.20f);
            V3 knee = V3.Mix(joint, ankle, 0.5f) + new V3(bend * (0.03f + slack * 0.8f), 0, 0);
            V3 toe = new V3(paw.X + 0.075f, paw.Y + 0.085f, paw.Z);
            Add(knee, ankle, 0.105f, 0.092f, Leg0 + i, 0.03f, 0.5f, 1, 0.5f);
            Add(ankle, toe, 0.092f, 0.086f, Leg0 + i, 0.03f, 1, 1.1f, 0.9f);
            Add(joint, knee, 0.135f, 0.105f, Leg0 + i, 0.06f, 0, 0.5f, 0);
            lay.Legs[i * 4] = Screen(World(joint)); lay.Legs[i * 4 + 1] = Screen(World(knee));
            lay.Legs[i * 4 + 2] = Screen(World(ankle)); lay.Legs[i * 4 + 3] = Screen(World(toe));
        }

        void BuildCaps(CatLayout lay)
        {
            n = 0; nb = 0;
            V3 hip = new V3(P.HipX, P.HipY, 0), chest = new V3(P.ChestX, P.ChestY, 0), head = new V3(P.HeadX, P.HeadY, P.HeadZ);

            // Đuôi: chuỗi đốt uốn dần, không cho chui xuống nền khi mèo đứng/nằm bình thường.
            // Đuôi quét về phía người xem nhìn thấy, không nấp sau thân.
            float side = M.Clamp(cosH * 5, -1, 1);
            V3 pt = new V3(P.TailX, P.TailY, 0);
            lay.Tail[0] = Screen(World(pt));
            int seg = TailPoints - 1;
            bool grounded = Math.Abs(M.Wrap(P.Roll)) < 0.3f && Math.Abs(M.Wrap(P.Tumble)) < 0.3f;
            Add(new V3(P.HipX - 0.05f, P.HipY, 0), pt, 0.15f, 0.078f, Tail, 0, -0.1f, 0, 0);
            for (int i = 0; i < seg; i++)
            {
                float f = (i + 0.5f) / seg, a = P.TailPitch + P.TailCurl * f, y = P.TailYaw + P.TailSway * f;
                float ca = M.Cos(a); y *= side;
                V3 q = pt + new V3(-ca * M.Cos(y), M.Sin(a), ca * M.Sin(y)) * (P.TailLen / seg);
                if (grounded && q.Y < 0.075f) q.Y = 0.075f;
                float thick = dog ? 0.090f : 0.078f, thin = dog ? 0.055f : 0.048f, r0 = M.Mix(thick, thin, i / (float)seg), r1 = M.Mix(thick, thin, (i + 1) / (float)seg);
                Add(pt, q, r0, r1, Tail, 0, i / (float)seg, (i + 1) / (float)seg, 0.55f);
                pt = q; lay.Tail[i + 1] = Screen(World(pt));
            }

            Leg(lay, 0, chest + new V3(0.03f, -0.10f, -0.125f), new V3(P.LfX, P.LfY, P.LfZ), -1);
            Leg(lay, 1, chest + new V3(0.03f, -0.10f, 0.125f), new V3(P.RfX, P.RfY, P.RfZ), -1);
            Leg(lay, 2, hip + new V3(-0.02f, -0.10f, -0.13f), new V3(P.LhX, P.LhY, P.LhZ), 1);
            Leg(lay, 3, hip + new V3(-0.02f, -0.10f, 0.13f), new V3(P.RhX, P.RhY, P.RhZ), 1);

            V3 neck = V3.Mix(chest, head, 0.55f);
            Add(hip, chest, P.HipR, P.ChestR, Body, 0.13f, 0, 0.62f, 1);
            Add(chest, neck, P.ChestR * 0.94f, 0.215f, Body, 0.10f, 0.62f, 1, 0.4f);

            // Khung đầu
            float cy = M.Cos(P.HeadYaw), sy = M.Sin(P.HeadYaw), cp = M.Cos(P.HeadPitch), sp = M.Sin(P.HeadPitch);
            V3 f0 = new V3(cp * cy, sp, cp * sy), r0b = new V3(-sy, 0, cy), u0b = V3.Cross(r0b, f0);
            float cr = M.Cos(P.HeadRoll), sr = M.Sin(P.HeadRoll);
            V3 r = r0b * cr + u0b * sr, u = u0b * cr - r0b * sr;
            hf = Dir(f0); hu = Dir(u); hr = Dir(r);
            V3 wide = r * 0.035f;
            Add(head - wide, head + wide, HeadR, HeadR, Head, 0.11f, 0, 1, 0.8f);
            PointF hs = Screen(World(head)); hx = hs.X * SS; hy = hs.Y * SS; hR = (HeadR + 0.012f) * S * SS;

            if (dog) DogFace(lay, head, f0, u, r);
            else for (int i = 0; i < 2; i++)
            {
                float sgn = i == 0 ? -1 : 1, back = i == 0 ? P.EarL : P.EarR;
                V3 bas = head + u * 0.185f + r * (sgn * 0.175f) - f0 * 0.02f;
                V3 tip = head + u * (0.60f - 0.14f * back) + r * (sgn * (0.245f + 0.12f * back)) - f0 * (0.03f + 0.30f * back);
                Add(bas, tip, 0.178f, 0.030f, Head, 0.060f, 0, 1, 0.25f);
                lay.Ear[i * 2] = Screen(World(bas)); lay.Ear[i * 2 + 1] = Screen(World(tip));
            }

            lay.Mouth = Screen(World(dog ? head + f0 * 0.50f - u * 0.17f : head + f0 * 0.37f - u * 0.08f));
            lay.S = S; lay.Head = hs; lay.Body = Screen(World(V3.Mix(hip, chest, 0.5f)));
            lay.EarTop = dog ? Screen(World(head + u * 0.40f)) : lay.Ear[1].Y < lay.Ear[3].Y ? lay.Ear[1] : lay.Ear[3];
            V3 fh = f0 * 0.27f + u * 0.21f;
            lay.Forehead = Screen(World(head + fh));
            V3 fw = Dir(f0); lay.ForeheadFacing = fw.Z * Cp + fw.Y * Sp;
            lay.PawL = lay.Legs[3]; lay.PawR = lay.Legs[7];
            lay.Hip = Screen(World(hip)); lay.Chest = Screen(World(chest)); lay.Mid = Screen(World(V3.Mix(hip, chest, 0.5f))); lay.Neck = Screen(World(neck));
            lay.Origin = new PointF(ox, oy);
        }

        // Chó: tai cụp hai bên, mõm nhô ra trước, mũi, lưỡi thè ra khi há miệng.
        void DogFace(CatLayout lay, V3 head, V3 f, V3 u, V3 r)
        {
            float tuck = M.Smooth(0.5f, 0.9f, P.EarL);      // cuộn tròn thì rụt mõm lại
            for (int i = 0; i < 2; i++)
            {
                float sgn = i == 0 ? -1 : 1, back = Math.Min(0.6f, i == 0 ? P.EarL : P.EarR), flap = 0.02f * M.Sin(clock * 9 + i) * (P.EyeOpen > 0.5f ? 1 : 0);
                V3 root = head + u * 0.185f + r * (sgn * 0.235f) - f * 0.02f;
                V3 bend = head + u * (0.155f + 0.12f * back) + r * (sgn * 0.375f) - f * (0.02f + 0.10f * back);
                V3 tip = head + u * (-0.15f + 0.42f * back + flap) + r * (sgn * (0.425f + 0.10f * back)) + f * (0.02f - 0.34f * back);
                Add(root, bend, 0.085f, 0.105f, EarL + i, 0.03f, 0, 0.4f, 0.2f);
                Add(bend, tip, 0.105f, 0.120f, EarL + i, 0.03f, 0.4f, 1, 0.25f);
                lay.Ear[i * 2] = Screen(World(root)); lay.Ear[i * 2 + 1] = Screen(World(tip));
            }
            float reach = 0.415f - 0.16f * tuck, open = P.Mouth;
            V3 front = head + f * reach - u * (0.115f - 0.03f * open);
            Add(head + f * 0.16f - u * 0.12f, front, 0.205f, 0.150f, Snout, 0.05f, 0, 1, 0.3f);
            if (open > 0.05f)
            {
                V3 jaw = head + f * (reach - 0.06f) - u * (0.16f + 0.17f * open);
                Add(head + f * 0.14f - u * 0.18f, jaw, 0.13f, 0.088f, Snout, 0.02f, 2, 3, 0);
            }
            float lick = Math.Max(open, P.FxHeart);
            if (lick > 0.05f) Add(front - u * 0.10f, front - u * (0.12f + 0.15f * lick) + f * 0.035f, 0.060f, 0.066f, Tongue, 0, 0, 1, 0);
            Add(front + f * 0.115f + u * 0.055f - r * 0.022f, front + f * 0.115f + u * 0.055f + r * 0.022f, 0.056f, 0.056f, Nose, 0, 0, 1, 0);
        }

        void Begin(Pose pose, float heading, Coat coat, float unit, float originX, float originY, float time)
        {
            S = unit; ox = originX; oy = originY; P = pose; jump = pose.JumpY;
            dog = Pets.IsDog(coat); orange = coat == Coat.Orange; dark = Pets.Dark(coat); clock = time;
            if (dog)
            {
                // Đuôi ngắn, vểnh, vẫy ba nhịp mỗi giây khi thức; mừng thì vẫy mạnh hơn.
                float wag = M.Clamp01(P.EyeOpen + P.FxHeart) * (1 - M.Clamp01(P.EyeDizzy)) * (1 + 0.5f * P.FxHeart);
                P.TailLen *= 0.60f; P.TailCurl *= 1.25f; P.TailYaw += 0.50f * wag * M.Sin(M.Tau * 3 * time);
            }
            float h = heading + pose.Spin;
            sinH = M.Sin(h); cosH = M.Cos(h); sinT = M.Sin(pose.Tumble); cosT = M.Cos(pose.Tumble); sinR = M.Sin(pose.Roll); cosR = M.Cos(pose.Roll);
        }

        // Miệng (chó) hoặc mũi (mèo) nằm ở đâu so với chỗ đứng, chưa cần vẽ.
        readonly CatLayout probe = new CatLayout();
        public PointF MouthAt(Pose pose, float heading, Coat coat, float unit, float time)
        {
            sw = sh = 1; Begin(pose, heading, coat, unit, 0, 0, time); BuildCaps(probe); return probe.Mouth;
        }

        // unit = số điểm ảnh ứng với 1 đơn vị của mèo; (originX, originY) là điểm chạm đất giữa thân.
        public CatLayout Render(Surface dst, Pose pose, float heading, Coat coat, float unit, float originX, float originY, float time, bool castShadow, CatLayout lay)
        {
            if (lay == null) lay = new CatLayout();
            sw = dst.W * SS; sh = dst.H * SS; Begin(pose, heading, coat, unit, originX, originY, time);
            if (dist.Length < sw * sh) { dist = new float[sw * sh]; depth = new float[sw * sh]; part = new byte[sw * sh]; }
            shw = dst.W / 2 + 2; shh = dst.H / 2 + 2;
            if (shadow.Length < shw * shh) shadow = new float[shw * shh];
            BuildCaps(lay);

            int y0 = sh, y1 = 0, x0 = sw, x1 = 0;
            for (int i = 0; i < n; i++) { y0 = Math.Min(y0, caps[i].Y0); y1 = Math.Max(y1, caps[i].Y1); x0 = Math.Min(x0, caps[i].X0); x1 = Math.Max(x1, caps[i].X1); }
            if (castShadow) ShadowPass();
            bool wide = (x1 - x0) * (long)(y1 - y0) > 260000;
            int bx0 = Math.Max(0, x0 / SS - 1), bx1 = Math.Min(dst.W - 1, x1 / SS + 1);
            if (wide)
            {
                Parallel.For(y0, y1 + 1, delegate(int y) { FieldRow(y, x0, x1); });
                Parallel.For(0, dst.H, delegate(int y) { ShadeRow(dst, y, bx0, bx1, y0, y1, x0, x1, coat, time, castShadow); });
            }
            else
            {
                for (int y = y0; y <= y1; y++) FieldRow(y, x0, x1);
                for (int y = 0; y < dst.H; y++) ShadeRow(dst, y, bx0, bx1, y0, y1, x0, x1, coat, time, castShadow);
            }
            return lay;
        }

        void ShadowPass()
        {
            Array.Clear(shadow, 0, shw * shh);
            float step = 2 / S;
            for (int i = 0; i < nb; i++)
            {
                Blob b = blobs[i];
                int ix0 = Math.Max(0, (int)((b.X0 * S + ox) / 2)), ix1 = Math.Min(shw - 1, (int)((b.X1 * S + ox) / 2) + 1);
                int iy0 = Math.Max(0, (int)((b.Y0 * S * Sp + oy) / 2)), iy1 = Math.Min(shh - 1, (int)((b.Y1 * S * Sp + oy) / 2) + 1);
                for (int iy = iy0; iy <= iy1; iy++)
                {
                    float gy = (iy * 2 - oy) / (S * Sp) - b.Ay;
                    for (int ix = ix0; ix <= ix1; ix++)
                    {
                        float gx = (ix * 2 - ox) / S - b.Ax;
                        float t = M.Clamp01((gx * b.Dx + gy * b.Dy) * b.Inv);
                        float ex = gx - b.Dx * t, ey = gy - b.Dy * t;
                        float d = (float)Math.Sqrt(ex * ex + ey * ey) - (b.Ra + b.Dr * t);
                        float v = M.Clamp01((0.12f - d) / 0.26f); v = v * v * (3 - 2 * v) * b.Alpha;
                        int at = iy * shw + ix;
                        if (v > shadow[at]) shadow[at] = v;
                    }
                }
            }
        }

        void FieldRow(int y, int x0, int x1)
        {
            int row = y * sw;
            fixed (float* fd = dist, fz = depth) fixed (byte* fp = part) fixed (Cap* fc = caps)
            {
                float* d = fd + row, z = fz + row; byte* p = fp + row;
                for (int x = x0; x <= x1; x++) { d[x] = Far; z[x] = -Far; p[x] = 255; }
                for (int i = 0; i < n; i++)
                {
                    Cap* c = fc + i;
                    if (y < c->Y0 || y > c->Y1) continue;
                    float py = y + 0.5f - c->Ay, k = c->K, ik = k > 0 ? 1 / k : 0;
                    int e = c->X1;
                    for (int x = c->X0; x <= e; x++)
                    {
                        float px = x + 0.5f - c->Ax;
                        float t = (px * c->Dx + py * c->Dy) * c->Inv;
                        t = t < 0 ? 0 : (t > 1 ? 1 : t);
                        float ex = px - c->Dx * t, ey = py - c->Dy * t, q = ex * ex + ey * ey, r = c->Ra + c->Dr * t;
                        float dc = (float)Math.Sqrt(q) - r, a = d[x];
                        float diff = a > dc ? a - dc : dc - a, lo = a < dc ? a : dc;
                        if (diff < k) { float hh = (k - diff) * ik; lo -= hh * hh * k * 0.25f; }
                        d[x] = lo;
                        if (dc <= 0)
                        {
                            float zz = c->Az + c->Dz * t + (float)Math.Sqrt(r * r - q);
                            if (zz > z[x]) { z[x] = zz; p[x] = (byte)i; }
                        }
                        else if (z[x] == -Far && dc <= a) p[x] = (byte)i;
                    }
                }
            }
        }

        static float Band(float v, float half, float soft) { return M.Clamp01((half - Math.Abs(v)) / soft + 0.5f); }

        void ShadeRow(Surface dst, int y, int bx0, int bx1, int fy0, int fy1, int fx0, int fx1, Coat coat, float time, bool castShadow)
        {
            int* o = dst.Px + y * dst.W;
            float outline = Outline * S * SS;
            float baseR = 7, baseG = 7, baseB = 9, lineR = 66, lineG = 66, lineB = 70;
            if (coat == Coat.Orange) { baseR = 243; baseG = 146; baseB = 52; lineR = 188; lineG = 96; lineB = 24; }
            if (coat == Coat.DogPink) { baseR = 250; baseG = 158; baseB = 190; lineR = 206; lineG = 84; lineB = 128; }
            if (coat == Coat.DogBlack) { baseR = 20; baseG = 20; baseB = 23; lineR = 92; lineG = 92; lineB = 98; }
            float gap = 0.075f * S * SS;
            for (int x = 0; x < dst.W; x++)
            {
                float r = 0, g = 0, b = 0, al = 0;
                if (x >= bx0 && x <= bx1)
                    for (int j = 0; j < SS; j++)
                    {
                        int yy = y * SS + j;
                        if (yy < fy0 || yy > fy1) continue;
                        for (int i = 0; i < SS; i++)
                        {
                            int xx = x * SS + i;
                            if (xx < fx0 || xx > fx1) continue;
                            int at = yy * sw + xx;
                            float d = dist[at];
                            float cover = M.Clamp01(outline - d + 0.5f);
                            if (cover <= 0) continue;
                            float fill = M.Clamp01(0.5f - d);
                            float cr = 246, cg = 245, cb = 240;
                            if (fill > 0)
                            {
                                float br = baseR, bg = baseG, bb = baseB;
                                Shade(xx, yy, at, time, ref br, ref bg, ref bb);
                                // Nét mảnh ở chỗ bộ phận này che bộ phận kia.
                                if (d < -2.2f && xx + 1 <= fx1 && yy + 1 <= fy1)
                                {
                                    int gr = Group(at);
                                    if (Edge(at, at + 1, gr, gap) || Edge(at, at + sw, gr, gap)) { br = M.Mix(br, lineR, 0.85f); bg = M.Mix(bg, lineG, 0.85f); bb = M.Mix(bb, lineB, 0.85f); }
                                }
                                cr = M.Mix(cr, br, fill); cg = M.Mix(cg, bg, fill); cb = M.Mix(cb, bb, fill);
                            }
                            r += cr * cover; g += cg * cover; b += cb * cover; al += cover;
                        }
                    }
                const float inv = 1f / (SS * SS);
                r *= inv; g *= inv; b *= inv; al *= inv;
                if (castShadow && al < 1)
                {
                    float fx = x * 0.5f, fy = y * 0.5f; int ix = (int)fx, iy = (int)fy; fx -= ix; fy -= iy;
                    int q = iy * shw + ix;
                    float s0 = shadow[q] + (shadow[q + 1] - shadow[q]) * fx, s1 = shadow[q + shw] + (shadow[q + shw + 1] - shadow[q + shw]) * fx;
                    al += (1 - al) * 0.20f * (s0 + (s1 - s0) * fy);
                }
                int A = (int)(al * 255 + 0.5f);
                if (A <= 0) { o[x] = 0; continue; }
                int R = Math.Min(A, (int)(r + 0.5f)), Gg = Math.Min(A, (int)(g + 0.5f)), B = Math.Min(A, (int)(b + 0.5f));
                o[x] = (A << 24) | (R << 16) | (Gg << 8) | B;
            }
        }

        int Group(int at) { byte c = part[at]; return c == 255 ? -1 : caps[c].G; }

        bool Edge(int a, int b, int ga, float gap)
        {
            int gb = Group(b);
            if (ga < 0 || gb < 0 || ga == gb) return false;
            float za = depth[a], zb = depth[b];
            return za > -Far && zb > -Far && Math.Abs(za - zb) > gap;
        }

        static void Put(ref float r, ref float g, ref float b, float cr, float cg, float cb, float k)
        {
            if (k <= 0) return;
            r += (cr - r) * k; g += (cg - g) * k; b += (cb - b) * k;
        }

        void Shade(int x, int y, int at, float time, ref float r, ref float g, ref float b)
        {
            byte ci = part[at];
            if (ci == 255) return;
            int grp = caps[ci].G;
            if (grp == Head) { ShadeHead(x, y, time, ref r, ref g, ref b); return; }
            if (dark && !dog) return;
            Cap c = caps[ci];
            float px = x + 0.5f - c.Ax, py = y + 0.5f - c.Ay;
            float t = M.Clamp01((px * c.Dx + py * c.Dy) * c.Inv), rad = c.Ra + c.Dr * t, u = c.U0 + c.Du * t;
            float nx = (px - c.Dx * t) / rad, ny = (py - c.Dy * t) / rad, nz = (float)Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny));
            float up = -ny * Cp + nz * Sp, k = 0;
            if (dog)
            {
                if (grp == Snout) { if (u > 1.9f) Put(ref r, ref g, ref b, dark ? 60 : 236, dark ? 58 : 150, dark ? 62 : 178, 1); else Put(ref r, ref g, ref b, dark ? 86 : 255, dark ? 83 : 216, dark ? 88 : 226, 1); }
                else if (grp == Tongue) Put(ref r, ref g, ref b, 236, 84, 112, 1);
                else if (grp == Nose) { Put(ref r, ref g, ref b, dark ? 4 : 96, dark ? 4 : 34, dark ? 6 : 58, 1); Put(ref r, ref g, ref b, 255, 255, 255, 0.85f * M.Clamp01((up - 0.86f) * 12)); }
                else if (grp == EarL || grp == EarR) Put(ref r, ref g, ref b, dark ? 52 : 230, dark ? 51 : 104, dark ? 56 : 150, 1);
                else if (grp == Body && u > 0.63f)
                {
                    float band = Band(u - 0.835f, 0.105f, 0.03f);      // vòng cổ
                    Put(ref r, ref g, ref b, dark ? 226 : 64, dark ? 58 : 158, dark ? 58 : 214, band);
                }
                else if (grp >= Leg0 && grp < Leg0 + 4) Put(ref r, ref g, ref b, dark ? 86 : 255, dark ? 83 : 216, dark ? 88 : 226, M.Clamp01((u - 0.90f) * 14));
                return;
            }
            if (grp == Tail) k = u < 0 ? 0 : Band(M.Frac(u * 5.5f) - 0.5f, 0.20f, 0.10f);
            else if (grp == Body) k = u > 0.66f ? 0 : Band(M.Frac(u * 6.5f + 0.15f) - 0.5f, 0.24f * M.Clamp01((up + 0.10f) * 1.1f), 0.10f);
            else k = Band(u - 0.62f, 0.055f, 0.05f);
            Put(ref r, ref g, ref b, 206, 106, 24, k);
        }

        void ShadeHead(int x, int y, float time, ref float r, ref float g, ref float b)
        {
            float nx = (x + 0.5f - hx) / hR, ny = (y + 0.5f - hy) / hR, q = nx * nx + ny * ny;
            if (q >= 1) return;
            float nz = (float)Math.Sqrt(1 - q);
            float wy = -ny * Cp + nz * Sp, wd = ny * Sp + nz * Cp;           // pháp tuyến trong hệ thế giới
            float f = nx * hf.X + wy * hf.Y + wd * hf.Z, u = nx * hu.X + wy * hu.Y + wd * hu.Z, s = nx * hr.X + wy * hr.Y + wd * hr.Z;
            float px = 1 / hR, a = Math.Abs(s);
            if (orange)
            {
                float k = 0;
                if (u > 0.30f && f > -0.35f) { float w = 0.055f * M.Clamp01((u - 0.30f) * 4); k = Math.Max(Band(s, w, 2 * px), Band(a - 0.20f, w, 2 * px)); }
                if (f < 0.55f && a > 0.55f) k = Math.Max(k, Math.Max(Band(u + 0.02f, 0.045f, 2 * px), Band(u + 0.24f, 0.045f, 2 * px)));
                if (f < -0.35f) k = Math.Max(k, Band(M.Frac(u * 2.6f) - 0.5f, 0.16f, 0.08f));
                Put(ref r, ref g, ref b, 206, 106, 24, k);
            }
            if (f <= 0) return;

            // Mắt: hình bầu dục dán trên mặt cầu của đầu nên tự méo theo góc nhìn.
            float EX = dog ? 0.40f : 0.42f, EY = dog ? 0.10f : -0.10f, RX = dog ? (dark ? 0.185f : 0.170f) : 0.205f, RY = dog ? (dark ? 0.215f : 0.200f) : 0.225f;
            float vx = a - EX, vy = u - EY, open = P.EyeOpen;
            float er = dark ? 236 : 22, eg = dark ? 183 : 18, eb = dark ? 58 : 18;
            if (P.EyeDizzy > 0.5f)
            {
                float e = (float)Math.Sqrt(vx * vx / (RX * RX) + vy * vy / (RY * RY)), soft = px / RX;
                if (e < 1.15f)
                {
                    float ang = (float)Math.Atan2(vy, s < 0 ? -vx : vx) / M.Tau;
                    float sp = M.Frac(e * 1.9f - ang - time * 1.6f) - 0.5f;
                    Put(ref r, ref g, ref b, er, eg, eb, Band(sp, 0.24f, soft * 1.9f + 0.05f) * M.Clamp01((1.08f - e) / soft + 0.5f));
                }
            }
            else if (open > 0.18f)
            {
                float ry = RY * open, e = (float)Math.Sqrt(vx * vx / (RX * RX) + vy * vy / (ry * ry)), soft = px / Math.Min(RX, ry);
                float outer = M.Clamp01((1 - e) / soft + 0.5f);
                if (!dark)
                {
                    Put(ref r, ref g, ref b, er, eg, eb, outer * M.Clamp01((0.90f - e) / soft + 0.5f));
                    float gx = vx * (s < 0 ? -1 : 1) - 0.055f, gy = vy - 0.075f * open;
                    Put(ref r, ref g, ref b, 255, 255, 255, M.Clamp01((0.050f - (float)Math.Sqrt(gx * gx + gy * gy)) / px + 0.5f));
                }
                else Put(ref r, ref g, ref b, er, eg, eb, outer * M.Clamp01((e - 0.66f) / soft + 0.5f));
            }
            else
            {
                float w = vx / 0.20f;
                if (Math.Abs(w) < 1.1f)
                {
                    float arc = P.EyeHappy * 0.075f * (1 - w * w) - P.EyeHappy * 0.03f;
                    Put(ref r, ref g, ref b, er, eg, eb, Band(vy - arc, 0.034f, px) * M.Clamp01((1 - Math.Abs(w)) * 8));
                }
            }

            if (dog) return;                 // miệng chó nằm ở mõm
            if (P.Mouth > 0.05f)
            {
                float mw = 0.17f, mh = 0.20f * P.Mouth, my = u + 0.38f + mh * 0.35f;
                float e = (float)Math.Sqrt(s * s / (mw * mw) + my * my / (mh * mh)), k = M.Clamp01((1 - e) / (px / Math.Min(mw, mh)) + 0.5f);
                Put(ref r, ref g, ref b, 200, 44, 62, k);
                Put(ref r, ref g, ref b, 244, 130, 140, k * M.Clamp01((-my - mh * 0.25f) / px));
                float fang = M.Clamp01((my - mh * 0.45f) / px) * Band(a - 0.09f, 0.028f, px);
                Put(ref r, ref g, ref b, 255, 255, 255, k * fang);
            }
            else if (orange)
                Put(ref r, ref g, ref b, 150, 66, 40, M.Clamp01((0.045f - (float)Math.Sqrt(s * s + (u + 0.30f) * (u + 0.30f) * 2)) / px + 0.5f));
        }
    }
}
