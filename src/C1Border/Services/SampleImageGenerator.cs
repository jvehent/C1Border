using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace C1Border.Services
{
    public enum SampleOrientation
    {
        Landscape3x2,
        Portrait2x3,
        Square1x1
    }

    public sealed class SamplePhoto
    {
        public string DisplayName { get; }
        public BitmapSource PreviewBitmap { get; }
        public int SimulatedOriginalWidth { get; }
        public int SimulatedOriginalHeight { get; }

        public SamplePhoto(string displayName, BitmapSource previewBitmap, int simulatedOriginalWidth, int simulatedOriginalHeight)
        {
            DisplayName = displayName;
            PreviewBitmap = previewBitmap;
            SimulatedOriginalWidth = simulatedOriginalWidth;
            SimulatedOriginalHeight = simulatedOriginalHeight;
        }
    }

    public static class SampleImageGenerator
    {
        public static SamplePhoto Create(SampleOrientation orientation)
        {
            int previewW;
            int previewH;
            int origW;
            int origH;
            string name;

            switch (orientation)
            {
                case SampleOrientation.Portrait2x3:
                    previewW = 640;
                    previewH = 960;
                    origW = 4000;
                    origH = 6000;
                    name = "Sample_Portrait";
                    break;

                case SampleOrientation.Square1x1:
                    previewW = 800;
                    previewH = 800;
                    origW = 4000;
                    origH = 4000;
                    name = "Sample_Square";
                    break;

                case SampleOrientation.Landscape3x2:
                default:
                    previewW = 960;
                    previewH = 640;
                    origW = 6000;
                    origH = 4000;
                    name = "Sample_Landscape";
                    break;
            }

            var bmp = RenderScenicPhoto(previewW, previewH);
            return new SamplePhoto(name, bmp, origW, origH);
        }

        private static BitmapSource RenderScenicPhoto(int width, int height)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                // Twilight golden-hour sky gradient (gives bright & dark tones to test watermarks + borders)
                var skyBrush = new LinearGradientBrush
                {
                    StartPoint = new Point(0.5, 0.0),
                    EndPoint = new Point(0.5, 0.68)
                };
                skyBrush.GradientStops.Add(new GradientStop(Color.FromRgb(22, 34, 58), 0.0));
                skyBrush.GradientStops.Add(new GradientStop(Color.FromRgb(58, 76, 108), 0.35));
                skyBrush.GradientStops.Add(new GradientStop(Color.FromRgb(186, 128, 96), 0.72));
                skyBrush.GradientStops.Add(new GradientStop(Color.FromRgb(242, 198, 134), 1.0));
                skyBrush.Freeze();
                dc.DrawRectangle(skyBrush, null, new Rect(0, 0, width, height * 0.68));

                // Soft setting sun glow
                var sunCenter = new Point(width * 0.62, height * 0.50);
                var sunBrush = new RadialGradientBrush
                {
                    Center = new Point(0.5, 0.5),
                    GradientOrigin = new Point(0.5, 0.5),
                    RadiusX = 0.5,
                    RadiusY = 0.5
                };
                sunBrush.GradientStops.Add(new GradientStop(Color.FromArgb(245, 255, 244, 214), 0.0));
                sunBrush.GradientStops.Add(new GradientStop(Color.FromArgb(140, 255, 204, 136), 0.32));
                sunBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 240, 150, 96), 1.0));
                sunBrush.Freeze();
                double sunR = Math.Min(width, height) * 0.28;
                dc.DrawEllipse(sunBrush, null, sunCenter, sunR, sunR);

                // Distant mountain ridge
                DrawRidge(dc, width, height, 0.57, 0.11, 2.3, 0.7, Color.FromRgb(64, 68, 86));

                // Mid mountain ridge
                DrawRidge(dc, width, height, 0.63, 0.09, 3.6, 2.1, Color.FromRgb(42, 48, 62));

                // Calm lake reflection
                double waterTop = height * 0.64;
                var waterBrush = new LinearGradientBrush
                {
                    StartPoint = new Point(0.5, 0.0),
                    EndPoint = new Point(0.5, 1.0)
                };
                waterBrush.GradientStops.Add(new GradientStop(Color.FromRgb(166, 126, 102), 0.0));
                waterBrush.GradientStops.Add(new GradientStop(Color.FromRgb(44, 58, 76), 0.35));
                waterBrush.GradientStops.Add(new GradientStop(Color.FromRgb(20, 28, 38), 1.0));
                waterBrush.Freeze();
                dc.DrawRectangle(waterBrush, null, new Rect(0, waterTop, width, height - waterTop));

                // Subtle golden shimmer on water
                var shimmerBrush = new LinearGradientBrush
                {
                    StartPoint = new Point(0.0, 0.5),
                    EndPoint = new Point(1.0, 0.5)
                };
                shimmerBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 210, 150), 0.0));
                shimmerBrush.GradientStops.Add(new GradientStop(Color.FromArgb(105, 255, 214, 158), 0.5));
                shimmerBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 210, 150), 1.0));
                shimmerBrush.Freeze();
                for (int i = 0; i < 12; i++)
                {
                    double t = i / 11.0;
                    double y = waterTop + t * (height - waterTop) * 0.75;
                    double w = width * (0.14 + 0.16 * (1.0 - t));
                    double h = Math.Max(1.5, height * 0.005);
                    dc.DrawRectangle(shimmerBrush, null, new Rect(sunCenter.X - w / 2.0, y, w, h));
                }

                // Foreground dark headland
                DrawRidge(dc, width, height, 0.84, 0.06, 1.8, 4.4, Color.FromRgb(16, 20, 26));
            }

            var rtb = new RenderTargetBitmap(width, height, 96.0, 96.0, PixelFormats.Pbgra32);
            rtb.Render(visual);
            var bgr = new FormatConvertedBitmap(rtb, PixelFormats.Bgr24, null, 0);
            bgr.Freeze();
            return bgr;
        }

        private static void DrawRidge(
            DrawingContext dc,
            int width,
            int height,
            double baseYFrac,
            double ampFrac,
            double freq,
            double phase,
            Color color)
        {
            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                ctx.BeginFigure(new Point(0, height), isFilled: true, isClosed: true);
                int steps = 48;
                for (int i = 0; i <= steps; i++)
                {
                    double u = i / (double)steps;
                    double x = u * width;
                    double wave = Math.Sin(u * Math.PI * freq + phase) * 0.55
                                + Math.Sin(u * Math.PI * (freq * 2.1) + phase * 1.7) * 0.30
                                + Math.Cos(u * Math.PI * (freq * 3.7) - phase) * 0.15;
                    double y = height * (baseYFrac - ampFrac * (0.5 + 0.5 * wave));
                    ctx.LineTo(new Point(x, y), isStroked: false, isSmoothJoin: false);
                }
                ctx.LineTo(new Point(width, height), isStroked: false, isSmoothJoin: false);
            }
            geom.Freeze();

            var brush = new SolidColorBrush(color);
            brush.Freeze();
            dc.DrawGeometry(brush, null, geom);
        }
    }
}
