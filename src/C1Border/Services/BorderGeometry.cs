using System;
using System.Globalization;
using C1Border.Models;

namespace C1Border.Services
{
    public struct BorderInsets
    {
        public int Top { get; }
        public int Bottom { get; }
        public int Left { get; }
        public int Right { get; }
        public int ImageWidth { get; }
        public int ImageHeight { get; }

        public int FinalWidth => ImageWidth + Left + Right;
        public int FinalHeight => ImageHeight + Top + Bottom;
        public bool IsZero => Top == 0 && Bottom == 0 && Left == 0 && Right == 0;

        public BorderInsets(int imageWidth, int imageHeight, int top, int bottom, int left, int right)
        {
            ImageWidth = imageWidth;
            ImageHeight = imageHeight;
            Top = top;
            Bottom = bottom;
            Left = left;
            Right = right;
        }
    }

    public static class BorderGeometry
    {
        public const int MaxOutputDimension = 65000;

        public static BorderInsets Calculate(int imageWidth, int imageHeight, BorderOptions options)
        {
            if (imageWidth <= 0)
                throw new ArgumentOutOfRangeException(nameof(imageWidth), "Image width must be positive.");
            if (imageHeight <= 0)
                throw new ArgumentOutOfRangeException(nameof(imageHeight), "Image height must be positive.");
            if (options == null)
                throw new ArgumentNullException(nameof(options));

            int top, bottom, left, right;
            if (options.Mode == BorderMode.CustomSides)
            {
                top = ToPixels(options.TopThickness, imageWidth, imageHeight, options.Unit);
                bottom = ToPixels(options.BottomThickness, imageWidth, imageHeight, options.Unit);
                left = ToPixels(options.LeftThickness, imageWidth, imageHeight, options.Unit);
                right = ToPixels(options.RightThickness, imageWidth, imageHeight, options.Unit);
            }
            else
            {
                int uniform = ToPixels(options.UniformThickness, imageWidth, imageHeight, options.Unit);
                top = uniform;
                bottom = uniform;
                left = uniform;
                right = uniform;
            }

            if (TryParseAspectRatio(options.TargetAspectRatio, out double targetRatio))
            {
                long baseW = (long)imageWidth + left + right;
                long baseH = (long)imageHeight + top + bottom;
                double currentRatio = (double)baseW / baseH;

                if (currentRatio < targetRatio - 1e-9)
                {
                    long desiredW = (long)Math.Round(baseH * targetRatio, MidpointRounding.AwayFromZero);
                    long extraW = Math.Max(0, desiredW - baseW);
                    int addLeft = (int)(extraW / 2);
                    int addRight = (int)(extraW - addLeft);
                    left += addLeft;
                    right += addRight;
                }
                else if (currentRatio > targetRatio + 1e-9)
                {
                    long desiredH = (long)Math.Round(baseW / targetRatio, MidpointRounding.AwayFromZero);
                    long extraH = Math.Max(0, desiredH - baseH);
                    int addTop = (int)(extraH / 2);
                    int addBottom = (int)(extraH - addTop);
                    top += addTop;
                    bottom += addBottom;
                }
            }

            long finalW = (long)imageWidth + left + right;
            long finalH = (long)imageHeight + top + bottom;
            if (finalW > MaxOutputDimension || finalH > MaxOutputDimension)
            {
                throw new InvalidOperationException(
                    $"Resulting image dimensions ({finalW} x {finalH}) exceed the maximum supported size of {MaxOutputDimension} px.");
            }

            return new BorderInsets(imageWidth, imageHeight, top, bottom, left, right);
        }

        public static int ToPixels(double rawValue, int imageWidth, int imageHeight, BorderUnit unit)
        {
            if (rawValue <= 0 || double.IsNaN(rawValue) || double.IsInfinity(rawValue))
                return 0;

            double px;
            switch (unit)
            {
                case BorderUnit.PercentLongEdge:
                    px = Math.Max(imageWidth, imageHeight) * (rawValue / 100.0);
                    break;
                case BorderUnit.PercentShortEdge:
                    px = Math.Min(imageWidth, imageHeight) * (rawValue / 100.0);
                    break;
                case BorderUnit.Pixels:
                default:
                    px = rawValue;
                    break;
            }

            return (int)Math.Round(px, MidpointRounding.AwayFromZero);
        }

        public static bool TryParseAspectRatio(string aspectId, out double ratio)
        {
            ratio = 0;
            if (string.IsNullOrWhiteSpace(aspectId) ||
                string.Equals(aspectId, SettingsKeys.AspectKeep, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var parts = aspectId.Split(':');
            if (parts.Length != 2)
                return false;

            if (double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double w) &&
                double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double h) &&
                w > 0 && h > 0)
            {
                ratio = w / h;
                return true;
            }

            return false;
        }
    }
}
