using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using C1Border.Models;

namespace C1Border.Services
{
    public struct WatermarkOverlayPatch
    {
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public byte[] Pbgra32Pixels { get; }

        public bool IsEmpty => Width <= 0 || Height <= 0 || Pbgra32Pixels == null || Pbgra32Pixels.Length == 0;

        public WatermarkOverlayPatch(int x, int y, int width, int height, byte[] pbgra32Pixels)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Pbgra32Pixels = pbgra32Pixels;
        }
    }

    public static class WatermarkRenderer
    {
        private static readonly object LogoCacheLock = new object();
        private static readonly Dictionary<string, CachedLogo> LogoCache = new Dictionary<string, CachedLogo>(StringComparer.OrdinalIgnoreCase);

        private sealed class CachedLogo
        {
            public DateTime LastWriteUtc;
            public BitmapSource Image;
        }

        public static string ResolveTokens(string rawText, string sourceFileNameWithoutExtension)
        {
            if (string.IsNullOrEmpty(rawText))
                return "";

            string safeName = string.IsNullOrWhiteSpace(sourceFileNameWithoutExtension)
                ? "Photo"
                : sourceFileNameWithoutExtension;

            string result = rawText
                .Replace("{year}", DateTime.Now.Year.ToString(CultureInfo.InvariantCulture))
                .Replace("{YEAR}", DateTime.Now.Year.ToString(CultureInfo.InvariantCulture))
                .Replace("{filename}", safeName)
                .Replace("{FILENAME}", safeName);

            return result;
        }

        public static bool IsChromaticWatermark(BorderOptions options)
        {
            if (options == null || !options.HasActiveWatermark)
                return false;

            if (options.WatermarkMode == WatermarkMode.Image)
                return true;

            if (options.WatermarkMode == WatermarkMode.Text)
            {
                var c = options.ResolveWatermarkTextColor();
                return !(c.R == c.G && c.G == c.B);
            }

            return false;
        }

        public static WatermarkOverlayPatch RenderOverlayPatch(
            BorderInsets insets,
            BorderOptions options,
            string sourceFileNameWithoutExtension)
        {
            if (options == null || !options.HasActiveWatermark)
                return default(WatermarkOverlayPatch);

            double opacity = Clamp(options.WatermarkOpacity, 0.0, 100.0) / 100.0;
            if (opacity <= 0.0)
                return default(WatermarkOverlayPatch);

            int canvasW = insets.FinalWidth;
            int canvasH = insets.FinalHeight;
            if (canvasW <= 0 || canvasH <= 0)
                return default(WatermarkOverlayPatch);

            double photoShortEdge = Math.Max(1.0, Math.Min(insets.ImageWidth, insets.ImageHeight));
            bool centerVerticallyInStrip;
            Rect targetRect = ComputeTargetRect(insets, options.WatermarkTarget, out centerVerticallyInStrip);

            double contentW;
            double contentH;
            Action<DrawingContext> drawLocalContent;

            if (options.WatermarkMode == WatermarkMode.Text)
            {
                string resolvedText = ResolveTokens(options.WatermarkText, sourceFileNameWithoutExtension);
                if (string.IsNullOrWhiteSpace(resolvedText))
                    return default(WatermarkOverlayPatch);

                double fontSizePx = Math.Max(6.0, photoShortEdge * (Clamp(options.WatermarkTextSize, 0.5, 50.0) / 100.0));
                string familyName = string.IsNullOrWhiteSpace(options.WatermarkFontFamily)
                    ? "Segoe UI"
                    : options.WatermarkFontFamily.Trim();

                var typeface = new Typeface(
                    new FontFamily(familyName),
                    options.WatermarkFontItalic ? FontStyles.Italic : FontStyles.Normal,
                    options.WatermarkFontBold ? FontWeights.Bold : FontWeights.Normal,
                    FontStretches.Normal);

                var rgb = options.ResolveWatermarkTextColor();
                var textBrush = new SolidColorBrush(Color.FromRgb(rgb.R, rgb.G, rgb.B));
                textBrush.Freeze();

                var formatted = CreateFormattedText(resolvedText, typeface, fontSizePx, textBrush);
                if (formatted.Width <= 0 || formatted.Height <= 0)
                    return default(WatermarkOverlayPatch);

                contentW = formatted.Width;
                contentH = formatted.Height;

                FormattedText shadowFormatted = null;
                double shadowOffset = 0;
                if (options.WatermarkDropShadow)
                {
                    shadowOffset = Math.Max(1.0, fontSizePx * 0.045);
                    var shadowBrush = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0));
                    shadowBrush.Freeze();
                    shadowFormatted = CreateFormattedText(resolvedText, typeface, fontSizePx, shadowBrush);
                }

                drawLocalContent = dc =>
                {
                    double originX = -contentW / 2.0;
                    double originY = -contentH / 2.0;
                    if (shadowFormatted != null)
                    {
                        dc.DrawText(shadowFormatted, new Point(originX + shadowOffset, originY + shadowOffset));
                    }
                    dc.DrawText(formatted, new Point(originX, originY));
                };
            }
            else if (options.WatermarkMode == WatermarkMode.Image)
            {
                var logo = TryLoadLogoBitmap(options.WatermarkImagePath);
                if (logo == null || logo.PixelWidth <= 0 || logo.PixelHeight <= 0)
                    return default(WatermarkOverlayPatch);

                double scaleFraction = Clamp(options.WatermarkImageScale, 1.0, 100.0) / 100.0;
                double referenceWidth = Math.Max(1.0, insets.ImageWidth);
                contentW = Math.Max(4.0, referenceWidth * scaleFraction);
                contentH = Math.Max(4.0, contentW * (logo.PixelHeight / (double)logo.PixelWidth));

                // When placed inside a border mat strip, keep height tidy if logo would overflow vertically
                if (centerVerticallyInStrip && targetRect.Height >= 8.0 && contentH > targetRect.Height * 0.85)
                {
                    double fitScale = (targetRect.Height * 0.85) / contentH;
                    contentW *= fitScale;
                    contentH *= fitScale;
                }

                drawLocalContent = dc =>
                {
                    var rect = new Rect(-contentW / 2.0, -contentH / 2.0, contentW, contentH);
                    dc.DrawImage(logo, rect);
                };
            }
            else
            {
                return default(WatermarkOverlayPatch);
            }

            double marginPx = photoShortEdge * (Clamp(options.WatermarkMargin, 0.0, 50.0) / 100.0);
            double rotationDeg = Clamp(options.WatermarkRotation, -180.0, 180.0);

            // Compute rotated bounding box size around local origin (0,0)
            double pad = options.WatermarkMode == WatermarkMode.Text && options.WatermarkDropShadow
                ? Math.Max(4.0, contentH * 0.12)
                : 2.0;

            double halfW = contentW / 2.0 + pad;
            double halfH = contentH / 2.0 + pad;
            double rad = rotationDeg * Math.PI / 180.0;
            double cos = Math.Abs(Math.Cos(rad));
            double sin = Math.Abs(Math.Sin(rad));
            double rotHalfW = halfW * cos + halfH * sin;
            double rotHalfH = halfW * sin + halfH * cos;

            double centerX = ComputeAnchorCenterX(targetRect, options.WatermarkPosition, rotHalfW, marginPx);
            double centerY = ComputeAnchorCenterY(targetRect, options.WatermarkPosition, rotHalfH, marginPx, centerVerticallyInStrip);

            int patchLeft = Math.Max(0, (int)Math.Floor(centerX - rotHalfW - 2.0));
            int patchTop = Math.Max(0, (int)Math.Floor(centerY - rotHalfH - 2.0));
            int patchRight = Math.Min(canvasW, (int)Math.Ceiling(centerX + rotHalfW + 2.0));
            int patchBottom = Math.Min(canvasH, (int)Math.Ceiling(centerY + rotHalfH + 2.0));

            int patchW = patchRight - patchLeft;
            int patchH = patchBottom - patchTop;
            if (patchW <= 0 || patchH <= 0)
                return default(WatermarkOverlayPatch);

            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            TextOptions.SetTextFormattingMode(visual, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(visual, TextRenderingMode.Grayscale);

            using (var dc = visual.RenderOpen())
            {
                dc.PushOpacity(opacity);

                var transform = new TransformGroup();
                if (Math.Abs(rotationDeg) > 0.001)
                {
                    transform.Children.Add(new RotateTransform(rotationDeg));
                }
                transform.Children.Add(new TranslateTransform(centerX - patchLeft, centerY - patchTop));
                dc.PushTransform(transform);

                drawLocalContent(dc);

                dc.Pop();
                dc.Pop();
            }

            var rtb = new RenderTargetBitmap(patchW, patchH, 96.0, 96.0, PixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();

            int stride = checked(patchW * 4);
            byte[] pixels = new byte[checked(stride * patchH)];
            rtb.CopyPixels(pixels, stride, 0);

            return new WatermarkOverlayPatch(patchLeft, patchTop, patchW, patchH, pixels);
        }

        public static void BlendPatchOntoBuffer(
            byte[] dstPixels,
            int dstWidth,
            int dstHeight,
            int dstStride,
            PixelFormat dstFormat,
            WatermarkOverlayPatch patch)
        {
            if (patch.IsEmpty)
                return;

            int srcStride = patch.Width * 4;
            byte[] src = patch.Pbgra32Pixels;

            int startX = Math.Max(0, patch.X);
            int startY = Math.Max(0, patch.Y);
            int endX = Math.Min(dstWidth, patch.X + patch.Width);
            int endY = Math.Min(dstHeight, patch.Y + patch.Height);

            if (dstFormat == PixelFormats.Bgr24)
            {
                for (int y = startY; y < endY; y++)
                {
                    int srcRow = (y - patch.Y) * srcStride;
                    int dstRow = y * dstStride;
                    for (int x = startX; x < endX; x++)
                    {
                        int sIdx = srcRow + (x - patch.X) * 4;
                        byte sa = src[sIdx + 3];
                        if (sa == 0) continue;

                        int dIdx = dstRow + x * 3;
                        if (sa == 255)
                        {
                            dstPixels[dIdx] = src[sIdx];
                            dstPixels[dIdx + 1] = src[sIdx + 1];
                            dstPixels[dIdx + 2] = src[sIdx + 2];
                        }
                        else
                        {
                            int invA = 255 - sa;
                            dstPixels[dIdx] = ClampByte(src[sIdx] + (dstPixels[dIdx] * invA + 127) / 255);
                            dstPixels[dIdx + 1] = ClampByte(src[sIdx + 1] + (dstPixels[dIdx + 1] * invA + 127) / 255);
                            dstPixels[dIdx + 2] = ClampByte(src[sIdx + 2] + (dstPixels[dIdx + 2] * invA + 127) / 255);
                        }
                    }
                }
                return;
            }

            if (dstFormat == PixelFormats.Rgb24)
            {
                for (int y = startY; y < endY; y++)
                {
                    int srcRow = (y - patch.Y) * srcStride;
                    int dstRow = y * dstStride;
                    for (int x = startX; x < endX; x++)
                    {
                        int sIdx = srcRow + (x - patch.X) * 4;
                        byte sa = src[sIdx + 3];
                        if (sa == 0) continue;

                        int dIdx = dstRow + x * 3;
                        if (sa == 255)
                        {
                            dstPixels[dIdx] = src[sIdx + 2];
                            dstPixels[dIdx + 1] = src[sIdx + 1];
                            dstPixels[dIdx + 2] = src[sIdx];
                        }
                        else
                        {
                            int invA = 255 - sa;
                            dstPixels[dIdx] = ClampByte(src[sIdx + 2] + (dstPixels[dIdx] * invA + 127) / 255);
                            dstPixels[dIdx + 1] = ClampByte(src[sIdx + 1] + (dstPixels[dIdx + 1] * invA + 127) / 255);
                            dstPixels[dIdx + 2] = ClampByte(src[sIdx] + (dstPixels[dIdx + 2] * invA + 127) / 255);
                        }
                    }
                }
                return;
            }

            if (dstFormat == PixelFormats.Bgr32 || dstFormat == PixelFormats.Pbgra32)
            {
                bool hasAlpha = dstFormat == PixelFormats.Pbgra32;
                for (int y = startY; y < endY; y++)
                {
                    int srcRow = (y - patch.Y) * srcStride;
                    int dstRow = y * dstStride;
                    for (int x = startX; x < endX; x++)
                    {
                        int sIdx = srcRow + (x - patch.X) * 4;
                        byte sa = src[sIdx + 3];
                        if (sa == 0) continue;

                        int dIdx = dstRow + x * 4;
                        if (sa == 255)
                        {
                            dstPixels[dIdx] = src[sIdx];
                            dstPixels[dIdx + 1] = src[sIdx + 1];
                            dstPixels[dIdx + 2] = src[sIdx + 2];
                            dstPixels[dIdx + 3] = 255;
                        }
                        else
                        {
                            int invA = 255 - sa;
                            dstPixels[dIdx] = ClampByte(src[sIdx] + (dstPixels[dIdx] * invA + 127) / 255);
                            dstPixels[dIdx + 1] = ClampByte(src[sIdx + 1] + (dstPixels[dIdx + 1] * invA + 127) / 255);
                            dstPixels[dIdx + 2] = ClampByte(src[sIdx + 2] + (dstPixels[dIdx + 2] * invA + 127) / 255);
                            dstPixels[dIdx + 3] = hasAlpha
                                ? ClampByte(sa + (dstPixels[dIdx + 3] * invA + 127) / 255)
                                : (byte)255;
                        }
                    }
                }
                return;
            }

            if (dstFormat == PixelFormats.Bgra32)
            {
                for (int y = startY; y < endY; y++)
                {
                    int srcRow = (y - patch.Y) * srcStride;
                    int dstRow = y * dstStride;
                    for (int x = startX; x < endX; x++)
                    {
                        int sIdx = srcRow + (x - patch.X) * 4;
                        byte sa = src[sIdx + 3];
                        if (sa == 0) continue;

                        int dIdx = dstRow + x * 4;
                        byte da = dstPixels[dIdx + 3];
                        if (sa == 255)
                        {
                            dstPixels[dIdx] = src[sIdx];
                            dstPixels[dIdx + 1] = src[sIdx + 1];
                            dstPixels[dIdx + 2] = src[sIdx + 2];
                            dstPixels[dIdx + 3] = 255;
                        }
                        else if (da == 255)
                        {
                            int invA = 255 - sa;
                            dstPixels[dIdx] = ClampByte(src[sIdx] + (dstPixels[dIdx] * invA + 127) / 255);
                            dstPixels[dIdx + 1] = ClampByte(src[sIdx + 1] + (dstPixels[dIdx + 1] * invA + 127) / 255);
                            dstPixels[dIdx + 2] = ClampByte(src[sIdx + 2] + (dstPixels[dIdx + 2] * invA + 127) / 255);
                            dstPixels[dIdx + 3] = 255;
                        }
                        else
                        {
                            double saF = sa / 255.0;
                            double daF = da / 255.0;
                            double outA = saF + daF * (1.0 - saF);
                            if (outA <= 1e-6)
                            {
                                dstPixels[dIdx] = dstPixels[dIdx + 1] = dstPixels[dIdx + 2] = dstPixels[dIdx + 3] = 0;
                            }
                            else
                            {
                                double dstFactor = daF * (1.0 - saF);
                                dstPixels[dIdx] = ClampByte((int)Math.Round((src[sIdx] + dstPixels[dIdx] * dstFactor) / outA));
                                dstPixels[dIdx + 1] = ClampByte((int)Math.Round((src[sIdx + 1] + dstPixels[dIdx + 1] * dstFactor) / outA));
                                dstPixels[dIdx + 2] = ClampByte((int)Math.Round((src[sIdx + 2] + dstPixels[dIdx + 2] * dstFactor) / outA));
                                dstPixels[dIdx + 3] = ClampByte((int)Math.Round(outA * 255.0));
                            }
                        }
                    }
                }
                return;
            }

            if (dstFormat == PixelFormats.Rgb48)
            {
                for (int y = startY; y < endY; y++)
                {
                    int srcRow = (y - patch.Y) * srcStride;
                    int dstRow = y * dstStride;
                    for (int x = startX; x < endX; x++)
                    {
                        int sIdx = srcRow + (x - patch.X) * 4;
                        byte sa = src[sIdx + 3];
                        if (sa == 0) continue;

                        int dIdx = dstRow + x * 6;
                        int invA = 255 - sa;
                        ushort dr = (ushort)(dstPixels[dIdx] | (dstPixels[dIdx + 1] << 8));
                        ushort dg = (ushort)(dstPixels[dIdx + 2] | (dstPixels[dIdx + 3] << 8));
                        ushort db = (ushort)(dstPixels[dIdx + 4] | (dstPixels[dIdx + 5] << 8));

                        ushort nr = ClampUShort(src[sIdx + 2] * 257 + (dr * invA + 127) / 255);
                        ushort ng = ClampUShort(src[sIdx + 1] * 257 + (dg * invA + 127) / 255);
                        ushort nb = ClampUShort(src[sIdx] * 257 + (db * invA + 127) / 255);

                        dstPixels[dIdx] = (byte)(nr & 0xFF);
                        dstPixels[dIdx + 1] = (byte)(nr >> 8);
                        dstPixels[dIdx + 2] = (byte)(ng & 0xFF);
                        dstPixels[dIdx + 3] = (byte)(ng >> 8);
                        dstPixels[dIdx + 4] = (byte)(nb & 0xFF);
                        dstPixels[dIdx + 5] = (byte)(nb >> 8);
                    }
                }
                return;
            }

            if (dstFormat == PixelFormats.Rgba64 || dstFormat == PixelFormats.Prgba64)
            {
                for (int y = startY; y < endY; y++)
                {
                    int srcRow = (y - patch.Y) * srcStride;
                    int dstRow = y * dstStride;
                    for (int x = startX; x < endX; x++)
                    {
                        int sIdx = srcRow + (x - patch.X) * 4;
                        byte sa = src[sIdx + 3];
                        if (sa == 0) continue;

                        int dIdx = dstRow + x * 8;
                        int invA = 255 - sa;
                        ushort dr = (ushort)(dstPixels[dIdx] | (dstPixels[dIdx + 1] << 8));
                        ushort dg = (ushort)(dstPixels[dIdx + 2] | (dstPixels[dIdx + 3] << 8));
                        ushort db = (ushort)(dstPixels[dIdx + 4] | (dstPixels[dIdx + 5] << 8));
                        ushort da = (ushort)(dstPixels[dIdx + 6] | (dstPixels[dIdx + 7] << 8));

                        ushort nr = ClampUShort(src[sIdx + 2] * 257 + (dr * invA + 127) / 255);
                        ushort ng = ClampUShort(src[sIdx + 1] * 257 + (dg * invA + 127) / 255);
                        ushort nb = ClampUShort(src[sIdx] * 257 + (db * invA + 127) / 255);
                        ushort na = ClampUShort(sa * 257 + (da * invA + 127) / 255);

                        dstPixels[dIdx] = (byte)(nr & 0xFF);
                        dstPixels[dIdx + 1] = (byte)(nr >> 8);
                        dstPixels[dIdx + 2] = (byte)(ng & 0xFF);
                        dstPixels[dIdx + 3] = (byte)(ng >> 8);
                        dstPixels[dIdx + 4] = (byte)(nb & 0xFF);
                        dstPixels[dIdx + 5] = (byte)(nb >> 8);
                        dstPixels[dIdx + 6] = (byte)(na & 0xFF);
                        dstPixels[dIdx + 7] = (byte)(na >> 8);
                    }
                }
                return;
            }

            if (dstFormat == PixelFormats.Gray8)
            {
                for (int y = startY; y < endY; y++)
                {
                    int srcRow = (y - patch.Y) * srcStride;
                    int dstRow = y * dstStride;
                    for (int x = startX; x < endX; x++)
                    {
                        int sIdx = srcRow + (x - patch.X) * 4;
                        byte sa = src[sIdx + 3];
                        if (sa == 0) continue;

                        int dIdx = dstRow + x;
                        int grayPremul = (int)Math.Round(0.2126 * src[sIdx + 2] + 0.7152 * src[sIdx + 1] + 0.0722 * src[sIdx]);
                        int invA = 255 - sa;
                        dstPixels[dIdx] = ClampByte(grayPremul + (dstPixels[dIdx] * invA + 127) / 255);
                    }
                }
                return;
            }

            if (dstFormat == PixelFormats.Gray16)
            {
                for (int y = startY; y < endY; y++)
                {
                    int srcRow = (y - patch.Y) * srcStride;
                    int dstRow = y * dstStride;
                    for (int x = startX; x < endX; x++)
                    {
                        int sIdx = srcRow + (x - patch.X) * 4;
                        byte sa = src[sIdx + 3];
                        if (sa == 0) continue;

                        int dIdx = dstRow + x * 2;
                        int grayPremul8 = (int)Math.Round(0.2126 * src[sIdx + 2] + 0.7152 * src[sIdx + 1] + 0.0722 * src[sIdx]);
                        ushort dg = (ushort)(dstPixels[dIdx] | (dstPixels[dIdx + 1] << 8));
                        int invA = 255 - sa;
                        ushort ng = ClampUShort(grayPremul8 * 257 + (dg * invA + 127) / 255);
                        dstPixels[dIdx] = (byte)(ng & 0xFF);
                        dstPixels[dIdx + 1] = (byte)(ng >> 8);
                    }
                }
            }
        }

        private static Rect ComputeTargetRect(BorderInsets insets, WatermarkTarget target, out bool centerVerticallyInStrip)
        {
            centerVerticallyInStrip = false;
            switch (target)
            {
                case WatermarkTarget.Canvas:
                    return new Rect(0, 0, insets.FinalWidth, insets.FinalHeight);

                case WatermarkTarget.BottomBorder:
                    if (insets.Bottom >= 4)
                    {
                        centerVerticallyInStrip = true;
                        return new Rect(insets.Left, insets.Top + insets.ImageHeight, insets.ImageWidth, insets.Bottom);
                    }
                    return new Rect(insets.Left, insets.Top, insets.ImageWidth, insets.ImageHeight);

                case WatermarkTarget.TopBorder:
                    if (insets.Top >= 4)
                    {
                        centerVerticallyInStrip = true;
                        return new Rect(insets.Left, 0, insets.ImageWidth, insets.Top);
                    }
                    return new Rect(insets.Left, insets.Top, insets.ImageWidth, insets.ImageHeight);

                case WatermarkTarget.Image:
                default:
                    return new Rect(insets.Left, insets.Top, insets.ImageWidth, insets.ImageHeight);
            }
        }

        private static double ComputeAnchorCenterX(Rect rect, WatermarkPosition position, double halfWidth, double marginPx)
        {
            switch (position)
            {
                case WatermarkPosition.TopLeft:
                case WatermarkPosition.MiddleLeft:
                case WatermarkPosition.BottomLeft:
                    return rect.Left + marginPx + halfWidth;

                case WatermarkPosition.TopRight:
                case WatermarkPosition.MiddleRight:
                case WatermarkPosition.BottomRight:
                    return rect.Right - marginPx - halfWidth;

                case WatermarkPosition.TopCenter:
                case WatermarkPosition.Center:
                case WatermarkPosition.BottomCenter:
                default:
                    return rect.Left + rect.Width / 2.0;
            }
        }

        private static double ComputeAnchorCenterY(
            Rect rect,
            WatermarkPosition position,
            double halfHeight,
            double marginPx,
            bool centerVerticallyInStrip)
        {
            if (centerVerticallyInStrip)
                return rect.Top + rect.Height / 2.0;

            switch (position)
            {
                case WatermarkPosition.TopLeft:
                case WatermarkPosition.TopCenter:
                case WatermarkPosition.TopRight:
                    return rect.Top + marginPx + halfHeight;

                case WatermarkPosition.BottomLeft:
                case WatermarkPosition.BottomCenter:
                case WatermarkPosition.BottomRight:
                    return rect.Bottom - marginPx - halfHeight;

                case WatermarkPosition.MiddleLeft:
                case WatermarkPosition.Center:
                case WatermarkPosition.MiddleRight:
                default:
                    return rect.Top + rect.Height / 2.0;
            }
        }

        private static FormattedText CreateFormattedText(string text, Typeface typeface, double fontSizePx, Brush brush)
        {
            return new FormattedText(
                text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSizePx,
                brush,
                1.0);
        }

        public static BitmapSource TryLoadLogoBitmap(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(path.Trim());
            }
            catch
            {
                return null;
            }

            if (!File.Exists(fullPath))
                return null;

            DateTime lastWriteUtc = File.GetLastWriteTimeUtc(fullPath);

            lock (LogoCacheLock)
            {
                if (LogoCache.TryGetValue(fullPath, out var cached) && cached.LastWriteUtc == lastWriteUtc)
                    return cached.Image;
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(fullPath);
                using (var ms = new MemoryStream(bytes, writable: false))
                {
                    var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    if (decoder.Frames.Count == 0)
                        return null;

                    var frame = decoder.Frames[0];
                    BitmapSource img = frame;
                    if (img.Format != PixelFormats.Pbgra32 && img.Format != PixelFormats.Bgra32)
                    {
                        var conv = new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0);
                        conv.Freeze();
                        img = conv;
                    }
                    else if (!img.IsFrozen)
                    {
                        img.Freeze();
                    }

                    lock (LogoCacheLock)
                    {
                        if (LogoCache.Count > 16)
                            LogoCache.Clear();

                        LogoCache[fullPath] = new CachedLogo
                        {
                            LastWriteUtc = lastWriteUtc,
                            Image = img
                        };
                    }

                    return img;
                }
            }
            catch
            {
                return null;
            }
        }

        private static double Clamp(double value, double min, double max)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static byte ClampByte(int value)
        {
            if (value <= 0) return 0;
            if (value >= 255) return 255;
            return (byte)value;
        }

        private static ushort ClampUShort(int value)
        {
            if (value <= 0) return 0;
            if (value >= 65535) return 65535;
            return (ushort)value;
        }
    }
}
