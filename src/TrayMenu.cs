using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;

namespace MousePals
{
    // Bảng bật ra khi bấm phải vào biểu tượng cạnh đồng hồ. Bấm ra ngoài hoặc Esc thì đóng.
    // Cửa sổ không trong suốt để chữ giữ được ClearType; góc tròn và bóng do Windows 11 vẽ, Windows 10 thì góc vuông.
    sealed class TrayMenu : Window
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int value, int size);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        const int Corner = 33, Cloak = 13; const uint MoveOnly = 0x0001 | 0x0004 | 0x0010;      // giữ cỡ, giữ thứ tự, không giành focus

        readonly FrameworkElement root; readonly RadioButton[] pets = new RadioButton[Pets.Count]; readonly IntPtr handle;
        Settings cfg; DateTime closed = DateTime.MinValue; bool stay; int level = 2;      // mức tiếng dùng khi bật lại
        public Action<Settings> Changed; public Action OpenApp, Leave, Renew; System.Drawing.Point spot;

        T Find<T>(string name) where T : class { return root.FindName(name) as T; }

        public TrayMenu(ResourceDictionary looks)
        {
            Resources = looks; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual; Title = "MousePals"; UseLayoutRounding = true; Background = new SolidColorBrush(Color.FromRgb(234, 234, 232));
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("tray.xaml")) root = (FrameworkElement)XamlReader.Load(s);
            Content = root;
            for (int i = 0; i < pets.Length; i++)
            {
                Coat pet = (Coat)i; StackPanel p = new StackPanel(); Image face = new Image(); face.Width = face.Height = 46; RenderOptions.SetBitmapScalingMode(face, BitmapScalingMode.HighQuality);
                using (Surface f = Fx.Face(92, pet)) face.Source = MainWindow.ToBitmap(f);
                TextBlock name = new TextBlock(); name.Text = Pets.Name(pet); name.HorizontalAlignment = HorizontalAlignment.Center; name.Margin = new Thickness(0, 4, 0, 0);
                p.Children.Add(face); p.Children.Add(name);
                RadioButton r = new RadioButton(); r.Style = (Style)root.Resources["Pet"]; r.Content = p; r.Click += delegate { Update(delegate(Settings c) { c.Coat = pet; }); };
                pets[i] = r; Find<Panel>("PetRow").Children.Add(r);
            }
            Find<CheckBox>("Power").Click += delegate { Update(delegate(Settings c) { c.On = !c.On; }); };
            Find<CheckBox>("Toy").Click += delegate { Update(delegate(Settings c) { c.Yarn = !c.Yarn; }); };
            Find<CheckBox>("Voice").Click += delegate { Update(delegate(Settings c) { c.Sound = c.Sound > 0 ? 0 : level; }); };
            Find<Button>("NewsGo").Click += delegate { Renew(); };
            Find<Button>("Open").Click += delegate { Shut(); OpenApp(); };
            Find<Button>("Leave").Click += delegate { Shut(); Leave(); };
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) { Shut(); e.Handled = true; } };
            Deactivated += delegate { if (!stay) Shut(); };
            handle = new WindowInteropHelper(this).EnsureHandle(); int round = 2; DwmSetWindowAttribute(handle, Corner, ref round, 4);
        }

        void Update(Action<Settings> change) { Settings c = cfg.Copy(); change(c); c.Fix(); Changed(c); }

        void Shut() { if (!IsVisible) return; closed = DateTime.UtcNow; Hide(); }

        public void Sync(Settings c)
        {
            bool first = cfg == null, coat = first || c.Coat != cfg.Coat; cfg = c; if (c.Sound > 0) level = c.Sound;
            if (coat) using (Surface f = Fx.Face(104, c.Coat)) Find<Image>("Face").Source = MainWindow.ToBitmap(f);
            for (int i = 0; i < pets.Length; i++) pets[i].IsChecked = i == (int)c.Coat;
            Find<TextBlock>("Who").Text = Pets.Name(c.Coat); Find<TextBlock>("State").Text = c.On ? "Đang bật" : "Đang tắt"; Find<CheckBox>("Power").IsChecked = c.On;
            Find<CheckBox>("Toy").Content = Pets.Toy(c.Coat, true); Find<CheckBox>("Toy").IsChecked = c.Yarn; Find<CheckBox>("Voice").IsChecked = c.Sound > 0;
            double k = c.FontScale / 100.0; root.LayoutTransform = k == 1 ? null : new ScaleTransform(k, k);
        }

        // Khung đen chỉ hiện khi có bản mới. Chữ đổi làm bảng cao thấp khác đi, nên đang mở thì xếp lại chỗ.
        public void ShowUpdate(UpdateDesk d)
        {
            Find<FrameworkElement>("News").Visibility = d.New != null ? Visibility.Visible : Visibility.Collapsed; Find<TextBlock>("NewsHead").Text = d.Head; Find<TextBlock>("NewsNote").Text = d.Note;
            Button go = Find<Button>("NewsGo"); go.Content = d.Button; go.Visibility = d.Busy ? Visibility.Collapsed : Visibility.Visible; if (IsVisible) { UpdateLayout(); Settle(); }
        }

        void Settle()
        {
            Native.RECT r; Native.GetWindowRect(handle, out r); System.Drawing.Point p = Spot(spot, r.Right - r.Left, r.Bottom - r.Top, System.Windows.Forms.Screen.FromPoint(spot).WorkingArea);
            SetWindowPos(handle, IntPtr.Zero, p.X, p.Y, 0, 0, MoveOnly);
        }

        // Bấm vào biểu tượng khi bảng đang mở: bảng đã tự đóng ngay trước đó, nên không mở lại.
        public void Toggle(System.Drawing.Point at) { if ((DateTime.UtcNow - closed).TotalMilliseconds > 300) Popup(at, false); }

        // at: toạ độ pixel thật của chuột. Bảng nằm sát thanh tác vụ, không tràn khỏi vùng làm việc của màn hình đó.
        public void Popup(System.Drawing.Point at, bool forTest)
        {
            stay = forTest; spot = at; int hide = 1, show = 0; DwmSetWindowAttribute(handle, Cloak, ref hide, 4);
            try
            {
                SetWindowPos(handle, IntPtr.Zero, at.X, at.Y, 0, 0, MoveOnly); Show(); UpdateLayout();      // sang đúng màn hình trước để có đúng cỡ theo DPI
                Settle();
            }
            finally { DwmSetWindowAttribute(handle, Cloak, ref show, 4); }
            if (!forTest) { SetForegroundWindow(handle); Activate(); }
        }

        public static System.Drawing.Point Spot(System.Drawing.Point at, int w, int h, System.Drawing.Rectangle area)
        {
            const int Gap = 12; int x = at.X - w / 2, y = at.Y - h - Gap;
            return new System.Drawing.Point(Math.Max(area.Left + Gap, Math.Min(area.Right - w - Gap, x)), Math.Max(area.Top + Gap, Math.Min(area.Bottom - h - Gap, y)));
        }

        // Bấm hộ một nút, dùng khi chụp thử.
        public void Press(string name) { FrameworkElement b = name.StartsWith("Pet") ? pets[int.Parse(name.Substring(3))] : Find<FrameworkElement>(name); b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, b)); }
        public void Done() { stay = false; Shut(); }
    }
}
