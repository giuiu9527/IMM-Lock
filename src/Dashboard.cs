using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace ImmLock
{
    internal sealed partial class Shell
    {
        static readonly string[] Sections = { "锁屏中心", "锁屏外观", "密码与安全", "自动锁屏", "快捷键", "通用设置", "关于" };
        static readonly string[] Symbols = { "home", "image", "shield", "clock", "keyboard", "settings", "info" };
        const int W = 754;

        void Build()
        {
            scene.Children.Clear();
            window.Background = scene.Background = B("Base");
            main = new Grid();
            scene.Children.Add(main);
            notice = T("", 14, "Text", true);
            notice.MaxWidth = 650;
            notice.TextTrimming = TextTrimming.CharacterEllipsis;
            toast = Box(B("Panel"), 12, notice, B("Edge"));
            toast.Padding = new Thickness(21, 12, 21, 12);
            toast.VerticalAlignment = VerticalAlignment.Bottom;
            toast.HorizontalAlignment = HorizontalAlignment.Center;
            toast.Margin = new Thickness(206, 0, 0, 32);
            toast.IsHitTestVisible = false;
            toast.Visibility = Visibility.Collapsed;
            toast.Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 3, Opacity = .3 };
            Panel.SetZIndex(toast, 5);
            scene.Children.Add(toast);
            Go(current, false);
        }
        void Drag(FrameworkElement control)
        {
            control.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (e.LeftButton == MouseButtonState.Pressed) window.DragMove();
            };
        }
        void Go(int index, bool animate = true)
        {
            current = index;
            preview = null;
            main.Children.Clear();
            var side = new Grid { Background = B("Side") };
            Add(main, side, 0, 0, 206, 720);
            Add(side, new Border { Background = B("Edge") }, 205, 0, 1, 720);
            var brand = Row(11, Size(new Image { Source = Logo }, 37, 37), T("IMM Lock", 22, "Text", true));
            Drag(side);
            Add(side, brand, 24, 24);
            for (int i = 0; i < Sections.Length; i++)
            {
                int n = i;
                bool active = n == current;
                string color = active ? "Accent" : "Soft";
                var label = Row(15, Icon(Symbols[i], 20, color, active ? 2 : 1.75), T(Sections[i], 15, color, active));
                var item = Btn(label, delegate { Go(n); }, active ? B("Active") : null, 11);
                item.Padding = new Thickness(17, 0, 0, 0);
                item.HorizontalContentAlignment = HorizontalAlignment.Left;
                Add(side, item, 15, i < 5 ? 95 + 54 * i : 544 + (i - 5) * 50, 175, 45);
            }
            Add(side, new Border { Background = B("Edge") }, 23, 653, 159, 1);
            var dot = new Ellipse { Width = 7, Height = 7, Fill = B("Green") };
            Add(side, Row(9, dot, T("运行中", 12, "Soft")), 30, 677);
            Add(side, T("v" + Releases.Current, 12, "Dim"), 139, 677);

            var bar = new Grid { Background = Brushes.Transparent };
            Add(main, bar, 206, 0, 818, 80);
            Drag(bar);
            Add(bar, T(Sections[index], 24, "Text", true), 32, 23);
            var appearance = Hint(Btn(Icon(s.Light ? "moon" : "sun", 20, "Soft"), delegate {
                s.Light = !s.Light; Theme(s.Light); Build(); Save();
            }), s.Light ? "切换为深色" : "切换为浅色");
            Add(bar, appearance, 665, 22, 36, 36);
            Add(bar, new Border { Background = B("Edge") }, 712, 31, 1, 18);
            Add(bar, Hint(Btn(Icon("min", 18, "Soft"), delegate { window.WindowState = WindowState.Minimized; }), "最小化"), 724, 22, 36, 36);
            Add(bar, Hint(Btn(Icon("close", 18, "Soft"), ClosePanel), s.Tray ? "关闭到系统托盘" : "退出"), 765, 22, 36, 36);
            page = new Grid();
            Add(main, page, 238, 80, W, 612);
            switch (index)
            {
                case 0: Home(); break;
                case 1: Appearance(); break;
                case 2: Security(); break;
                case 3: Automatic(); break;
                case 4: Shortcuts(); break;
                case 5: General(); break;
                case 6: About(); break;
            }
            if (animate) Fade(page);
        }

        void Hero(int height)
        {
            var hero = new Grid { Clip = new RectangleGeometry(new Rect(0, 0, W, height), 18, 18) };
            Add(page, hero, 0, 0, W, height);
            var backdrop = new Grid();
            hero.Children.Add(backdrop);
            preview = new Wallpaper(s, backdrop, height, false, Wallpaper.Photo(s.Wallpaper, s.CustomFile, false));
            var glass = B("#4C101326");
            string label = Wallpaper.Names[s.Wallpaper];
            if (s.Wallpaper == Wallpaper.Desktop) label += " · 效果示意";
            var title = Row(8, Icon("image", 17, "#FFFFFF"), T(label, 13, "#FFFFFF"));
            if (current == 0)
            {
                title.Children.Add(Icon("right", 13, "#FFFFFF"));
                var choose = Btn(title, delegate { Go(1); }, glass, 10);
                Add(hero, choose, 19, height - 51, s.Wallpaper == Wallpaper.Desktop ? 186 : 122, 34);
            }
            else Add(hero, title, 20, height - 40);
            var expand = Btn(Row(7, Icon("expand", 16, "#FFFFFF", 2), T("全屏预览", 13, "#FFFFFF")), delegate {
                Begin(Mode.Preview);
            }, B("#36FFFFFF"), 10, B("#38FFFFFF"));
            Add(hero, expand, W - 123, height - 51, 104, 34);
            if (current != 0) return;
            var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0,0,0,25) };
            hero.Children.Add(dots);
            int count = Math.Max(5, s.Wallpaper + 1);
            for (int i = 0; i < count; i++)
            {
                int n = i;
                var indicator = Size(Box(B(i == s.Wallpaper ? "#FFFFFF" : "#84FFFFFF"), 3), i == s.Wallpaper ? 18 : 6, 6);
                dots.Children.Add(Hint(Size(Btn(indicator, delegate { SelectWallpaper(n); }), i == s.Wallpaper ? 26 : 16, 19), Wallpaper.Names[i]));
            }
            var prev = Hint(Btn(Icon("left", 17, "#FFFFFF"), delegate { SelectWallpaper((s.Wallpaper + count - 1) % count); }, glass, 18), "上一张");
            var next = Hint(Btn(Icon("right", 17, "#FFFFFF"), delegate { SelectWallpaper((s.Wallpaper + 1) % count); }, glass, 18), "下一张");
            Add(hero, prev, 19, height / 2 - 17, 34, 34);
            Add(hero, next, W - 53, height / 2 - 17, 34, 34);
            prev.Opacity = next.Opacity = 0;
            hero.MouseEnter += delegate { prev.Opacity = next.Opacity = 1; };
            hero.MouseLeave += delegate { prev.Opacity = next.Opacity = 0; };
        }
        void SelectWallpaper(int index)
        {
            s.Wallpaper = index;
            Save();
            Go(current, false);
        }
        void Home()
        {
            Hero(302);
            var lockLabel = Row(10, Icon("lock", 20, "#FFFFFF", 2), T("立即锁屏", 16, "#FFFFFF", true));
            if (s.Keys[0] != 0 && (registered[0] || handle == IntPtr.Zero))
            {
                var key = Box(B("#21FFFFFF"), 6, T(KeyName(s.Keys[0]), 12, "#FFFFFF", true), B("#29FFFFFF"));
                key.Padding = new Thickness(8, 2, 8, 3);
                key.Margin = new Thickness(6, 0, 0, 0);
                lockLabel.Children.Add(key);
            }
            var start = Btn(lockLabel, delegate { Begin(Mode.Lock); }, Primary(), 12);
            start.Effect = new DropShadowEffect { BlurRadius = 21, ShadowDepth = 5, Color = B("#6744FF").Color, Opacity = .2 };
            Add(page, Hint(start, s.Ready ? "使用 IMM Lock 密码锁屏" : "首次使用需先设置解锁密码"), 0, 320, 326, 56);
            Add(page, Hint(Btn(Row(10, Icon("moon", 20, "Text"), T("临时黑屏", 15, "Text", true)),
                delegate { Begin(Mode.Black); }, B("Panel"), 12, B("Edge")), "按任意键或单击即可退出，无需密码"), 340, 320, 200, 56);
            Add(page, Hint(Btn(Row(10, Icon("windows", 19, "Text"), T("系统锁屏", 15, "Text", true)),
                SystemLock, B("Panel"), 12, B("Edge")), "使用 Windows 系统锁屏（Win + L）"), 554, 320, 200, 56);
            Add(page, T("快捷设置", 17, "Text", true), 0, 403);

            Add(page, Card("key", "Accent", "解锁密码", s.Ready ? "已设置密码" : "尚未设置密码",
                Icon("right", 17, "Dim"), delegate { if (!s.Ready) PasswordDialog(null); else Go(2); }), 0, 443, 369, 78);
            Add(page, Card("timer", "Cyan", "自动锁屏", "空闲 " + s.Minutes + " 分钟后锁屏",
                Switch(s.Idle, "自动锁屏", ToggleIdle), delegate { Go(3); }), 385, 443, 369, 78);
            Add(page, Card("mute", "Orange", "锁屏时静音", "解锁后恢复原状态",
                Switch(s.Mute, "锁屏时静音", delegate(bool on) { s.Mute = on; return Save(); })), 0, 535, 369, 78);
            Add(page, Card("clock", "Green", "显示时钟", "在锁屏上显示时间和日期",
                Switch(s.Clock, "显示时钟", delegate(bool on) { s.Clock = on; preview.Update(); return Save(); })), 385, 535, 369, 78);
        }
        static Grid Card(string symbol, string color, string title, string sub, FrameworkElement action, Action click = null)
        {
            var panel = new Grid();
            var bg = Box(B("Panel"), 13, null, B("Edge"));
            panel.Children.Add(bg);
            var mark = Size(Box(Tint(color, 28), 11, Icon(symbol, 21, color, 1.85)), 40, 40);
            var caption = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            caption.Children.Add(T(title, 15, "Text", true));
            var description = T(sub, 12.5, "Dim");
            description.Margin = new Thickness(0, 4, 0, 0);
            caption.Children.Add(description);
            var line = Row(14, mark, caption);
            line.Margin = new Thickness(18, 0, 0, 0);
            if (click != null)
            {
                var item = Btn(line, click, null, 13);
                item.HorizontalContentAlignment = HorizontalAlignment.Left;
                panel.Children.Add(item);
            }
            else panel.Children.Add(line);
            if (action is Viewbox) action.IsHitTestVisible = false;
            action.HorizontalAlignment = HorizontalAlignment.Right;
            action.VerticalAlignment = VerticalAlignment.Center;
            action.Margin = new Thickness(0, 0, 19, 0);
            panel.Children.Add(action);
            return panel;
        }
        void Setting(int y, string symbol, string color, string title, string sub, FrameworkElement action, Action click = null)
        {
            Add(page, Card(symbol, color, title, sub, action, click), 0, y, W, 82);
        }
    }
}
