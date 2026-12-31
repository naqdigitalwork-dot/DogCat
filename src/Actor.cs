using System;
using System.Collections.Generic;

namespace MousePals
{
    enum Act { None, Move, LeftClick, RightClick, MiddleClick, Drag, Load, Scroll, Volume, ShakeGentle, ShakeHard, Rest }
    enum Shake { None, Gentle, Hard }

    // Nhận ra động tác lắc chuột: đếm số lần đổi chiều trong một khoảng ngắn.
    class ShakeDetector
    {
        public const float Window = 1.0f, HardSpeed = 2400f, MinSwing = 26f;
        public const int Turns = 5;
        class Axis { public float Extreme, Start; public int Dir; public bool Init; }
        struct Swing { public float T, Size; }
        readonly Axis ax = new Axis(), ay = new Axis();
        readonly List<Swing> sx = new List<Swing>(), sy = new List<Swing>();

        public int Swings { get { return Math.Max(sx.Count, sy.Count); } }      // số lần đổi chiều gần đây, kể cả khi chưa đủ để gọi là lắc
        public void Reset() { sx.Clear(); sy.Clear(); ax.Init = ay.Init = false; }

        // scale: hệ số DPI, để màn hình 4K và 1080p cảm nhận như nhau.
        public Shake Feed(float t, float x, float y, float scale)
        {
            Shake a = One(ax, sx, t, x, scale), b = One(ay, sy, t, y, scale);
            return a > b ? a : b;
        }

        static Shake One(Axis a, List<Swing> list, float t, float v, float scale)
        {
            if (!a.Init) { a.Init = true; a.Extreme = a.Start = v; a.Dir = 0; return Shake.None; }
            float back = 8 * scale; bool turned = false;
            if (a.Dir == 0) { if (Math.Abs(v - a.Start) > back) { a.Dir = v > a.Start ? 1 : -1; a.Extreme = v; } }
            else if ((v - a.Extreme) * a.Dir >= 0) a.Extreme = v;
            else if ((a.Extreme - v) * a.Dir > back)
            {
                float size = Math.Abs(a.Extreme - a.Start);
                if (size >= MinSwing * scale) { list.Add(new Swing { T = t, Size = size }); turned = true; } else list.Clear();
                a.Start = a.Extreme; a.Extreme = v; a.Dir = -a.Dir;
            }
            while (list.Count > 0 && t - list[0].T > Window) list.RemoveAt(0);
            if (!turned || list.Count < Turns) return Shake.None;
            float sum = 0; for (int i = 1; i < list.Count; i++) sum += list[i].Size;
            float span = Math.Max(0.05f, list[list.Count - 1].T - list[0].T);
            return sum / span / scale >= HardSpeed ? Shake.Hard : Shake.Gentle;
        }
    }

    // Quyết định mèo đang làm gì. Không đụng tới Windows nên kiểm tra được bằng dữ liệu giả.
    class CatActor
    {
        enum St { Idle, Walk, Run, Sit, Loading, LieDown, Sleep, WakeUp, LeftPaw, RightPaw, BothPaws, Spin, Purr, Meow, Roll, Drag }

        public float RestAfter = 20f;       // giây không đụng chuột thì ngủ
        public bool Busy;                   // Windows đang báo bận
        public bool TwoSided;               // ngậm xương hoặc dí mũi vào chấm: chỉ quay mặt sang trái hoặc phải
        public bool Leash;                  // chó đi theo khúc xương: quay đủ mọi hướng, nhưng chỉ khi chuột đã đi hẳn một đoạn
        public bool Holding { get { return st != St.Spin && st != St.Purr && st != St.Roll; } }
        public float MeowSize = 1f;
        public Pose Pose = Clips.Stand();
        public float Heading = 2.356f;      // 0 = sang phải, pi/2 = về phía người xem
        public float Time;                  // đồng hồ chạy hiệu ứng
        public Act Active = Act.None;
        public Action<Cue, float> Heard;    // báo ra ngoài khi mèo phát ra tiếng

        St st = St.Idle; float age, phase, idle, sinceWheel = 9, roll, rollTarget, blendT = 1, blendDur = 0.12f, actHold, forceBusy, slow;
        Pose from = Clips.Stand();
        float lx, ly, vx, vy, downX, downY; bool has, left;
        readonly ShakeDetector shake = new ShakeDetector();

        // Lắc nhiều thì con vật quen dần, kẻo xoay và kêu liên hồi gây nhức đầu: mỗi đợt lắc chỉ phản ứng một lần (nhẹ rồi mạnh lên thì thêm một lần),
        // các đợt sau phải cách nhau 8, 16, 32 rồi 45 giây, nghỉ lắc 30 giây thì trở lại như đầu. Chỉ số 0 là lắc nhẹ, 1 là lắc mạnh.
        const float BurstGap = 1f, FirstWait = 8f, MaxWait = 45f, Forget = 30f;
        readonly float[] wait = new float[2]; readonly int[] times = new int[2]; readonly bool[] done = new bool[2]; float still = 99;
        bool Shaky { get { return still < 0.25f; } }

        void Shaken(Shake s)
        {
            int i = s == Shake.Hard ? 1 : 0;
            if (Locked || done[i] || i == 0 && done[1]) return;
            done[i] = true;
            if (wait[i] > 0) return;
            wait[i] = Math.Min(MaxWait, FirstWait * (1 << Math.Min(times[i], 5))); times[i]++;
            if (i == 1) { Go(St.Spin, 0.08f); Mark(Act.ShakeHard); } else { Go(St.Purr, 0.12f); Mark(Act.ShakeGentle); }
        }

        public string StateName { get { return st.ToString(); } }
        public bool Asleep { get { return st == St.Sleep; } }
        public bool Calm { get { return blendT >= 1 && (st == St.Idle || st == St.Sit || st == St.Sleep); } }

        void Go(St s, float blend)
        {
            Heading = M.Wrap(Heading + Pose.Spin);
            Pose.Spin = 0; Pose.Roll = M.Wrap(Pose.Roll); Pose.Tumble = M.Wrap(Pose.Tumble);
            from = Pose; blendT = 0; blendDur = blend; st = s; age = 0;
            switch (s)
            {
                case St.Purr: Say(Cue.Purr, 1); break;
                case St.Spin: Say(Cue.Dizzy, 1); break;
                case St.WakeUp: Say(Cue.Wake, 0.7f); break;
                case St.Meow: Say(Cue.Meow, MeowSize); sinceMeow = 0; break;
            }
        }
        void Say(Cue c, float force) { if (Heard != null) Heard(c, force); }
        float sinceMeow = 9;

        bool Locked { get { return st == St.Spin && age < Clips.Info(Motion.SpinFall).Seconds * 0.95f; } }

        public void Press(int button)
        {
            idle = 0;
            if (button == 0) { left = true; downX = lx; downY = ly; }
            if (Locked) return;
            Go(button == 0 ? St.LeftPaw : (button == 1 ? St.RightPaw : St.BothPaws), 0.05f);
            Mark(button == 0 ? Act.LeftClick : (button == 1 ? Act.RightClick : Act.MiddleClick));
        }

        public void Release(int button)
        {
            idle = 0;
            if (button != 0) return;
            left = false;
            if (st == St.Drag) Go(St.Idle, 0.18f);
        }

        // delta theo Windows: 120 là một nấc, dương là cuộn lên.
        public void Wheel(int delta)
        {
            idle = 0;
            if (Locked || delta == 0) return;
            if (st != St.Roll) { Go(St.Roll, 0.10f); roll = rollTarget = 0; }
            rollTarget = M.Clamp(rollTarget - delta / 120f * 1.15f, roll - 9f, roll + 9f);
            sinceWheel = 0; Mark(Act.Scroll);
        }

        public void VolumeChanged(float level)
        {
            if (Locked) return;
            idle = 0; MeowSize = 0.72f + 0.55f * M.Clamp01(level);
            if (st != St.Meow) Go(St.Meow, 0.08f);
            else
            {
                age = Math.Min(age, Clips.Info(Motion.Meow).Seconds * 0.45f);
                if (sinceMeow > 0.6f) { Say(Cue.Meow, MeowSize); sinceMeow = 0; }      // giữ phím âm lượng thì kêu từng tiếng, không chồng lên nhau
            }
            Mark(Act.Volume);
        }

        // Bấm vào ô minh hoạ trong cửa sổ để xem thử.
        public void Demo(Act a)
        {
            if (a == Act.LeftClick || a == Act.RightClick || a == Act.MiddleClick) { bool l = left; Press(a == Act.LeftClick ? 0 : (a == Act.RightClick ? 1 : 2)); left = l; return; }
            if (a == Act.Scroll) { Wheel(-480); return; }
            if (a == Act.Volume) { VolumeChanged(0.6f); return; }
            if (a == Act.ShakeGentle) { Go(St.Purr, 0.12f); Mark(a); }
            if (a == Act.ShakeHard) { Go(St.Spin, 0.08f); Mark(a); }
            if (a == Act.Rest) { Go(St.LieDown, 0.2f); idle = RestAfter; Mark(a); }
            if (a == Act.Load) { forceBusy = 4; Mark(a); }
            if (a == Act.Drag) { Go(St.Drag, 0.12f); demoDrag = 1.6f; Mark(a); }
            if (a == Act.Move) { Go(St.Walk, 0.12f); demoWalk = 1.6f; Mark(a); }
        }
        float demoDrag, demoWalk;

        void Mark(Act a) { Active = a; actHold = 0.55f; }

        public void Teleport(float x, float y) { lx = x; ly = y; vx = vy = 0; has = true; shake.Reset(); tailX = x - M.Cos(course) * 60; tailY = y - M.Sin(course) * 60; }

        public void Step(float dt, float x, float y, float unit, float scale)
        {
            if (dt <= 0) return;
            if (dt > 0.25f) dt = 0.25f;
            if (!has) Teleport(x, y);
            Time += dt; age += dt; idle += dt; sinceWheel += dt; sinceMeow += dt; actHold -= dt; still += dt; wait[0] -= dt; wait[1] -= dt; forceBusy -= dt; demoDrag -= dt; demoWalk -= dt;
            blendT = Math.Min(1, blendT + dt / blendDur);
            float dx = x - lx, dy = y - ly, moved = (float)Math.Sqrt(dx * dx + dy * dy);
            lx = x; ly = y;
            float k = 1 - (float)Math.Exp(-dt * 20);
            vx += (dx / dt - vx) * k; vy += (dy / dt - vy) * k;
            float speed = (float)Math.Sqrt(vx * vx + vy * vy) / unit;     // đơn vị thân mèo mỗi giây
            if (moved > 0) idle = 0;
            slow = speed < 0.8f ? slow + dt : 0;
            bool moving = speed > 1.4f || (slow < 0.10f && (st == St.Walk || st == St.Run)) || demoWalk > 0;
            bool busy = Busy || forceBusy > 0;

            Shake s = left ? Shake.None : shake.Feed(Time, x, y, scale);
            if (left) shake.Reset();
            if (shake.Swings >= 3) still = 0;
            if (still > BurstGap) done[0] = done[1] = false;
            if (still > Forget) times[0] = times[1] = 0;
            if (s != Shake.None) Shaken(s);
            if (Shaky && demoWalk <= 0) moving = false;          // chuột rung thì đứng yên bám theo, không chạy và lật mặt trái phải

            if (left && st != St.Drag && !Locked)
            {
                float ddx = x - downX, ddy = y - downY;
                if (ddx * ddx + ddy * ddy > 36 * scale * scale) { Go(St.Drag, 0.10f); Mark(Act.Drag); }
            }

            Face(dx, scale); Pull(x, y, scale); Next(moving, speed, busy);
            Turn(dt, moving, speed);
            Phase(dt, speed);
            Pose target = Target(speed, busy, moving);
            Pose = blendT >= 1 ? target : Pose.Lerp(from, target, M.Smooth(0, 1, blendT));
            if (actHold <= 0) Active = Current(moving, busy);
        }

        // Quay mặt sau khi chuột đã đi hẳn một đoạn theo hướng mới; rung nhẹ, lắc hay đang giữ nút thì giữ nguyên để điểm bấm ổn định.
        int facing = -1; float against;
        // Dây dắt: một điểm bị chuột kéo lê phía sau, hướng của dây là hướng mặt. Rung nhẹ thì dây không đổi hướng mấy.
        float tailX, tailY, course = Stand.Left;
        void Pull(float x, float y, float scale)
        {
            float length = 60 * scale, dx = x - tailX, dy = y - tailY, d = (float)Math.Sqrt(dx * dx + dy * dy);
            if (left || Shaky || Locked || d > 40 * length)
            {
                // Đang giữ nút hoặc đang lắc thì giữ nguyên hướng, dây đi theo chuột.
                tailX = x - M.Cos(course) * length; tailY = y - M.Sin(course) * length; return;
            }
            if (d > length) { tailX = x - dx / d * length; tailY = y - dy / d * length; }
            // Đi ngang thì hơi quay về phía người xem cho thấy mặt; thẳng xuống hoặc thẳng lên thì đúng hướng đó.
            if (d > 0.7f * length) course = (float)Math.Atan2(dy * 1.5f + 0.45f * Math.Abs(dx), dx);
            // Dừng lại khi đang quay lưng thì quay mặt lại.
            if (idle > 0.5f && M.Sin(course) < 0) { course = M.Cos(course) >= 0 ? Stand.Right : Stand.Left; tailX = x - M.Cos(course) * length; tailY = y - M.Sin(course) * length; }
        }

        void Face(float dx, float scale)
        {
            if (left || Shaky || Locked || idle > 1) { against = 0; return; }
            against = Math.Max(0, against - dx * facing);
            if (against > 90 * scale) { facing = -facing; against = 0; }
        }

        void Next(bool moving, float speed, bool busy)
        {
            switch (st)
            {
                case St.Spin: if (age >= Clips.Info(Motion.SpinFall).Seconds) Go(St.Idle, 0.15f); return;
                case St.Purr: if (age >= Clips.Info(Motion.PurrTurn).Seconds) Go(St.Idle, 0.15f); return;
                case St.Meow: if (age >= Clips.Info(Motion.Meow).Seconds) Go(St.Idle, 0.12f); return;
                case St.Drag: if (!left && demoDrag <= 0) Go(St.Idle, 0.18f); return;
                case St.Roll: if (sinceWheel > 0.38f && Math.Abs(rollTarget - roll) < 0.12f) Go(St.Idle, 0.16f); return;
                case St.LeftPaw: case St.RightPaw: case St.BothPaws:
                {
                    float len = Clips.Info(st == St.LeftPaw ? Motion.LeftPaw : (st == St.RightPaw ? Motion.RightPaw : Motion.BothPaws)).Seconds;
                    if (age >= len || (moving && speed > 5 && age > len * 0.5f)) Go(St.Idle, 0.10f);
                    return;
                }
                case St.WakeUp:
                    if (moving && speed > 5 && age > 0.2f) { Go(St.Walk, 0.14f); return; }
                    if (age >= Clips.Info(Motion.WakeUp).Seconds) Go(St.Idle, 0.12f);
                    return;
                case St.Sleep:
                    if (idle < 0.1f || busy) Go(moving && speed > 5 ? St.Walk : St.WakeUp, 0.12f);
                    return;
            }
            if (moving)
            {
                if (st == St.Run) { if (speed < 6.5f) Go(St.Walk, 0.12f); }
                else if (speed > 9.5f) Go(St.Run, 0.12f);
                else if (st != St.Walk) Go(St.Walk, 0.12f);
                return;
            }
            if (st == St.LieDown)
            {
                if (idle < 0.1f || busy) Go(St.Idle, 0.2f);
                else if (age >= Clips.Info(Motion.LieDown).Seconds) Go(St.Sleep, 0.2f);
                return;
            }
            if (busy) { if (st != St.Loading) Go(St.Loading, 0.22f); return; }
            if (idle >= RestAfter) { Go(St.LieDown, 0.25f); return; }
            if (idle >= 5) { if (st != St.Sit) Go(St.Sit, 0.35f); return; }
            if (st != St.Idle && !(st == St.Sit && idle > 0.1f)) Go(St.Idle, 0.16f);
        }

        void Turn(float dt, bool moving, float speed)
        {
            if (st == St.Spin || st == St.Purr) return;
            float want, rate;
            if (Leash) { Heading = M.Wrap(Heading + M.Wrap(course - Heading) * (1 - (float)Math.Exp(-dt * 11))); return; }
            if (TwoSided) { Heading = M.Wrap(Heading + M.Wrap((facing > 0 ? Stand.Right : Stand.Left) - Heading) * (1 - (float)Math.Exp(-dt * 14))); return; }
            if (moving && speed > 1.4f && st != St.Roll) { want = (float)Math.Atan2(vy / CatRenderer.Sp * 0.6f, vx); rate = 13; }
            else
            {
                // Đứng yên thì quay mặt chếch về phía người xem.
                bool paw = st == St.LeftPaw || st == St.RightPaw || st == St.BothPaws;
                if (!paw && idle < 0.30f && st != St.Meow && !Shaky) return;
                if (paw && M.Sin(Heading) > 0.25f) return;
                want = M.Cos(Heading) > 0.05f ? 0.80f : 2.34f; rate = paw ? 26 : 6;
            }
            Heading = M.Wrap(Heading + M.Wrap(want - Heading) * (1 - (float)Math.Exp(-dt * rate)));
        }

        void Phase(float dt, float speed)
        {
            // Nhịp chân theo quãng đường, nhưng giới hạn để không rối mắt.
            float rate = st == St.Run ? M.Clamp(speed / 5f, 2.0f, 3.4f) : M.Clamp(speed / 2.4f, 0.9f, 2.6f);
            if (st == St.Drag) rate = M.Clamp(speed / 2f, 0, 2.6f);
            phase = M.Frac(phase + rate * dt);
            float diff = rollTarget - roll, step = 15f * dt;
            roll += M.Clamp(diff, -step, step);
        }

        Pose Target(float speed, bool busy, bool moving)
        {
            Pose p;
            switch (st)
            {
                case St.Walk: p = Clips.Walking(phase); break;
                case St.Run: p = Clips.Running(phase); break;
                case St.Drag: p = Clips.Dragging(phase, M.Clamp01(speed / 2.5f)); break;
                case St.Roll: p = Clips.Ball(); p.Tumble = M.Wrap(roll); break;
                case St.Sit: p = Loop(Motion.Sit); break;
                case St.Loading: p = Loop(Motion.Loading); break;
                case St.Sleep: p = Loop(Motion.Sleep); break;
                case St.LieDown: p = Once(Motion.LieDown); break;
                case St.WakeUp: p = Once(Motion.WakeUp); break;
                case St.LeftPaw: p = Once(Motion.LeftPaw); break;
                case St.RightPaw: p = Once(Motion.RightPaw); break;
                case St.BothPaws: p = Once(Motion.BothPaws); break;
                case St.Spin: p = Once(Motion.SpinFall); break;
                case St.Purr: p = Once(Motion.PurrTurn); break;
                case St.Meow: p = Once(Motion.Meow); break;
                default: p = Loop(Motion.Idle); break;
            }
            if (busy && (st == St.Walk || st == St.Run || st == St.Idle)) p.FxLoad = 1;
            return p;
        }

        Pose Loop(Motion c) { return Clips.Eval(c, M.Frac(Time / Clips.Info(c).Seconds)); }
        Pose Once(Motion c) { return Clips.Eval(c, M.Clamp01(age / Clips.Info(c).Seconds)); }

        Act Current(bool moving, bool busy)
        {
            switch (st)
            {
                case St.Drag: return Act.Drag;
                case St.Roll: return Act.Scroll;
                case St.Meow: return Act.Volume;
                case St.Purr: return Act.ShakeGentle;
                case St.Spin: return Act.ShakeHard;
                case St.Sleep: case St.LieDown: return Act.Rest;
                case St.Loading: return Act.Load;
            }
            if (busy) return Act.Load;
            return moving ? Act.Move : Act.None;
        }
    }
}
