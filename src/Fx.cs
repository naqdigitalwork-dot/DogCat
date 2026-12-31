using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace MousePals
{
    // Con vật đứng ở đâu so với điểm bấm, và khung hình cần lớn cỡ nào.
    static class Stand
    {
        public const int Feet = 0, Side = 1, Head = 2;      // số được lưu trong caidat.json

        // Xương dính vào chó ở kiểu nào: trước mũi thì ngậm, dưới chân thì nằm dưới hai chân trước. Mèo dưới chân vẫn quay đủ hướng quanh chấm vàng.
        public static bool Attached(int place, bool dog) { return place == Side || place == Feet && dog; }

        // Hướng từ điểm bấm vào phía con vật: quay mặt sang trái thì con vật ở bên phải điểm bấm, quay sang phải thì ngược lại. NaN: dấu nằm giữa điểm bấm.
        public static float Angle(int place, bool dog, float heading)
        {
            if (!Attached(place, dog)) return float.NaN;
            if (place == Side) return M.Pi / 4 + M.Pi / 2 * M.Clamp01((M.Cos(heading) / M.Cos(Right) + 1) / 2);
            // Dưới chân: xương nằm phía trước mặt ở mọi hướng, nên con vật ở phía ngược lại. Đi ngang thì đầu ngoài hơi hếch lên cho dễ nhắm.
            return (float)Math.Atan2(-0.55f * M.Sin(heading) + 0.6f * Math.Abs(M.Cos(heading)), -M.Cos(heading));
        }
        public const float Right = 0.59f, Left = M.Pi - Right;      // hai hướng mặt khi đứng kiểu trước mũi

        // Từ điểm bấm tới miệng chó (gần hết khúc xương), chân chó, hoặc mũi mèo (ngoài rìa chấm, thân càng to càng lùi ra).
        public static float Reach(int place, bool dog, float U, float scale) { return !dog ? 9 * scale + 0.15f * U : (place == Side ? 18 : 13) * scale; }

        // Bộ phận dính vào khúc xương hoặc chấm nằm ở đâu so với chỗ đứng: miệng, mũi, hoặc hai chân trước.
        public static PointF Anchor(CatRenderer ren, int place, Pose pose, float heading, Coat coat, float U, float time)
        {
            bool dog = Pets.IsDog(coat);
            if (place == Side) return ren.MouthAt(Still(pose), heading, coat, U, time);
            if (!Attached(place, dog)) return PointF.Empty;
            // Nằm hay ngủ thì đầu hạ xuống đất và vươn quá chân, nên lùi lại cho khúc xương ở trước mõm.
            float low = 1 - M.Smooth(0.45f, 0.80f, pose.HeadY), front = pose.HeadX + 0.55f * M.Cos(pose.HeadPitch), ahead = 0.62f + low * Math.Max(0, front - 0.62f);
            // Quay lưng đi lên thì thân cao che mất điểm bấm, nên đứng thấp xuống cho khúc xương ló ra trên đầu.
            float back = M.Smooth(0, 0.8f, -M.Sin(heading));
            return new PointF(M.Cos(heading) * ahead * U, M.Sin(heading) * ahead * CatRenderer.Sp * U - (1.22f - 0.62f * low) * U * back);
        }

        // Tư thế dùng để tính chỗ đứng: bỏ phần xoay, lăn, nhảy để con vật quay tại chỗ chứ không văng quanh điểm bấm.
        public static Pose Still(Pose p) { p.Spin = p.Roll = p.Tumble = p.JumpY = p.HeadYaw = p.HeadRoll = 0; return p; }

        // hotX, hotY: điểm bấm trong khung hình. ox, oy: chỗ con vật đứng. anchor: lấy từ hàm Anchor.
        public static void Lay(int place, bool dog, float U, float scale, float heading, PointF anchor, out int w, out int h, out int hotX, out int hotY, out float ox, out float oy)
        {
            if (place == Side)
            {
                // Chó ngậm một đầu xương, đầu kia là điểm bấm; mèo dí mũi vào chấm vàng.
                float reach = Reach(place, dog, U, scale), a = Angle(place, dog, heading);
                hotX = (int)(2.6f * U + 16 * scale); hotY = (int)(1.75f * U + 14 * scale); w = hotX * 2 | 1; h = hotY + (int)(1.75f * U + 14 * scale);
                ox = hotX + 0.5f + M.Cos(a) * reach - anchor.X; oy = hotY + 0.5f + M.Sin(a) * reach - anchor.Y;
                return;
            }
            bool head = place == Head;
            w = (int)(U * 4.9f) | 1; hotX = w / 2; hotY = (int)(U * (head ? 1.15f : 2.80f)); h = hotY + (int)(U * (head ? 2.85f : 1.20f)); if (!head && dog) { hotY += (int)(12 * scale); h = hotY + (int)(2.15f * U + 18 * scale); } ox = hotX + 0.5f; oy = hotY + 0.5f;
            if (head) oy += 1.62f * U + 6 * scale;
            else if (dog) { float a = Angle(place, true, heading), reach = Reach(place, true, U, scale); ox += M.Cos(a) * reach - anchor.X; oy += M.Sin(a) * reach - anchor.Y; }     // chân đặt lên đầu xương phía trong
            else { ox -= M.Cos(heading) * 0.62f * U; oy -= M.Sin(heading) * 0.62f * CatRenderer.Sp * U; }
        }
    }

    // Hiệu ứng vẽ đè lên mèo: MEOW, Zz, tim, sao, vòng chờ, vệt rung, dấu gõ chân, xương.
    static class Fx
    {
        // Cận cảnh khuôn mặt một con.
        public static Surface Face(int size, Coat coat)
        {
            Surface s = new Surface(size, size); bool dog = Pets.IsDog(coat); float unit = size * (dog ? 0.76f : 0.90f);      // tai chó xoè ngang nên lùi ra một chút
            new CatRenderer().Render(s, Clips.HeadOnly(), 1.92f, coat, unit, size * 0.5f, size * (dog ? 0.51f : 0.61f) + CatRenderer.Cp * unit, 0, false, null); return s;
        }

        // Logo của app: mèo đen ngồi sau, chó hồng đứng trước. Dùng chung cho file exe, khay đồng hồ và góc cửa sổ.
        public static Surface Logo(int size)
        {
            Surface s = new Surface(size, size); CatRenderer ren = new CatRenderer(); float n = size;
            using (Surface cat = new Surface(size, size)) using (Surface dog = new Surface(size, size))
            {
                ren.Render(cat, Clips.HeadOnly(), 1.92f, Coat.Black, n * 0.60f, n * 0.33f, n * 0.42f + CatRenderer.Cp * n * 0.60f, 0, false, null); cat.G.Flush(FlushIntention.Sync);
                ren.Render(dog, Clips.HeadOnly(), 1.22f, Coat.DogPink, n * 0.56f, n * 0.645f, n * 0.68f + CatRenderer.Cp * n * 0.56f, 0, false, null); dog.G.Flush(FlushIntention.Sync);
                s.G.DrawImageUnscaled(cat.Bmp, 0, 0); s.G.DrawImageUnscaled(dog.Bmp, 0, 0); s.G.Flush(FlushIntention.Sync);
            }
            return s;
        }

        static readonly Color Yellow = Color.FromArgb(236, 183, 58), Paper = Color.FromArgb(246, 245, 240), Ink = Color.FromArgb(16, 16, 18);
        static readonly FontFamily Hand = Family("Comic Sans MS", "Segoe Print", "Segoe UI");

        static FontFamily Family(params string[] names)
        {
            foreach (string s in names) { try { return new FontFamily(s); } catch (ArgumentException) { } }
            return FontFamily.GenericSansSerif;
        }

        static Color A(Color c, float a) { return Color.FromArgb((int)(255 * M.Clamp01(a)), c); }

        public static void Draw(Graphics g, CatLayout L, Pose p, float time, float meowSize, Coat coat)
        {
            if (p.FxTapL > 0.02f) Tap(g, L, L.PawL, p.FxTapL);
            if (p.FxTapR > 0.02f) Tap(g, L, L.PawR, p.FxTapR);
            if (p.FxBuzz > 0.02f) Buzz(g, L, p.FxBuzz, time);
            if (p.FxLoad > 0.02f) Spinner(g, L, p.FxLoad, time, coat);
            if (p.FxSleep > 0.02f) Zzz(g, L, p.FxSleep, time);
            if (p.FxHeart > 0.02f) Hearts(g, L, p.FxHeart, time);
            if (p.FxStar > 0.02f) Stars(g, L, p.FxStar, time);
            if (p.FxMeow > 0.02f) Bubble(g, L, p.FxMeow, meowSize, Pets.IsDog(coat) ? "GÂU!" : "MEOW!");
        }

        static void Tap(Graphics g, CatLayout L, PointF at, float k)
        {
            float s = L.S, r0 = 0.15f * s, r1 = r0 + 0.11f * s * (0.6f + 0.8f * (1 - k));
            using (Pen white = new Pen(A(Paper, k), 0.075f * s)) using (Pen ink = new Pen(A(Color.FromArgb(60, 60, 60), k), 0.035f * s))
            {
                white.StartCap = white.EndCap = ink.StartCap = ink.EndCap = LineCap.Round;
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 0; i < 6; i++)
                    {
                        float a = 0.25f + i * (M.Pi - 0.5f) / 5, c = M.Cos(a), q = M.Sin(a) * 0.62f;
                        g.DrawLine(pass == 0 ? white : ink, at.X + c * r0, at.Y + 0.05f * s + q * r0, at.X + c * r1, at.Y + 0.05f * s + q * r1);
                    }
            }
        }

        static void Buzz(Graphics g, CatLayout L, float k, float time)
        {
            float s = L.S; PointF c = L.Body;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 2; i++)
                {
                    float r = (0.70f + 0.09f * i + 0.025f * M.Sin(time * 40 + i)) * s;
                    using (Pen pen = new Pen(A(Color.FromArgb(135, 135, 135), k * (i == 0 ? 0.9f : 0.5f)), 0.030f * s))
                    {
                        pen.StartCap = pen.EndCap = LineCap.Round;
                        g.DrawArc(pen, c.X - r, c.Y - 0.1f * s - r, 2 * r, 2 * r, side > 0 ? -15 : 165, 30);
                    }
                }
        }

        static void Spinner(Graphics g, CatLayout L, float k, float time, Coat coat)
        {
            if (L.ForeheadFacing < 0.25f) return;
            float s = L.S, r = 0.085f * s;
            for (int i = 0; i < 8; i++)
            {
                float a = i * M.Tau / 8, age = M.Frac(i / 8f - time * 1.3f);
                float d = 0.040f * s;
                using (SolidBrush b = new SolidBrush(A(coat == Coat.Orange ? Color.FromArgb(92, 40, 8) : coat == Coat.DogPink ? Color.FromArgb(120, 24, 66) : Color.White, k * (0.25f + 0.75f * age)))) g.FillEllipse(b, L.Forehead.X + M.Cos(a) * r - d / 2, L.Forehead.Y + M.Sin(a) * r * 0.9f - d / 2, d, d);
            }
        }

        static void Letter(Graphics g, string text, float x, float y, float size, float angle, Color fill, float a, float border)
        {
            using (GraphicsPath path = new GraphicsPath())
            using (StringFormat f = new StringFormat())
            {
                f.Alignment = f.LineAlignment = StringAlignment.Center;
                path.AddString(text, Hand, (int)FontStyle.Bold, size, new PointF(0, 0), f);
                using (Matrix m = new Matrix()) { m.Translate(x, y); m.Rotate(angle); path.Transform(m); }
                using (Pen p = new Pen(A(Paper, a), border)) { p.LineJoin = LineJoin.Round; g.DrawPath(p, path); }
                using (SolidBrush b = new SolidBrush(A(fill, a))) g.FillPath(b, path);
            }
        }

        static void Zzz(Graphics g, CatLayout L, float k, float time)
        {
            float s = L.S;
            for (int i = 0; i < 3; i++)
            {
                float t = M.Frac(time * 0.42f + i / 3f), a = k * M.Smooth(0, 0.2f, t) * (1 - M.Smooth(0.7f, 1, t));
                Letter(g, "z", L.Head.X + (0.38f + 0.20f * t) * s + 0.05f * s * M.Sin(t * 7), L.Head.Y - (0.30f + 0.66f * t) * s, (0.17f + 0.15f * t) * s, -12 + 14 * t, Color.FromArgb(45, 45, 48), a, 0.07f * s);
            }
        }

        static void Heart(Graphics g, float x, float y, float r, float a, float border)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddBezier(x, y + r, x - 1.5f * r, y - 0.1f * r, x - 0.8f * r, y - 1.25f * r, x, y - 0.45f * r);
                p.AddBezier(x, y - 0.45f * r, x + 0.8f * r, y - 1.25f * r, x + 1.5f * r, y - 0.1f * r, x, y + r);
                p.CloseFigure();
                using (Pen pen = new Pen(A(Paper, a), border)) { pen.LineJoin = LineJoin.Round; g.DrawPath(pen, p); }
                using (SolidBrush b = new SolidBrush(A(Yellow, a))) g.FillPath(b, p);
            }
        }

        static void Hearts(Graphics g, CatLayout L, float k, float time)
        {
            float s = L.S;
            for (int i = 0; i < 4; i++)
            {
                float t = M.Frac(time * 0.8f + i * 0.25f), a = k * M.Smooth(0, 0.15f, t) * (1 - M.Smooth(0.65f, 1, t));
                float x = L.Head.X + ((i % 2 == 0 ? -1 : 1) * (0.34f + 0.10f * i) + 0.06f * M.Sin(t * 9 + i)) * s;
                Heart(g, x, L.Head.Y - (0.30f + 0.62f * t) * s, (0.075f + 0.022f * (i % 3)) * s, a, 0.055f * s);
            }
        }

        static void Stars(Graphics g, CatLayout L, float k, float time)
        {
            float s = L.S;
            for (int i = 0; i < 6; i++)
            {
                float a = time * 3.4f + i * M.Tau / 6, x = L.Head.X + M.Cos(a) * 0.46f * s, y = L.Head.Y - 0.42f * s + M.Sin(a) * 0.15f * s, r = 0.060f * s * (0.75f + 0.25f * M.Sin(a));
                PointF[] q = new PointF[10];
                for (int j = 0; j < 10; j++) { float b = -M.Pi / 2 + j * M.Pi / 5, e = j % 2 == 0 ? r : r * 0.48f; q[j] = new PointF(x + M.Cos(b) * e, y + M.Sin(b) * e); }
                using (Pen pen = new Pen(A(Paper, k), 0.045f * s)) { pen.LineJoin = LineJoin.Round; g.DrawPolygon(pen, q); }
                using (SolidBrush br = new SolidBrush(A(Yellow, k))) g.FillPolygon(br, q);
            }
        }

        static void Bubble(Graphics g, CatLayout L, float k, float size, string word)
        {
            float s = L.S * size * (0.75f + 0.25f * k), w = 1.10f * s, h = 0.48f * s;
            float tail = 0.13f * L.S;
            float cx = L.Head.X - 0.12f * L.S, cy = L.EarTop.Y - tail * 1.5f - h / 2;
            using (Pen white = new Pen(A(Paper, k), 0.12f * L.S)) using (Pen ink = new Pen(A(Ink, k), 0.045f * L.S)) using (SolidBrush fill = new SolidBrush(A(Color.White, k)))
            {
                RectangleF big = new RectangleF(cx - w / 2, cy - h / 2, w, h);
                RectangleF b1 = new RectangleF(cx + 0.10f * s, cy + h / 2 + tail * 0.20f, tail * 0.85f, tail * 0.62f), b2 = new RectangleF(cx + 0.10f * s + tail * 0.75f, cy + h / 2 + tail * 0.95f, tail * 0.5f, tail * 0.4f);
                foreach (RectangleF r in new RectangleF[] { big, b1, b2 }) g.DrawEllipse(white, r);
                foreach (RectangleF r in new RectangleF[] { big, b1, b2 }) { g.FillEllipse(fill, r); g.DrawEllipse(ink, r); }
            }
            using (GraphicsPath path = new GraphicsPath()) using (StringFormat f = new StringFormat()) using (SolidBrush b = new SolidBrush(A(Ink, k)))
            {
                path.AddString(word, Hand, (int)FontStyle.Bold, 0.27f * s, new PointF(0, 0), StringFormat.GenericTypographic);
                RectangleF r = path.GetBounds();
                float fit = Math.Min(0.72f * w / Math.Max(1, r.Width), 0.62f * h / Math.Max(1, r.Height));
                using (Matrix m = new Matrix()) { m.Translate(cx, cy); m.Rotate(-4); m.Scale(fit, fit); m.Translate(-r.X - r.Width / 2, -r.Y - r.Height / 2); path.Transform(m); }
                g.FillPath(b, path);
            }
        }

        // Hình khúc xương quanh tâm (x, y); đường viền ngoài liền một khối nhờ FillMode.Winding của người gọi.
        public static void Bone(GraphicsPath p, float x, float y, float half, float knob, float neck, float off, float angle)
        {
            p.AddRectangle(new RectangleF(-half, -neck, 2 * half, 2 * neck));
            for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2) p.AddEllipse(i * half - knob, j * off - knob, 2 * knob, 2 * knob);
            using (Matrix turn = new Matrix()) { turn.Translate(x, y); turn.Rotate(angle * 180 / M.Pi % 360); p.Transform(turn); }
        }

        // Dấu nhỏ ở đúng điểm trỏ, thay cho hình con trỏ Windows đã bị ẩn: mèo là chấm tròn, chó là khúc xương.
        // hold: hướng từ điểm bấm tới miệng (hoặc tới chân) của chó, đầu xương chìa ra chạm điểm bấm; NaN thì tâm xương nằm ở điểm bấm.
        public static void Pointer(Graphics g, Glyph kind, float x, float y, float k, bool dog, float hold)
        {
            if (kind == Glyph.Custom) return;
            using (GraphicsPath p = new GraphicsPath())
            {
                float a = 8 * k, h = 3.2f * k;
                bool line = true;
                switch (kind)
                {
                    case Glyph.IBeam:
                        p.AddLine(x, y - 9 * k, x, y + 9 * k); p.StartFigure(); p.AddLine(x - 3.5f * k, y - 9 * k, x + 3.5f * k, y - 9 * k); p.StartFigure(); p.AddLine(x - 3.5f * k, y + 9 * k, x + 3.5f * k, y + 9 * k); break;
                    case Glyph.Cross:
                        p.AddLine(x - a, y, x + a, y); p.StartFigure(); p.AddLine(x, y - a, x, y + a); break;
                    case Glyph.No:
                        p.AddEllipse(x - 7 * k, y - 7 * k, 14 * k, 14 * k); p.StartFigure(); p.AddLine(x - 5 * k, y - 5 * k, x + 5 * k, y + 5 * k); break;
                    case Glyph.We: Arrow(p, x, y, a, h, 0); break;
                    case Glyph.Ns: Arrow(p, x, y, a, h, 90); break;
                    case Glyph.Nwse: Arrow(p, x, y, a, h, 45); break;
                    case Glyph.Nesw: Arrow(p, x, y, a, h, -45); break;
                    case Glyph.All: Arrow(p, x, y, a, h, 0); Arrow(p, x, y, a, h, 90); break;
                    default: line = false; break;
                }
                if (line)
                    using (Pen w = new Pen(Color.White, 4.6f * k)) using (Pen b = new Pen(kind == Glyph.No ? Color.FromArgb(205, 40, 40) : Ink, 1.9f * k))
                    {
                        w.StartCap = w.EndCap = b.StartCap = b.EndCap = LineCap.Round; w.LineJoin = b.LineJoin = LineJoin.Round;
                        g.DrawPath(w, p); g.DrawPath(b, p);
                    }
                else if (dog)
                {
                    float m = (kind == Glyph.Hand ? 1.12f : 1) * k;
                    using (GraphicsPath bone = new GraphicsPath(FillMode.Winding)) using (Pen w = new Pen(Color.White, 5.2f * k)) using (Pen i = new Pen(Ink, 2.6f * k)) using (SolidBrush b = new SolidBrush(kind == Glyph.Hand ? Color.FromArgb(255, 150, 70) : Color.FromArgb(255, 236, 190)))
                    {
                        bool held = !float.IsNaN(hold); float d = held ? 8.6f * m + 1.4f * k : 0, dir = held ? hold : -0.45f;
                        Bone(bone, x + M.Cos(dir) * d, y + M.Sin(dir) * d, 5.6f * m, 3.0f * m, 1.8f * m, 2.4f * m, dir);
                        w.LineJoin = i.LineJoin = LineJoin.Round;
                        g.DrawPath(w, bone); g.DrawPath(i, bone); g.FillPath(b, bone);
                    }
                }
                else
                {
                    float r = (kind == Glyph.Hand ? 5.2f : 3.6f) * k;
                    using (SolidBrush w = new SolidBrush(Color.White)) using (SolidBrush i = new SolidBrush(Ink)) using (SolidBrush b = new SolidBrush(kind == Glyph.Hand ? Color.FromArgb(255, 112, 40) : Yellow))
                    {
                        g.FillEllipse(w, x - r - 2.6f * k, y - r - 2.6f * k, 2 * r + 5.2f * k, 2 * r + 5.2f * k);
                        g.FillEllipse(i, x - r - 1.3f * k, y - r - 1.3f * k, 2 * r + 2.6f * k, 2 * r + 2.6f * k);
                        g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
                    }
                }
            }
        }

        static void Arrow(GraphicsPath p, float x, float y, float a, float h, float deg)
        {
            float r = deg * M.Pi / 180, c = M.Cos(r), s = M.Sin(r);
            Func<float, float, PointF> q = delegate(float u, float v) { return new PointF(x + u * c - v * s, y + u * s + v * c); };
            p.StartFigure(); p.AddLine(q(-a, 0), q(a, 0));
            p.StartFigure(); p.AddLines(new PointF[] { q(a - h, -h), q(a, 0), q(a - h, h) });
            p.StartFigure(); p.AddLines(new PointF[] { q(h - a, -h), q(-a, 0), q(h - a, h) });
        }

        // ---- Trang Cơ chế ----
        public static void Disc(Graphics g, float cx, float cy, float s, float heading)
        {
            float rx = 1.12f * s, ry = rx * CatRenderer.Sp;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(222, 222, 217))) g.FillEllipse(b, cx - rx, cy - ry, 2 * rx, 2 * ry);
            int on = (int)Math.Round(M.Frac(heading / M.Tau) * 8) % 8;
            for (int i = 0; i < 8; i++)
            {
                float a = i * M.Tau / 8, w = (i == on ? 0.055f : 0.025f) * s, x = cx + M.Cos(a) * rx * 0.90f, y = cy + M.Sin(a) * ry * 0.90f;
                using (SolidBrush b = new SolidBrush(i == on ? Yellow : Color.FromArgb(182, 182, 176))) g.FillEllipse(b, x - w, y - w * 0.42f, 2 * w, 2 * w * 0.42f);
            }
        }

        public static void Spot(Graphics g, float cx, float cy, float s, float a)
        {
            float rx = 0.78f * s, ry = rx * CatRenderer.Sp * 0.9f;
            using (SolidBrush b = new SolidBrush(A(Yellow, a))) g.FillEllipse(b, cx - rx, cy - ry, 2 * rx, 2 * ry);
        }

        static void Chain(Graphics g, Color c, float w, params PointF[] p)
        {
            using (Pen pen = new Pen(c, w)) { pen.LineJoin = LineJoin.Round; pen.StartCap = pen.EndCap = LineCap.Round; g.DrawLines(pen, p); }
            float r = w * 1.05f;
            using (Pen pen = new Pen(c, w * 0.55f))
                foreach (PointF q in p) { g.FillEllipse(Brushes.White, q.X - r, q.Y - r, 2 * r, 2 * r); g.DrawEllipse(pen, q.X - r, q.Y - r, 2 * r, 2 * r); }
        }

        public static void Bones(Graphics g, CatLayout L)
        {
            float w = Math.Max(1.5f, 0.022f * L.S);
            Color blue = Color.FromArgb(56, 173, 220), red = Color.FromArgb(240, 84, 110), gold = Color.FromArgb(240, 178, 60), green = Color.FromArgb(98, 208, 146), violet = Color.FromArgb(164, 112, 236);
            Color[] leg = { red, blue, red, blue };
            Chain(g, violet, w, L.Tail);
            Chain(g, violet, w, L.Hip, L.Tail[0]);
            for (int i = 0; i < 4; i++) Chain(g, leg[i], w, i < 2 ? L.Chest : L.Hip, L.Legs[i * 4], L.Legs[i * 4 + 1], L.Legs[i * 4 + 2], L.Legs[i * 4 + 3]);
            Chain(g, green, w, L.Ear[1], L.Ear[0], L.Head);
            Chain(g, green, w, L.Ear[3], L.Ear[2], L.Head);
            Chain(g, gold, w, L.Hip, L.Mid, L.Chest, L.Neck, L.Head);
        }
    }
}
