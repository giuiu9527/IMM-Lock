using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("IMM Lock")]
[assembly: AssemblyProduct("IMM Lock")]
[assembly: AssemblyDescription("IMM Lock 桌面锁屏")]
#if VERIFY_RELEASE
[assembly: AssemblyVersion("0.0.0.0")]
#else
[assembly: AssemblyVersion("1.1.0.0")]
#endif

namespace ImmLock
{
    enum Mode { Lock, Black, Preview }

    internal sealed partial class Shell : UI
    {
        static readonly uint Wake = Native.RegisterWindowMessage("IMMLock.7B1B13CD.Show");
        readonly Settings s;
        readonly Window window;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        readonly DispatcherTimer saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        readonly DispatcherTimer toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        readonly bool[] registered = new bool[3];
        readonly Grid scene = new Grid { Width = 1024, Height = 720 };
        Grid main, page, modal;
        Border toast;
        TextBlock notice;
        Wallpaper preview;
        Cover cover;
        Forms.NotifyIcon tray;
        System.Drawing.Icon trayIcon;
        IntPtr handle;
        int current;
        bool ending, busy, sessionLocked, wasVisible = false, dialogOpen, idleTriggered;
        DateTime lastSchedule;
        Action<KeyEventArgs> captureKey;
        Action closeModal;
        const int HotkeyBase = 0x3510;

        [STAThread]
        static int Main(string[] args)
        {
#if VERIFY_RELEASE
            try
            {
                var token = CancellationToken.None;
                var latest = Releases.Latest(token).GetAwaiter().GetResult();
                Console.WriteLine("Latest release: " + latest);
                var package = Releases.Download(latest, token).GetAwaiter().GetResult();
                Releases.Install(package);
                Console.WriteLine("Verified release signature, version and executable replacement.");
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
#else
            try
            {
#if !TEST
                bool first;
                using (var mutex = new Mutex(true, @"Local\IMMLock.7B1B13CD", out first))
                {
                    if (!first && Array.IndexOf(args, "--updated") >= 0)
                    {
                        try { first = mutex.WaitOne(TimeSpan.FromSeconds(12)); }
                        catch (AbandonedMutexException) { first = true; }
                    }
                    if (!first)
                    {
                        Native.PostMessage(new IntPtr(0xFFFF), Wake, IntPtr.Zero, IntPtr.Zero);
                        return 0;
                    }
#endif
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    using (var stream = Asset("Styles.xaml"))
                        app.Resources = (ResourceDictionary)XamlReader.Load(stream);
                    using (var stream = Asset("app.ico"))
                    {
                        var decoder = System.Windows.Media.Imaging.BitmapDecoder.Create(stream, System.Windows.Media.Imaging.BitmapCreateOptions.None,
                            System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                        Logo = decoder.Frames[decoder.Frames.Count - 1];
                        Logo.Freeze();
                    }
#if TEST
                    Test();
                    return 0;
#else
                    var shell = new Shell(Settings.Load());
                    shell.Start(Array.IndexOf(args, "--tray") >= 0);
                    return app.Run();
                }
#endif
            }
            catch (Exception e)
            {
#if TEST
                Console.Error.WriteLine(e);
#else
                MessageBox.Show("无法运行 IMM Lock。\n" + e.GetBaseException().Message +
                    "\n\n设置位置：" + Settings.Folder, "IMM Lock", MessageBoxButton.OK, MessageBoxImage.Error);
#endif
                return 1;
            }
#endif
        }

        Shell(Settings settings)
        {
            s = settings;
            Theme(s.Light);
            var area = SystemParameters.WorkArea;
            double factor = Math.Min(1, Math.Min((area.Width - 12) / scene.Width, (area.Height - 12) / scene.Height));
            window = new Window {
                Title = "IMM Lock", Icon = Logo, Width = Math.Round(scene.Width * factor), Height = Math.Round(scene.Height * factor),
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Content = new Viewbox { Child = scene }, Background = B("Base"), FontFamily = Font,
                UseLayoutRounding = true, SnapsToDevicePixels = true
            };
            WindowChrome.SetWindowChrome(window, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(0),
                GlassFrameThickness = new Thickness(1), UseAeroCaptionButtons = false });
            TextOptions.SetTextFormattingMode(window, TextFormattingMode.Display);
            Application.Current.MainWindow = window;
            saveTimer.Tick += delegate { Save(); };
            toastTimer.Tick += delegate { toastTimer.Stop(); toast.Visibility = Visibility.Collapsed; };
            timer.Tick += delegate { Tick(); };
            window.PreviewKeyDown += OnKey;
            window.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (ending) return;
                e.Cancel = true;
                window.Dispatcher.BeginInvoke(new Action(ClosePanel));
            };
            Build();
        }

        void Start(bool hidden)
        {
            handle = new WindowInteropHelper(window).EnsureHandle();
            HwndSource.FromHwnd(handle).AddHook(Hook);
            int rounded = 2;
            Native.DwmSetWindowAttribute(handle, 33, ref rounded, sizeof(int));
            SystemEvents.SessionSwitch += SessionChanged;
            SystemEvents.DisplaySettingsChanged += DisplaysChanged;
            Application.Current.SessionEnding += delegate { ending = true; Cleanup(); };
            Application.Current.Exit += delegate { Cleanup(); };
            SetupTray();
            RegisterAll();
            Go(0, false);
            timer.Start();
            if (!hidden) ShowPanel();
#if !TEST
            StartUpdates();
#endif
            if (Array.IndexOf(registered, false) >= 0)
            {
                for (int i = 0; i < 3; i++)
                    if (!registered[i] && s.Keys[i] != 0) { Say("有快捷键已被占用，请在「快捷键」中更改"); break; }
            }
        }

        void SetupTray()
        {
            using (var stream = Asset("app.ico")) trayIcon = new System.Drawing.Icon(stream, 32, 32);
            var menu = new Forms.ContextMenuStrip { ShowImageMargin = false };
            menu.Items.Add("打开 IMM Lock", null, delegate { ShowPanel(); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("立即锁屏", null, delegate { Begin(Mode.Lock); });
            menu.Items.Add("临时黑屏", null, delegate { Begin(Mode.Black); });
            menu.Items.Add("Windows 系统锁屏", null, delegate { SystemLock(); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出 IMM Lock", null, delegate { Exit(); });
            tray = new Forms.NotifyIcon { Visible = true, Icon = trayIcon, ContextMenuStrip = menu };
            tray.MouseClick += delegate(object sender, Forms.MouseEventArgs e)
            {
                if (e.Button != Forms.MouseButtons.Left) return;
                if (s.LeftClickLock) Begin(Mode.Lock);
                else ShowPanel();
            };
            TrayText();
        }
        void TrayText()
        {
            if (tray != null) tray.Text = s.LeftClickLock ? "IMM Lock · 单击锁屏，右键打开菜单" : "IMM Lock · 单击打开，右键打开菜单";
        }
        void ShowPanel()
        {
            if (cover != null) { cover.Focus(); return; }
            window.Show();
            window.WindowState = WindowState.Normal;
            window.Activate();
            if (handle != IntPtr.Zero) Native.SetForegroundWindow(handle);
        }
        void ClosePanel()
        {
            if (busy || cover != null || dialogOpen) return;
            if (modal != null) { Dismiss(); return; }
            if (!s.Tray) { Exit(); return; }
            window.Hide();
        }
        void Exit()
        {
            if (busy || cover != null || dialogOpen) return;
            ending = true;
            Application.Current.Shutdown();
        }
        void Cleanup()
        {
            timer.Stop();
            updateTimer.Stop();
            stopUpdates.Cancel();
            if (saveTimer.IsEnabled) Save();
            SystemEvents.SessionSwitch -= SessionChanged;
            SystemEvents.DisplaySettingsChanged -= DisplaysChanged;
            if (cover != null) { cover.Dispose(); cover = null; }
            if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            if (trayIcon != null) { trayIcon.Dispose(); trayIcon = null; }
            for (int i = 0; i < registered.Length; i++) Unregister(i);
        }
        void SessionChanged(object sender, SessionSwitchEventArgs e)
        {
            window.Dispatcher.BeginInvoke(new Action(delegate {
                if (e.Reason == SessionSwitchReason.SessionLock) sessionLocked = true;
                if (e.Reason == SessionSwitchReason.SessionUnlock)
                {
                    sessionLocked = false;
                    idleTriggered = true;
                    if (cover != null) cover.Focus();
                }
            }));
        }
        void DisplaysChanged(object sender, EventArgs e)
        {
            window.Dispatcher.BeginInvoke(new Action(delegate {
                if (cover != null)
                {
                    try { cover.ShowScreens(true); }
                    catch (Exception) { EndCover(); Say("显示器布局已变化，请重新锁屏"); }
                }
            }));
        }
        void Unregister(int index)
        {
            if (registered[index]) Native.UnregisterHotKey(handle, HotkeyBase + index);
            registered[index] = false;
        }
        bool Register(int index, int value)
        {
            if (value == 0) return true;
            return registered[index] = Native.RegisterHotKey(handle, HotkeyBase + index,
                (uint)((value >> 8) | 0x4000), (uint)(value & 255));
        }
        void RegisterAll()
        {
            for (int i = 0; i < 3; i++) { Unregister(i); Register(i, s.Keys[i]); }
        }
        IntPtr Hook(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == Wake) { ShowPanel(); handled = true; }
            if (msg == 0x0312 && w.ToInt32() >= HotkeyBase && w.ToInt32() < HotkeyBase + 3)
            {
                int index = w.ToInt32() - HotkeyBase;
                handled = true;
                if (cover == null && modal == null && !dialogOpen)
                    window.Dispatcher.BeginInvoke(new Action(delegate { Begin((Mode)index); }));
            }
            return IntPtr.Zero;
        }
        void OnKey(object sender, KeyEventArgs e)
        {
            if (modal == null || busy) return;
            if (e.Key == Key.Escape) { Dismiss(); e.Handled = true; }
            else if (captureKey != null) { captureKey(e); e.Handled = true; }
        }
        void Tick()
        {
            if (preview != null && window.IsVisible) preview.Tick();
            if (cover != null) cover.Tick();
            if (pendingPackage != null && SafeToInstall()) ApplyPackage();
            DateTime now = DateTime.Now;
            bool scheduled = s.IsDue(now) && lastSchedule.Date != now.Date;
            if (scheduled) lastSchedule = now.Date;
            if (!s.Ready || busy || sessionLocked || dialogOpen || modal != null) return;
            bool idle = s.Idle && Native.IdleMilliseconds() >= s.Minutes * 60000;
            if (!idle) idleTriggered = false;
            if (!scheduled && (!idle || idleTriggered)) return;
            idleTriggered = true;
            if (cover != null && cover.Kind == Mode.Lock) return;
            if (cover != null) EndCover();
            Begin(Mode.Lock);
        }
        void SystemLock()
        {
            if (!Native.LockWorkStation()) Say("Windows 未能锁屏，请按 Win + L");
        }
        void Begin(Mode mode)
        {
#if TEST
            throw new InvalidOperationException("The test runner cannot lock the desktop.");
#else
            if (busy || ending || dialogOpen || sessionLocked) return;
            if (cover != null) { cover.Focus(); return; }
            if (modal != null) { ShowPanel(); return; }
            if (mode == Mode.Lock && !s.Ready)
            {
                ShowPanel();
                PasswordDialog(delegate { Begin(Mode.Lock); }, true);
                return;
            }
            if (saveTimer.IsEnabled && !Save()) return;
            wasVisible = window.IsVisible && window.WindowState == WindowState.Normal;
            window.Hide();
            cover = new Cover(s, mode, EndCover);
            try { cover.ShowScreens(false); }
            catch (Exception e)
            {
                EndCover(); ShowPanel();
                Say("无法显示锁屏：" + e.GetBaseException().Message);
            }
#endif
        }
        void EndCover()
        {
            if (cover == null) return;
            cover.Dispose();
            cover = null;
            idleTriggered = true;
            if (wasVisible) ShowPanel();
        }
        void DeferredSave()
        {
            saveTimer.Stop(); saveTimer.Start();
        }
        bool Save()
        {
            saveTimer.Stop();
            try { s.Save(); return true; }
            catch (Exception) { Say("设置保存失败，请检查本地文件夹的写入权限"); return false; }
        }
        void Say(string text)
        {
            notice.Text = text;
            toast.Visibility = Visibility.Visible;
            Fade(toast);
            toastTimer.Stop(); toastTimer.Start();
        }
    }
}
