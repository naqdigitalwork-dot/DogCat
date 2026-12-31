using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace MousePals
{
    class Settings
    {
        public bool On = true, HideArrow = true, ShowDot = true, HeadMode = false, HideFull = true, Yarn = false, TrayTip = false, InVideo = true, AskUpdate = true;
        public bool Orange = false;                 // Orange và HeadMode chỉ để đọc file cài đặt cũ, bản mới dùng Pet và Place
        public int Size = 56, RestAfter = 20, FontScale = 100, Sound = 2, Pet = -1, Place = Stand.Feet;      // Sound: 0 tắt, 1 nhỏ, 2 vừa, 3 to
        public string Told = "";                    // bản mới đã báo bằng thông báo, để không báo lại mỗi lần mở máy

        public const int DefaultSize = 56;
        public static string Dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DuLieu");
        static string FilePath { get { return Path.Combine(Dir, "caidat.json"); } }

        public Coat Coat { get { return Pet < 0 ? (Orange ? MousePals.Coat.Orange : MousePals.Coat.Black) : (Coat)Pet; } set { Pet = (int)value; } }
        public Settings Copy() { return (Settings)MemberwiseClone(); }

        public void Fix()
        {
            Size = Math.Max(36, Math.Min(112, Size));
            RestAfter = Math.Max(5, Math.Min(600, RestAfter));
            if (HeadMode) { Place = Stand.Head; HeadMode = false; }
            Place = Math.Max(Stand.Feet, Math.Min(Stand.Head, Place));
            Pet = Pet >= Pets.Count ? 0 : (int)Coat;
            Sound = Math.Max(0, Math.Min(3, Sound));
            if (Told == null || !System.Text.RegularExpressions.Regex.IsMatch(Told, @"^[\d.]{0,20}$")) Told = "";
            if (FontScale != 115 && FontScale != 130) FontScale = 100;
        }

        public static Settings Load()
        {
            Settings s = null;
            try { if (File.Exists(FilePath)) s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(FilePath, Encoding.UTF8)); }
            catch (Exception e) { Log.Write("Đọc cài đặt lỗi, dùng mặc định: " + e.Message); }
            if (s == null) s = new Settings();
            s.Fix();
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, "{" + string.Join(", ", new string[] {
                    J("On", On), J("HideArrow", HideArrow), J("ShowDot", ShowDot), J("HideFull", HideFull), J("Yarn", Yarn), J("TrayTip", TrayTip), J("InVideo", InVideo), J("AskUpdate", AskUpdate),
                    "\"Size\": " + Size, "\"RestAfter\": " + RestAfter, "\"FontScale\": " + FontScale, "\"Sound\": " + Sound, "\"Pet\": " + Pet, "\"Place\": " + Place, "\"Told\": \"" + Told + "\"" }) + "}", new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
            }
            catch (Exception e) { Log.Write("Lưu cài đặt lỗi: " + e.Message); }
        }
        static string J(string k, bool v) { return "\"" + k + "\": " + (v ? "true" : "false"); }
    }

    static class Autostart
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "MousePals";
        static string Command { get { return "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --an"; } }

        // Bản tự build từng ghi mục này bằng tên DogCat. File đó không còn mà app mới nằm cùng chỗ thì chuyển mục sang tên mới.
        public static void Adopt()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key, true))
                {
                    string old = k == null ? null : k.GetValue("DogCat") as string, exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DogCat.exe");
                    if (old == null || old.IndexOf(exe, StringComparison.OrdinalIgnoreCase) < 0 || File.Exists(exe)) return;
                    k.SetValue(Name, Command); k.DeleteValue("DogCat", false);
                }
            }
            catch (Exception e) { Log.Write("Chuyển mục khởi động cùng Windows: " + e.Message); }
        }

        public static bool Enabled
        {
            get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key)) return k != null && string.Equals(k.GetValue(Name) as string, Command, StringComparison.OrdinalIgnoreCase); }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key))
                    if (value) k.SetValue(Name, Command); else k.DeleteValue(Name, false);
            }
        }
    }

    static class Log
    {
        static readonly object gate = new object();
        public static void Write(string text)
        {
            try
            {
                lock (gate)
                {
                    Directory.CreateDirectory(Settings.Dir);
                    string f = Path.Combine(Settings.Dir, "mousepals.log");
                    if (File.Exists(f) && new FileInfo(f).Length > 512 * 1024) File.Delete(f);
                    File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + text + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
