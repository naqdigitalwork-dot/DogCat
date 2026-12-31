using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("MousePals Setup")]
#if CAU
[assembly: AssemblyProduct("DogCat")]      // bản cho người đang dùng DogCat 1.1.0: app đó chỉ nhận bộ cài mang tên này
#else
[assembly: AssemblyProduct("MousePals")]
#endif
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]
[assembly: AssemblyCompany("ChuVanQuay")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]

namespace MousePalsSetup
{
    // Bộ cài một file: cài cho riêng người dùng đang đăng nhập nên không cần quyền quản trị.
    // MousePals-Setup.exe              mở cửa sổ cài
    //   --go                        gỡ (Settings của Windows gọi cách này)
    //   --im-lang                   làm luôn, không hiện cửa sổ; mã thoát 0 là xong
    //   --thu-muc=<đường dẫn>       cài vào chỗ khác
    //   --khong-bieu-tuong          không tạo biểu tượng ngoài màn hình (đi cùng --im-lang)
    //   --tu-chay                   bật khởi động cùng Windows (đi cùng --im-lang)
    //   --mo                        cài xong thì mở app; hỏng thì mở lại bản cũ và báo (app gọi cách này khi cập nhật, đi cùng --im-lang)
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            bool remove = false, quiet = false, moved = false, desk = true, auto = false, open = false; string dir = null, old = null;
            foreach (string a in args)
            {
                if (a == "--go") remove = true; else if (a == "--im-lang") quiet = true; else if (a == "--tu-tam") moved = true; else if (a == "--khong-bieu-tuong") desk = false; else if (a == "--tu-chay") auto = true; else if (a == "--mo") open = true;
                else if (a.StartsWith("--thu-muc=")) dir = Path.GetFullPath(a.Substring(10));
            }
            if (dir == null) dir = remove ? Machine.Installed() ?? Machine.Default : Machine.Default;
            dir = dir.TrimEnd('\\'); if (!remove) { old = Machine.FindOld(dir); if (old == dir) dir = Machine.NewHome(dir); }
            try
            {
                if (remove && !moved) return Machine.MoveOut(dir, quiet);      // file exe đang chạy không tự xoá được chính nó
                if (quiet) { if (remove) Machine.Remove(dir); else { Machine.Install(dir, old, desk, auto ? true : (bool?)null); if (open) Machine.Open(dir, old != null ? "--doi-ten" : "--da-cap-nhat"); } return 0; }
            }
            catch (Exception e)
            {
                string why = Explain(e); if (quiet && !open) { Console.Error.WriteLine(why); return 1; }
                if (open) Machine.Reopen(old ?? dir);
                MessageBox.Show(open ? "Chưa cập nhật được, " + (old != null ? "DogCat" : "MousePals") + " vẫn là bản cũ.\n\n" + why : why, "MousePals", MessageBoxButton.OK, MessageBoxImage.Warning); return 1;
            }
            Application app = new Application(); app.Run(new SetupWindow(dir, old, remove)); return 0;
        }

        // Windows báo hai lỗi hay gặp bằng tiếng Anh, đổi sang câu người dùng làm theo được.
        public static string Explain(Exception e)
        {
            int code = e.HResult & 0xFFFF; if (e is IOException && (code == 32 || code == 33)) return "Một file của MousePals đang bị phần mềm khác giữ. Đợi vài giây rồi thử lại.";
            if (e is IOException && (code == 112 || code == 39)) return "Ổ đĩa đã đầy. Dọn bớt rồi thử lại.";
            return e is UnauthorizedAccessException ? "Windows không cho ghi vào thư mục MousePals. Có thể phần mềm diệt virus đang chặn." : e.Message;
        }
    }

    static class Machine
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", AppRoot = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\", Name = "MousePals", AppKey = AppRoot + Name, Remover = "GoBo.exe";
        const string OldName = "DogCat";      // tên của app trước bản 1.2.0
        static readonly string[] Files = { "MousePals.exe", "MousePalsCanh.exe", "MousePals.exe.config", "assets\\app.ico", "HUONG_DAN.md", "LICENSE.txt" };
        static readonly string[] Data = { "DuLieu\\caidat.json", "DuLieu\\caidat.json.tmp", "DuLieu\\mousepals.log" };      // app tự tạo khi chạy
        static readonly string[] OldFiles = { "DogCat.exe", "DogCatCanh.exe", "DogCat.exe.config", "assets\\app.ico", "HUONG_DAN.md", "LICENSE.txt", Remover, "DuLieu\\caidat.json", "DuLieu\\caidat.json.tmp", "DuLieu\\dogcat.log" };

        public static string Default { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs\\MousePals"); } }
        public static string Version { get { Version v = Assembly.GetExecutingAssembly().GetName().Version; return v.Major + "." + v.Minor + "." + v.Build; } }
        static string MenuLink(string name) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), name + ".lnk"); }
        static string DeskLink(string name) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), name + ".lnk"); }

        static string Read(string key, string value) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key)) return k == null ? null : k.GetValue(value) as string; }
        public static string Installed() { string d = Read(AppKey, "InstallLocation"); return !string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, "MousePals.exe")) ? d : null; }
        public static string InstalledVersion() { return Installed() == null ? null : Read(AppKey, "DisplayVersion"); }
        static bool Points(string name, string dir) { string run = Read(RunKey, name); return run != null && Inside(run.TrimStart('"'), dir); }
        public static bool AutoOn(string old) { return Read(RunKey, Name) != null || old != null && Points(OldName, old); }

        // Chỗ đã cài DogCat, hoặc null. Bản giải nén tay không có GoBo.exe nên không bị đụng tới.
        public static string FindOld(string dir)
        {
            foreach (string d in new string[] { dir, Read(AppRoot + OldName, "InstallLocation") }) if (!string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, "DogCat.exe")) && File.Exists(Path.Combine(d, Remover))) return d.TrimEnd('\\');
            return null;
        }

        // DogCat gọi bộ cài với thư mục của chính nó, ...\Programs\DogCat: app mới nằm ở thư mục mang tên mới ngay bên cạnh.
        public static string NewHome(string dir) { return string.Equals(Path.GetFileName(dir), OldName, StringComparison.OrdinalIgnoreCase) ? Path.Combine(Path.GetDirectoryName(dir), Name) : dir; }

        static bool Inside(string file, string dir) { return file != null && file.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase); }

        static List<Process> Running(string dir)
        {
            List<Process> found = new List<Process>();
            foreach (string n in new string[] { Name, Name + "Canh", OldName, OldName + "Canh" }) foreach (Process p in Process.GetProcessesByName(n))
            {
                string path = null; try { path = p.MainModule.FileName; } catch (Exception) { }      // không đọc được thì là của người dùng khác
                if (dir == null ? path != null : Inside(path, dir)) found.Add(p); else p.Dispose();
            }
            return found;
        }

        // Nhờ app tự thoát để nó kịp trả lại con trỏ chuột, không tắt ngang. dir null: mọi bản đang chạy.
        static void Close(string dir)
        {
            List<Process> all = Running(dir); if (all.Count == 0) return;
            List<string> told = new List<string>();
            foreach (Process p in all) if ((p.ProcessName == Name || p.ProcessName == OldName) && !told.Contains(p.ProcessName)) { told.Add(p.ProcessName); using (Process q = Process.Start(new ProcessStartInfo(p.MainModule.FileName, "--thoat") { UseShellExecute = false })) q.WaitForExit(5000); }
            DateTime end = DateTime.UtcNow.AddSeconds(12);
            foreach (Process p in all) { int left = (int)(end - DateTime.UtcNow).TotalMilliseconds; bool gone = p.WaitForExit(Math.Max(1, left)); p.Dispose(); if (!gone) throw new IOException("MousePals đang chạy và chưa thoát được. Bấm phải vào biểu tượng cạnh đồng hồ, chọn Thoát rồi thử lại."); }
        }

        static void Unpack(string name, string to)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name.Replace('\\', '/')))
            {
                if (s == null) throw new IOException("Bộ cài thiếu file " + name + ". Hãy tải lại.");
                using (FileStream f = File.Create(to)) s.CopyTo(f);
            }
        }

        // auto null: không đụng tới mục khởi động cùng Windows. old: chỗ đã cài DogCat, app mới nhận cài đặt, biểu tượng và mục tự chạy của nó rồi mới xoá nó.
        public static void Install(string dir, string old, bool desk, bool? auto)
        {
            if (old != null) { desk |= File.Exists(DeskLink(OldName)) && Inside(Link.Target(DeskLink(OldName)), old); if (!auto.HasValue && Points(OldName, old)) auto = true; }
            string self = Assembly.GetExecutingAssembly().Location; List<string> fresh = new List<string>(), moved = new List<string>(); string copied = null;
            try
            {
                // Chép đủ mọi file ra tên tạm trước, có lỗi giữa chừng thì bản cũ vẫn nguyên.
                foreach (string f in Files) { string to = Path.Combine(dir, f); Directory.CreateDirectory(Path.GetDirectoryName(to)); fresh.Add(to); Unpack(f, to + ".moi"); }
                string gone = Path.Combine(dir, Remover); if (!string.Equals(self, gone, StringComparison.OrdinalIgnoreCase)) { fresh.Add(gone); File.Copy(self, gone + ".moi", true); }
                Close(dir); if (old != null) Close(old);
                string had = old == null ? null : Path.Combine(old, Data[0]), now = Path.Combine(dir, Data[0]);
                if (had != null && File.Exists(had) && !File.Exists(now)) { Directory.CreateDirectory(Path.GetDirectoryName(now)); File.Copy(had, now); copied = now; }
                foreach (string f in fresh) { File.Delete(f + ".cu"); if (File.Exists(f)) File.Move(f, f + ".cu"); moved.Add(f); File.Move(f + ".moi", f); }
            }
            catch (Exception)
            {
                foreach (string f in moved) try { File.Delete(f); if (File.Exists(f + ".cu")) File.Move(f + ".cu", f); } catch (Exception) { }      // trả lại đủ bản cũ, không để lẫn hai bản
                foreach (string f in fresh) try { File.Delete(f + ".moi"); } catch (Exception) { }
                try { if (copied != null) File.Delete(copied); Prune(dir); } catch (Exception) { }
                throw;
            }
            foreach (string f in fresh) try { File.Delete(f + ".cu"); } catch (Exception) { }
            string exe = Path.Combine(dir, "MousePals.exe"), icon = Path.Combine(dir, "assets\\app.ico"); long size = 0; foreach (string f in fresh) size += new FileInfo(f).Length;
            Link.Make(MenuLink(Name), exe, dir, icon); if (desk) Link.Make(DeskLink(Name), exe, dir, icon);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(AppKey))
            {
                string cut = "\"" + Path.Combine(dir, Remover) + "\" --go";
                k.SetValue("DisplayName", "MousePals"); k.SetValue("DisplayVersion", Version); k.SetValue("Publisher", "ChuVanQuay"); k.SetValue("DisplayIcon", icon); k.SetValue("InstallLocation", dir); k.SetValue("UninstallString", cut); k.SetValue("QuietUninstallString", cut + " --im-lang");
                k.SetValue("URLInfoAbout", "https://github.com/naqdigitalwork-dot/MousePals"); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1); k.SetValue("EstimatedSize", (int)(size / 1024));
            }
            if (auto.HasValue) using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) if (auto.Value) k.SetValue(Name, "\"" + exe + "\" --an"); else k.DeleteValue(Name, false);
            if (old != null) RemoveOld(old, dir);
        }

        // App mới đã đủ để chạy, nên file cũ nào không xoá được thì bỏ qua, không báo hỏng.
        static void RemoveOld(string old, string dir)
        {
            bool same = string.Equals(old, dir, StringComparison.OrdinalIgnoreCase); List<string> keep = new List<string>(Files); keep.AddRange(Data); keep.Add(Remover);
            foreach (string f in OldFiles) if (!same || !keep.Contains(f)) try { Wipe(Path.Combine(old, f)); } catch (Exception) { }
            if (!same) try { Prune(old); } catch (Exception) { }
            Forget(OldName, old);
        }

        // Bỏ biểu tượng, mục tự chạy và mục gỡ trong Windows, chỉ khi chúng trỏ vào đúng thư mục đó.
        static void Forget(string name, string dir)
        {
            foreach (string l in new string[] { MenuLink(name), DeskLink(name) }) if (File.Exists(l) && Inside(Link.Target(l), dir)) File.Delete(l);
            if (Points(name, dir)) using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) k.DeleteValue(name, false);
            if (string.Equals(Read(AppRoot + name, "InstallLocation"), dir, StringComparison.OrdinalIgnoreCase)) Registry.CurrentUser.DeleteSubKey(AppRoot + name, false);
        }

        static void Prune(string dir) { foreach (string d in new string[] { "assets", "DuLieu", "" }) { string p = Path.Combine(dir, d).TrimEnd('\\'); if (Directory.Exists(p) && Directory.GetFileSystemEntries(p).Length == 0) try { Directory.Delete(p); } catch (IOException) { } } }

        public static void Reopen(string dir) { try { if (Running(dir).Count == 0) Start(Path.Combine(dir, File.Exists(Path.Combine(dir, "MousePals.exe")) ? "MousePals.exe" : "DogCat.exe"), "--an"); } catch (Exception) { } }
        static void Start(string exe, string how) { using (Process.Start(new ProcessStartInfo(exe, how) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = true })) { } }

        public static void Open(string dir, string how)
        {
            Close(null);      // mỗi lúc chỉ một bản MousePals chạy được, kể cả bản giải nén ở chỗ khác
            Start(Path.Combine(dir, "MousePals.exe"), how);
        }

        public static int MoveOut(string dir, bool quiet)
        {
            string self = Assembly.GetExecutingAssembly().Location, copy = Path.Combine(Path.GetTempPath(), "MousePals-GoBo.exe"); File.Copy(self, copy, true);
            using (Process p = Process.Start(new ProcessStartInfo(copy, "--go --tu-tam" + (quiet ? " --im-lang" : "") + " \"--thu-muc=" + dir + "\"") { WorkingDirectory = Path.GetTempPath(), UseShellExecute = false })) { }
            return 0;
        }

        // Chỉ xoá đúng những file bộ cài và app đã tạo. File lạ trong thư mục được giữ lại.
        public static void Remove(string dir)
        {
            Close(dir);
            List<string> names = new List<string>(Files); names.AddRange(Data); names.Add(Remover); foreach (string f in Files) names.Add(f + ".cu"); names.Add(Remover + ".cu");
            foreach (string f in names) Wipe(Path.Combine(dir, f));
            Prune(dir); Forget(Name, dir);
        }

        static void Wipe(string file)
        {
            for (int i = 0; ; i++)
            {
                try { if (File.Exists(file)) File.Delete(file); return; }
                catch (UnauthorizedAccessException) { if (i >= 40) throw; }      // GoBo.exe còn đang thoát
                catch (IOException) { if (i >= 40) throw; }
                Thread.Sleep(125);
            }
        }
    }

    static class Link
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, IntPtr data, uint flags);
            void GetIDList(out IntPtr pidl); void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int max); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int max); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int max); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key); void SetHotkey(short key); void GetShowCmd(out int show); void SetShowCmd(int show);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, out int index); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string file, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved); void Resolve(IntPtr h, uint flags); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }

        public static void Make(string link, string exe, string dir, string icon)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(link)); IShellLinkW s = (IShellLinkW)new ShellLink();
            try { s.SetPath(exe); s.SetWorkingDirectory(dir); s.SetIconLocation(icon, 0); s.SetDescription("Mèo hoặc chó thay cho con trỏ chuột"); ((IPersistFile)s).Save(link, true); }
            finally { Marshal.FinalReleaseComObject(s); }
        }

        public static string Target(string link)
        {
            IShellLinkW s = (IShellLinkW)new ShellLink();
            try { ((IPersistFile)s).Load(link, 0); StringBuilder b = new StringBuilder(1024); s.GetPath(b, b.Capacity, IntPtr.Zero, 4); return b.ToString(); }
            catch (Exception) { return null; }
            finally { Marshal.FinalReleaseComObject(s); }
        }
    }

    sealed class SetupWindow : Window
    {
        readonly FrameworkElement root; readonly string dir, before; readonly bool remove; Action main; bool busy;
        T Find<T>(string n) where T : class { return root.FindName(n) as T; }

        public SetupWindow(string where, string from, bool go)
        {
            dir = where; before = from; remove = go; Title = go ? "Gỡ MousePals" : "Cài MousePals"; ResizeMode = ResizeMode.CanMinimize; SizeToContent = SizeToContent.WidthAndHeight; WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true;
            Background = new SolidColorBrush(Color.FromRgb(234, 234, 232)); TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); Assembly me = Assembly.GetExecutingAssembly();
            using (Stream s = me.GetManifestResourceStream("caidat.xaml")) root = (FrameworkElement)XamlReader.Load(s);
            Content = root; ImageSource best = null; int size = 0;
            using (Stream s = me.GetManifestResourceStream("assets/app.ico")) foreach (BitmapFrame f in new IconBitmapDecoder(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames) { if (f.PixelWidth > size) { size = f.PixelWidth; best = f; } if (f.PixelWidth == 32) Icon = f; }
            Find<Image>("Logo").Source = best;
            Find<Button>("Main").Click += delegate { main(); }; Find<Button>("Other").Click += delegate { Close(); };
            Closing += delegate(object o, System.ComponentModel.CancelEventArgs e) { e.Cancel = busy; };
            if (go) Show("Gỡ MousePals?", "Xoá app, biểu tượng và cài đặt của MousePals khỏi máy này.", dir, "Gỡ MousePals", "Giữ lại", Work);
            else
            {
                string old = Machine.InstalledVersion(); Find<CheckBox>("Auto").IsChecked = Machine.AutoOn(before);
                if (before != null) Show("Đổi sang MousePals", "DogCat giờ tên là MousePals, bản " + Machine.Version + ". Con vật và cài đặt của bạn được giữ nguyên.", "Cài vào " + dir + ". Bản DogCat cũ sẽ được gỡ.", "Cập nhật", "Huỷ", Work);
                else
                Show(old == null ? "Cài MousePals" : old == Machine.Version ? "Cài lại MousePals" : "Cập nhật MousePals", old == null ? "Mèo hoặc chó thay cho con trỏ chuột. Bản " + Machine.Version + "." : old == Machine.Version ? "Máy đã có bản " + old + ". Cài đặt của bạn được giữ nguyên." : "Từ bản " + old + " lên " + Machine.Version + ". Cài đặt của bạn được giữ nguyên.", "Cài vào " + dir, old == null ? "Cài đặt" : old == Machine.Version ? "Cài lại" : "Cập nhật", "Huỷ", Work);
                Find<FrameworkElement>("Options").Visibility = Visibility.Visible;
            }
        }

        void Show(string head, string note, string detail, string yes, string no, Action act)
        {
            Find<TextBlock>("Head").Text = head; Find<TextBlock>("Note").Text = note; TextBlock d = Find<TextBlock>("Detail"); d.Text = detail; d.Visibility = detail == "" ? Visibility.Collapsed : Visibility.Visible;
            Find<FrameworkElement>("Options").Visibility = Visibility.Collapsed; Button m = Find<Button>("Main"), o = Find<Button>("Other"); m.Content = yes; o.Content = no; o.Visibility = no == "" ? Visibility.Collapsed : Visibility.Visible; main = act;
        }

        void Work()
        {
            bool desk = Find<CheckBox>("Desk").IsChecked == true, auto = Find<CheckBox>("Auto").IsChecked == true; bool? want = auto || Machine.AutoOn(before) ? auto : (bool?)null; Button m = Find<Button>("Main"), o = Find<Button>("Other");
            busy = true; m.IsEnabled = o.IsEnabled = Find<FrameworkElement>("Options").IsEnabled = false; m.Content = remove ? "Đang gỡ..." : "Đang cài...";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string bad = null;
                Thread t = new Thread(delegate() { try { if (remove) Machine.Remove(dir); else Machine.Install(dir, before, desk, want); } catch (Exception e) { bad = Program.Explain(e); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();      // biểu tượng tắt cần luồng STA
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    busy = false; m.IsEnabled = o.IsEnabled = Find<FrameworkElement>("Options").IsEnabled = true;
                    if (bad != null) Show(remove ? "Chưa gỡ được" : "Chưa cài được", bad, "", "Thử lại", "Đóng", Work);
                    else if (remove) Show("Đã gỡ MousePals", "Cảm ơn bạn đã nuôi mèo và chó.", "", "Đóng", "", Close);
                    else Show("Xong rồi", "Bật tắt nhanh bằng Ctrl + Alt + M. Thoát hoặc chọn con vật ở biểu tượng cạnh đồng hồ.", "Muốn gỡ: Settings, Apps, Installed apps, MousePals.", "Mở MousePals", "Đóng", OpenApp);
                }));
            });
        }

        void OpenApp()
        {
            try { Machine.Open(dir, ""); Close(); }
            catch (Exception e) { Show("Chưa mở được", e.Message, "", "Thử lại", "Đóng", OpenApp); }
        }
    }
}
