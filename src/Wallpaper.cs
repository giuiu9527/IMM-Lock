using System;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;
using Screen = System.Windows.Forms.Screen;

namespace ImmLock
{
    internal sealed class Wallpaper : UI
    {
        static readonly string[] Files = { "snow.jpg", "lake.jpg", "coast.jpg", "aurora.jpg", "mist.jpg" };
        internal static readonly string[] Names = { "星夜雪峰", "林间小屋", "落日海岸", "北境极光", "云雾山谷", "模糊桌面", "自定义" };
        internal const int Desktop = 5, Custom = 6;
        static BitmapSource[] thumbs = new BitmapSource[Files.Length];
        static int last = -1;
        static BitmapSource cached;
        static readonly CultureInfo ChineseDate = CultureInfo.GetCultureInfo("zh-CN");
        readonly Grid backdrop;
        readonly Border shade;
        readonly Grid content;
        readonly TextBlock time, date, message;
        readonly StackPanel clock;
        readonly Settings settings;
        readonly bool full;
        readonly double scale;

        internal static BitmapSource Decode(Stream data, int width)
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.StreamSource = data;
            image.DecodePixelWidth = width;
            image.EndInit();
            image.Freeze();
            return image;
        }

        static BitmapSource CustomImage(string path, int width)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) || path.StartsWith(@"\\"))
                throw new IOException("请选择本地图片。");
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length > 60 * 1024 * 1024) throw new IOException("图片过大。");
                var frame = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                int w = frame.PixelWidth, h = frame.PixelHeight;
                if (w < 1 || h < 1 || (long)w * h > 80000000) throw new IOException("图片尺寸过大。");
                width = Math.Max(1, Math.Min(w, (int)(Math.Min(1.0, w / (double)h) * width)));
                stream.Position = 0;
                return Decode(stream, width);
            }
        }
        internal static void CheckFile(string path) { CustomImage(path, 1440); }

        internal static BitmapSource Photo(int index, string path, bool full, bool thumb = false)
        {
            if (index == Custom)
            {
                try { return CustomImage(path, full ? 4096 : thumb ? 240 : 1440); }
                catch (Exception) { index = 0; }
            }
            if (index == Desktop) return null;
            if (thumb && thumbs[index] != null) return thumbs[index];
            if (!full && !thumb && last == index) return cached;
            using (var stream = Asset(Files[index]))
            {
                var result = Decode(stream, full ? 0 : thumb ? 240 : 1500);
                if (thumb) thumbs[index] = result;
                else if (!full) { last = index; cached = result; }
                return result;
            }
        }

        // Never persist desktop captures. Only a tiny, low-detail copy goes to WPF.
        internal static BitmapSource Capture(Screen screen, int blur)
        {
            try
            {
                var bounds = screen.Bounds;
                int step = 24 + blur;
                using (var original = new Drawing.Bitmap(bounds.Width, bounds.Height))
                using (var tiny = new Drawing.Bitmap(Math.Max(2, bounds.Width / step), Math.Max(2, bounds.Height / step)))
                using (var data = new MemoryStream())
                {
                    using (var g = Drawing.Graphics.FromImage(original))
                        g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size);
                    using (var g = Drawing.Graphics.FromImage(tiny))
                    {
                        g.InterpolationMode = Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(original, 0, 0, tiny.Width, tiny.Height);
                    }
                    tiny.Save(data, Drawing.Imaging.ImageFormat.Png);
                    data.Position = 0;
                    return Decode(data, 0);
                }
            }
            catch (Exception) { return null; }
        }

        internal static Brush Picture(BitmapSource photo)
        {
            if (photo != null) return new ImageBrush(photo) { Stretch = Stretch.UniformToFill };
            return new LinearGradientBrush {
                StartPoint = new Point(0, 0), EndPoint = new Point(1, 1),
                GradientStops = { new GradientStop(B("#252451").Color,0), new GradientStop(B("#9D88D8").Color,.4),
                    new GradientStop(B("#5089B7").Color,.75), new GradientStop(B("#344469").Color,1) } };
        }
        internal Wallpaper(Settings options, Grid root, double height, bool fullscreen, BitmapSource source)
        {
            settings = options;
            full = fullscreen;
            scale = full ? Math.Max(0.66, Math.Min(1.65, height / 940)) : height / 302;
            root.Background = B("#0F1020");
            root.ClipToBounds = true;
            backdrop = new Grid { Background = Picture(source) };
            RenderOptions.SetBitmapScalingMode(backdrop, BitmapScalingMode.HighQuality);
            root.Children.Add(backdrop);
            shade = new Border { Background = B("#080A20") };
            root.Children.Add(shade);
            var gradient = new LinearGradientBrush { StartPoint = new Point(0,.15), EndPoint = new Point(0,1),
                GradientStops = { new GradientStop(B("#05121945").Color,0), new GradientStop(B("#10141946").Color,.47),
                    new GradientStop(B("#89070819").Color,1) } };
            root.Children.Add(new Border { Background = gradient });
            content = new Grid { IsHitTestVisible = false };
            root.Children.Add(content);
            clock = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0,0,0,full ? 184 * scale : 18 * scale) };
            var mark = Icon("lock", (full ? 32 : 21) * scale, "#FFFFFF", 1.9);
            mark.Margin = new Thickness(0, 0, 0, (full ? 13 : 4) * scale);
            clock.Children.Add(mark);
            time = T("", (full ? 116 : 68) * scale, "#FFFFFF");
            time.FontWeight = FontWeights.SemiBold;
            time.TextAlignment = TextAlignment.Center;
            time.LineHeight = time.FontSize * 1.18;
            time.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            clock.Children.Add(time);
            date = T("", (full ? 22 : 15) * scale, "#FFFFFF");
            date.TextAlignment = TextAlignment.Center;
            date.Margin = new Thickness(0, (full ? 8 : 3) * scale, 0, 0);
            clock.Children.Add(date);
            message = T("", (full ? 18 : 13) * scale, "#FFFFFF");
            message.HorizontalAlignment = HorizontalAlignment.Center;
            message.MaxWidth = full ? 600 : 420;
            message.TextTrimming = TextTrimming.CharacterEllipsis;
            message.Margin = new Thickness(0, (full ? 22 : 9) * scale, 0, 0);
            clock.Children.Add(message);
            clock.Effect = new DropShadowEffect { ShadowDepth = 2, BlurRadius = 15, Opacity = .5, Color = Colors.MidnightBlue };
            content.Children.Add(clock);
            Update();
        }
        internal void Update()
        {
            shade.Opacity = settings.Darkness / 100.0;
            double radius = settings.Wallpaper == Desktop ? 35 + settings.Blur / 2 : settings.Blur;
            radius *= full ? scale : scale * .5;
            backdrop.Margin = new Thickness(-radius);
            backdrop.Effect = radius > 0 ? new BlurEffect { Radius = radius, RenderingBias = RenderingBias.Performance } : null;
            time.Visibility = date.Visibility = settings.Clock ? Visibility.Visible : Visibility.Collapsed;
            message.Text = settings.Message;
            message.Visibility = string.IsNullOrWhiteSpace(settings.Message) ? Visibility.Collapsed : Visibility.Visible;
            Tick();
        }
        internal void Tick()
        {
            var now = DateTime.Now;
            time.Text = now.ToString(settings.Seconds ? "HH:mm:ss" : "HH:mm", CultureInfo.InvariantCulture);
            date.Text = now.ToString("M月d日   dddd", ChineseDate);
        }
    }
}
