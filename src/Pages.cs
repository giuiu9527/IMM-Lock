using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ImmLock
{
    internal sealed partial class Shell
    {
        void Appearance()
        {
            Hero(206);
            Add(page, T("锁屏背景", 16, "Text", true), 0, 224);
            var reset = Btn(Row(5, Icon("undo", 15, "Dim"), T("恢复默认", 13, "Soft")), delegate
            {
                s.Darkness = 16; s.Blur = 0; s.Message = ""; s.Clock = true; s.Seconds = false; SelectWallpaper(0);
            });
            Add(page, reset, W - 85, 219, 85, 32);
            for (int i = 0; i < Wallpaper.Names.Length; i++)
            {
                int n = i;
                bool hasFile = n != Wallpaper.Custom || File.Exists(s.CustomFile);
                bool active = n == s.Wallpaper;
                Brush brush = hasFile ? Wallpaper.Picture(Wallpaper.Photo(n, s.CustomFile, false, true)) : B("Field");
                var image = Box(brush, 8);
                if (n == Wallpaper.Desktop) image.Child = Icon("blur", 24, "#FFFFFF");
                if (!hasFile) image.Child = Icon("plus", 24, "Soft");
                var rim = Box(null, 11, image, active ? B("Accent") : B("Edge"));
                rim.BorderThickness = new Thickness(active ? 2 : 1);
                rim.Padding = new Thickness(active ? 2 : 1);
                Size(rim, 98, 63);
                var thumb = new StackPanel();
                thumb.Children.Add(rim);
                var caption = T(n == Wallpaper.Custom && hasFile ? "更换图片" : Wallpaper.Names[n], 12, active ? "Accent" : "Soft", active);
                caption.HorizontalAlignment = HorizontalAlignment.Center;
                caption.Margin = new Thickness(0, 6, 0, 0);
                thumb.Children.Add(caption);
                var choose = Btn(thumb, delegate {
                    if (n == Wallpaper.Custom) Browse();
                    else SelectWallpaper(n);
                });
                if (n == Wallpaper.Desktop) Hint(choose, "全屏时模糊当前桌面，不保存截图");
                Add(page, choose, 109 * i, 256, 100, 91);
            }
            var effects = new Grid();
            Add(page, Box(B("Panel"), 13, effects, B("Edge")), 0, 366, W, 124);
            SliderLine(effects, 14, "背景模糊", s.Blur, 60, " px", delegate(int value) { s.Blur = value; });
            SliderLine(effects, 72, "背景暗度", s.Darkness, 80, "%", delegate(int value) { s.Darkness = value; });
            Add(effects, new Border { Background = B("Edge") }, 20, 61, W - 42, 1);
            Add(page, T("锁屏留言", 15, "Text", true), 0, 518);
            Add(page, T("可选，最多 32 个字符", 12, "Dim"), 85, 521);
            var message = Input(s.Message, 32);
            message.TextChanged += delegate { s.Message = message.Text; preview.Update(); DeferredSave(); };
            Add(page, message, 0, 554, W, 48);
        }
        void SliderLine(Grid grid, int top, string label, int initial, int maximum, string unit, Action<int> set)
        {
            Add(grid, T(label, 14), 22, top + 4);
            var value = T(initial + unit, 14, "Accent", true);
            value.TextAlignment = TextAlignment.Right;
            Add(grid, value, W - 97, top + 4, 71);
            var slider = new Slider { Minimum = 0, Maximum = maximum, Value = initial, IsSnapToTickEnabled = true };
            slider.ValueChanged += delegate {
                set((int)slider.Value);
                value.Text = (int)slider.Value + unit;
                preview.Update();
                DeferredSave();
            };
            Add(grid, Hint(slider, label), 131, top, W - 228, 30);
        }
        void Browse()
        {
            dialogOpen = true;
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog {
                    Title = "选择锁屏壁纸", Filter = "本地图片|*.jpg;*.jpeg;*.png;*.bmp", CheckFileExists = true
                };
                if (dialog.ShowDialog(window) != true) return;
                Wallpaper.CheckFile(dialog.FileName);
                s.CustomFile = dialog.FileName;
                SelectWallpaper(Wallpaper.Custom);
            }
            catch (Exception) { Say("无法读取图片，请使用 60 MB 以内的本地 JPG、PNG 或 BMP"); }
            finally { dialogOpen = false; }
        }
        void Heading(int y, string title)
        {
            Add(page, T(title, 16, "Text", true), 0, y);
        }
        void Note(int y, string title, string description)
        {
            var box = new Grid();
            Add(box, Icon("info", 19, "Accent"), 20, 19);
            Add(box, T(title, 14, "Text", true), 51, 18);
            var text = T(description, 13, "Soft");
            text.TextWrapping = TextWrapping.Wrap;
            text.LineHeight = 23;
            Add(box, text, 51, 45, W - 74);
            Add(page, Box(Tint("Accent", 17), 13, box), 0, y, W, 110);
        }
        void Security()
        {
            Setting(0, "key", "Accent", "解锁密码", s.Ready ? "已设置，仅用于 IMM Lock" : "设置独立密码后即可使用锁屏和自动锁屏",
                Size(ActionButton(s.Ready ? "修改密码" : "设置密码", delegate { PasswordDialog(null); }, true), 108, 39));
            Setting(96, "unlock", "Green", "输对即解锁", "输入完整密码时自动验证，无需按 Enter",
                Switch(s.Instant, "输对即解锁", delegate(bool on) { s.Instant = on; return Save(); }));
            Heading(214, "Windows 安全");
            Setting(255, "windows", "Cyan", "系统锁屏", "离开电脑时，使用 Windows 账户验证身份",
                Size(ActionButton("系统锁屏", SystemLock), 108, 39));
            Note(366, "两种锁屏有何区别？",
                "IMM Lock 在所有显示器上遮住桌面，适合临时保护隐私。它无法阻止系统快捷键或进程被结束。需要保护账户和文件时，请按 Win + L 使用系统锁屏。");
        }
        bool RequirePassword(Action then)
        {
            if (s.Ready) { then(); return true; }
            PasswordDialog(then);
            return false;
        }
        bool ToggleIdle(bool on)
        {
            if (!on) { s.Idle = false; return Save(); }
            return RequirePassword(delegate {
                s.Idle = true; idleTriggered = false; Save();
            });
        }
        void Automatic()
        {
            Setting(0, "timer", "Cyan", "空闲自动锁屏", "鼠标和键盘停止操作后，使用 IMM Lock 锁屏",
                Switch(s.Idle, "空闲自动锁屏", ToggleIdle));
            var duration = new Grid();
            Add(page, Box(B("Panel"), 13, duration, B("Edge")), 0, 96, W, 77);
            Add(duration, T("等待时间", 14, "Text", true), 22, 26);
            var numbers = new[] { 1, 3, 5, 10, 15, 30, 60 };
            for (int i = 0; i < numbers.Length; i++)
            {
                int n = numbers[i]; bool active = s.Minutes == n;
                var option = Btn(T(n + " 分钟", 13, active ? "Accent" : "Soft", active), delegate {
                    s.Minutes = n; Save(); Go(3, false);
                }, active ? B("Active") : B("Field"), 8, active ? B("Accent") : null);
                Add(duration, option, 152 + i * 84, 20, 75, 35);
            }
            Heading(208, "定时计划");
            Setting(250, "calendar", "Accent", "定时锁屏", "在所选日期和时间锁屏，每天执行一次",
                Switch(s.Daily, "定时锁屏", delegate(bool on) {
                    if (!on) { s.Daily = false; return Save(); }
                    return RequirePassword(delegate { s.Daily = true; Save(); });
                }));
            var plan = new Grid();
            Add(page, Box(B("Panel"), 13, plan, B("Edge")), 0, 346, W, 161);
            Add(plan, T("锁屏时间", 14, "Text", true), 22, 26);
            var display = T(string.Format("{0:00}:{1:00}", s.Time / 60, s.Time % 60), 17, "Text", true);
            Add(plan, Btn(Row(14, display, Icon("edit", 16, "Dim")), TimeDialog, B("Field"), 9), W - 140, 16, 117, 42);
            Add(plan, new Border { Background = B("Edge") }, 22, 77, W - 46, 1);
            Add(plan, T("重复日期", 14, "Text", true), 22, 108);
            for (int i = 0; i < 7; i++)
            {
                int mask = 1 << i; bool active = (s.Days & mask) != 0;
                var day = Btn(T("周" + "一二三四五六日"[i], 13, active ? "Accent" : "Soft", active), delegate {
                    if (s.Days == mask) { Say("请至少保留一天"); return; }
                    s.Days ^= mask; Save(); Go(3, false);
                }, active ? B("Active") : B("Field"), 8, active ? B("Accent") : null);
                Add(plan, day, 152 + i * 84, 101, 75, 35);
            }
            Add(page, Row(8, Icon("info", 16, "Dim"), T("自动锁屏仅在应用运行时生效，可在「通用设置」中启用开机启动。", 13, "Dim")), 1, 530);
        }
        static string KeyName(int value)
        {
            if (value == 0) return "未设置";
            var key = KeyInterop.KeyFromVirtualKey(value & 255);
            string name = key >= Key.D0 && key <= Key.D9 ? ((char)(value & 255)).ToString() : key.ToString();
            return ((value & 0x200) != 0 ? "Ctrl + " : "") + ((value & 0x100) != 0 ? "Alt + " : "") +
                ((value & 0x400) != 0 ? "Shift + " : "") + name;
        }
        static readonly string[] KeyLabels = { "立即锁屏", "临时黑屏", "全屏预览" };
        void Shortcuts()
        {
            string[] labels = { "使用应用密码锁屏", "遮住所有显示器，按任意键退出", "查看当前锁屏样式，按 Esc 退出" };
            string[] icons = { "lock", "moon", "expand" };
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                bool conflict = s.Keys[i] != 0 && !registered[i] && handle != IntPtr.Zero;
                var key = Btn(Row(13, T(KeyName(s.Keys[i]), 14, conflict ? "Orange" : "Accent", true), Icon("edit", 15, "Dim")),
                    delegate { KeyDialog(n); }, B("Field"), 9, B("Edge"));
                Setting(i * 96, icons[i], "Accent", KeyLabels[i], conflict ? "该快捷键已被占用，请更改" : labels[i], Size(key, 223, 39));
            }
            Add(page, Btn(Row(7, Icon("undo", 17, "Soft"), T("恢复默认", 14, "Soft")), delegate {
                s.Keys = Settings.DefaultKeys(); RegisterAll(); Save(); Go(4, false);
            }, B("Panel"), 10, B("Edge")), W - 130, 297, 130, 40);
            Note(372, "全局快捷键", "单击组合键即可更改或停用。主窗口收起后，快捷键依然有效。Win + L 仍由 Windows 接管。");
        }
        void General()
        {
            bool startup = false;
            try { startup = Native.Startup; } catch (Exception) { }
            Setting(0, "power", "Green", "开机启动", "登录 Windows 时自动启动并收起到托盘",
                Switch(startup, "开机启动", delegate(bool on) {
                    try { Native.Startup = on; return true; }
                    catch (Exception) { Say("无法修改当前用户的启动项"); return false; }
                }));
            Setting(96, "tray", "Accent", "关闭到托盘", "关闭主窗口后，保留快捷键与自动锁屏功能",
                Switch(s.Tray, "关闭到托盘", delegate(bool on) { s.Tray = on; Save(); Go(5, false); return true; }));
            Setting(192, "mouse", "Cyan", "单击托盘图标锁屏", "关闭后单击打开主窗口，右键始终显示菜单",
                Switch(s.LeftClickLock, "单击托盘图标锁屏", delegate(bool on) { s.LeftClickLock = on; TrayText(); return Save(); }));
            Setting(288, "clock", "Orange", "时钟显示秒数", "在锁屏时钟中显示时、分、秒",
                Switch(s.Seconds, "时钟显示秒数", delegate(bool on) { s.Seconds = on; return Save(); }));
            Setting(384, "mute", "Pink", "锁屏时静音", "只对应用密码锁屏生效，解锁后恢复原状态",
                Switch(s.Mute, "锁屏时静音", delegate(bool on) { s.Mute = on; return Save(); }));
            Add(page, ActionButton("退出 IMM Lock", Exit), W - 148, 508, 148, 43);
        }
        void About()
        {
            var block = new Grid();
            Add(page, Box(B("Panel"), 16, block, B("Edge")), 0, 0, W, 121);
            Add(block, new Image { Source = Logo }, 22, 26, 68, 68);
            Add(block, T("IMM Lock", 25, "Text", true), 112, 25);
            Add(block, T("Windows 桌面锁屏工具  ·  版本 " + Releases.Current, 14, "Soft"), 113, 68);
            if (Releases.Configured)
                Add(block, ActionButton("GitHub 发布页", OpenReleases), W - 154, 40, 130, 39);
            Heading(147, "软件更新");
            UpdateCards();
            Heading(391, "使用帮助");
            Setting(431, "folder", "Accent", "本地设置", "偏好和密码校验数据保存在当前 Windows 用户目录",
                Size(ActionButton("打开文件夹", delegate {
                    try { Directory.CreateDirectory(Settings.Folder); Process.Start("explorer.exe", "\"" + Settings.Folder + "\""); }
                    catch (Exception) { Say("无法打开设置目录"); }
                }), 128, 39));
            var help = T("忘记密码时，退出应用后移走设置目录中的 settings.xml，再启动即可重设密码和偏好。\n锁屏功能可离线使用。检查更新时仅访问 GitHub。内置风景壁纸来自 Unsplash。", 13, "Dim");
            help.LineHeight = 25;
            Add(page, help, 1, 537);
        }
    }
}
