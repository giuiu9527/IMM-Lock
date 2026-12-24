using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Screen = System.Windows.Forms.Screen;

namespace ImmLock
{
    internal sealed class Cover : UI, IDisposable
    {
        internal readonly Mode Kind;
        readonly Settings s;
        readonly Action finished;
        readonly List<Window> windows = new List<Window>();
        readonly List<Wallpaper> displays = new List<Wallpaper>();
        readonly QuietMode mute = new QuietMode();
        Window primary;
        PasswordBox password;
        TextBlock status, placeholder;
        bool closing, verifying, soundFailed;
        int failed;
        DateTime nextTry, lastEdit;
        BitmapSource wall;

        internal Cover(Settings options, Mode mode, Action end)
        {
            s = options; Kind = mode; finished = end;
        }
        internal void ShowScreens(bool changed)
        {
            if (changed) CloseWindows();
            if (Kind != Mode.Black && wall == null)
                wall = Wallpaper.Photo(s.Wallpaper, s.CustomFile, true);
            var screens = Screen.AllScreens;
            var backgrounds = new BitmapSource[screens.Length];
            for (int i = 0; i < screens.Length; i++)
                backgrounds[i] = Kind != Mode.Black && s.Wallpaper == Wallpaper.Desktop && !changed
                    ? Wallpaper.Capture(screens[i], s.Blur) : wall;
            if (!changed && Kind == Mode.Lock && s.Mute) soundFailed = !mute.Start();
            for (int i = 0; i < screens.Length; i++)
            {
                var screen = screens[i];
                var rect = screen.Bounds;
                var root = new Grid { Background = Brushes.Black };
                var win = new Window {
                    WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.Manual,
                    Topmost = true, ShowInTaskbar = false, ShowActivated = false, Content = root,
                    FontFamily = Font, Background = Brushes.Black, Title = "IMM Lock", Icon = Logo
                };
                windows.Add(win);
                var handle = new WindowInteropHelper(win).EnsureHandle();
                var dpi = HwndSource.FromHwnd(handle).CompositionTarget.TransformToDevice;
                win.Left = rect.Left / dpi.M11; win.Top = rect.Top / dpi.M22;
                win.Width = rect.Width / dpi.M11; win.Height = rect.Height / dpi.M22;
                int noCorners = 1;
                Native.DwmSetWindowAttribute(handle, 33, ref noCorners, sizeof(int));
                if (screen.Primary) primary = win;
                Layout(root, screen.Primary, win.Height, backgrounds[i]);
                win.PreviewKeyDown += OnKey;
                win.PreviewMouseDown += delegate(object sender, MouseButtonEventArgs e)
                {
                    if (Kind != Mode.Lock) { e.Handled = true; Finish(); }
                    else if (win != primary) { e.Handled = true; Focus(); }
                    else if (password != null) password.Focus();
                };
                win.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
                    if (closing) return;
                    e.Cancel = true;
                    if (Kind != Mode.Lock) win.Dispatcher.BeginInvoke(new Action(Finish));
                    else Focus();
                };
#if !TEST
                win.Show();
                if (!Native.SetWindowPos(handle, new IntPtr(-1), rect.Left, rect.Top, rect.Width, rect.Height, 0x0010))
                    throw new InvalidOperationException("显示器定位失败");
#endif
            }
            if (primary == null) throw new InvalidOperationException("找不到主显示器");
            primary.Activated += delegate { if (password != null) { password.Focus(); Tick(); } };
            primary.Deactivated += delegate {
                if (password != null && !closing) password.Clear();
            };
            Focus();
        }
        internal void Layout(Grid root, bool main, double height, BitmapSource photo)
        {
            if (Kind == Mode.Black) { root.Cursor = Cursors.None; return; }
            displays.Add(new Wallpaper(s, root, height, true, photo));
            if (Kind == Mode.Preview)
            {
                var exit = Box(B("#8011172A"), 19, Row(9, Icon("expand", 17, "#FFFFFF"), T("预览模式   ·   按 Esc 或单击退出", 14, "#FFFFFF")), B("#3EFFFFFF"));
                exit.Padding = new Thickness(17, 9, 17, 10);
                exit.HorizontalAlignment = HorizontalAlignment.Right; exit.VerticalAlignment = VerticalAlignment.Top;
                exit.Margin = new Thickness(28);
                root.Children.Add(exit);
            }
            if (!main) return;
            double scale = Math.Min(1.4, Math.Max(.8, height / 940));
            var login = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 266 * scale, 0, 0), LayoutTransform = new ScaleTransform(scale, scale) };
            var field = new Grid();
            var pill = Size(Box(B("#7314172C"), 26, field, B("#77FFFFFF")), 322, 52);
            login.Children.Add(pill);
            placeholder = T("输入解锁密码", 15, "#E6FFFFFF");
            placeholder.Margin = new Thickness(22,0,0,0);
            field.Children.Add(placeholder);
            status = T(s.Instant ? "输入正确密码即可解锁" : "按 Enter 确认", 13, "#F5FFFFFF");
            status.HorizontalAlignment = HorizontalAlignment.Center;
            status.Margin = new Thickness(0, 14, 0, 0);
            login.Children.Add(status);
            if (Kind == Mode.Lock)
            {
                password = Password();
                password.Margin = new Thickness(8, 0, 48, 0);
                password.BorderThickness = new Thickness(0);
                password.Foreground = password.CaretBrush = Brushes.White;
                password.Background = Brushes.Transparent;
                password.FontSize = 17;
                password.PasswordChanged += delegate {
                    if (closing || password == null) return;
                    lastEdit = DateTime.UtcNow;
                    int count = password.Password.Length;
                    placeholder.Visibility = count == 0 ? Visibility.Visible : Visibility.Hidden;
                    if (count > 0) status.Text = "";
                    if (s.Instant && count == s.PasswordLength) Check();
                };
                field.Children.Add(password);
            }
            var enter = Hint(Size(Btn(Icon("arrow", 21, "#FFFFFF", 2), Check, B("#36FFFFFF"), 19), 37, 37), "确认解锁");
            enter.HorizontalAlignment = HorizontalAlignment.Right;
            enter.Margin = new Thickness(0, 0, 7, 0);
            enter.Focusable = false;
            field.Children.Add(enter);
            root.Children.Add(login);
            var footer = Row(9, Icon("shield", 17, "#FFFFFF"), T("IMM Lock", 14, "#FFFFFF", true));
            footer.Opacity = .8; footer.Margin = new Thickness(32);
            footer.VerticalAlignment = VerticalAlignment.Bottom; footer.HorizontalAlignment = HorizontalAlignment.Left;
            root.Children.Add(footer);
            if (soundFailed)
            {
                var alert = T("音频设备不可用，未能静音", 14, "#FFFFFF");
                alert.HorizontalAlignment = HorizontalAlignment.Right; alert.VerticalAlignment = VerticalAlignment.Bottom;
                alert.Margin = new Thickness(32); root.Children.Add(alert);
            }
        }
        void OnKey(object sender, KeyEventArgs e)
        {
            if (Kind == Mode.Black || (Kind == Mode.Preview && e.Key == Key.Escape))
            { e.Handled = true; Finish(); return; }
            if (Kind != Mode.Lock) return;
            if (e.Key == Key.Escape) { password.Clear(); e.Handled = true; }
            if (e.Key == Key.Enter) { Check(); e.Handled = true; }
            if (e.Key == Key.Tab) { Focus(); e.Handled = true; }
        }
        async void Check()
        {
            if (Kind != Mode.Lock || password == null || verifying || DateTime.UtcNow < nextTry) return;
            var current = password;
            string input = current.Password;
            if (input.Length == 0) { current.Focus(); return; }
            verifying = true;
            current.IsEnabled = false;
            status.Text = "正在验证…";
            bool valid = false;
            try { valid = await Task.Run(delegate { return s.Verify(input); }); }
            catch (Exception) { status.Text = "验证失败，请稍后重试"; }
            finally { verifying = false; }
            if (closing || current != password) return;
            if (valid) { Finish(); return; }
            current.Clear();
            failed++;
            if (failed % 5 == 0) { nextTry = DateTime.UtcNow.AddSeconds(15); Tick(); }
            else
            {
                status.Text = "密码不正确，请重试";
                current.IsEnabled = true; current.Focus();
            }
        }
        internal void Tick()
        {
            foreach (var display in displays) display.Tick();
            if (password == null || verifying) return;
            if (primary != null && !primary.IsActive)
            { status.Text = "请先单击锁屏画面，再输入密码"; return; }
            int remaining = (int)Math.Ceiling((nextTry - DateTime.UtcNow).TotalSeconds);
            if (nextTry > DateTime.UtcNow)
            {
                password.IsEnabled = false;
                status.Text = "请在 " + remaining + " 秒后重试";
                return;
            }
            if (!password.IsEnabled) { password.IsEnabled = true; password.Focus(); }
            if ((DateTime.UtcNow - lastEdit).TotalSeconds > 12)
            {
                if (password.Password.Length > 0) password.Clear();
                status.Text = Keyboard.IsKeyToggled(Key.CapsLock) ? "大写锁定已开启" : s.Instant ? "输入正确密码即可解锁" : "按 Enter 确认";
            }
        }
        internal void Focus()
        {
            if (primary == null || closing || !primary.IsVisible) return;
            primary.Activate();
            Native.SetForegroundWindow(new WindowInteropHelper(primary).Handle);
            if (password != null) password.Focus();
        }
        void Finish() { if (!closing) finished(); }
        void CloseWindows()
        {
            closing = true;
            if (password != null) password.Clear();
            password = null; primary = null;
            foreach (var win in windows) win.Close();
            windows.Clear(); displays.Clear();
            closing = false;
        }
        public void Dispose()
        {
            mute.Dispose();
            CloseWindows();
            closing = true;
            wall = null;
        }
    }
}
