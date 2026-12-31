using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace MousePals
{
    sealed class Release { public Version Number; public string Url, Sha256; public long Size; }

    // Hỏi GitHub bản phát hành mới nhất, tải bộ cài và kiểm tra. Không gửi gì ngoài chính câu hỏi đó.
    static class Updater
    {
        // Gọi theo mã số của kho chứ không theo tên, để đổi tên tài khoản hay tên kho thì bản đang dùng vẫn tìm được.
        static string feed = "https://api.github.com/repositories/1514988057/releases/latest"; static bool local;
        const string Page = "https://github.com/naqdigitalwork-dot/MousePals/releases/latest";
        const string Asset = "MousePals-Setup.exe"; const long Least = 50 << 10, Most = 64 << 20;

        public static Version Current { get { return Short(Assembly.GetExecutingAssembly().GetName().Version); } }
        static string Folder { get { return Path.Combine(Path.GetTempPath(), "MousePals-CapNhat"); } }
        static Version Short(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }

        // Chỉ để thử: đổi nguồn sang máy chủ trên chính máy này, địa chỉ khác thì bỏ qua.
        public static void UseLocal(string url) { Uri u; if (Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "http" && u.Host == "127.0.0.1") { feed = url; local = true; } }

        static bool Trusted(string url)
        {
            Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u) || !u.AbsolutePath.EndsWith("/" + Asset, StringComparison.Ordinal)) return false;
            return local ? u.Host == "127.0.0.1" : u.Scheme == "https" && u.Host == "github.com" && u.IsDefaultPort && u.UserInfo == "";
        }

        public static Release Parse(string json)
        {
            Dictionary<string, object> top; try { top = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>; } catch (ArgumentException) { top = null; }
            if (top == null) throw new FormatException("GitHub trả lời không đúng dạng.");
            Match m = Regex.Match(Text(top, "tag_name"), @"^v?(\d{1,5})\.(\d{1,5})\.(\d{1,5})$"); object list;
            if (!m.Success || Flag(top, "draft") || Flag(top, "prerelease") || !top.TryGetValue("assets", out list) || !(list is object[])) throw new FormatException("Bản phát hành trên GitHub không đúng dạng.");
            foreach (object o in (object[])list)
            {
                Dictionary<string, object> a = o as Dictionary<string, object>; if (a == null || Text(a, "name") != Asset) continue;
                Release r = new Release(); r.Number = new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)); r.Url = Text(a, "browser_download_url");
                Match d = Regex.Match(Text(a, "digest"), "^sha256:([0-9a-fA-F]{64})$"); long size; object s; r.Size = a.TryGetValue("size", out s) && s != null && long.TryParse(s.ToString(), out size) ? size : 0;
                if (!d.Success || r.Size < Least || r.Size > Most || !Trusted(r.Url)) throw new FormatException("Bộ cài trên GitHub thiếu mã kiểm tra hoặc sai địa chỉ.");
                r.Sha256 = d.Groups[1].Value.ToLowerInvariant(); return r;
            }
            throw new FormatException("Bản phát hành trên GitHub chưa có bộ cài.");
        }
        static string Text(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is string ? (string)v : ""; }
        static bool Flag(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is bool && (bool)v; }

        static HttpWebRequest Request(string url)
        {
            HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "MousePals/" + Current; q.Timeout = 15000; q.ReadWriteTimeout = 20000; q.MaximumAutomaticRedirections = 5; return q;
        }

        public static Release Ask()
        {
            HttpWebRequest q = Request(feed); q.Accept = "application/vnd.github+json";
            using (WebResponse a = q.GetResponse()) using (StreamReader r = new StreamReader(a.GetResponseStream(), Encoding.UTF8))
            {
                char[] b = new char[512 << 10]; int n = 0, k; while (n < b.Length && (k = r.Read(b, n, b.Length - n)) > 0) n += k;
                if (n == b.Length) throw new FormatException("GitHub trả lời quá dài."); return Parse(new string(b, 0, n));
            }
        }

        // Trả về đường dẫn bộ cài đã kiểm đúng cỡ, đúng mã SHA-256 và đúng số phiên bản. Sai một thứ thì xoá và báo lỗi.
        public static string Download(Release r, Action<int> progress)
        {
            if (!Trusted(r.Url)) throw new IOException("Địa chỉ tải không phải của GitHub.");
            Directory.CreateDirectory(Folder); string done = Path.Combine(Folder, Asset), part = Path.Combine(Folder, "dang-tai.exe");
            try
            {
                using (WebResponse a = Request(r.Url).GetResponse())
                {
                    if (!local && a.ResponseUri.Scheme != "https") throw new IOException("Đường tải không được mã hoá nên đã dừng.");
                    using (Stream s = a.GetResponseStream()) using (FileStream f = File.Create(part)) using (SHA256 h = SHA256.Create())
                    {
                        byte[] b = new byte[81920]; long n = 0; int k, last = -1;
                        while ((k = s.Read(b, 0, b.Length)) > 0)
                        {
                            n += k; if (n > r.Size) break; f.Write(b, 0, k); h.TransformBlock(b, 0, k, null, 0);
                            int p = (int)(n * 100 / r.Size); if (p != last) progress(last = p);
                        }
                        h.TransformFinalBlock(b, 0, 0);
                        if (n != r.Size || BitConverter.ToString(h.Hash).Replace("-", "").ToLowerInvariant() != r.Sha256) throw new IOException("File tải về không khớp với bản trên GitHub nên đã xoá. Hãy thử lại.");
                    }
                }
                FileVersionInfo v = FileVersionInfo.GetVersionInfo(part);
                if (v.ProductName != "MousePals" || new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart) != r.Number) throw new IOException("Bộ cài tải về không phải bản " + r.Number + " nên đã xoá.");
                File.Delete(done); File.Move(part, done); return done;
            }
            catch (Exception) { try { File.Delete(part); } catch (Exception) { } throw; }
        }

        // Bộ cài tự nhờ app thoát, thay file rồi mở lại. App vẫn chạy cho tới lúc đó, nên bộ cài bị chặn thì con vật vẫn còn.
        public static Process Launch(string setup, string dir)
        {
            return Process.Start(new ProcessStartInfo(setup, "--im-lang --mo --khong-bieu-tuong \"--thu-muc=" + dir.TrimEnd('\\') + "\"") { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }

        // Dọn bộ cài của lần cập nhật trước. Còn đang chạy thì để lần sau.
        public static void Sweep()
        {
            foreach (string d in new string[] { Folder, Path.Combine(Path.GetTempPath(), "DogCat-CapNhat") })      // chỗ thứ hai là của bản tên cũ
                try { if (!Directory.Exists(d)) continue; foreach (string n in new string[] { Asset, "DogCat-Setup.exe", "dang-tai.exe" }) File.Delete(Path.Combine(d, n)); if (Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d); }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        public static void OpenPage() { using (Process.Start(new ProcessStartInfo(Page) { UseShellExecute = true })) { } }

        public static string Explain(Exception e)
        {
            WebException w = e as WebException;
            if (w != null)
            {
                HttpWebResponse a = w.Response as HttpWebResponse; int code = a == null ? 0 : (int)a.StatusCode;
                return code == 403 || code == 429 ? "GitHub đang bận. Thử lại sau một giờ." : code == 404 ? "GitHub chưa có bản phát hành nào." : code != 0 ? "GitHub báo lỗi " + code + ". Thử lại sau." : "Không kết nối được GitHub. Xem lại mạng rồi thử lại.";
            }
            if (e is Win32Exception) return "Windows không cho chạy bộ cài: " + e.Message;
            return e.Message;
        }
    }

    enum UpdateStage { Unknown, Checking, Latest, Found, Loading, Installing, Failed }

    // Tình trạng cập nhật đang hiện ở bảng cạnh đồng hồ và trang Cài đặt. Mọi trường chỉ đổi trên luồng giao diện.
    sealed class UpdateDesk
    {
        readonly Action<Action> ui; readonly string dir; bool noted; DateTime due = DateTime.UtcNow.AddSeconds(20);
        public UpdateStage Stage; public Release New; public int Percent; public string Problem = ""; public bool Busy, Asked; public Action Changed = delegate { };

        public UpdateDesk(Action<Action> post, string folder) { ui = post; dir = folder; }

        // Bản giải nén tay hoặc bản tự build không có GoBo.exe: chỉ mở trang tải, không cài đè lên thư mục đó.
        bool Installed { get { return File.Exists(Path.Combine(dir, "GoBo.exe")); } }

        public string Head { get { return New != null ? "Có bản " + New.Number : "Phiên bản " + Updater.Current; } }
        public string Button { get { return New == null ? "Kiểm tra" : Stage == UpdateStage.Failed ? "Thử lại" : Installed ? "Cập nhật" : "Tải về"; } }
        public string Note
        {
            get
            {
                switch (Stage)
                {
                    case UpdateStage.Checking: return "Đang hỏi GitHub...";
                    case UpdateStage.Latest: return "Đang là bản mới nhất.";
                    case UpdateStage.Found: return "Đang dùng bản " + Updater.Current;
                    case UpdateStage.Loading: return "Đang tải " + Percent + "%";
                    case UpdateStage.Installing: return "Đang cài, MousePals sẽ tự mở lại";
                    case UpdateStage.Failed: return Problem;
                    default: return "Chưa kiểm tra lần nào từ lúc mở.";
                }
            }
        }

        void Set(UpdateStage s) { Stage = s; Changed(); }
        void Fail(Exception e) { Problem = Updater.Explain(e); Set(UpdateStage.Failed); }

        public void Tick(bool allowed) { if (allowed && !Busy && DateTime.UtcNow >= due) Check(false); }
        public void Press() { if (Busy) return; if (New == null) Check(true); else if (Installed) Fetch(); else Updater.OpenPage(); }

        void Check(bool asked)
        {
            Busy = true; Asked = asked; due = DateTime.UtcNow.AddHours(24); if (asked) Set(UpdateStage.Checking);
            ThreadPool.QueueUserWorkItem(delegate
            {
                Release r = null; Exception bad = null; try { Updater.Sweep(); r = Updater.Ask(); } catch (Exception e) { bad = e; }
                ui(delegate
                {
                    Busy = false;
                    if (bad == null) { New = r.Number > Updater.Current ? r : null; Set(New != null ? UpdateStage.Found : UpdateStage.Latest); return; }
                    due = DateTime.UtcNow.AddHours(1); if (!noted || asked) Log.Write("Chưa xem được bản mới: " + bad.Message); noted = true; if (asked) Fail(bad);      // tự kiểm tra mà mất mạng thì im lặng
                });
            });
        }

        void Fetch()
        {
            Busy = true; Percent = 0; Release r = New; Set(UpdateStage.Loading);
            Thread t = new Thread(delegate()
            {
                Exception bad = null;
                try
                {
                    string setup = Updater.Download(r, delegate(int p) { ui(delegate { Percent = p; Changed(); }); });
                    ui(delegate { Set(UpdateStage.Installing); });
                    using (Process p = Updater.Launch(setup, dir)) { p.WaitForExit(); if (p.ExitCode != 0) bad = new IOException("Chưa cài được, MousePals vẫn là bản cũ. Hãy thử lại."); }
                }
                catch (Exception e) { bad = e; }
                ui(delegate { Busy = false; if (bad != null) { Log.Write("Cập nhật lỗi: " + bad.Message); Fail(bad); } else Set(UpdateStage.Found); });
            });
            t.IsBackground = true; t.Start();
        }

        // Dựng sẵn một tình trạng để chụp thử giao diện.
        public void Pretend(UpdateStage s, Release r, int percent, string problem) { New = r; Percent = percent; Problem = problem; Busy = s == UpdateStage.Checking || s == UpdateStage.Loading || s == UpdateStage.Installing; Set(s); }
    }
}
