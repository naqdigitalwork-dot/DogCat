using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.Windows.Shapes.Path;

namespace MousePals
{
    class MainWindow : Window
    {
        class Tile { public Act Act; public Motion Motion; public float Still; public CatView View; public TextBlock Label; public bool Hover; public float U; }

        readonly Overlay overlay; Settings cfg; readonly FrameworkElement root;
        readonly List<Tile> tiles = new List<Tile>(); readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
        readonly List<CatView[]> sheet = new List<CatView[]>(); readonly List<CatView> detail = new List<CatView>(); Motion detailClip;
        readonly CatView mech = new CatView(); bool playing = true, sliding; float frame, speed = 1; double last; int tick;
        readonly List<RadioButton> clipButtons = new List<RadioButton>(), dirButtons = new List<RadioButton>(), coatButtons = new List<RadioButton>(), soundButtons = new List<RadioButton>();
        Border volFill; TextBlock volText; bool volDrag; string hotkeyNote = "";
        TextBlock sizeText; CheckBox yarnSwitch; TextBlock yarnTitle, markTitle, newsTitle; Button newsGo; string soundProblem = "";
        public bool ReallyClose;
        public Action<Settings> Changed; public Action Renew;

        T Find<T>(string name) where T : class { return root.FindName(name) as T; }
        static Brush B(byte r, byte g, byte b) { SolidColorBrush s = new SolidColorBrush(Color.FromRgb(r, g, b)); s.Freeze(); return s; }
        static readonly Brush Dark = B(20, 20, 20), Soft = B(69, 69, 67);

        public MainWindow(Overlay o, Settings s)
        {
            overlay = o; cfg = s;
            Title = "MousePals"; Width = 1120; Height = 900; MinWidth = 860; MinHeight = 700; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("ui.xaml")) root = (FrameworkElement)XamlReader.Load(st);
            Content = root; UseLayoutRounding = true; Background = B(214, 214, 209);
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Rect area = SystemParameters.WorkArea;
            Height = Math.Min(Height, area.Height - 20); Width = Math.Min(Width, area.Width - 20);
            Icon = BitmapFrame.Create(new Uri(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets\\app.ico")));

            BuildPlay(); BuildSheet(); BuildMech(); BuildSettings();
            string[] tabs = { "TabPlay", "TabSheet", "TabMech", "TabSet" };
            foreach (string t in tabs) Find<RadioButton>(t).Checked += delegate { ShowPage(); };
            Find<RadioButton>("TabPlay").IsChecked = true;
            CheckBox power = Find<CheckBox>("Power");
            power.Click += delegate { Update(delegate(Settings c) { c.On = power.IsChecked == true; }); };
            Refresh();
            timer.Interval = TimeSpan.FromMilliseconds(40); timer.Tick += OnTick;
            IsVisibleChanged += delegate { if (IsVisible) { last = overlay.Now; timer.Start(); } else timer.Stop(); };
            StateChanged += delegate { if (WindowState == WindowState.Minimized) timer.Stop(); else if (IsVisible) { last = overlay.Now; timer.Start(); } };
            Loaded += delegate { ApplyScale(); };
        }

        public void SetHotkeyNote(string s) { hotkeyNote = s; Refresh(); }

        protected override void OnClosing(CancelEventArgs e) { if (!ReallyClose) { e.Cancel = true; Hide(); } base.OnClosing(e); }

        void Update(Action<Settings> change)
        {
            Settings c = cfg.Copy(); change(c); c.Fix(); if (Changed != null) Changed(c);
        }

        // Gọi khi cài đặt đổi, kể cả từ khay hệ thống hay phím tắt.
        public void Apply(Settings s)
        {
            bool coat = s.Coat != cfg.Coat, scale = s.FontScale != cfg.FontScale; cfg = s;
            if (scale) ApplyScale();
            Refresh();
            if (coat) { foreach (Tile t in tiles) t.View.Redraw(); SheetStill(); BuildDetail(); }
        }

        void ApplyScale()
        {
            double k = cfg.FontScale / 100.0; CatView.TextScale = k;
            root.LayoutTransform = k == 1 ? null : new ScaleTransform(k, k);
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate { foreach (Tile t in tiles) t.View.Redraw(); SheetStill(); BuildDetail(); }));
        }

        void Refresh()
        {
            Find<CheckBox>("Power").IsChecked = cfg.On;
            Find<TextBlock>("PowerText").Text = Pets.Name(cfg.Coat) + (cfg.On ? " đang bật" : " đang tắt");
            Find<ToggleButton>("YarnBtn").IsChecked = cfg.Yarn; Find<ToggleButton>("YarnBtn").Content = (cfg.Yarn ? "Cất " : "Thả ") + Pets.Toy(cfg.Coat, false);
            if (yarnSwitch != null) { yarnSwitch.IsChecked = cfg.Yarn; yarnTitle.Text = Pets.Toy(cfg.Coat, true) + " trên màn hình"; markTitle.Text = Pets.Mark(cfg.Coat); }
            foreach (RadioButton r in coatButtons) r.IsChecked = (int)r.Tag == (int)cfg.Coat;
            foreach (RadioButton r in soundButtons) r.IsChecked = (int)r.Tag == cfg.Sound;
            if (Find<Image>("Logo").Source == null) using (Surface f = Fx.Logo(104)) Find<Image>("Logo").Source = ToBitmap(f);
            Tile last = tiles[tiles.Count - 1]; last.View.Coat = Next(cfg.Coat); last.Label.Text = Pets.Name(last.View.Coat);
            for (int i = 0; i < tiles.Count - 1; i++) tiles[i].View.Coat = cfg.Coat;
            string problem = !string.IsNullOrEmpty(overlay.Status) ? overlay.Status : (cfg.Sound > 0 ? Sound.Problem : "");
            Find<TextBlock>("Status").Text = !string.IsNullOrEmpty(problem) ? problem : hotkeyNote;
        }

        static Coat Next(Coat c) { return (Coat)(((int)c + 1) % Pets.Count); }

        public ResourceDictionary Looks { get { return root.Resources; } }

        public static unsafe BitmapSource ToBitmap(Surface s)
        {
            BitmapSource b = BitmapSource.Create(s.W, s.H, 96, 96, PixelFormats.Pbgra32, null, (IntPtr)s.Px, s.W * s.H * 4, s.W * 4);
            b.Freeze(); return b;
        }

        void ShowPage()
        {
            string[,] map = { { "TabPlay", "PagePlay" }, { "TabSheet", "PageSheet" }, { "TabMech", "PageMech" }, { "TabSet", "PageSet" } };
            for (int i = 0; i < 4; i++) Find<UIElement>(map[i, 1]).Visibility = Find<RadioButton>(map[i, 0]).IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        }
        bool On(string page) { return Find<UIElement>(page).Visibility == Visibility.Visible; }
        public void OpenTab(int i) { Find<RadioButton>(new string[] { "TabPlay", "TabSheet", "TabMech", "TabSet" }[i]).IsChecked = true; }

        // ---- Sân chơi ----
        void AddTile(Act act, string name, Motion clip, float still)
        {
            Tile t = new Tile(); t.Act = act; t.Motion = clip; t.Still = t.U = still;
            t.View = new CatView(); t.View.Motion = clip; t.View.U = still; t.View.Unit = clip == Motion.Meow ? 37 : 42; t.View.Height = 104; t.View.GroundFromBottom = 0.17f;
            t.Label = new TextBlock(); t.Label.Text = name; t.Label.FontSize = 17; t.Label.TextAlignment = TextAlignment.Center; t.Label.Margin = new Thickness(0, 2, 0, 6);
            StackPanel p = new StackPanel(); p.Children.Add(t.View); p.Children.Add(t.Label);
            Border b = new Border(); b.Child = p; b.Background = Brushes.Transparent; b.CornerRadius = new CornerRadius(16); b.ToolTip = act == Act.None ? "Đổi sang con này" : "Bấm để xem làm thử";
            b.MouseEnter += delegate { t.Hover = true; b.Background = B(224, 224, 219); };
            b.MouseLeave += delegate { t.Hover = false; b.Background = Brushes.Transparent; };
            b.MouseLeftButtonUp += delegate
            {
                if (act == Act.None) Update(delegate(Settings c) { c.Coat = Next(c.Coat); });
                else overlay.Do(delegate(CatActor a) { a.Demo(act); });
            };
            tiles.Add(t); Find<UniformGrid>("Tiles").Children.Add(b);
        }

        void BuildPlay()
        {
            AddTile(Act.Move, "Di chuyển", Motion.Walk, 0.30f); AddTile(Act.LeftClick, "Bấm trái", Motion.LeftPaw, 0.40f); AddTile(Act.RightClick, "Bấm phải", Motion.RightPaw, 0.15f);
            AddTile(Act.MiddleClick, "Bấm giữa", Motion.BothPaws, 0.17f); AddTile(Act.Drag, "Giữ và kéo", Motion.Stretch, 0.30f); AddTile(Act.Load, "Máy bận", Motion.Loading, 0.10f);
            AddTile(Act.Scroll, "Cuộn", Motion.Roll, 0.02f); AddTile(Act.Volume, "Âm lượng", Motion.Meow, 0.40f); AddTile(Act.ShakeGentle, "Lắc nhẹ", Motion.PurrTurn, 0.14f);
            AddTile(Act.ShakeHard, "Lắc mạnh", Motion.SpinFall, 0.62f); AddTile(Act.Rest, "Nghỉ", Motion.Sleep, 0.30f); AddTile(Act.None, "Mèo cam", Motion.Idle, 0.20f);

            Border vol = Find<Border>("VolBox"); Grid g = new Grid(); vol.Child = g;
            volFill = new Border(); volFill.Background = B(232, 181, 58); volFill.VerticalAlignment = VerticalAlignment.Bottom; volFill.CornerRadius = new CornerRadius(25);
            volText = new TextBlock(); volText.VerticalAlignment = VerticalAlignment.Bottom; volText.HorizontalAlignment = HorizontalAlignment.Center; volText.Margin = new Thickness(0, 0, 0, 13); volText.FontSize = 17; volText.FontWeight = FontWeights.SemiBold; volText.IsHitTestVisible = false;
            g.Children.Add(volFill); g.Children.Add(volText);
            Action<MouseEventArgs> set = delegate(MouseEventArgs e) { double v = 1 - e.GetPosition(vol).Y / vol.ActualHeight; Volume.Set((float)v); };
            vol.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (Volume.Level < 0) return; volDrag = true; vol.CaptureMouse(); set(e); };
            vol.MouseMove += delegate(object s, MouseEventArgs e) { if (volDrag) set(e); };
            vol.MouseLeftButtonUp += delegate { volDrag = false; vol.ReleaseMouseCapture(); };

            Canvas desk = Find<Canvas>("Desk"); Border card = FileCard(); desk.Children.Add(card);
            bool placed = false; Point grab = new Point(); bool drag = false;
            desk.SizeChanged += delegate
            {
                double x = placed ? Canvas.GetLeft(card) : desk.ActualWidth - 112;
                Canvas.SetLeft(card, Math.Max(0, Math.Min(desk.ActualWidth - 110, x))); if (!placed) Canvas.SetTop(card, 4); placed = true;
            };
            card.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { drag = true; grab = e.GetPosition(card); card.CaptureMouse(); card.Background = B(216, 216, 211); };
            card.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!drag) return; Point q = e.GetPosition(desk);
                Canvas.SetLeft(card, Math.Max(0, Math.Min(desk.ActualWidth - card.ActualWidth, q.X - grab.X))); Canvas.SetTop(card, Math.Max(0, Math.Min(desk.ActualHeight - card.ActualHeight, q.Y - grab.Y)));
            };
            card.MouseLeftButtonUp += delegate { drag = false; card.ReleaseMouseCapture(); card.Background = Brushes.Transparent; };

            Find<ToggleButton>("YarnBtn").Click += delegate { ToggleYarn(!cfg.Yarn); };
            Find<Button>("BusyBtn").Click += delegate { overlay.Do(delegate(CatActor a) { a.Demo(Act.Load); }); };
        }

        void ToggleYarn(bool on)
        {
            if (on && On("PagePlay")) { FrameworkElement st = Find<FrameworkElement>("Stage"); Point p = st.PointToScreen(new Point(st.ActualWidth * 0.62, st.ActualHeight * 0.72)); overlay.PlaceYarn((float)p.X, (float)p.Y); }
            Update(delegate(Settings c) { c.Yarn = on; });
        }

        static Border FileCard()
        {
            StackPanel p = new StackPanel(); p.IsHitTestVisible = false;
            Grid icon = new Grid(); icon.Width = 50; icon.Height = 62;
            Path page = new Path(); page.Data = Geometry.Parse("M4,1 L34,1 L49,16 L49,58 Q49,61 46,61 L4,61 Q1,61 1,58 L1,4 Q1,1 4,1 Z M34,1 L34,16 L49,16"); page.Fill = Brushes.White; page.Stroke = B(150, 150, 146); page.StrokeThickness = 1.5;
            Path lines = new Path(); lines.Data = Geometry.Parse("M10,26 L40,26 M10,33 L40,33 M10,40 L30,40"); lines.Stroke = B(170, 170, 166); lines.StrokeThickness = 2;
            icon.Children.Add(page); icon.Children.Add(lines);
            TextBlock t = new TextBlock(); t.Text = "meo.txt"; t.TextAlignment = TextAlignment.Center; t.Margin = new Thickness(0, 6, 0, 0); t.FontSize = 16;
            p.Children.Add(icon); p.Children.Add(t);
            Border b = new Border(); b.Child = p; b.Padding = new Thickness(18, 10, 18, 8); b.CornerRadius = new CornerRadius(12); b.Background = Brushes.Transparent; return b;
        }

        // ---- Khung hình ----
        static readonly float[] Shown = { 0.06f, 0.32f, 0.56f, 0.80f };
        void BuildSheet()
        {
            UniformGrid grid = Find<UniformGrid>("SheetGrid");
            foreach (ClipInfo info in Clips.All)
            {
                ClipInfo ci = info; CatView[] v = new CatView[4]; UniformGrid row = new UniformGrid(); row.Columns = 4; row.Rows = 1;
                for (int i = 0; i < 4; i++) { v[i] = new CatView(); v[i].Motion = ci.Id; v[i].U = Shown[i]; v[i].Unit = 38; v[i].Height = 100; v[i].GroundFromBottom = 0.19f; row.Children.Add(v[i]); }
                TextBlock t = new TextBlock(); t.Text = ci.Name + "  "; t.FontWeight = FontWeights.SemiBold; t.FontSize = 18; t.Margin = new Thickness(14, 8, 0, 0);
                System.Windows.Documents.Run n = new System.Windows.Documents.Run(ci.Frames + " khung"); n.FontWeight = FontWeights.Normal; n.FontSize = 16; n.Foreground = Soft; t.Inlines.Add(n);
                StackPanel p = new StackPanel(); p.Children.Add(t); p.Children.Add(row);
                Border b = new Border(); b.Child = p; b.CornerRadius = new CornerRadius(16); b.Background = Brushes.Transparent; b.Margin = new Thickness(2);
                b.MouseEnter += delegate { b.Background = B(222, 222, 217); }; b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
                b.MouseLeftButtonUp += delegate { OpenDetail(ci.Id); };
                sheet.Add(v); grid.Children.Add(b);
            }
            Find<Button>("SheetBack").Click += delegate { Find<UIElement>("SheetOne").Visibility = Visibility.Collapsed; Find<UIElement>("SheetAll").Visibility = Visibility.Visible; detail.Clear(); Find<WrapPanel>("SheetFrames").Children.Clear(); };
        }

        void SheetStill() { foreach (CatView[] v in sheet) foreach (CatView c in v) { c.Coat = cfg.Coat; c.Redraw(); } mech.Coat = cfg.Coat; mech.Redraw(); }

        public void OpenDetail(Motion c)
        {
            detailClip = c; Find<UIElement>("SheetAll").Visibility = Visibility.Collapsed; Find<UIElement>("SheetOne").Visibility = Visibility.Visible;
            ClipInfo info = Clips.Info(c); Find<TextBlock>("SheetTitle").Text = info.Name;
            WrapPanel w = Find<WrapPanel>("SheetFrames"); w.Children.Clear(); detail.Clear();
            for (int i = 0; i < info.Frames; i++)
            {
                CatView v = new CatView(); v.Motion = c; v.U = i / (float)info.Frames; v.Unit = 56; v.Width = 172; v.Height = 142; v.Coat = cfg.Coat; v.GroundFromBottom = 0.18f;
                TextBlock t = new TextBlock(); t.Text = (i + 1).ToString(); t.FontSize = 16; t.Foreground = Soft; t.TextAlignment = TextAlignment.Center;
                StackPanel p = new StackPanel(); p.Children.Add(v); p.Children.Add(t); w.Children.Add(p); detail.Add(v);
            }
        }
        void BuildDetail() { if (detail.Count > 0) OpenDetail(detailClip); }

        // ---- Cơ chế ----
        void BuildMech()
        {
            mech.Motion = Motion.Walk; mech.Unit = 150; mech.Disc = true; mech.GroundFromBottom = 0.19f; mech.Heading = 2.356f; Find<Border>("MechHost").Child = mech;
            mech.SizeChanged += delegate { mech.Unit = (float)Math.Max(70, Math.Min(170, mech.ActualHeight / 2.75)); };
            WrapPanel w = Find<WrapPanel>("MechClips"); Style pill = (Style)root.FindResource("Pill"), round = (Style)root.FindResource("Round");
            foreach (ClipInfo info in Clips.All)
            {
                ClipInfo ci = info; RadioButton r = new RadioButton(); r.Style = pill; r.Content = ci.Name; r.GroupName = "clip"; r.Margin = new Thickness(0, 0, 8, 8); r.Padding = new Thickness(18, 0, 18, 0);
                r.Checked += delegate { mech.Motion = ci.Id; frame = 0; Slider sl = Find<Slider>("MechSlide"); sliding = true; sl.Maximum = ci.Frames - 1; sl.Value = 0; sliding = false; mech.Redraw(); FrameText(); };
                clipButtons.Add(r); w.Children.Add(r);
            }
            // Ô giữa để trống; góc tính theo hướng nhìn trên màn hình.
            int[] order = { 5, 6, 7, 4, -1, 0, 3, 2, 1 };
            foreach (int d in order)
            {
                UniformGrid u = Find<UniformGrid>("MechDirs");
                if (d < 0) { Ellipse e = new Ellipse(); e.Width = e.Height = 10; e.Fill = B(175, 175, 170); u.Children.Add(e); continue; }
                float a = d * M.Pi / 4; RadioButton r = new RadioButton(); r.Style = round; r.GroupName = "dir"; r.Content = Arrow("M0,8 L16,8 M9,1 L16,8 L9,15", d * 45);
                r.Checked += delegate { mech.Heading = a; mech.Redraw(); };
                dirButtons.Add(r); u.Children.Add(r); if (d == 3) r.IsChecked = true;
            }
            Button prev = Find<Button>("MechPrev"), next = Find<Button>("MechNext"), play = Find<Button>("MechPlay"); Slider s = Find<Slider>("MechSlide");
            prev.Content = Arrow("M10,1 L3,8 L10,15", 0); next.Content = Arrow("M5,1 L12,8 L5,15", 0); PlayIcon();
            prev.Click += delegate { Jump(-1); }; next.Click += delegate { Jump(1); }; play.Click += delegate { playing = !playing; PlayIcon(); };
            s.ValueChanged += delegate { if (sliding) return; playing = false; PlayIcon(); frame = (float)Math.Round(s.Value); MechFrame(); };
            Find<RadioButton>("Sp25").Checked += delegate { speed = 0.25f; }; Find<RadioButton>("Sp50").Checked += delegate { speed = 0.5f; }; Find<RadioButton>("Sp100").Checked += delegate { speed = 1; };
            ToggleButton bones = Find<ToggleButton>("MechBones"); bones.Click += delegate { mech.Bones = bones.IsChecked == true; mech.Redraw(); };
            clipButtons[(int)Motion.Walk].IsChecked = true;
        }

        public void MechDemo(Motion c, float f, bool bones, int dir) { clipButtons[(int)c].IsChecked = true; playing = false; PlayIcon(); frame = f; mech.Bones = bones; Find<ToggleButton>("MechBones").IsChecked = bones; mech.Heading = dir * M.Pi / 4; MechFrame(); }

        static Path Arrow(string data, double deg)
        {
            Path p = new Path(); p.Data = Geometry.Parse(data); p.Stroke = Dark; p.StrokeThickness = 2.6; p.StrokeStartLineCap = p.StrokeEndLineCap = PenLineCap.Round; p.StrokeLineJoin = PenLineJoin.Round; p.Width = 17; p.Height = 17;
            if (deg != 0) p.RenderTransform = new RotateTransform(deg, 8, 8); return p;
        }
        void PlayIcon()
        {
            Path p = new Path(); p.Fill = Dark; p.Data = Geometry.Parse(playing ? "M1,0 L6,0 L6,16 L1,16 Z M10,0 L15,0 L15,16 L10,16 Z" : "M2,0 L16,8 L2,16 Z"); Find<Button>("MechPlay").Content = p;
        }
        void Jump(int d) { playing = false; PlayIcon(); int n = Clips.Info(mech.Motion).Frames; frame = ((int)frame + d + n) % n; MechFrame(); }
        void FrameText() { Find<TextBlock>("MechFrame").Text = "Khung " + ((int)frame + 1) + " / " + Clips.Info(mech.Motion).Frames; }
        void MechFrame() { mech.U = frame / Clips.Info(mech.Motion).Frames; mech.Redraw(); sliding = true; Find<Slider>("MechSlide").Value = (int)frame; sliding = false; FrameText(); }

        // ---- Cài đặt ----
        TextBlock Row(string title, string note, FrameworkElement control)
        {
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 0, 0, 0); d.MinHeight = 74;
            DockPanel.SetDock(control, Dock.Right); control.VerticalAlignment = VerticalAlignment.Center; control.Margin = new Thickness(24, 0, 0, 0); d.Children.Add(control);
            StackPanel p = new StackPanel(); p.VerticalAlignment = VerticalAlignment.Center; p.Margin = new Thickness(0, 10, 0, 10);
            TextBlock a = new TextBlock(); a.Text = title; a.FontSize = 18; a.FontWeight = FontWeights.SemiBold; p.Children.Add(a);
            if (note != null) { TextBlock b = new TextBlock(); b.Text = note; b.FontSize = 16; b.Foreground = Soft; b.TextWrapping = TextWrapping.Wrap; b.Margin = new Thickness(0, 2, 0, 0); p.Children.Add(b); }
            d.Children.Add(p);
            Border line = new Border(); line.BorderBrush = B(208, 208, 203); line.BorderThickness = new Thickness(0, 0, 0, 1); line.Child = d; Find<StackPanel>("SetList").Children.Add(line);
            return a;
        }

        CheckBox Switch(bool on, Action<bool> act)
        {
            CheckBox c = new CheckBox(); c.Style = (Style)root.FindResource("Switch"); c.IsChecked = on; c.Click += delegate { act(c.IsChecked == true); }; return c;
        }

        StackPanel Choice(string group, string[] names, object[] values, object now, Action<object> act, List<RadioButton> keep)
        {
            StackPanel p = new StackPanel(); p.Orientation = Orientation.Horizontal;
            for (int i = 0; i < names.Length; i++)
            {
                object v = values[i]; RadioButton r = new RadioButton(); r.Style = (Style)root.FindResource("Pill"); r.Content = names[i]; r.GroupName = group; r.Tag = v; r.Margin = new Thickness(8, 0, 0, 0); r.IsChecked = v.Equals(now);
                r.Click += delegate { act(v); }; p.Children.Add(r); if (keep != null) keep.Add(r);
            }
            return p;
        }

        void BuildSettings()
        {
            string[] pets = new string[Pets.Count]; object[] ids = new object[Pets.Count]; for (int i = 0; i < Pets.Count; i++) { pets[i] = Pets.Name((Coat)i); ids[i] = i; }
            Row("Con vật", null, Choice("coat", pets, ids, (int)cfg.Coat, delegate(object v) { Update(delegate(Settings c) { c.Coat = (Coat)(int)v; }); }, coatButtons));

            StackPanel size = new StackPanel(); size.Orientation = Orientation.Horizontal;
            Slider s = new Slider(); s.Style = (Style)root.FindResource("Line"); s.Width = 260; s.Minimum = 36; s.Maximum = 112; s.Value = cfg.Size; s.SmallChange = 2; s.LargeChange = 8;
            sizeText = new TextBlock(); sizeText.Width = 64; sizeText.TextAlignment = TextAlignment.Right; sizeText.VerticalAlignment = VerticalAlignment.Center; sizeText.Text = cfg.Size * 100 / Settings.DefaultSize + "%";
            s.ValueChanged += delegate { int v = (int)Math.Round(s.Value); sizeText.Text = v * 100 / Settings.DefaultSize + "%"; if (v != cfg.Size) Update(delegate(Settings c) { c.Size = v; }); };
            size.Children.Add(s); size.Children.Add(sizeText); Row("Cỡ con vật", null, size);

            Row("Vị trí điểm trỏ", "Dưới chân: giống video. Trước mũi: chó ngậm xương, mèo dí mũi vào chấm vàng.", Choice("hot", new string[] { "Dưới chân", "Trước mũi", "Trên đầu" }, new object[] { Stand.Feet, Stand.Side, Stand.Head }, cfg.Place, delegate(object v) { Update(delegate(Settings c) { c.Place = (int)v; }); }, null));
            Row("Ẩn mũi tên Windows", "Tắt mục này thì mũi tên vẫn còn, con vật đi kèm bên cạnh.", Switch(cfg.HideArrow, delegate(bool v) { Update(delegate(Settings c) { c.HideArrow = v; }); }));
            Row("Có mặt trong video quay", "Nên quay bằng Snipping Tool: Xbox Game Bar chỉ ghi được cử động trên cửa sổ MousePals. Cần bật mục Ẩn mũi tên Windows.", Switch(cfg.InVideo, delegate(bool v) { Update(delegate(Settings c) { c.InVideo = v; }); }));
            Row("Tiếng kêu", "Khi đổi âm lượng, lắc nhẹ, lắc mạnh và lúc thức dậy.", Choice("sound", new string[] { "Tắt", "Nhỏ", "Vừa", "To" }, new object[] { 0, 1, 2, 3 }, cfg.Sound, delegate(object v) { Update(delegate(Settings c) { c.Sound = (int)v; }); Sound.Play(Synth.For(Cue.Meow, Pets.IsDog(cfg.Coat)), (int)v, 1); }, soundButtons));
            markTitle = Row(Pets.Mark(cfg.Coat), "Cho biết chính xác chỗ sẽ bấm khi mũi tên đã ẩn. Ở vị trí Trước mũi thì luôn hiện.", Switch(cfg.ShowDot, delegate(bool v) { Update(delegate(Settings c) { c.ShowDot = v; }); }));
            Row("Ngủ sau", "Khi không đụng tới chuột.", Choice("rest", new string[] { "10 giây", "20 giây", "1 phút", "5 phút" }, new object[] { 10, 20, 60, 300 }, cfg.RestAfter, delegate(object v) { Update(delegate(Settings c) { c.RestAfter = (int)v; }); }, null));
            yarnSwitch = Switch(cfg.Yarn, delegate(bool v) { ToggleYarn(v); }); yarnTitle = Row(Pets.Toy(cfg.Coat, true) + " trên màn hình", "Mèo có cuộn len, chó có khúc xương. Cầm kéo được, bấm một cái thì văng đi.", yarnSwitch);
            Row("Tự ẩn khi toàn màn hình", "Trả lại mũi tên thường lúc chơi game, xem phim hoặc trình chiếu.", Switch(cfg.HideFull, delegate(bool v) { Update(delegate(Settings c) { c.HideFull = v; }); }));
            CheckBox auto = null;
            auto = Switch(Autostart.Enabled, delegate(bool v)
            {
                try { Autostart.Enabled = v; } catch (Exception e) { Log.Write("Khởi động cùng Windows: " + e.Message); MessageBox.Show(this, "Không ghi được cài đặt khởi động: " + e.Message, "MousePals"); }
                auto.IsChecked = Autostart.Enabled;
            });
            Row("Khởi động cùng Windows", "Chạy ngầm, cửa sổ này không hiện lên.", auto);
            Row("Cỡ chữ của cửa sổ này", null, Choice("font", new string[] { "100%", "115%", "130%" }, new object[] { 100, 115, 130 }, cfg.FontScale, delegate(object v) { Update(delegate(Settings c) { c.FontScale = (int)v; }); }, null));
            Row("Tự xem có bản mới", "Lúc mở app và mỗi ngày một lần, MousePals hỏi GitHub số phiên bản mới nhất. Không tự cài, bạn bấm Cập nhật thì mới tải.", Switch(cfg.AskUpdate, delegate(bool v) { Update(delegate(Settings c) { c.AskUpdate = v; }); }));
            newsGo = new Button(); newsGo.Name = "NewsGo"; newsGo.Style = (Style)root.FindResource("Pill"); newsGo.MinWidth = 120; newsGo.Click += delegate { Renew(); }; newsTitle = Row("", "", newsGo);
        }

        public void ShowUpdate(UpdateDesk d)
        {
            newsTitle.Text = d.Head; ((TextBlock)((StackPanel)newsTitle.Parent).Children[1]).Text = d.Note + (d.Stage == UpdateStage.Found ? ". Cài đặt của bạn được giữ nguyên." : "");
            newsGo.Content = d.Button; newsGo.IsEnabled = !d.Busy; newsGo.SetResourceReference(BackgroundProperty, d.New != null ? "Accent" : "Paper"); newsGo.FontWeight = d.New != null ? FontWeights.SemiBold : FontWeights.Normal;
        }
        public void ScrollSettings() { Find<ScrollViewer>("PageSet").ScrollToEnd(); }

        // ---- Nhịp vẽ ----
        void OnTick(object o, EventArgs e)
        {
            double now = overlay.Now; float dt = (float)Math.Min(0.2, now - last); last = now; tick++;
            if (On("PagePlay"))
            {
                float v = Volume.Level; Border box = Find<Border>("VolBox");
                volFill.Height = v < 0 ? 0 : Math.Max(50, box.ActualHeight * v); volText.Text = v < 0 ? "–" : ((int)Math.Round(v * 100)).ToString();
                Act act = (Act)overlay.Active;
                foreach (Tile t in tiles)
                {
                    bool on = t.Act != Act.None && t.Act == act, run = on || t.Hover;
                    float spot = M.Clamp(t.View.SpotAlpha + (on ? dt * 9 : -dt * 5), 0, 1), u = run ? M.Frac(t.U + dt / Clips.Info(t.Motion).Seconds) : t.Still;
                    if (spot == t.View.SpotAlpha && u == t.U) continue;
                    t.U = u; t.View.U = u; t.View.SpotAlpha = spot; t.Label.FontWeight = on ? FontWeights.Bold : FontWeights.Normal; t.View.Redraw();
                }
            }
            else if (On("PageSheet") && tick % 4 == 0)
            {
                if (detail.Count > 0) { int n = tick / 4 % detail.Count; Spot(detail[(n + detail.Count - 1) % detail.Count], 0); Spot(detail[n], 1); }
                else foreach (CatView[] v in sheet) { int n = tick / 8 % 4; for (int i = 0; i < 4; i++) Spot(v[i], i == n ? 1 : 0); }
            }
            else if (On("PageMech") && playing)
            {
                int n = Clips.Info(mech.Motion).Frames; frame += dt * Clips.Fps * speed; while (frame >= n) frame -= n; MechFrame();
            }
            if (tick % 25 == 0 && (!string.IsNullOrEmpty(overlay.Status) || Sound.Problem != soundProblem)) { soundProblem = Sound.Problem; Refresh(); }
        }
        static void Spot(CatView v, float a) { if (v.SpotAlpha == a) return; v.SpotAlpha = a; v.Redraw(); }
    }
}
