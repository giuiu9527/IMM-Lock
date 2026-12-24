using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Automation;
using Path = System.Windows.Shapes.Path;

namespace ImmLock
{
    internal class UI
    {
        internal static FontFamily Font = new FontFamily("Segoe UI, Microsoft YaHei UI");
        internal static FontFamily Chinese = new FontFamily("Microsoft YaHei UI");
        internal static ImageSource Logo;
        internal static Stream Asset(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }

        static readonly Dictionary<string, string> Paths = new Dictionary<string, string>
        {
            {"home","M3 10 L12 2.7 21 10 V19 A2 2 0 0 1 19 21 H15 V14 H9 V21 H5 A2 2 0 0 1 3 19 Z"},
            {"lock","M6 10 H18 Q20 10 20 12 V19 Q20 21 18 21 H6 Q4 21 4 19 V12 Q4 10 6 10 Z M7 10 V7 A5 5 0 0 1 17 7 V10 M12 14 V17"},
            {"unlock","M6 10 H18 Q20 10 20 12 V19 Q20 21 18 21 H6 Q4 21 4 19 V12 Q4 10 6 10 Z M7 10 V7 A5 5 0 0 1 16.8 5.4 M12 14 V17"},
            {"image","M5 3.5 H19 Q21 3.5 21 5.5 V18.5 Q21 20.5 19 20.5 H5 Q3 20.5 3 18.5 V5.5 Q3 3.5 5 3.5 Z M4 18 L9 13 12 16 17 10.5 21 15 M10 8.5 A1.5 1.5 0 1 1 7 8.5 A1.5 1.5 0 1 1 10 8.5 Z"},
            {"clock","M22 12 A10 10 0 1 1 2 12 A10 10 0 1 1 22 12 Z M12 6 V12 L16 14.5"},
            {"timer","M20.5 13.5 A8.5 8.5 0 1 1 3.5 13.5 A8.5 8.5 0 1 1 20.5 13.5 Z M9 2 H15 M12 2 V5 M12 13.5 L15.5 10 M18 7.5 L20 5.5"},
            {"shield","M12 2 C14 4 18 5 20 5.5 V11 Q20 18.5 12 22 Q4 18.5 4 11 V5.5 Q9 4.5 12 2 Z M8.5 12 L11 14.5 15.5 10"},
            {"key","M14.5 14 A6 6 0 1 0 10 9.5 L2.5 17 V21.5 H7 V19 H10 V16 H12.5 Z M16.5 7.5 L16.6 7.5"},
            {"keyboard","M4 5 H20 Q22 5 22 7 V17 Q22 19 20 19 H4 Q2 19 2 17 V7 Q2 5 4 5 Z M6 9 h.1 M10 9 h.1 M14 9 h.1 M18 9 h.1 M6 12 h.1 M10 12 h.1 M14 12 h.1 M18 12 h.1 M8 15.3 H16"},
            {"settings","M10 2 H14 L14.7 4.7 16.7 5.8 19.4 5.1 21.4 8.6 19.5 10.6 V13.4 L21.4 15.4 19.4 18.9 16.7 18.2 14.7 19.3 14 22 H10 L9.3 19.3 7.3 18.2 4.6 18.9 2.6 15.4 4.5 13.4 V10.6 L2.6 8.6 4.6 5.1 7.3 5.8 9.3 4.7 Z M15.5 12 A3.5 3.5 0 1 1 8.5 12 A3.5 3.5 0 1 1 15.5 12 Z"},
            {"info","M22 12 A10 10 0 1 0 2 12 A10 10 0 1 0 22 12 Z M12 11 V16.5 M12 7.5 V7.6"},
            {"sun","M17 12 A5 5 0 1 0 7 12 A5 5 0 1 0 17 12 Z M12 1.5 V3.5 M12 20.5 V22.5 M1.5 12 H3.5 M20.5 12 H22.5 M4.5 4.5 L6 6 M18 18 L19.5 19.5 M4.5 19.5 L6 18 M18 6 L19.5 4.5"},
            {"moon","M21 13 A9.3 9.3 0 0 1 11 3 A9.4 9.4 0 1 0 21 13 Z"},
            {"black","M4 4 H20 Q22 4 22 6 V16 Q22 18 20 18 H4 Q2 18 2 16 V6 Q2 4 4 4 Z M8 21 H16 M12 18 V21 M15.5 11 A4 4 0 0 1 11.5 7 A3.8 3.8 0 1 0 15.5 11 Z"},
            {"windows","M2 4.5 L10 3.4 V11 H2 Z M12 3.2 L22 1.8 V11 H12 Z M2 13 H10 V20.6 L2 19.5 Z M12 13 H22 V22.2 L12 20.8 Z"},
            {"mute","M3 9 H7 L12 5 V19 L7 15 H3 Z M16 10 L21 15 M21 10 L16 15"},
            {"right","M9 5 L16 12 9 19"},{"left","M15 5 L8 12 15 19"},
            {"arrow","M4 12 H20 M13 5 L20 12 13 19"},
            {"expand","M3 9 V4 H8 M16 4 H21 V9 M3 15 V20 H8 M16 20 H21 V15"},
            {"close","M5 5 L19 19 M19 5 L5 19"},{"min","M4 12 H20"},
            {"minus","M5 12 H19"},{"plus","M5 12 H19 M12 5 V19"},
            {"check","M4 12 L10 18 20 6"},
            {"calendar","M5 5 H19 Q21 5 21 7 V19 Q21 21 19 21 H5 Q3 21 3 19 V7 Q3 5 5 5 Z M7 3 V7 M17 3 V7 M3 10 H21 M8 14 H9 M12 14 H13 M16 14 H17 M8 17 H9 M12 17 H13"},
            {"power","M12 2 V12 M6.5 5 A9 9 0 1 0 17.5 5"},
            {"tray","M9 3 H15 Q17 3 18 6 L22 15 V19 Q22 21 20 21 H4 Q2 21 2 19 V15 L6 6 Q7 3 9 3 Z M2 15 H8 L10 17 H14 L16 15 H22"},
            {"mouse","M5 9 A7 7 0 1 1 19 9 V15 A7 7 0 1 1 5 15 Z M12 6 V10"},
            {"blur","M12 2 L18 10 A7.5 7.5 0 1 1 6 10 Z M9 14 Q9 17 12 18"},
            {"undo","M4 10 A8.5 8.5 0 1 1 5 17 M4 4 V10 H10"},
            {"folder","M2 6 Q2 4 4 4 H9 L12 7 H20 Q22 7 22 9 V18 Q22 20 20 20 H4 Q2 20 2 18 Z M2 10 H22"},
            {"edit","M15 5 L19 9 M4 16 L17 3 Q18 2 19 3 L21 5 Q22 6 21 7 L8 20 3 21 Z"}
        };

        internal static void Theme(bool light)
        {
            string[] names = "Base Side Panel Edge Text Soft Dim Accent Active Track Switch Field Hover Green Cyan Orange Pink".Split(' ');
            string[] values = (light ?
                "F5F6FC FFFFFF FFFFFF E3E5F0 1B2036 5B637C 69718A 6751DF EDEAFF BFC3D1 7862EE F4F5FA 0E35258E 158562 1478BA BF7117 B74F91" :
                "12131A 191A23 1F212D 2D2F40 F3F4FC B2B5C9 969AAF B2A4FF 332E50 44485D 8971FE 161721 10FFFFFF 58DDB2 73C5FF F6BC79 EFA6D2").Split(' ');
            for (int i = 0; i < names.Length; i++)
                Application.Current.Resources[names[i]] = B("#" + values[i]);
        }
        internal static SolidColorBrush B(string value)
        {
            if (!value.StartsWith("#")) return (SolidColorBrush)Application.Current.Resources[value];
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
            brush.Freeze();
            return brush;
        }
        internal static Brush Tint(string color, byte alpha)
        {
            var c = B(color).Color;
            c.A = alpha;
            return new SolidColorBrush(c);
        }
        internal static Brush Primary()
        {
            return new LinearGradientBrush(B("#8972FF").Color, B("#6950EA").Color, 15);
        }
        internal static Viewbox Icon(string name, double size, string color, double weight = 1.75)
        {
            var path = new Path { Data = Geometry.Parse(Paths[name]), Stroke = B(color), StrokeThickness = weight,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            if (name == "windows") { path.StrokeThickness = 0; path.Fill = B(color); }
            return new Viewbox { Width = size, Height = size, Child = new Grid { Width = 24, Height = 24, Children = { path } },
                VerticalAlignment = VerticalAlignment.Center };
        }
        internal static TextBlock T(string text, double size = 14, string color = "Text", bool bold = false)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = B(color), VerticalAlignment = VerticalAlignment.Center,
                FontFamily = Font, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
        }
        internal static Border Box(Brush bg, double radius, UIElement child = null, Brush edge = null)
        {
            return new Border { Background = bg, CornerRadius = new CornerRadius(radius), Child = child,
                BorderBrush = edge, BorderThickness = new Thickness(edge == null ? 0 : 1) };
        }
        internal static TElement Size<TElement>(TElement e, double width, double height) where TElement : FrameworkElement
        {
            e.Width = width; e.Height = height;
            return e;
        }
        internal static StackPanel Row(double gap, params FrameworkElement[] children)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var element in children)
            {
                if (row.Children.Count > 0) row.Children.Add(new Border { Width = gap });
                row.Children.Add(element);
            }
            return row;
        }
        internal static void Add(Panel parent, FrameworkElement child, double left, double top, double width = double.NaN, double height = double.NaN)
        {
            child.HorizontalAlignment = HorizontalAlignment.Left; child.VerticalAlignment = VerticalAlignment.Top;
            child.Margin = new Thickness(left, top, 0, 0);
            if (!double.IsNaN(width)) child.Width = width;
            if (!double.IsNaN(height)) child.Height = height;
            parent.Children.Add(child);
        }
        internal static Button Btn(FrameworkElement content, Action click, Brush back = null, double radius = 10, Brush edge = null)
        {
            var b = new Button { Content = content, Background = back ?? Brushes.Transparent, Tag = new CornerRadius(radius),
                BorderBrush = edge, BorderThickness = new Thickness(edge == null ? 0 : 1), Padding = new Thickness(0) };
            b.Click += delegate { click(); };
            return b;
        }
        internal static Button ActionButton(string text, Action action, bool primary = false)
        {
            return Btn(T(text, 14, primary ? "#FFFFFF" : "Text", true), action, primary ? Primary() : B("Field"), 10,
                primary ? null : B("Edge"));
        }
        internal static TElement Hint<TElement>(TElement e, string text) where TElement : FrameworkElement
        {
            e.ToolTip = text;
            AutomationProperties.SetName(e, text);
            return e;
        }
        internal static CheckBox Switch(bool value, string label, Func<bool, bool> change)
        {
            var toggle = new CheckBox { IsChecked = value };
            AutomationProperties.SetName(toggle, label);
            toggle.Click += delegate { if (!change(toggle.IsChecked == true)) toggle.IsChecked = !toggle.IsChecked; };
            return toggle;
        }
        internal static TextBox Input(string text, int length)
        {
            return new TextBox { Style = (Style)Application.Current.Resources["Input"], Text = text,
                MaxLength = length, CaretBrush = B("Text"), FontFamily = Font };
        }
        internal static PasswordBox Password()
        {
            var input = new PasswordBox { Style = (Style)Application.Current.Resources["Input"], MaxLength = 64,
                FontFamily = Font, CaretBrush = B("Text"), ContextMenu = null };
            InputMethod.SetIsInputMethodEnabled(input, false);
            return input;
        }
        internal static void Fade(UIElement element)
        {
#if !TEST
            if (SystemParameters.ClientAreaAnimation)
                element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
#endif
        }
    }
}
