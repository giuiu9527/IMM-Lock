#if TEST
using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ImmLock
{
    internal sealed partial class Shell
    {
        static void Require(bool result, string label)
        {
            if (!result) throw new Exception("Test failed: " + label);
            Console.WriteLine("OK: " + label);
        }
        static void Snapshot(FrameworkElement element, string file, int w = 1024, int h = 720)
        {
            element.Measure(new Size(w,h));
            element.Arrange(new Rect(0,0,w,h));
            element.UpdateLayout();
            var render = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            render.Render(element);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(render));
            using (var stream = File.Create("preview/" + file + ".png")) encoder.Save(stream);
        }
        static T Find<T>(DependencyObject element) where T:DependencyObject
        {
            if (element is T) return (T)element;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            {
                var result = Find<T>(VisualTreeHelper.GetChild(element, i));
                if (result != null) return result;
            }
            return null;
        }
        static void WaitFor(Func<bool> condition)
        {
            var clock = Stopwatch.StartNew();
            var frame = new DispatcherFrame();
            var tick = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(30) };
            tick.Tick += delegate {
                if (condition() || clock.Elapsed.TotalSeconds > 12) frame.Continue = false;
            };
            tick.Start();
            Dispatcher.PushFrame(frame);
            tick.Stop();
        }
        static void UpdateTests()
        {
            Require(Releases.Configured && Releases.Page == "https://github.com/giuiu9527/IMM-Lock/releases", "fixed update source");
            var version = Releases.Parse("{\"tag_name\":\"v9.10.0\",\"draft\":false,\"prerelease\":false,\"assets\":[]}");
            Require(version > new Version(9, 2, 0), "numeric version comparison");
            foreach (string bad in new[] { "{\"tag_name\":\"v3.0.0\",\"draft\":true}", "{\"tag_name\":\"v3.0.0\",\"prerelease\":true}",
                "{\"tag_name\":\"v3.0.0-beta.1\"}", "{\"tag_name\":\"v3.0.0/..\"}" })
            {
                try { Releases.Parse(bad); throw new Exception("Invalid GitHub release accepted"); }
                catch (InvalidDataException) { }
            }
            Require(!Releases.Trusted(new Uri("https://github.com.example.net/")) &&
                !Releases.Trusted(new Uri("http://github.com/")) &&
                Releases.Trusted(new Uri("https://release-assets.githubusercontent.com/")), "HTTPS redirect allowlist");
            using (var key = new System.Security.Cryptography.RSACryptoServiceProvider(2048))
            {
                key.PersistKeyInCsp = false;
                string pub = key.ToXmlString(false);
                var package = new ReleasePackage { Version = version, Bytes = new byte[4096] };
                package.Signature = key.SignData(Releases.SignedContent(Releases.Repository, version, package.Bytes), "SHA256");
                Releases.Verify(package, Releases.Repository, pub);
                package.Bytes[40] = 42;
                bool rejected = false;
                try { Releases.Verify(package, Releases.Repository, pub); }
                catch (System.Security.Cryptography.CryptographicException) { rejected = true; }
                Require(rejected, "invalid update signature rejected");
                package.Version = Releases.Current;
                try { Releases.Verify(package, Releases.Repository, pub); throw new Exception("Old update accepted"); }
                catch (InvalidDataException) { }
            }
            // Exercise the same-volume operation on the running test executable, never on the product.
            string target = Releases.ProgramPath;
            if (Path.GetFileName(target) != "IMM.Tests.exe") throw new InvalidOperationException();
            string stage = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.Copy(target, stage);
                Releases.Replace(stage, target);
                Require(File.Exists(target) && File.Exists(target + ".previous"), "running executable replaced with backup");
            }
            finally { if (File.Exists(stage)) File.Delete(stage); }
        }
        static void Test()
        {
            System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            Settings.Folder = Path.Combine(Path.GetTempPath(), "opencode", "IMMLock-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory("preview");
            var settings = Settings.Load();
            Require(!settings.Ready && !settings.Idle && !settings.Daily, "safe first run");
            var app = new Shell(settings);
            app.window.ShowActivated = false;
            app.window.Opacity = 0;
            app.window.ShowInTaskbar = false;
            app.Start(true);
            Require(app.handle != IntPtr.Zero && app.tray.Visible, "hidden native window and tray");
            app.timer.Stop();
            app.window.Show();
            app.window.UpdateLayout();
            Require(app.window.IsVisible && app.scene.ActualWidth == 1024, "native window layout");
            app.window.Hide();
            app.Cleanup();
            app.handle = IntPtr.Zero;
            // A running copy may own the default hotkeys. Keep its warning out of the screenshots.
            app.toast.Visibility = Visibility.Collapsed;
            using (var screen = new Cover(settings, Mode.Preview, delegate { }))
            {
                screen.ShowScreens(false);
                screen.ShowScreens(true);
                Require(true, "preview windows created and rebuilt offscreen");
            }
            string[] pages = { "Home", "Appearance", "Security", "Automatic", "Shortcuts", "General", "About" };
            for (int i = 0; i < pages.Length; i++)
            {
                app.Go(i);
                Snapshot(app.scene, pages[i]);
            }
            app.Go(0);
            app.PasswordDialog(null);
            Snapshot(app.scene, "Password");
            app.Dismiss();
            Theme(true); settings.Light = true; app.Build();
            Snapshot(app.scene, "Light");
            Theme(false);
            Require(Settings.Valid("a1B!") && !Settings.Valid("aaa") && !Settings.Valid("    "), "input validation");
            string test = Guid.NewGuid().ToString("N").Substring(0, 9);
            var clock = Stopwatch.StartNew();
            settings.Secret = Settings.Hash(test);
            Console.WriteLine("PBKDF2: {0} ms", clock.ElapsedMilliseconds);
            settings.PasswordLength = test.Length;
            settings.Save(); settings.Save();
            var copy = Settings.Load();
            Require(copy.Verify(test) && !copy.Verify("different") && !File.ReadAllText(Settings.FileName).Contains(test), "password roundtrip");
            Require(copy.Keys.Length == 3 && KeyName(copy.Keys[0]) == "Ctrl + Alt + L", "hotkey format");
            for (Key key = Key.F1; key <= Key.F12; key++)
                Require(IsShortcutKey(key, ModifierKeys.None) && KeyName(KeyInterop.VirtualKeyFromKey(key)) == key.ToString(),
                    "standalone shortcut " + key);
            Require(IsShortcutKey(Key.F8, ModifierKeys.Shift) && IsShortcutKey(Key.L, ModifierKeys.Control | ModifierKeys.Alt) &&
                IsShortcutKey(Key.D1, ModifierKeys.Alt), "modified shortcuts");
            Require(!IsShortcutKey(Key.A, ModifierKeys.None) && !IsShortcutKey(Key.D0, ModifierKeys.Shift) &&
                !IsShortcutKey(Key.F13, ModifierKeys.None) && !IsShortcutKey(Key.F8, ModifierKeys.Windows),
                "unsupported shortcuts rejected");
            copy.Daily = true;
            Require(copy.IsDue(new DateTime(2026,12,25,18,0,10)) && !copy.IsDue(new DateTime(2026,12,26,18,0,10)), "weekday scheduling");
            Wallpaper.CheckFile(Path.GetFullPath("assets/lake.jpg"));
            var root = new Grid();
            bool unlocked = false;
            using (var cover = new Cover(copy, Mode.Lock, delegate { unlocked = true; }))
            {
                cover.Layout(root, true, 900, Wallpaper.Photo(0, "", true));
                Snapshot(root, "Lock", 1600, 900);
                var box = Find<PasswordBox>(root);
                box.Password = "123456789";
                WaitFor(delegate { return box.IsEnabled; });
                Require(!unlocked && box.IsEnabled && box.Password == "", "wrong password rejected");
                box.Password = test;
                WaitFor(delegate { return unlocked; });
                Require(unlocked, "direct password unlock");
            }
            Directory.Delete(Settings.Folder, true);
            UpdateTests();
            Console.WriteLine("All tests completed without displaying a lock window.");
        }
    }
}
#endif
