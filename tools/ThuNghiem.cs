using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.IO; using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Windows.Forms;
namespace MousePals
{
    // Bộ thử: ThuNghiem.exe hanhvi | ve [meo hoặc cho] | tieng [thư mục wav] | contro | manhinh [thư mục ảnh] | quay [cho] | capnhat | maychu <cổng> <bộ cài> <giây>
    static unsafe class ThuNghiem
    {
        static int bad, good;
        static void Ok(bool c, string what) { if (c) good++; else bad++; Console.WriteLine((c ? "  dat   " : "  HONG  ") + what); }

        // Bài cần chuột thật: người dùng đang dùng máy thì kết quả hỏng không nói lên điều gì, ghi riêng là không đo được, không tính là đạt.
        static int unsure;
        static void OkIf(bool measured, bool c, string what) { if (c || measured) Ok(c, what); else { unsure++; Console.WriteLine("  ?     không đo được: " + what); } }

        [STAThread] static int Main(string[] a)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Settings.Dir = Path.Combine(Path.GetTempPath(), "MousePalsThu");
            if (a[0] == "hanhvi") Behaviour(); else if (a[0] == "ve") Drawing(a.Length > 1 ? a[1] : "", a.Length > 2 ? int.Parse(a[2]) : -1); else if (a[0] == "dochoi") Toys(); else if (a[0] == "capnhat") Updates(); else if (a[0] == "maychu") { using (Hub h = new Hub(int.Parse(a[1]))) { h.Serve(a[2]); Console.WriteLine("san sang"); Console.Out.Flush(); Thread.Sleep(int.Parse(a[3]) * 1000); } return 0; } else if (a[0] == "contro") Cursor_(); else if (a[0] == "manhinh") Screen_(a.Length > 1 ? a[1] : null); else if (a[0] == "tieng") Sounds(a.Length > 1 ? a[1] : null); else if (a[0] == "quay") Record(a.Length > 1 && a[1] == "cho");
            else if (a[0] == "ranh")
            {
                // ranh <giây yên> <giây chờ tối đa>: trả 0 khi người dùng đã ngừng tay đủ lâu và con trỏ đang hiện.
                Stopwatch t = Stopwatch.StartNew(); double need = double.Parse(a[1]), max = double.Parse(a[2]);
                while (t.Elapsed.TotalSeconds < max) { if (IdleSeconds() >= need && PointerShown()) return 0; Thread.Sleep(200); }
                return 1;
            }
            else if (a[0] == "muiten") { Console.WriteLine(Ink(32512)); return 0; }
            else if (a[0] == "maytrinhquay") { Recorder(int.Parse(a[1])); return 0; }
            else if (a[0] == "giau") { Console.WriteLine(SystemCursor.Hide() ? "an" : "loi " + SystemCursor.Problem); Console.Out.Flush(); Thread.Sleep(20000); return 0; }
            Console.WriteLine(a[0] + ": " + good + " dat, " + bad + " hong" + (unsure > 0 ? ", " + unsure + " khong do duoc" : "")); return bad > 0 ? 1 : unsure > 0 ? 2 : 0;
        }

        class Sim
        {
            public CatActor A = new CatActor(); public float X = 500, Y = 500, Dt = 1 / 60f; public HashSet<string> Seen = new HashSet<string>(); public HashSet<Act> Acts = new HashSet<Act>();
            public Sim() { A.Teleport(X, Y); }
            public void Run(float sec, Func<float, PointF> path)
            {
                float x0 = X, y0 = Y;
                for (float t = 0; t < sec; t += Dt) { if (path != null) { PointF p = path(t); X = x0 + p.X; Y = y0 + p.Y; } A.Step(Dt, X, Y, 56, 1); Seen.Add(A.StateName); Acts.Add(A.Active); Check(A.Pose); }
            }
            public void Clear() { Seen.Clear(); Acts.Clear(); }
        }
        // Lắc lâu dài: đếm số lần phản ứng, số tiếng kêu và số lần lật mặt trái phải sau giây đầu (trước đó chưa đủ dữ liệu để biết là lắc).
        static void Shaking(CatActor c, float sec, Func<float, PointF> path, out int acts, out int sounds, out int flips)
        {
            int n = 0, k = 0; flips = 0; int side = 0; string prev = c.StateName; c.Heard = delegate(Cue q, float f) { if (q == Cue.Purr || q == Cue.Dizzy) k++; };
            for (float t = 0; t < sec; t += 1 / 60f)
            {
                PointF p = path == null ? PointF.Empty : path(t); c.Step(1 / 60f, 500 + p.X, 500 + p.Y, 36, 1); Check(c.Pose);
                if (c.StateName != prev) { prev = c.StateName; if (prev == "Purr" || prev == "Spin") n++; }
                if (prev == "Purr" || prev == "Spin") continue;
                float x = M.Cos(c.Heading); int s = x > 0.3f ? 1 : x < -0.3f ? -1 : side; if (s != side) { if (side != 0 && t > 1) flips++; side = s; }
            }
            c.Heard = null; acts = n; sounds = k;
        }
        static bool finite = true;
        static void Check(Pose p) { float* f = (float*)&p; for (int i = 0; i < sizeof(Pose) / 4; i++) if (float.IsNaN(f[i]) || Math.Abs(f[i]) > 100) finite = false; }
        static float Tri(float t, float period, float amp) { float f = t / period; f -= (float)Math.Floor(f); return amp * (f < 0.5f ? 4 * f - 1 : 3 - 4 * f); }

        // Máy chủ giả trên chính máy này, đóng vai GitHub.
        sealed class Hub : IDisposable
        {
            readonly System.Net.Sockets.TcpListener t; public readonly int Port; public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>(); public int Short, Asked; public string Agent = "";
            public Hub(int port) { t = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, port); t.Start(); Port = ((System.Net.IPEndPoint)t.LocalEndpoint).Port; Thread w = new Thread(Loop); w.IsBackground = true; w.Start(); }
            public string Root { get { return "http://127.0.0.1:" + Port; } }
            public void Dispose() { t.Stop(); }
            void Loop()
            {
                while (true)
                {
                    try
                    {
                        using (System.Net.Sockets.TcpClient c = t.AcceptTcpClient()) using (Stream s = c.GetStream())
                        {
                            StringBuilder b = new StringBuilder(); int k; while (!b.ToString().EndsWith("\r\n\r\n") && (k = s.ReadByte()) >= 0) b.Append((char)k);
                            string[] first = b.ToString().Split(' '); if (first.Length < 2) continue; foreach (string l in b.ToString().Split('\n')) if (l.StartsWith("User-Agent:")) Agent = l.Substring(11).Trim(); Asked++;
                            byte[] body; bool ok = Files.TryGetValue(first[1], out body); if (!ok) body = new byte[0];
                            byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 " + (ok ? "200 OK" : "404 Not Found") + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n"); s.Write(head, 0, head.Length); s.Write(body, 0, Math.Max(0, body.Length - Short));
                        }
                    }
                    catch (System.Net.Sockets.SocketException) { return; } catch (ObjectDisposedException) { return; } catch (InvalidOperationException) { return; } catch (IOException) { }
                }
            }
            public Release Serve(string setup)
            {
                byte[] b = File.ReadAllBytes(setup); FileVersionInfo v = FileVersionInfo.GetVersionInfo(setup);
                Files["/f/MousePals-Setup.exe"] = b; string json = Json("v" + v.FileMajorPart + "." + v.FileMinorPart + "." + v.FileBuildPart, "MousePals-Setup.exe", Root + "/f/MousePals-Setup.exe", Sum(b), b.Length, "");
                string old = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(setup)), "DogCat-Setup.exe");      // bản phát hành thật có cả file cho người đang dùng tên cũ
                if (File.Exists(old)) { byte[] o = File.ReadAllBytes(old); Files["/f/DogCat-Setup.exe"] = o; json = json.Replace("{\"name\":\"khac.zip\",\"size\":1}", "{" + Item("DogCat-Setup.exe", Root + "/f/DogCat-Setup.exe", Sum(o), o.Length) + "}"); }
                Files["/latest"] = Encoding.UTF8.GetBytes(json);
                Updater.UseLocal(Root + "/latest"); return Updater.Parse(json);
            }
        }
        static string Sum(byte[] b) { using (System.Security.Cryptography.SHA256 h = System.Security.Cryptography.SHA256.Create()) return "sha256:" + BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }
        static string Item(string name, string url, string digest, long size) { return "\"name\":\"" + name + "\",\"size\":" + size + ",\"digest\":" + (digest == null ? "null" : "\"" + digest + "\"") + ",\"browser_download_url\":\"" + url + "\""; }
        static string Json(string tag, string name, string url, string digest, long size, string more) { return "{\"tag_name\":\"" + tag + "\",\"draft\":false," + more + "\"assets\":[{\"name\":\"khac.zip\",\"size\":1},{" + Item(name, url, digest, size) + "}]}"; }
        static bool Refused(Action a) { try { a(); return false; } catch (Exception e) { return e is FormatException || e is IOException || e is System.Net.WebException; } }

        static void Updates()
        {
            const string Good = "https://github.com/naqdigitalwork-dot/MousePals/releases/download/v1.2.3/MousePals-Setup.exe", Name = "MousePals-Setup.exe"; string sum = "sha256:" + new string('a', 64);
            Release r = Updater.Parse(Json("v1.2.3", Name, Good, sum, 700000, "")); Ok(r.Number == new Version(1, 2, 3) && r.Url == Good && r.Size == 700000 && r.Sha256 == new string('a', 64), "đọc đúng câu trả lời của GitHub");
            Ok(Updater.Parse(Json("1.10.0", Name, Good, sum, 700000, "")).Number > new Version(1, 9, 9), "1.10.0 mới hơn 1.9.9");
            string wrong = ""; foreach (string u in new string[] { "http://github.com/a/MousePals-Setup.exe", "https://github.com.la.example/a/MousePals-Setup.exe", "https://la.example/MousePals-Setup.exe", "https://github.com@la.example/MousePals-Setup.exe", "https://github.com:8443/a/MousePals-Setup.exe", "https://github.com/a/khac.exe", "file:///C:/MousePals-Setup.exe", "http://127.0.0.1/MousePals-Setup.exe", "" }) if (!Refused(delegate { Updater.Parse(Json("v1.2.3", Name, u, sum, 700000, "")); })) wrong += " " + u;
            Ok(wrong == "", "địa chỉ tải lạ đều bị từ chối" + wrong);
            wrong = ""; foreach (string j in new string[] { "", "[]", "null", "{}", "<html>", Json("moi", Name, Good, sum, 700000, ""), Json("v1.2", Name, Good, sum, 700000, ""), Json("v1.2.3", "khac.exe", Good, sum, 700000, ""), Json("v1.2.3", Name, Good, null, 700000, ""), Json("v1.2.3", Name, Good, "md5:12", 700000, ""), Json("v1.2.3", Name, Good, sum, 0, ""), Json("v1.2.3", Name, Good, sum, 9999999999, ""), Json("v1.2.3", Name, Good, sum, 700000, "\"prerelease\":true,") }) if (!Refused(delegate { Updater.Parse(j); })) wrong += " [" + j + "]";
            Ok(wrong == "", "câu trả lời hỏng, thiếu mã kiểm tra, bản thử nghiệm đều bị từ chối" + wrong);

            string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MousePals.exe"), dir = Path.Combine(Path.GetTempPath(), "MousePals-CapNhat"); Directory.CreateDirectory(dir);
            using (Hub h = new Hub(0))
            {
                Updater.UseLocal("http://la.example/latest"); h.Serve(exe); int last = -1, steps = 0; bool up = true; r = Updater.Ask();
                string f = Updater.Download(r, delegate(int p) { up &= p > last; last = p; steps++; }); Ok(File.ReadAllBytes(f).Length == r.Size && last == 100 && up && steps > 1, "tải đủ file, phần trăm tăng dần tới 100 (" + steps + " bước)");
                Ok(h.Agent == "MousePals/" + Updater.Current && h.Asked == 2, "chỉ gửi tên app và số phiên bản (" + h.Agent + ")"); File.Delete(f);
                Func<bool> clean = delegate { return Directory.GetFiles(dir).Length == 0; }; Action<int> none = delegate { };
                byte[] real = h.Files["/f/MousePals-Setup.exe"], bad = (byte[])real.Clone(); bad[bad.Length / 2] ^= 1; h.Files["/f/MousePals-Setup.exe"] = bad; Ok(Refused(delegate { Updater.Download(r, none); }) && clean(), "file bị sửa một bit: từ chối và xoá");
                byte[] big = new byte[real.Length + 1000]; real.CopyTo(big, 0); h.Files["/f/MousePals-Setup.exe"] = big; Ok(Refused(delegate { Updater.Download(r, none); }) && clean(), "file dài hơn công bố: từ chối và xoá");
                h.Files["/f/MousePals-Setup.exe"] = real; h.Short = 5000; Ok(Refused(delegate { Updater.Download(r, none); }) && clean(), "đứt mạng giữa chừng: từ chối và xoá"); h.Short = 0;
                Version keep = r.Number; r.Number = new Version(8, 8, 8); Ok(Refused(delegate { Updater.Download(r, none); }) && clean(), "số phiên bản không khớp: từ chối và xoá"); r.Number = keep;
                h.Files.Remove("/latest"); string say = ""; try { Updater.Ask(); } catch (Exception e) { say = Updater.Explain(e); } Ok(say == "GitHub chưa có bản phát hành nào.", "báo lỗi bằng tiếng Việt (" + say + ")");

                // Cả vòng qua UpdateDesk, giao diện là một hàng đợi. Thư mục không có GoBo.exe nên không được cài đè.
                h.Serve(exe); System.Collections.Concurrent.BlockingCollection<Action> ui = new System.Collections.Concurrent.BlockingCollection<Action>(); UpdateDesk d = new UpdateDesk(delegate(Action a) { ui.Add(a); }, dir); int before = h.Asked;
                d.Tick(true); Ok(!d.Busy && h.Asked == before, "vừa mở app thì chưa hỏi ngay"); d.Press(); Ok(d.Busy && d.Stage == UpdateStage.Checking, "bấm Kiểm tra: đang hỏi"); d.Press(); Action next; while (d.Busy && ui.TryTake(out next, 8000)) next();
                Ok(d.Stage == UpdateStage.Found && d.New.Number == r.Number && h.Asked == before + 1 && d.Button == "Tải về", "thấy bản mới, bấm dồn vẫn chỉ hỏi một lần, bản không cài thì chỉ mời tải về (" + d.Button + ")");
            }
            UpdateDesk off = new UpdateDesk(delegate(Action a) { a(); }, dir); typeof(UpdateDesk).GetField("due", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(off, DateTime.MinValue); off.Tick(false); Ok(!off.Busy, "tắt công tắc thì không tự hỏi dù đã tới giờ");
            Settings c = new Settings(); c.Told = "1.2.0\", \"On\": false, \"x\": \""; c.Fix(); Ok(c.Told == "" && c.AskUpdate, "số phiên bản đã báo chỉ nhận chữ số và dấu chấm");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        static void Behaviour()
        {
            Sim s = new Sim(); s.Run(0.5f, null); Ok(s.A.StateName == "Idle", "để yên thì đứng yên");
            s.Run(1, delegate(float t) { return new PointF(250 * t, 0); }); Ok(s.A.StateName == "Walk" && Math.Abs(s.A.Heading) < 0.2f, "đi chậm sang phải: đi bộ, quay mặt sang phải (" + s.A.StateName + ", " + s.A.Heading.ToString("0.00") + ")");
            s.Run(0.8f, delegate(float t) { return new PointF(-1400 * t, 0); }); Ok(s.A.StateName == "Run" && Math.Abs(Math.Abs(s.A.Heading) - M.Pi) < 0.2f, "đi nhanh sang trái: chạy, quay mặt sang trái (" + s.A.StateName + ")");
            s.Run(1, null); Ok(s.A.StateName == "Idle" && M.Sin(s.A.Heading) > 0.5f, "dừng lại thì đứng yên, quay mặt về phía người xem");
            s.Run(5, null); Ok(s.A.StateName == "Sit", "đứng lâu thì ngồi"); s.Clear(); s.Run(17, null); Ok(s.A.StateName == "Sleep" && s.Seen.Contains("LieDown") && s.A.Active == Act.Rest, "hơn 20 giây thì nằm rồi ngủ");
            s.Clear(); s.Run(0.15f, delegate(float t) { return new PointF(60 * t, 0); }); s.Run(2, null); Ok(s.Seen.Contains("WakeUp") && s.A.StateName == "Idle", "nhích chuột thì thức dậy");
            string[] paw = { "LeftPaw", "RightPaw", "BothPaws" };
            for (int b = 0; b < 3; b++) { s.Clear(); s.A.Press(b); s.Run(0.05f, null); bool on = s.A.StateName == paw[b]; s.A.Release(b); s.Run(1.2f, null); Ok(on && s.A.StateName == "Idle", "nút " + b + ": " + paw[b] + " rồi trở lại"); }
            s.A.Press(0); s.Run(0.5f, delegate(float t) { return new PointF(200 * t, 100 * t); }); Ok(s.A.StateName == "Drag" && s.A.Active == Act.Drag, "giữ trái rồi kéo: ôm kéo"); s.A.Release(0); s.Run(0.5f, null); Ok(s.A.StateName == "Idle", "thả ra thì thôi kéo");
            s.A.Wheel(-120); s.Run(0.2f, null); Ok(s.A.StateName == "Roll" && s.A.Pose.Tumble > 0, "cuộn xuống: cuộn tròn lăn tới"); s.Run(1.5f, null); Ok(s.A.StateName == "Idle", "hết cuộn thì đứng dậy");
            s.A.Wheel(120); s.Run(0.2f, null); Ok(s.A.Pose.Tumble < 0, "cuộn lên: lăn lui"); s.Run(1.5f, null);
            for (int i = 0; i < 200; i++) { s.A.Wheel(-120); s.Run(0.017f, null); } s.Run(1.6f, null); Ok(s.A.StateName == "Idle", "cuộn liên tục 200 nấc vẫn dừng được");
            s.A.VolumeChanged(1); s.Run(0.3f, null); Ok(s.A.StateName == "Meow" && s.A.MeowSize > 1.2f, "tăng âm lượng: kêu to"); s.Run(2, null); s.A.VolumeChanged(0.1f); Ok(s.A.MeowSize < 0.8f, "âm lượng nhỏ: kêu nhỏ"); s.Run(2, null);
            s.A.Busy = true; s.Run(0.6f, null); Ok(s.A.StateName == "Loading" && s.A.Active == Act.Load, "máy bận: ngồi chờ"); s.Run(0.4f, delegate(float t) { return new PointF(300 * t, 0); }); Ok(s.A.Pose.FxLoad > 0.9f && s.A.StateName == "Walk", "máy bận mà vẫn đi: vòng chờ trên trán"); s.A.Busy = false; s.Run(1, null);
            s.Clear(); s.Run(1.6f, delegate(float t) { return new PointF(Tri(t, 0.26f, 55), 0); }); Ok(s.Acts.Contains(Act.ShakeGentle) && !s.Acts.Contains(Act.ShakeHard), "lắc nhẹ: rừ rừ"); s.Run(5, null);
            s.Clear(); s.Run(1.2f, delegate(float t) { return new PointF(Tri(t, 0.17f, 190), 0); }); bool hard = s.Acts.Contains(Act.ShakeHard); s.Run(3.5f, null); Ok(hard && s.A.StateName == "Idle", "lắc mạnh: chóng mặt rồi đứng dậy");
            s.Clear(); s.Run(1.6f, delegate(float t) { return new PointF(0, Tri(t, 0.26f, 55)); }); Ok(s.Acts.Contains(Act.ShakeGentle), "lắc dọc cũng nhận"); s.Run(5, null);
            s.Clear(); s.Run(8, delegate(float t) { return new PointF(300 * M.Sin(t * 2.2f), 40 * t); }); Ok(!s.Acts.Contains(Act.ShakeGentle) && !s.Acts.Contains(Act.ShakeHard), "rê qua lại khi đọc: không nhận nhầm là lắc"); s.Run(1, null);
            s.Clear(); s.Run(6, delegate(float t) { return new PointF(160 * M.Cos(t * 7), 160 * M.Sin(t * 7)); }); Console.WriteLine("        vẽ vòng tròn nhanh: " + string.Join(",", s.Acts)); s.Run(4, null);

            Sim two = new Sim(); two.A.TwoSided = true; Func<bool> toRight = delegate { return Math.Abs(M.Wrap(two.A.Heading - Stand.Right)) < 0.1f; }, toLeft = delegate { return Math.Abs(M.Wrap(two.A.Heading - Stand.Left)) < 0.1f; };
            two.Run(1, null); bool f0 = toLeft(); two.Run(0.8f, delegate(float t) { return new PointF(400 * t, 0); }); bool f1 = toRight(); two.Run(0.4f, delegate(float t) { return new PointF(-150 * t, 0); }); two.Run(1, null); bool f2 = toRight();
            two.Run(1, delegate(float t) { return new PointF(0, -400 * t); }); bool f3 = toRight(); two.A.Press(0); two.Run(0.8f, delegate(float t) { return new PointF(-400 * t, 0); }); bool f4 = toRight(); two.A.Release(0); two.Run(0.8f, delegate(float t) { return new PointF(-400 * t, 0); }); bool f5 = toLeft();
            Ok(f0 && f1 && f5, "ngậm xương: đi phải quay phải, đi trái quay trái"); Ok(f2 && f3 && f4, "nhích nhẹ, đi lên hay đang giữ nút thì không quay mặt");

            // Chó đi theo khúc xương: hướng mặt theo hướng chuột đi, đủ tám hướng, cả rê nhanh lẫn rê chậm.
            string wrong = ""; foreach (float v in new float[] { 80, 400, 1500 }) for (int d = 0; d < 8; d++)
            {
                float cx = M.Cos(d * M.Pi / 4), cy = M.Sin(d * M.Pi / 4), sec = Math.Max(0.6f, 200 / v); Sim g = new Sim(); g.A.Leash = true; g.Run(0.2f, null); g.Run(sec, delegate(float t) { return new PointF(cx * v * t, cy * v * t); });
                float want = (float)Math.Atan2(cy * 1.5f + 0.45f * Math.Abs(cx), cx); if (Math.Abs(M.Wrap(g.A.Heading - want)) > 0.2f) wrong += " " + d * 45 + "°@" + v;
            }
            Ok(wrong == "", "chó quay đúng tám hướng theo chuột, rê thẳng xuống thì nhìn thẳng" + wrong);
            Sim le = new Sim(); le.A.Leash = true; le.Run(0.8f, delegate(float t) { return new PointF(0, 400 * t); }); le.Run(3, null); Ok(M.Sin(le.A.Heading) > 0.98f, "rê xuống rồi dừng: chó vẫn nhìn thẳng");
            float was = le.A.Heading, sway = 0; for (int k = 0; k < 60; k++) { float a = k * 2.4f; le.Run(0.05f, delegate(float t) { return new PointF(M.Cos(a) * 60 * t, M.Sin(a) * 60 * t); }); sway = Math.Max(sway, Math.Abs(M.Wrap(le.A.Heading - was))); } Ok(sway < 0.35f, "nhích vài điểm để nhắm thì chó gần như không quay (" + (sway * 180 / M.Pi).ToString("0") + "°)");
            was = le.A.Heading; le.A.Press(0); le.Run(0.8f, delegate(float t) { return new PointF(-400 * t, 0); }); Ok(Math.Abs(M.Wrap(le.A.Heading - was)) < 0.05f, "đang giữ nút thì chó không quay"); le.A.Release(0);
            le.Run(0.8f, delegate(float t) { return new PointF(0, -400 * t); }); bool upOk = M.Sin(le.A.Heading) < -0.9f; le.Run(1.5f, null); Ok(upOk && M.Sin(le.A.Heading) > 0.3f, "rê lên thì quay lưng, dừng lại thì quay mặt về phía người xem");
            int la, lsn, lf; CatActor lq = new CatActor(); lq.Leash = true; lq.Teleport(500, 500); Shaking(lq, 20, delegate(float t) { return new PointF(Tri(t, 0.28f, 90), 0); }, out la, out lsn, out lf); Ok(la == 1 && lf == 0, "chó bị lắc liên tục 20 giây: " + la + " phản ứng, " + lf + " lần lật mặt");

            int na, ns, nf; CatActor q = new CatActor(); q.Teleport(500, 500);
            Shaking(q, 30, delegate(float t) { return new PointF(Tri(t, 0.17f, 190), 0); }, out na, out ns, out nf); Ok(na == 1 && ns == 1 && nf == 0, "lắc mạnh liên tục 30 giây: chóng mặt " + na + " lần, kêu " + ns + " lần, sau giây đầu lật mặt " + nf + " lần");
            Shaking(q, 35, null, out na, out ns, out nf); Shaking(q, 3, delegate(float t) { return new PointF(Tri(t, 0.17f, 190), 0); }, out na, out ns, out nf); Ok(na == 1, "nghỉ một lúc rồi lắc lại thì vẫn phản ứng");
            q = new CatActor(); q.Teleport(500, 500); Shaking(q, 30, delegate(float t) { return new PointF(Tri(t, 0.26f, 55), 0); }, out na, out ns, out nf); Ok(na == 1 && ns == 1 && nf == 0, "lắc nhẹ liên tục 30 giây: mừng " + na + " lần, kêu " + ns + " lần, sau giây đầu lật mặt " + nf + " lần");
            q = new CatActor(); q.Teleport(500, 500); Shaking(q, 60, delegate(float t) { float u = t % 9; return new PointF(u < 1 ? Tri(u, 0.20f, 150) : 0, 0); }, out na, out ns, out nf); Ok(na >= 1 && na <= 3, "cứ 9 giây lắc một cái trong một phút: phản ứng " + na + " lần");
            q = new CatActor(); q.Teleport(500, 500); Shaking(q, 30, delegate(float t) { return new PointF(Tri(t, 0.55f, 160), 0); }, out na, out ns, out nf); Ok(na == 0 && nf == 0, "rung chuột chưa tới mức lắc: đứng yên, sau giây đầu lật mặt " + nf + " lần");
            q = new CatActor(); q.Teleport(500, 500); Shaking(q, 2, delegate(float t) { return new PointF(Tri(t, 0.26f, 55), 0); }, out na, out ns, out nf); Shaking(q, 2, delegate(float t) { return new PointF(Tri(t, 0.17f, 190), 0); }, out ns, out ns, out nf); Ok(na == 1 && ns == 1 , "đang lắc nhẹ mà lắc mạnh lên: chóng mặt thêm một lần");
            q = new CatActor(); q.Teleport(500, 500); Shaking(q, 5, delegate(float t) { return new PointF(Tri(t, 0.26f, 55), 0); }, out na, out ns, out nf); for (int i = 0; i < 80; i++) q.Step(1 / 60f, 500 + i * 6, 500, 36, 1); Ok(q.StateName == "Walk" || q.StateName == "Run", "hết lắc thì đi lại bình thường (" + q.StateName + ")");

            Random r = new Random(7); CatActor f = new CatActor(); f.Teleport(0, 0); float x = 0, y = 0;
            for (int i = 0; i < 400000; i++)
            {
                if (r.Next(40) == 0) f.Press(r.Next(3)); if (r.Next(40) == 0) f.Release(r.Next(3)); if (r.Next(60) == 0) f.Wheel((r.Next(9) - 4) * 120); if (r.Next(200) == 0) f.VolumeChanged((float)r.NextDouble()); if (r.Next(300) == 0) f.Demo((Act)r.Next(12)); f.Busy = r.Next(500) == 0 ? !f.Busy : f.Busy;
                if (r.Next(3) == 0) { x += r.Next(-90, 91); y += r.Next(-90, 91); }
                f.Step((float)(r.NextDouble() * 0.05), x, y, 56, 1); Check(f.Pose);
            }
            Directory.CreateDirectory(Settings.Dir); File.WriteAllText(Path.Combine(Settings.Dir, "caidat.json"), "{\"On\": true, \"Orange\": true, \"Size\": 51}"); Settings old = Settings.Load(); bool kept = old.Coat == Coat.Orange && old.Size == 51;
            old.Coat = Coat.DogPink; old.Save(); Settings again = Settings.Load(); Ok(kept && again.Coat == Coat.DogPink && again.Size == 51, "file cài đặt cũ vẫn ra mèo cam, lưu chó hồng rồi mở lại vẫn là " + Pets.Name(again.Coat));
            File.WriteAllText(Path.Combine(Settings.Dir, "caidat.json"), "{\"On\": true, \"HeadMode\": true, \"Size\": 40}"); Settings hm = Settings.Load(); bool toHead = hm.Place == Stand.Head; hm.Place = Stand.Side; hm.Save(); bool toSide = Settings.Load().Place == Stand.Side; File.WriteAllText(Path.Combine(Settings.Dir, "caidat.json"), "{\"On\": true, \"Size\": 36, \"Pet\": 0, \"Place\": 0}"); toSide &= Settings.Load().Place == Stand.Feet; Ok(kept && old.Place == Stand.Feet && toHead && toSide, "vị trí điểm trỏ: file cũ chuyển đúng, đổi rồi lưu lại đúng");
            Ok(finite, "400.000 bước ngẫu nhiên: không có số hỏng"); f.Release(0); f.Busy = false; for (int i = 0; i < 1500; i++) f.Step(1 / 60f, x, y, 56, 1);
            Ok(f.StateName == "Sit" || f.StateName == "Sleep" || f.StateName == "LieDown", "sau mớ hỗn loạn vẫn về trạng thái nghỉ (" + f.StateName + ")");
        }

        static void Drawing(string only, int onlyPlace)       // ve [meo|cho] [0 dưới chân | 1 trước mũi | 2 trên đầu]: chia ra để chạy song song
        {
            CatRenderer ren = new CatRenderer(); bool premul = true, drawn = true, inside = true; int count = 0;
            foreach (int kind in only == "meo" ? new int[] { 0 } : only == "cho" ? new int[] { 2 } : new int[] { 0, 2 }) foreach (float U in new float[] { 36, 56, 112 }) foreach (int place in onlyPlace >= 0 ? new int[] { onlyPlace } : new int[] { Stand.Side, Stand.Feet, Stand.Head })
            {
                int w, h, hx, hy; float ox, oy; Stand.Lay(place, kind >= 2, U, 1, 0, PointF.Empty, out w, out h, out hx, out hy, out ox, out oy);
                using (Surface s = new Surface(w, h)) foreach (ClipInfo c in Clips.All) for (int d = 0; d < (place == Stand.Side ? 3 : 8); d += U > 100 && place != Stand.Side ? 2 : 1) for (int k = 0; k < 6; k++)
                {
                    float u = k / 6f, hd = place != Stand.Side ? d * M.Pi / 4 : d == 0 ? Stand.Left : d == 1 ? Stand.Right : M.Pi / 2; Coat coat = (Coat)(kind + d % 2); Stand.Lay(place, kind >= 2, U, 1, hd, Stand.Anchor(ren, place, Clips.Eval(c.Id, u), hd, coat, U, u), out w, out h, out hx, out hy, out ox, out oy);
                    s.Clear(); Pose p = Clips.Eval(c.Id, u); CatLayout l = ren.Render(s, p, hd, (Coat)(kind + d % 2), U, ox, oy, u, true, null); s.G.Flush();
                    int solid = 0, edge = 0;
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int q = s.Px[y * w + x], A = (q >> 24) & 255; if (((q >> 16) & 255) > A || ((q >> 8) & 255) > A || (q & 255) > A) premul = false; if (A > 250) { solid++; if (x == 0 || y == 0 || x == w - 1 || y == h - 1) edge++; } }
                    if (solid < U * U * 0.35f) drawn = false; if (edge > 0) { inside = false; Console.WriteLine("        chạm mép: " + c.Name + " U=" + U + " hướng " + d + " khung " + k + (place == Stand.Side ? " (trước mũi)" : place == Stand.Head ? " (trên đầu)" : "") + " " + Pets.Name((Coat)(kind + d % 2)) + " " + edge + " điểm"); }
                    Fx.Draw(s.G, l, p, u, 1.27f, (Coat)(kind + d % 2)); count++;
                }
            }
            Ok(premul, count + " hình: màu luôn hợp lệ cho cửa sổ trong suốt"); Ok(drawn, "hình nào cũng có con vật"); Ok(inside, "không con nào bị cắt ở mép cửa sổ");
            // Kiểu trước mũi: phía ngoài điểm bấm phải trống, và miệng luôn chạm đầu xương (hoặc mũi sát chấm) ở mọi động tác, trừ lúc xoay lăn.
            int outside = 0; float worst = 0, apart = 0; string who = "", who2 = "";
            if (onlyPlace < 0 || onlyPlace == Stand.Side) foreach (int kind in only == "meo" ? new int[] { 0 } : only == "cho" ? new int[] { 2 } : new int[] { 0, 2 }) foreach (float U in new float[] { 36, 56 }) foreach (float sc in new float[] { 1, 1.5f }) foreach (ClipInfo c in Clips.All) for (int d = 0; d < 2; d++) for (int k = 0; k < 6; k++)
            {
                if (c.Id == Motion.SpinFall || c.Id == Motion.PurrTurn || c.Id == Motion.Roll) continue;
                int w, h, hx, hy; float ox, oy, u = k / 6f, hd = d == 0 ? Stand.Left : Stand.Right, V = U * sc, reach = Stand.Reach(Stand.Side, kind == 2, V, sc), dir = Stand.Angle(Stand.Side, kind == 2, hd); Pose p = Clips.Eval(c.Id, u); p.HeadYaw = p.HeadRoll = 0;
                Stand.Lay(Stand.Side, kind == 2, V, sc, hd, Stand.Anchor(ren, Stand.Side, p, hd, (Coat)kind, V, u), out w, out h, out hx, out hy, out ox, out oy); int rad = (int)(8 * sc), all = 0, hit = 0; double near = 99; float mx = M.Cos(dir) * reach, my = M.Sin(dir) * reach;
                using (Surface s = new Surface(w, h))
                {
                    ren.Render(s, p, hd, (Coat)kind, V, ox, oy, u, true, null); s.G.Flush();
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    {
                        int X = x - hx, Y = y - hy; bool on = ((uint)s.Px[y * w + x] >> 24) > 200; if (X * X + Y * Y <= rad * rad) { all++; if (on) hit++; } if (!on) continue;
                        if ((d == 0 ? X <= 0 : X >= 0) && Y <= rad) outside++; near = Math.Min(near, Math.Sqrt((X - mx) * (X - mx) + (Y - my) * (Y - my)));
                    }
                }
                if (100f * hit / all > worst) { worst = 100f * hit / all; who = c.Name + " cỡ " + U; } if (near / sc > apart) { apart = (float)(near / sc); who2 = c.Name + " cỡ " + U; }
            }
            if (onlyPlace < 0 || onlyPlace == Stand.Side)
            {
                Ok(outside == 0, "trước mũi: phía ngoài điểm bấm trống (" + outside + " điểm lấn sang)"); Ok(worst < 15, "con vật che nhiều nhất " + worst.ToString("0") + "% vùng 8 điểm quanh chỗ bấm " + who);
                Ok(apart <= 3, "miệng luôn dính đầu xương hoặc sát chấm, cách xa nhất " + apart.ToString("0.0") + " điểm " + who2);
            }
            if (only != "meo" && (onlyPlace < 0 || onlyPlace == Stand.Feet))
            {
                // Xương dưới chân chó, xét các dáng lúc đang nhắm: đứng, đi, ngồi, chờ, nằm, ngủ, dậy, sủa. Chạy nhanh thì không nhắm; bấm chuột thì chân đập lên xương là chủ ý.
                float most = 0, far = 0; string w1 = "", w2 = "";
                foreach (float U in new float[] { 36, 56 }) foreach (float sc in new float[] { 1, 1.5f }) foreach (ClipInfo c in Clips.All) for (int d = 0; d < 8; d++) for (int k = 0; k < 6; k++)
                {
                    if (Array.IndexOf(new Motion[] { Motion.Idle, Motion.Walk, Motion.Sit, Motion.Loading, Motion.LieDown, Motion.Sleep, Motion.WakeUp, Motion.Meow }, c.Id) < 0) continue;
                    int w, h, hx, hy; float ox, oy, u = k / 6f, cx = M.Cos(d * M.Pi / 4), hd = (float)Math.Atan2(M.Sin(d * M.Pi / 4) * 1.5f + 0.45f * Math.Abs(cx), cx), V = U * sc, a = Stand.Angle(Stand.Feet, true, hd); Stand.Lay(Stand.Feet, true, V, sc, hd, Stand.Anchor(ren, Stand.Feet, Clips.Eval(c.Id, u), hd, Coat.DogPink, V, u), out w, out h, out hx, out hy, out ox, out oy); int rad = (int)(8 * sc), all = 0, hit = 0; double near = 99; float bx = M.Cos(a) * 15 * sc, by = M.Sin(a) * 15 * sc;
                    using (Surface s = new Surface(w, h))
                    {
                        ren.Render(s, Clips.Eval(c.Id, u), hd, Coat.DogPink, V, ox, oy, u, true, null); s.G.Flush();
                        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int X = x - hx, Y = y - hy; bool on = ((uint)s.Px[y * w + x] >> 24) > 200; if (X * X + Y * Y <= rad * rad) { all++; if (on) hit++; } if (on) near = Math.Min(near, Math.Sqrt((X - bx) * (X - bx) + (Y - by) * (Y - by))); }
                    }
                    if (100f * hit / all > most) { most = 100f * hit / all; w1 = c.Name + " cỡ " + U + " hướng " + d * 45; } near = Math.Max(0, near / sc - 5.5);      // khúc xương còn dài thêm 5,5 điểm sau chỗ đặt chân
                    if (near > far && c.Id != Motion.Walk && c.Id != Motion.LieDown && c.Id != Motion.WakeUp) { far = (float)near; w2 = c.Name + " cỡ " + U + " hướng " + d * 45; }
                }
                Ok(most < 20, "xương dưới chân: chó che nhiều nhất " + most.ToString("0") + "% vùng 8 điểm quanh chỗ bấm " + w1); Ok(far <= 3, "đứng, ngồi, ngủ, sủa: chó sát khúc xương, hở nhiều nhất " + far.ToString("0.0") + " điểm " + w2);
            }
            using (Surface s = new Surface(400, 300)) foreach (Glyph g in Enum.GetValues(typeof(Glyph))) for (float k = 1; k < 3; k += 0.25f) { Fx.Pointer(s.G, g, 200, 150, k, false, float.NaN); Fx.Pointer(s.G, g, 200, 150, k, true, float.NaN); Fx.Pointer(s.G, g, 200, 150, k, true, 1); } Ok(true, "vẽ đủ dấu trỏ");
        }

        [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int w, int h, uint step, IntPtr br, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string cls, string title);
        // Khung bao phần có màu của đồ chơi, tính cả viền; cạnh phải không chạm mép hình để khỏi bị cắt.
        static Rectangle Box(float angle, bool bone, out bool cut)
        {
            float r = 21; int size = (int)(r * 5.2f) + 8, x0 = size, y0 = size, x1 = -1, y1 = -1; cut = false;
            using (Surface s = new Surface(size, size))
            {
                if (bone) Yarn.PaintBone(s.G, size / 2f, size / 2f, r, angle); else Yarn.Paint(s.G, size / 2f, size / 2f, r, angle, 0.4f);
                s.G.Flush();
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                {
                    uint al = (uint)s.Px[y * size + x] >> 24; if (al == 0) continue;
                    if (x == 0 || y == 0 || x == size - 1 || y == size - 1) cut = true;
                    if (al > 250) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
                }
            }
            return Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
        }

        static int ToneOf(Glyph kind) { using (Surface s = new Surface(100, 100)) { Fx.Pointer(s.G, kind, 40.5f, 40.5f, 1, true, M.Pi / 4); s.G.Flush(); return s.Px[47 * 100 + 47]; } }
        // Trọng tâm và khung bao của dấu chỉ điểm bấm, so với điểm bấm (100, 100).
        static string Mark(Glyph kind, bool dog, float k, out PointF off, out Size size, out int middle)
        {
            using (Surface s = new Surface(200, 200))
            {
                Fx.Pointer(s.G, kind, 100.5f, 100.5f, k, dog, M.Pi / 4); s.G.Flush(); double sx = 0, sy = 0, sum = 0; int x0 = 200, x1 = 0, y0 = 200, y1 = 0;
                for (int y = 0; y < 200; y++) for (int x = 0; x < 200; x++) { uint al = (uint)s.Px[y * 200 + x] >> 24; if (al == 0) continue; sx += al * (x - 100.0); sy += al * (y - 100.0); sum += al; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
                off = new PointF((float)(sx / sum), (float)(sy / sum)); size = new Size(x1 - x0 + 1, y1 - y0 + 1); middle = s.Px[100 * 200 + 100]; return size.Width + "x" + size.Height;
            }
        }

        // Thời gian là giả lập nên cả bài chạy trong chớp mắt, không đụng tới chuột thật.
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        static void Toys()
        {
            bool cut, any = false; Rectangle flat = Box(0, true, out cut), up = Box(M.Pi / 2, true, out cut);
            Ok(flat.Width > flat.Height * 1.4 && up.Height > up.Width * 1.4, "xương nằm ngang " + flat.Width + "x" + flat.Height + ", dựng đứng " + up.Width + "x" + up.Height);
            for (int i = 0; i < 48; i++) { Box(i * M.Tau / 48, true, out cut); any |= cut; } Ok(!any, "xoay đủ vòng không bị cắt cạnh");
            Ok(Pets.Toy(Coat.DogPink, false) == "khúc xương" && Pets.Toy(Coat.DogBlack, true) == "Khúc xương" && Pets.Toy(Coat.Black, false) == "cuộn len" && Pets.Toy(Coat.Orange, true) == "Cuộn len", "chó có khúc xương, mèo có cuộn len");
            // Khúc xương: điểm bấm nằm trên viền đầu xương, phía trên và bên trái gần như trống.
            // Góc trên bên trái là phía mắt đang nhắm nên phải gần như trống; khúc xương cũ đặt giữa điểm bấm che 78% góc này và 89% cả vùng.
            float corner = 0, whole = 0, gap = 0; foreach (Glyph kind in new Glyph[] { Glyph.Dot, Glyph.Hand }) for (float k = 1; k < 3; k += 0.25f) using (Surface s = new Surface(200, 200))
            {
                Fx.Pointer(s.G, kind, 60.5f, 60.5f, k, true, M.Pi / 4); s.G.Flush(); int r = (int)(8 * k), n = 0, on = 0, cn = 0, con = 0; double near = 99;
                for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++) if (x * x + y * y <= r * r)
                {
                    uint al = (uint)s.Px[(60 + y) * 200 + 60 + x] >> 24; n++; if (al > 128) on++;
                    if (x <= 0 && y <= 0) { cn++; if (al > 128) con++; } if (al == 255) near = Math.Min(near, Math.Sqrt(x * x + y * y));
                }
                corner = Math.Max(corner, 100f * con / cn); whole = Math.Max(whole, 100f * on / n); gap = Math.Max(gap, (float)(near / k));
            }
            Ok(gap <= 1.5f, "đầu xương chạm điểm bấm, lệch nhiều nhất " + gap.ToString("0.0") + " điểm"); Ok(corner < 10 && whole < 60, "góc trên bên trái chỗ bấm chỉ bị che " + corner.ToString("0") + "%, cả vùng 8 điểm " + whole.ToString("0") + "%");
            PointF of; Size sz, dotSize; int mid, hand; string text = "";
            text = Mark(Glyph.Dot, true, 1, out of, out sz, out mid); string dotText = Mark(Glyph.Dot, false, 1, out of, out dotSize, out hand); Mark(Glyph.Hand, true, 1, out of, out sz, out hand);
            Console.WriteLine("        khúc xương " + text + ", chấm của mèo " + dotText); Ok(ToneOf(Glyph.Dot) != ToneOf(Glyph.Hand), "trên liên kết thì xương đổi màu");
            double t = 0; const float dt = 1 / 60f; Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            using (Yarn y = new Yarn(delegate { return t; }))
            {
                y.Bone = true; float cx = wa.Left + wa.Width / 2f, cy = wa.Top + wa.Height / 2f, rest = y.Angle; y.Place(cx, cy, 1);
                y.Step(dt, 0, 0, 1, true); SendMessage(y.Handle, 0x201, IntPtr.Zero, IntPtr.Zero); t += 0.05; SendMessage(y.Handle, 0x202, IntPtr.Zero, IntPtr.Zero);
                float far = 0, low = rest, high = rest; bool inside = true; int n = 0;
                for (; n < 900 && (n == 0 || y.Moving); n++) { t += dt; y.Step(dt, 0, 0, 1, true); PointF c = y.Center; far = Math.Max(far, Math.Abs(c.X - cx) + Math.Abs(c.Y - cy)); low = Math.Min(low, y.Angle); high = Math.Max(high, y.Angle); inside &= c.X >= wa.Left + y.Reach - 1 && c.X <= wa.Right - y.Reach + 1 && c.Y >= wa.Top + y.Reach - 1 && c.Y <= wa.Bottom - y.Reach + 1; }
                Ok(far > 150 && high - low > 2 && !y.Moving, "bấm một cái thì văng " + (int)far + " điểm, xoay " + ((high - low) * 57.3f).ToString("0") + " độ rồi nằm yên sau " + (n * dt).ToString("0.0") + " giây");
                Ok(inside, "văng không lọt ra ngoài màn hình");
                // Cầm kéo: vị trí lúc bấm cộng quãng kéo, bất kể chuột thật đang ở đâu.
                SendMessage(y.Handle, 0x201, IntPtr.Zero, IntPtr.Zero); Native.POINT m; Native.GetCursorPos(out m); float px = m.X, py = m.Y; float s0 = 9, s1 = -9;
                for (int i = 0; i < 120; i++) { t += dt; px += i < 60 ? 8 : -8; y.Step(dt, px, py, 1, true); if (i > 25) { float a = M.Wrap(y.Angle); s0 = Math.Min(s0, a); s1 = Math.Max(s1, a); } }
                Ok(s1 - s0 > 0.5f && s1 - s0 < 2.2f, "cầm kéo qua lại thì đung đưa " + ((s1 - s0) * 57.3f).ToString("0") + " độ, không lăn tròn");
                for (int i = 0; i < 120; i++) { t += dt; y.Step(dt, px, py, 1, true); }
                Ok(Math.Abs(M.Wrap(y.Angle - rest)) < 0.05f, "giữ yên thì trở về thế nằm ban đầu");
                SendMessage(y.Handle, 0x202, IntPtr.Zero, IntPtr.Zero); y.Bone = false; y.Step(dt, 0, 0, 1, true); Ok(y.Angle == 0 && y.Reach == y.R, "đổi sang mèo thì lại là cuộn len");
            }
        }

        static int Ink(int id)
        {
            using (Surface s = new Surface(48, 48)) { int n = 48 * 48; for (int i = 0; i < n; i++) s.Px[i] = unchecked((int)0xFF808080); DrawIconEx(s.Dc, 0, 0, Native.LoadCursor(IntPtr.Zero, (IntPtr)id), 0, 0, 0, IntPtr.Zero, 3); int c = 0; for (int i = 0; i < n; i++) if ((s.Px[i] & 0xFFFFFF) != 0x808080) c++; return c; }
        }

        static void Cursor_()
        {
            int[] ids = { 32512, 32513, 32649, 32644 }; int[] before = new int[4]; for (int i = 0; i < 4; i++) before[i] = Ink(ids[i]);
            Ok(before[0] > 20 && before[2] > 20, "trước khi thử, mũi tên Windows bình thường (" + string.Join(",", before) + ")");
            IntPtr arrow = Native.LoadCursor(IntPtr.Zero, (IntPtr)32512);
            Stopwatch t = Stopwatch.StartNew(); bool ok = SystemCursor.Hide(); double ms = t.Elapsed.TotalMilliseconds; int during = 0; foreach (int i in ids) during += Ink(i);
            Glyph beam = SystemCursor.Identify(Native.LoadCursor(IntPtr.Zero, (IntPtr)32513)), kept = SystemCursor.Identify(arrow);
            Native.CURSORINFO ci = new Native.CURSORINFO(); ci.cbSize = Marshal.SizeOf(typeof(Native.CURSORINFO)); Native.GetCursorInfo(ref ci); Glyph now = SystemCursor.Identify(ci.hCursor);
            t.Restart(); SystemCursor.Restore(); double back = t.Elapsed.TotalMilliseconds;
            Ok(ok && during == 0, "ẩn được mũi tên (" + ms.ToString("0") + " ms) " + SystemCursor.Problem); Ok(beam == Glyph.IBeam && kept == Glyph.Dot, "ẩn rồi vẫn nhận ra loại con trỏ (con trỏ lúc này: " + now + ")");
            bool same = true; for (int i = 0; i < 4; i++) if (Ink(ids[i]) != before[i]) same = false; Ok(same, "trả lại nguyên vẹn (" + back.ToString("0") + " ms)");

            string me = Process.GetCurrentProcess().MainModule.FileName; ProcessStartInfo si = new ProcessStartInfo(me, "giau"); si.UseShellExecute = false; si.RedirectStandardOutput = true;
            using (Process p = Process.Start(si)) { string line = p.StandardOutput.ReadLine(); Thread.Sleep(150); int hid = Ink(32512); p.Kill(); p.WaitForExit(); int w = 0; while (Ink(32512) == 0 && w < 4000) { Thread.Sleep(20); w += 20; } Ok(line == "an" && hid == 0 && Ink(32512) == before[0], "app bị tắt ngang: mũi tên tự trở lại sau khoảng " + w + " ms"); }

            using (MouseHook h = new MouseHook()) Ok(h.Ok, "nghe được chuột toàn máy");
            uint band; IntPtr bar = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null); bool g = Native.GetWindowBand(bar, out band); Ok(g, "đọc được lớp cửa sổ, thanh tác vụ ở lớp " + band);
            IntPtr c = IntPtr.Zero; List<string> bands = new List<string>(); while ((c = FindWindowEx(IntPtr.Zero, c, "Windows.UI.Core.CoreWindow", null)) != IntPtr.Zero) if (Native.GetWindowBand(c, out band)) bands.Add(band.ToString()); Console.WriteLine("        lớp của các cửa sổ hệ thống (Start, tìm kiếm...): " + string.Join(" ", bands));
            Volume.Start(); Thread.Sleep(700); Ok(Volume.Level >= 0 && Volume.Level <= 1, "đọc âm lượng máy: " + (Volume.Level * 100).ToString("0"));
        }

        static void Sounds(string dir)
        {
            foreach (Cue c in Enum.GetValues(typeof(Cue))) for (int take1 = 0; take1 < Synth.Count(c); take1++)
            {
                string name = c + (take1 > 0 ? (take1 + 1).ToString() : ""); Stopwatch t = Stopwatch.StartNew(); float[] d = Synth.Make(c, take1); double ms = t.Elapsed.TotalMilliseconds; float peak = 0, sum = 0, sq = 0, jump = 0; bool ok = true;
                for (int i = 0; i < d.Length; i++) { if (float.IsNaN(d[i]) || float.IsInfinity(d[i])) ok = false; peak = Math.Max(peak, Math.Abs(d[i])); sum += d[i]; sq += d[i] * d[i]; if (i > 0) jump = Math.Max(jump, Math.Abs(d[i] - d[i - 1])); }
                float dc = Math.Abs(sum / d.Length), rms = (float)Math.Sqrt(sq / d.Length), ends = Math.Max(Math.Abs(d[0]), Math.Abs(d[d.Length - 1]));
                Ok(ok && peak > 0.5f && peak <= 0.81f && dc < 0.02f && ends < 0.01f && jump < (c == Cue.Bark ? 0.9f : 0.5f), name + ": " + (d.Length * 1000 / Synth.Rate) + " ms, đỉnh " + peak.ToString("0.00") + ", trung bình " + rms.ToString("0.000") + ", mép " + ends.ToString("0.0000") + ", nhảy " + jump.ToString("0.00") + ", tính mất " + ms.ToString("0") + " ms");
                if (dir == null) continue;
                Directory.CreateDirectory(dir);
                using (BinaryWriter w = new BinaryWriter(File.Create(Path.Combine(dir, name + ".wav"))))
                { w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + d.Length * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Synth.Rate); w.Write(Synth.Rate * 2); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(d.Length * 2); foreach (float v in d) w.Write((short)(v * 32000)); }
            }
            // Tiếng sủa thu thật: bật ra sớm, phần xì hơi trên 5 kHz ít, và hai lần liền nhau không trùng bản.
            for (int k = 0; k < Synth.Count(Cue.Bark); k++)
            {
                float[] d = Synth.Make(Cue.Bark, k); int first = 0; while (Math.Abs(d[first]) < 0.4f) first++; double low = 0, all = 0, y = 0; for (int i = 0; i < d.Length; i++) { y += (d[i] - y) * 0.48; low += y * y; all += d[i] * d[i]; }
                Ok(first < Synth.Rate * 0.050 && low / all > 0.75, "gâu " + (k + 1) + ": bật sau " + (first * 1000.0 / Synth.Rate).ToString("0.0") + " ms, tiếng thật chiếm " + (100 * low / all).ToString("0") + "%");
            }
            int prevPick = -1; bool same = false; HashSet<int> used = new HashSet<int>(); for (int i = 0; i < 200; i++) { int k = Sound.Pick(Cue.Bark); same |= k == prevPick; prevPick = k; used.Add(k); } Ok(!same && used.Count == Synth.Count(Cue.Bark), "200 lần sủa: dùng đủ " + used.Count + " bản, không lặp liền nhau");
            Sim s = new Sim(); List<Cue> got = new List<Cue>(); s.A.Heard = delegate(Cue c, float f) { got.Add(c); }; Func<string> take = delegate { string x = string.Join(",", got); got.Clear(); return x; };
            s.Run(1, delegate(float t) { return new PointF(250 * t, 0); }); s.A.Wheel(-120); s.Run(2, null); Ok(take() == "", "đi và cuộn: im lặng");
            s.A.Press(0); s.A.Release(0); s.Run(1, null); s.A.Press(1); s.A.Release(1); s.Run(1, null); s.A.Press(2); s.A.Release(2); s.Run(1, null); s.A.Press(0); s.Run(0.5f, delegate(float t) { return new PointF(200 * t, 100 * t); }); s.A.Release(0); s.Run(1, null); string clicks = take(); Ok(Synth.For(Cue.Meow, true) == Cue.Bark && Synth.For(Cue.Wake, true) == Cue.Yip && Synth.For(Cue.Purr, false) == Cue.Purr, "chó dùng tiếng chó, mèo dùng tiếng mèo"); Ok(clicks == "", "bấm ba nút, giữ và kéo: im lặng " + clicks);
            s.A.VolumeChanged(0.5f); s.Run(2, null); string one = take(); Ok(one == "Meow", "đổi âm lượng một lần: một tiếng meo (" + one + ")");
            for (int i = 0; i < 60; i++) { s.A.VolumeChanged(i / 60f); s.Run(0.033f, null); } s.Run(2, null); int n = got.Count; take(); Ok(n >= 2 && n <= 4, "giữ phím âm lượng 2 giây: " + n + " tiếng meo, không dồn dập");
            s.Run(1.6f, delegate(float t) { return new PointF(Tri(t, 0.26f, 55), 0); }); s.Run(3, null); string purr = take(); Ok(purr.StartsWith("Purr"), "lắc nhẹ: rừ rừ (" + purr + ")");
            Sound.Play(Cue.Meow, 0, 1); Ok(Sound.Played == 0, "tắt tiếng thì không phát gì");
            for (int i = 0; i < 30; i++) { Sound.Play((Cue)(i % 8), 1, 0.3f); Thread.Sleep(20); } Thread.Sleep(2200); Ok(Sound.Played == 30 && Sound.Problem == "", "phát dồn 30 tiếng ra loa không lỗi " + Sound.Problem);
        }

        [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, Stride; public short Planes, Bits; public IntPtr Data; }
        [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h, out Native.ICONINFO i);
        [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out BITMAP b);
        [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr p, int kind);
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public int Size; public uint Time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT i);
        static bool PointerShown() { Native.CURSORINFO ci = new Native.CURSORINFO(); ci.cbSize = Marshal.SizeOf(typeof(Native.CURSORINFO)); return Native.GetCursorInfo(ref ci) && ci.flags == 1; }
        static double IdleSeconds() { LASTINPUT i = new LASTINPUT(); i.Size = 8; GetLastInputInfo(ref i); return unchecked((uint)Environment.TickCount - i.Time) / 1000.0; }

        // Đọc ngược con trỏ Windows: cỡ ảnh, điểm trỏ, số điểm màu lông cam.
        static bool pinkFur;
        static string Look(int id, out int orange)
        {
            orange = 0; Native.ICONINFO ii; IntPtr h = Native.LoadCursor(IntPtr.Zero, (IntPtr)id); if (!GetIconInfo(h, out ii)) return "?"; BITMAP b; GetObject(ii.hbmColor != IntPtr.Zero ? ii.hbmColor : ii.hbmMask, Marshal.SizeOf(typeof(BITMAP)), out b);
            using (Surface s = new Surface(b.W, b.H)) { DrawIconEx(s.Dc, 0, 0, h, b.W, b.H, 0, IntPtr.Zero, 3); int n = b.W * b.H; for (int i = 0; i < n; i++) { int q = s.Px[i], r = (q >> 16) & 255, g = (q >> 8) & 255, bl = q & 255; if (pinkFur ? r > 215 && g > 90 && g < 185 && bl > 135 && bl < 215 : r > 200 && g > 100 && g < 190 && bl < 110) orange++; } }
            if (ii.hbmColor != IntPtr.Zero) Native.DeleteObject(ii.hbmColor); Native.DeleteObject(ii.hbmMask); return b.W + "x" + b.H + " @" + ii.xHotspot + "," + ii.yHotspot;
        }

        class Quiet : Form
        {
            public Overlay O;
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override void WndProc(ref Message m) { if (O != null && O.HomeMessage(m.HWnd, m.Msg, m.LParam)) { m.Result = (IntPtr)1; return; } base.WndProc(ref m); }
        }

        // Bắt chước dịch vụ quay của Xbox Game Bar: chỉ lấy lại hình khi mã con trỏ khác lần trước. In ra số lần đổi mã, số hình khác nhau, số lần lỗi.
        static void Recorder(int ms)
        {
            IntPtr last = IntPtr.Zero; int changes = 0, errors = 0; HashSet<long> seen = new HashSet<long>(); Stopwatch t = Stopwatch.StartNew();
            while (t.ElapsedMilliseconds < ms)
            {
                Native.CURSORINFO ci = new Native.CURSORINFO(); ci.cbSize = Marshal.SizeOf(typeof(Native.CURSORINFO));
                if (Native.GetCursorInfo(ref ci) && ci.flags == 1 && ci.hCursor != last)
                {
                    last = ci.hCursor; changes++; Native.ICONINFO ii; BITMAP b;
                    if (!GetIconInfo(last, out ii)) errors++;
                    else
                    {
                        if (ii.hbmColor != IntPtr.Zero) { GetObject(ii.hbmColor, Marshal.SizeOf(typeof(BITMAP)), out b); using (Surface s = new Surface(b.W, b.H)) { DrawIconEx(s.Dc, 0, 0, last, b.W, b.H, 0, IntPtr.Zero, 3); long h = 17; for (int i = 0; i < b.W * b.H; i++) h = unchecked(h * 31 + s.Px[i]); seen.Add(h); } Native.DeleteObject(ii.hbmColor); }
                        Native.DeleteObject(ii.hbmMask);
                    }
                }
                Thread.Sleep(12);
            }
            Console.WriteLine(changes + " " + seen.Count + " " + errors);
        }
        static Process Watch(int ms) { ProcessStartInfo si = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "maytrinhquay " + ms); si.UseShellExecute = false; si.CreateNoWindow = true; si.RedirectStandardOutput = true; return Process.Start(si); }
        static int[] Numbers(Process p) { if (p == null) return new int[] { 0, 0, 0 }; string[] q = p.StandardOutput.ReadToEnd().Trim().Split(' '); p.WaitForExit(); return new int[] { int.Parse(q[0]), int.Parse(q[1]), int.Parse(q[2]) }; }

        // Mèo là con trỏ thật, nền là cửa sổ riêng của bộ thử đặt dưới chuột. Quay cửa sổ "MousePals thu quay" từ ngoài để xem video.
        static void Record(bool dog)
        {
            for (int k = 0; k < 150 && IdleSeconds() < 1.5; k++) Thread.Sleep(100);
            int before = Ink(32512); Native.POINT p; Native.GetCursorPos(out p); Settings s = new Settings(); s.Coat = dog ? Coat.DogPink : Coat.Orange; pinkFur = dog; s.Size = 51; s.HideFull = false; s.Sound = 1; Overlay o = new Overlay(s); Process me = Process.GetCurrentProcess();
            Quiet f = new Quiet(); f.O = o; Process plain = null, own = null; f.Text = "MousePals thu quay"; f.FormBorderStyle = FormBorderStyle.FixedSingle; f.BackColor = Color.FromArgb(232, 232, 231); f.TopMost = true; f.StartPosition = FormStartPosition.Manual; f.Bounds = new Rectangle(p.X - 380, p.Y - 330, 760, 560);
            int away = 0, gone = 0, step = 0, r0 = 0, r1 = 0, arrow = 0, hand = 0, beam = 0, blank = -1, f0 = 0, f1 = 0; string look = "", beamLook = ""; bool real = false, beamReal = false, overlay = false; double cpu = 0, fps = 0; TimeSpan c0 = TimeSpan.Zero; Stopwatch w = new Stopwatch();
            System.Windows.Forms.Timer tm = new System.Windows.Forms.Timer(); tm.Interval = 200;
            tm.Tick += delegate
            {
                step++; Native.POINT q;
                if (!PointerShown()) gone++; else if (Native.GetCursorPos(out q) && Native.GetAncestor(Native.WindowFromPoint(q), 2) != f.Handle) away++;
                if (step == 5) { o.Do(delegate(CatActor a) { a.Demo(Act.Move); }); me.Refresh(); c0 = me.TotalProcessorTime; f0 = o.Frames; w.Restart(); }
                if (step == 3) plain = Watch(700);                                  // như đang ở trên app khác
                if (step == 8) o.Home = f.Handle; if (step == 10) own = Watch(3000);      // như đang ở trên cửa sổ MousePals
                // Đo ở hai lúc đều đang chạy ổn định: con số phải đứng yên dù đã qua khoảng một trăm hình.
                if (step == 13) { r0 = GetGuiResources(me.Handle, 0) + GetGuiResources(me.Handle, 1); f1 = o.Frames; }
                if (step == 32) { r1 = GetGuiResources(me.Handle, 0) + GetGuiResources(me.Handle, 1); f1 = o.Frames - f1; }
                if (step == 33) o.Home = IntPtr.Zero;
                if (step == 10) { real = o.AsCursor; look = Look(32512, out arrow); Look(32649, out hand); }
                if (step == 13) o.Do(delegate(CatActor a) { a.Demo(Act.LeftClick); });
                if (step == 17) o.Do(delegate(CatActor a) { a.Demo(Act.Volume); });
                if (step == 24) o.Do(delegate(CatActor a) { a.Demo(Act.ShakeHard); });
                if (step == 36) f.Cursor = Cursors.IBeam;
                if (step == 38) { beamReal = o.AsCursor; beamLook = Look(32513, out beam); me.Refresh(); cpu = (me.TotalProcessorTime - c0).TotalSeconds / w.Elapsed.TotalSeconds; fps = (o.Frames - f0) / w.Elapsed.TotalSeconds; }
                if (step == 39) { Settings c = s.Copy(); c.InVideo = false; o.Cfg = c; f.Cursor = Cursors.Arrow; }
                if (step == 42) { overlay = !o.AsCursor && o.LastState != ""; blank = Ink(32512); }
                if (step == 43) { tm.Stop(); f.Close(); }
            };
            f.Shown += delegate { o.Start(); tm.Start(); }; Application.Run(f); o.Stop();
            bool calm = away + gone == 0; Console.WriteLine("        lúc đo: chuột rời cửa sổ thử " + away + "/" + step + " lần, con trỏ bị app khác ẩn " + gone + "/" + step + " lần"); OkIf(calm, real && arrow > 800, "mũi tên Windows chính là " + Pets.Name(s.Coat) + ": " + look + ", " + arrow + " điểm màu lông"); OkIf(calm, hand > 800, "con trỏ bàn tay cũng vậy: " + hand + " điểm");
            OkIf(calm, beamReal && beam > 800, "đổi sang con trỏ gõ chữ vẫn vậy: " + beamLook + ", " + beam + " điểm"); int[] n0 = Numbers(plain), n1 = Numbers(own); Console.WriteLine("        trình quay kiểu Game Bar trên app khác: đổi mã " + n0[0] + " lần, thấy " + n0[1] + " hình"); OkIf(calm, n1[1] > 40 && n1[2] <= 1, "trình quay kiểu Game Bar trên cửa sổ MousePals: trong 3 giây đổi mã " + n1[0] + " lần, thấy " + n1[1] + " hình khác nhau, lỗi " + n1[2]); OkIf(calm, fps > 18, fps.ToString("0") + " hình/giây, " + (cpu * 100).ToString("0.0") + "% một nhân"); Ok(Math.Abs(r1 - r0) <= 12, "không rò tài nguyên: " + r0 + ", sau " + f1 + " hình nữa là " + r1);
            Ok(overlay && blank == 0, "tắt mục này thì quay về cách cũ, con trỏ trong suốt (" + blank + ")"); Ok(before > 20 && Ink(32512) == before, "xong thì mũi tên trở lại nguyên vẹn (" + before + ", " + Ink(32512) + ")"); Ok(string.IsNullOrEmpty(o.Status), "không báo lỗi " + o.Status);
        }

        static int skipped;
        // Chỉ giữ ảnh mà bốn mép đều là nền của bộ thử, để không lưu nhầm cửa sổ của người dùng.
        static bool Clean(Bitmap b)
        {
            for (int x = 0; x < b.Width; x += 8) if (Foreign(b, x, 0) || Foreign(b, x, b.Height - 1)) return false;
            for (int y = 0; y < b.Height; y += 8) if (Foreign(b, 0, y) || Foreign(b, b.Width - 1, y)) return false;
            return true;
        }
        static bool Foreign(Bitmap b, int x, int y)
        {
            Color c = b.GetPixel(x, y); if (Math.Abs(c.R - 232) + Math.Abs(c.G - 232) + Math.Abs(c.B - 231) <= 6) return false;
            Console.WriteLine("        bỏ một ảnh: mép (" + x + "," + y + ") có màu " + c.R + "," + c.G + "," + c.B); return true;
        }

        // Nền trắng của riêng bộ thử, mèo chạy theo toạ độ giả phía trên; không đụng chuột thật.
        static void Screen_(string dir)
        {
            Form f = new Form(); f.FormBorderStyle = FormBorderStyle.None; f.BackColor = Color.FromArgb(232, 232, 231); f.TopMost = true; f.ShowInTaskbar = false; f.StartPosition = FormStartPosition.Manual; f.Bounds = new Rectangle(560, 260, 800, 520);
            Settings s = new Settings(); s.HideArrow = false; s.HideFull = false; Overlay o = new Overlay(s); double t0 = o.Now + 0.6;
            o.Script = delegate(double t) { t -= t0; if (t < 0) return new Native.POINT(720, 640); if (t < 2.4) return new Native.POINT((int)(720 + 200 * t), (int)(640 - 60 * Math.Sin(t * 2.6))); return new Native.POINT(1200, 660); };
            Process me = Process.GetCurrentProcess(); List<Bitmap> shots = new List<Bitmap>(); int maxOff = 0, step = 0, f0 = 0; TimeSpan c0 = TimeSpan.Zero; double moveCpu = 0, idleCpu = 0, moveFps = 0; Stopwatch w = new Stopwatch();
            System.Windows.Forms.Timer tm = new System.Windows.Forms.Timer(); tm.Interval = 200;
            tm.Tick += delegate
            {
                step++; if (o.LastState != "") maxOff = Math.Max(maxOff, Math.Abs(o.HotX - o.LastCursor.X) + Math.Abs(o.HotY - o.LastCursor.Y));
                if (step == 5) { me.Refresh(); c0 = me.TotalProcessorTime; f0 = o.Frames; w.Restart(); }
                if (step == 14) { me.Refresh(); moveCpu = (me.TotalProcessorTime - c0).TotalSeconds / w.Elapsed.TotalSeconds; moveFps = (o.Frames - f0) / w.Elapsed.TotalSeconds; }
                if (step == 22) { me.Refresh(); c0 = me.TotalProcessorTime; w.Restart(); } if (step == 38) { me.Refresh(); idleCpu = (me.TotalProcessorTime - c0).TotalSeconds / w.Elapsed.TotalSeconds; }
                if (step == 39) o.Do(delegate(CatActor a) { a.Demo(Act.Volume); }); if (step == 43) o.Do(delegate(CatActor a) { a.Demo(Act.ShakeHard); });
                if (step == 7 || step == 12 || step == 36 || step == 42 || step == 50) { Bitmap b = new Bitmap(f.Width, f.Height); using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(f.Location, Point.Empty, f.Size); if (Clean(b)) shots.Add(b); else { b.Dispose(); skipped++; } }
                if (step == 52) { tm.Stop(); f.Close(); }
            };
            f.Shown += delegate { o.Start(); tm.Start(); }; Application.Run(f); o.Stop();
            Ok(maxOff <= 40, "mèo bám con trỏ, lệch lớn nhất giữa hai lần đo " + maxOff + " px"); Ok(moveFps > 20, "khi di chuyển: " + moveFps.ToString("0") + " hình/giây, " + (moveCpu * 100).ToString("0.0") + "% một nhân");
            Ok(idleCpu < 0.15, "khi đứng yên: " + (idleCpu * 100).ToString("0.0") + "% một nhân; vẽ một hình " + o.AvgRenderMs.ToString("0.0") + " ms"); Ok(string.IsNullOrEmpty(o.Status), "luồng mèo không báo lỗi " + o.Status);
            int dark = 0; foreach (Bitmap b in shots) { bool found = false; for (int y = 0; y < b.Height && !found; y += 3) for (int x = 0; x < b.Width; x += 3) if (b.GetPixel(x, y).GetBrightness() < 0.08f) { found = true; break; } if (found) dark++; } OkIf(shots.Count > 0, shots.Count > 0 && dark == shots.Count, "mèo hiện thật trên màn hình ở " + dark + "/" + shots.Count + " ảnh, bỏ " + skipped + " ảnh bị cửa sổ khác che");
            if (dir != null) { Directory.CreateDirectory(dir); using (Bitmap all = new Bitmap(800 * 2, 520 * 3)) using (Graphics g = Graphics.FromImage(all)) { for (int i = 0; i < shots.Count; i++) g.DrawImageUnscaled(shots[i], i % 2 * 800, i / 2 * 520); all.Save(Path.Combine(dir, "manhinh.png")); } }
        }
    }
}
