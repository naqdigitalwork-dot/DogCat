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

[assembly: AssemblyTitle("DogCat Setup")]
[assembly: AssemblyProduct("DogCat")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]
[assembly: AssemblyCompany("ChuVanQuay")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]

namespace DogCatSetup
{
    // Bộ cài một file: cài cho riêng người dùng đang đăng nhập nên không cần quyền quản trị.
    // DogCat-Setup.exe              mở cửa sổ cài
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
            bool remove = false, quiet = false, moved = false, desk = true, auto = false, open = false; string dir = null;
            foreach (string a in args)
            {
                if (a == "--go") remove = true; else if (a == "--im-lang") quiet = true; else if (a == "--tu-tam") moved = true; else if (a == "--khong-bieu-tuong") desk = false; else if (a == "--tu-chay") auto = true; else if (a == "--mo") open = true;
                else if (a.StartsWith("--thu-muc=")) dir = Path.GetFullPath(a.Substring(10));
            }
            if (dir == null) dir = remove ? Machine.Installed() ?? Machine.Default : Machine.Default;
            dir = dir.TrimEnd('\\');
            try
            {
                if (remove && !moved) return Machine.MoveOut(dir, quiet);      // file exe đang chạy không tự xoá được chính nó
                if (quiet) { if (remove) Machine.Remove(dir); else { Machine.Install(dir, desk, auto ? true : (bool?)null); if (open) Machine.Open(dir, "--da-cap-nhat"); } return 0; }
            }
            catch (Exception e)
            {
                string why = Explain(e); if (quiet && !open) { Console.Error.WriteLine(why); return 1; }
                if (open) Machine.Reopen(dir);
                MessageBox.Show(open ? "Chưa cập nhật được, DogCat vẫn là bản cũ.\n\n" + why : why, "DogCat", MessageBoxButton.OK, MessageBoxImage.Warning); return 1;
            }
            Application app = new Application(); app.Run(new SetupWindow(dir, remove)); return 0;
        }

        // Windows báo hai lỗi hay gặp bằng tiếng Anh, đổi sang câu người dùng làm theo được.
        public static string Explain(Exception e)
        {
            int code = e.HResult & 0xFFFF; if (e is IOException && (code == 32 || code == 33)) return "Một file của DogCat đang bị phần mềm khác giữ. Đợi vài giây rồi thử lại.";
            if (e is IOException && (code == 112 || code == 39)) return "Ổ đĩa đã đầy. Dọn bớt rồi thử lại.";
            return e is UnauthorizedAccessException ? "Windows không cho ghi vào thư mục DogCat. Có thể phần mềm diệt virus đang chặn." : e.Message;
        }
    }

    static class Machine
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", AppKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DogCat", Name = "DogCat", Remover = "GoBo.exe";
        static readonly string[] Files = { "DogCat.exe", "DogCatCanh.exe", "DogCat.exe.config", "assets\\app.ico", "HUONG_DAN.md", "LICENSE.txt" };
        static readonly string[] Data = { "DuLieu\\caidat.json", "DuLieu\\caidat.json.tmp", "DuLieu\\dogcat.log" };      // app tự tạo khi chạy

        public static string Default { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs\\DogCat"); } }
        public static string Version { get { Version v = Assembly.GetExecutingAssembly().GetName().Version; return v.Major + "." + v.Minor + "." + v.Build; } }
        static string MenuLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "DogCat.lnk"); } }
        static string DeskLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "DogCat.lnk"); } }

        static string Read(string key, string value) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key)) return k == null ? null : k.GetValue(value) as string; }
        public static string Installed() { string d = Read(AppKey, "InstallLocation"); return !string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, "DogCat.exe")) ? d : null; }
        public static string InstalledVersion() { return Installed() == null ? null : Read(AppKey, "DisplayVersion"); }
        public static bool AutoOn() { return Read(RunKey, Name) != null; }

        static bool Inside(string file, string dir) { return file != null && file.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase); }

        static List<Process> Running(string dir)
        {
            List<Process> found = new List<Process>();
            foreach (string n in new string[] { "DogCat", "DogCatCanh" }) foreach (Process p in Process.GetProcessesByName(n))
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
            foreach (Process p in all) if (p.ProcessName == "DogCat") { using (Process q = Process.Start(new ProcessStartInfo(p.MainModule.FileName, "--thoat") { UseShellExecute = false })) q.WaitForExit(5000); break; }
            DateTime end = DateTime.UtcNow.AddSeconds(12);
            foreach (Process p in all) { int left = (int)(end - DateTime.UtcNow).TotalMilliseconds; bool gone = p.WaitForExit(Math.Max(1, left)); p.Dispose(); if (!gone) throw new IOException("DogCat đang chạy và chưa thoát được. Bấm phải vào biểu tượng cạnh đồng hồ, chọn Thoát rồi thử lại."); }
        }

        static void Unpack(string name, string to)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name.Replace('\\', '/')))
            {
                if (s == null) throw new IOException("Bộ cài thiếu file " + name + ". Hãy tải lại.");
                using (FileStream f = File.Create(to)) s.CopyTo(f);
            }
        }

        // auto null: không đụng tới mục khởi động cùng Windows.
        public static void Install(string dir, bool desk, bool? auto)
        {
            string self = Assembly.GetExecutingAssembly().Location; List<string> fresh = new List<string>(), moved = new List<string>();
            try
            {
                // Chép đủ mọi file ra tên tạm trước, có lỗi giữa chừng thì bản cũ vẫn nguyên.
                foreach (string f in Files) { string to = Path.Combine(dir, f); Directory.CreateDirectory(Path.GetDirectoryName(to)); fresh.Add(to); Unpack(f, to + ".moi"); }
                string gone = Path.Combine(dir, Remover); if (!string.Equals(self, gone, StringComparison.OrdinalIgnoreCase)) { fresh.Add(gone); File.Copy(self, gone + ".moi", true); }
                Close(dir);
                foreach (string f in fresh) { File.Delete(f + ".cu"); if (File.Exists(f)) File.Move(f, f + ".cu"); moved.Add(f); File.Move(f + ".moi", f); }
            }
            catch (Exception)
            {
                foreach (string f in moved) try { File.Delete(f); if (File.Exists(f + ".cu")) File.Move(f + ".cu", f); } catch (Exception) { }      // trả lại đủ bản cũ, không để lẫn hai bản
                foreach (string f in fresh) try { File.Delete(f + ".moi"); } catch (Exception) { }
                throw;
            }
            foreach (string f in fresh) try { File.Delete(f + ".cu"); } catch (Exception) { }
            string exe = Path.Combine(dir, "DogCat.exe"), icon = Path.Combine(dir, "assets\\app.ico"); long size = 0; foreach (string f in fresh) size += new FileInfo(f).Length;
            Link.Make(MenuLink, exe, dir, icon); if (desk) Link.Make(DeskLink, exe, dir, icon);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(AppKey))
            {
                string cut = "\"" + Path.Combine(dir, Remover) + "\" --go";
                k.SetValue("DisplayName", "DogCat"); k.SetValue("DisplayVersion", Version); k.SetValue("Publisher", "ChuVanQuay"); k.SetValue("DisplayIcon", icon); k.SetValue("InstallLocation", dir); k.SetValue("UninstallString", cut); k.SetValue("QuietUninstallString", cut + " --im-lang");
                k.SetValue("URLInfoAbout", "https://github.com/naqdigitalwork-dot/DogCat"); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1); k.SetValue("EstimatedSize", (int)(size / 1024));
            }
            if (auto.HasValue) using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) if (auto.Value) k.SetValue(Name, "\"" + exe + "\" --an"); else k.DeleteValue(Name, false);
        }

        public static void Reopen(string dir) { try { if (Running(dir).Count == 0) Open(dir, "--an"); } catch (Exception) { } }

        public static void Open(string dir, string how)
        {
            Close(null);      // mỗi lúc chỉ một bản DogCat chạy được, kể cả bản giải nén ở chỗ khác
            using (Process.Start(new ProcessStartInfo(Path.Combine(dir, "DogCat.exe"), how) { WorkingDirectory = dir, UseShellExecute = true })) { }
        }

        public static int MoveOut(string dir, bool quiet)
        {
            string self = Assembly.GetExecutingAssembly().Location, copy = Path.Combine(Path.GetTempPath(), "DogCat-GoBo.exe"); File.Copy(self, copy, true);
            using (Process p = Process.Start(new ProcessStartInfo(copy, "--go --tu-tam" + (quiet ? " --im-lang" : "") + " \"--thu-muc=" + dir + "\"") { WorkingDirectory = Path.GetTempPath(), UseShellExecute = false })) { }
            return 0;
        }

        // Chỉ xoá đúng những file bộ cài và app đã tạo. File lạ trong thư mục được giữ lại.
        public static void Remove(string dir)
        {
            Close(dir);
            List<string> names = new List<string>(Files); names.AddRange(Data); names.Add(Remover); foreach (string f in Files) names.Add(f + ".cu"); names.Add(Remover + ".cu");
            foreach (string f in names) Wipe(Path.Combine(dir, f));
            foreach (string d in new string[] { "assets", "DuLieu", "" }) { string p = Path.Combine(dir, d).TrimEnd('\\'); if (Directory.Exists(p) && Directory.GetFileSystemEntries(p).Length == 0) try { Directory.Delete(p); } catch (IOException) { } }
            foreach (string l in new string[] { MenuLink, DeskLink }) if (File.Exists(l) && Inside(Link.Target(l), dir)) File.Delete(l);
            string run = Read(RunKey, Name); if (run != null && Inside(run.TrimStart('"'), dir)) using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) k.DeleteValue(Name, false);
            if (string.Equals(Read(AppKey, "InstallLocation"), dir, StringComparison.OrdinalIgnoreCase)) Registry.CurrentUser.DeleteSubKey(AppKey, false);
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
        readonly FrameworkElement root; readonly string dir; readonly bool remove; Action main; bool busy;
        T Find<T>(string n) where T : class { return root.FindName(n) as T; }

        public SetupWindow(string where, bool go)
        {
            dir = where; remove = go; Title = go ? "Gỡ DogCat" : "Cài DogCat"; ResizeMode = ResizeMode.CanMinimize; SizeToContent = SizeToContent.WidthAndHeight; WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true;
            Background = new SolidColorBrush(Color.FromRgb(234, 234, 232)); TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); Assembly me = Assembly.GetExecutingAssembly();
            using (Stream s = me.GetManifestResourceStream("caidat.xaml")) root = (FrameworkElement)XamlReader.Load(s);
            Content = root; ImageSource best = null; int size = 0;
            using (Stream s = me.GetManifestResourceStream("assets/app.ico")) foreach (BitmapFrame f in new IconBitmapDecoder(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames) { if (f.PixelWidth > size) { size = f.PixelWidth; best = f; } if (f.PixelWidth == 32) Icon = f; }
            Find<Image>("Logo").Source = best;
            Find<Button>("Main").Click += delegate { main(); }; Find<Button>("Other").Click += delegate { Close(); };
            Closing += delegate(object o, System.ComponentModel.CancelEventArgs e) { e.Cancel = busy; };
            if (go) Show("Gỡ DogCat?", "Xoá app, biểu tượng và cài đặt của DogCat khỏi máy này.", dir, "Gỡ DogCat", "Giữ lại", Work);
            else
            {
                string old = Machine.InstalledVersion(); Find<CheckBox>("Auto").IsChecked = Machine.AutoOn();
                Show(old == null ? "Cài DogCat" : old == Machine.Version ? "Cài lại DogCat" : "Cập nhật DogCat", old == null ? "Mèo hoặc chó thay cho con trỏ chuột. Bản " + Machine.Version + "." : old == Machine.Version ? "Máy đã có bản " + old + ". Cài đặt của bạn được giữ nguyên." : "Từ bản " + old + " lên " + Machine.Version + ". Cài đặt của bạn được giữ nguyên.", "Cài vào " + dir, old == null ? "Cài đặt" : old == Machine.Version ? "Cài lại" : "Cập nhật", "Huỷ", Work);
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
            bool desk = Find<CheckBox>("Desk").IsChecked == true, auto = Find<CheckBox>("Auto").IsChecked == true; bool? want = auto || Machine.AutoOn() ? auto : (bool?)null; Button m = Find<Button>("Main"), o = Find<Button>("Other");
            busy = true; m.IsEnabled = o.IsEnabled = Find<FrameworkElement>("Options").IsEnabled = false; m.Content = remove ? "Đang gỡ..." : "Đang cài...";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string bad = null;
                Thread t = new Thread(delegate() { try { if (remove) Machine.Remove(dir); else Machine.Install(dir, desk, want); } catch (Exception e) { bad = Program.Explain(e); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();      // biểu tượng tắt cần luồng STA
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    busy = false; m.IsEnabled = o.IsEnabled = Find<FrameworkElement>("Options").IsEnabled = true;
                    if (bad != null) Show(remove ? "Chưa gỡ được" : "Chưa cài được", bad, "", "Thử lại", "Đóng", Work);
                    else if (remove) Show("Đã gỡ DogCat", "Cảm ơn bạn đã nuôi mèo và chó.", "", "Đóng", "", Close);
                    else Show("Xong rồi", "Bật tắt nhanh bằng Ctrl + Alt + M. Thoát hoặc chọn con vật ở biểu tượng cạnh đồng hồ.", "Muốn gỡ: Settings, Apps, Installed apps, DogCat.", "Mở DogCat", "Đóng", OpenApp);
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
