using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using C1Border.Models;

namespace C1Border.Services
{
    public sealed class PreviewProxyImage
    {
        public string SourcePath { get; }
        public string DisplayName { get; }
        public BitmapSource PreviewBitmap { get; }
        public int OriginalWidth { get; }
        public int OriginalHeight { get; }

        public PreviewProxyImage(string sourcePath, string displayName, BitmapSource previewBitmap, int originalWidth, int originalHeight)
        {
            SourcePath = sourcePath;
            DisplayName = displayName;
            PreviewBitmap = previewBitmap;
            OriginalWidth = originalWidth;
            OriginalHeight = originalHeight;
        }
    }

    public static class BorderImageProcessor
    {
        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".tif", ".tiff"
        };

        public static bool IsSupportedExtension(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;
            var ext = Path.GetExtension(path);
            return !string.IsNullOrEmpty(ext) && SupportedExtensions.Contains(ext);
        }

        public static bool IsSupportedExtensionName(string extWithoutDot)
        {
            if (string.IsNullOrWhiteSpace(extWithoutDot))
                return false;
            var normalized = extWithoutDot.StartsWith(".", StringComparison.Ordinal)
                ? extWithoutDot
                : "." + extWithoutDot;
            return SupportedExtensions.Contains(normalized);
        }

        public static PreviewProxyImage LoadPreviewProxy(string inputPath, int maxLongEdge = 1280)
        {
            if (string.IsNullOrWhiteSpace(inputPath))
                throw new ArgumentNullException(nameof(inputPath));
            if (!File.Exists(inputPath))
                throw new FileNotFoundException("Preview image file was not found.", inputPath);

            byte[] inputBytes = File.ReadAllBytes(inputPath);
            BitmapSource oriented;

            using (var ms = new MemoryStream(inputBytes, writable: false))
            {
                var decoder = BitmapDecoder.Create(
                    ms,
                    BitmapCreateOptions.None,
                    BitmapCacheOption.OnLoad);

                if (decoder.Frames.Count == 0)
                    throw new InvalidOperationException($"Image file '{inputPath}' contains no frames.");

                var frame = decoder.Frames[0];
                BitmapMetadata meta = null;
                if (frame.Metadata is BitmapMetadata rawMeta)
                {
                    try { meta = rawMeta.Clone() as BitmapMetadata; }
                    catch { meta = null; }
                }

                oriented = ApplyExifOrientationIfNeeded(frame, meta);
            }

            int origW = oriented.PixelWidth;
            int origH = oriented.PixelHeight;

            BitmapSource working = oriented;
            int longEdge = Math.Max(origW, origH);
            if (maxLongEdge > 0 && longEdge > maxLongEdge)
            {
                double scale = maxLongEdge / (double)longEdge;
                var scaled = new TransformedBitmap(working, new ScaleTransform(scale, scale));
                scaled.Freeze();
                working = scaled;
            }

            if (working.Format != PixelFormats.Bgr24)
            {
                var conv = new FormatConvertedBitmap(working, PixelFormats.Bgr24, null, 0);
                conv.Freeze();
                working = conv;
            }
            else if (!working.IsFrozen)
            {
                working.Freeze();
            }

            return new PreviewProxyImage(
                inputPath,
                Path.GetFileNameWithoutExtension(inputPath),
                working,
                origW,
                origH);
        }

        public static BitmapSource RenderPreview(
            BitmapSource previewSource,
            int originalWidth,
            int originalHeight,
            BorderOptions options,
            string sourceFileNameWithoutExtension,
            out BorderInsets realInsets)
        {
            if (previewSource == null)
                throw new ArgumentNullException(nameof(previewSource));
            if (options == null)
                throw new ArgumentNullException(nameof(options));

            int origW = originalWidth > 0 ? originalWidth : previewSource.PixelWidth;
            int origH = originalHeight > 0 ? originalHeight : previewSource.PixelHeight;

            realInsets = BorderGeometry.Calculate(origW, origH, options);

            double scaleX = previewSource.PixelWidth / (double)origW;
            double scaleY = previewSource.PixelHeight / (double)origH;

            int pTop = ScaleInset(realInsets.Top, scaleY);
            int pBottom = ScaleInset(realInsets.Bottom, scaleY);
            int pLeft = ScaleInset(realInsets.Left, scaleX);
            int pRight = ScaleInset(realInsets.Right, scaleX);

            var scaledInsets = new BorderInsets(
                previewSource.PixelWidth,
                previewSource.PixelHeight,
                pTop,
                pBottom,
                pLeft,
                pRight);

            var borderColor = options.ResolveBorderColor();
            bool unusedPreserve;
            var workingSource = PreparePixelFormat(previewSource, borderColor, options, out unusedPreserve);

            return CompositeBorderAndWatermark(
                workingSource,
                scaledInsets,
                borderColor,
                options,
                sourceFileNameWithoutExtension,
                96.0,
                96.0);
        }

        public static void AddBorder(string inputPath, string outputPath, BorderOptions options)
        {
            if (string.IsNullOrWhiteSpace(inputPath))
                throw new ArgumentNullException(nameof(inputPath));
            if (string.IsNullOrWhiteSpace(outputPath))
                throw new ArgumentNullException(nameof(outputPath));
            if (options == null)
                throw new ArgumentNullException(nameof(options));
            if (!File.Exists(inputPath))
                throw new FileNotFoundException("Input image file was not found.", inputPath);
            if (!IsSupportedExtension(inputPath))
                throw new NotSupportedException($"Unsupported input image format: '{Path.GetExtension(inputPath)}'. Supported formats: JPEG, PNG, TIFF.");

            var outExt = Path.GetExtension(outputPath);
            if (string.IsNullOrEmpty(outExt) || !SupportedExtensions.Contains(outExt))
                throw new NotSupportedException($"Unsupported output image format: '{outExt}'. Supported formats: JPEG, PNG, TIFF.");

            var outDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outDir))
                Directory.CreateDirectory(outDir);

            // Read entire input file into memory so the source handle is closed immediately
            // (enables safe atomic in-place replacement when inputPath == outputPath).
            byte[] inputBytes = File.ReadAllBytes(inputPath);

            BitmapSource sourceBitmap;
            BitmapMetadata clonedMetadata = null;
            ReadOnlyCollection<ColorContext> colorContexts = null;
            double dpiX;
            double dpiY;
            TiffCompressOption? sourceTiffCompression = null;

            using (var ms = new MemoryStream(inputBytes, writable: false))
            {
                var decoder = BitmapDecoder.Create(
                    ms,
                    BitmapCreateOptions.PreservePixelFormat,
                    BitmapCacheOption.OnLoad);

                if (decoder.Frames.Count == 0)
                    throw new InvalidOperationException($"Image file '{inputPath}' contains no frames.");

                var frame = decoder.Frames[0];
                dpiX = frame.DpiX > 0 ? frame.DpiX : 96.0;
                dpiY = frame.DpiY > 0 ? frame.DpiY : 96.0;

                if (frame.ColorContexts != null && frame.ColorContexts.Count > 0)
                    colorContexts = frame.ColorContexts;

                if (frame.Metadata is BitmapMetadata rawMeta)
                {
                    try
                    {
                        clonedMetadata = rawMeta.Clone() as BitmapMetadata;
                    }
                    catch
                    {
                        clonedMetadata = null;
                    }
                }

                sourceTiffCompression = TryReadTiffCompression(clonedMetadata);
                sourceBitmap = ApplyExifOrientationIfNeeded(frame, clonedMetadata);
            }

            var insets = BorderGeometry.Calculate(sourceBitmap.PixelWidth, sourceBitmap.PixelHeight, options);

            // Zero border AND no watermark fast path: avoid unnecessary re-encoding
            if (insets.IsZero && !options.HasActiveWatermark)
            {
                if (!PathsEqual(inputPath, outputPath))
                {
                    WriteBytesAtomically(outputPath, inputBytes);
                }
                return;
            }

            var borderColor = options.ResolveBorderColor();
            bool preserveColorContexts;
            var workingSource = PreparePixelFormat(sourceBitmap, borderColor, options, out preserveColorContexts);
            if (!preserveColorContexts)
                colorContexts = null;

            string sourceBaseName = Path.GetFileNameWithoutExtension(inputPath);
            var borderedSource = CompositeBorderAndWatermark(
                workingSource,
                insets,
                borderColor,
                options,
                sourceBaseName,
                dpiX,
                dpiY);

            SaveImageAtomically(
                outputPath,
                outExt,
                borderedSource,
                clonedMetadata,
                colorContexts,
                ClampQuality(options.JpegQuality),
                sourceTiffCompression);
        }

        private static int ScaleInset(int realInset, double scale)
        {
            if (realInset <= 0)
                return 0;
            int scaled = (int)Math.Round(realInset * scale, MidpointRounding.AwayFromZero);
            return Math.Max(1, scaled);
        }

        private static BitmapSource PreparePixelFormat(
            BitmapSource source,
            RgbColor borderColor,
            BorderOptions options,
            out bool preserveColorContexts)
        {
            var fmt = source.Format;
            bool isNeutralBorder = borderColor.R == borderColor.G && borderColor.G == borderColor.B;
            bool isChromaticWatermark = WatermarkRenderer.IsChromaticWatermark(options);

            // Keep native RGB/RGBA 8-bit and 16-bit formats untouched
            if (fmt == PixelFormats.Bgr24 ||
                fmt == PixelFormats.Rgb24 ||
                fmt == PixelFormats.Bgra32 ||
                fmt == PixelFormats.Pbgra32 ||
                fmt == PixelFormats.Bgr32 ||
                fmt == PixelFormats.Rgb48 ||
                fmt == PixelFormats.Rgba64 ||
                fmt == PixelFormats.Prgba64)
            {
                preserveColorContexts = true;
                return source;
            }

            // Keep native Grayscale when both border and watermark are neutral
            if ((fmt == PixelFormats.Gray8 || fmt == PixelFormats.Gray16) && isNeutralBorder && !isChromaticWatermark)
            {
                preserveColorContexts = true;
                return source;
            }

            // Convert Grayscale + chromatic border/watermark OR exotic formats (Indexed, CMYK, Float, etc.) to RGB
            var targetFormat = (fmt == PixelFormats.Gray16 || fmt.BitsPerPixel > 32)
                ? PixelFormats.Rgb48
                : PixelFormats.Bgr24;

            var converted = new FormatConvertedBitmap(source, targetFormat, null, 0);
            converted.Freeze();

            // Do not carry a Grayscale/CMYK ICC profile onto an RGB bitmap
            preserveColorContexts = false;
            return converted;
        }

        private static BitmapSource CompositeBorderAndWatermark(
            BitmapSource source,
            BorderInsets insets,
            RgbColor borderColor,
            BorderOptions options,
            string sourceFileNameWithoutExtension,
            double dpiX,
            double dpiY)
        {
            var format = source.Format;
            byte[] borderPixel = EncodeColorForFormat(format, borderColor);
            int bytesPerPixel = borderPixel.Length;

            int srcWidth = source.PixelWidth;
            int srcHeight = source.PixelHeight;
            int dstWidth = insets.FinalWidth;
            int dstHeight = insets.FinalHeight;

            int srcStride = checked(srcWidth * bytesPerPixel);
            int dstStride = checked(dstWidth * bytesPerPixel);

            byte[] srcPixels = new byte[checked(srcStride * srcHeight)];
            source.CopyPixels(srcPixels, srcStride, 0);

            byte[] dstPixels;
            if (insets.IsZero)
            {
                dstPixels = srcPixels;
            }
            else
            {
                dstPixels = new byte[checked(dstStride * dstHeight)];

                // Build one solid border row and replicate it cleanly
                byte[] borderRow = new byte[dstStride];
                for (int x = 0; x < dstWidth; x++)
                {
                    Buffer.BlockCopy(borderPixel, 0, borderRow, x * bytesPerPixel, bytesPerPixel);
                }

                // Top border rows
                for (int y = 0; y < insets.Top; y++)
                {
                    Buffer.BlockCopy(borderRow, 0, dstPixels, y * dstStride, dstStride);
                }

                // Bottom border rows
                int bottomStartRow = insets.Top + srcHeight;
                for (int y = bottomStartRow; y < dstHeight; y++)
                {
                    Buffer.BlockCopy(borderRow, 0, dstPixels, y * dstStride, dstStride);
                }

                // Middle rows: left border + original image pixels (exact copy) + right border
                int leftBytes = insets.Left * bytesPerPixel;
                int rightBytes = insets.Right * bytesPerPixel;
                int rightOffset = leftBytes + srcStride;

                for (int y = 0; y < srcHeight; y++)
                {
                    int dstRowOffset = (insets.Top + y) * dstStride;
                    int srcRowOffset = y * srcStride;

                    if (leftBytes > 0)
                        Buffer.BlockCopy(borderRow, 0, dstPixels, dstRowOffset, leftBytes);

                    Buffer.BlockCopy(srcPixels, srcRowOffset, dstPixels, dstRowOffset + leftBytes, srcStride);

                    if (rightBytes > 0)
                        Buffer.BlockCopy(borderRow, 0, dstPixels, dstRowOffset + rightOffset, rightBytes);
                }
            }

            if (options != null && options.HasActiveWatermark)
            {
                var patch = WatermarkRenderer.RenderOverlayPatch(insets, options, sourceFileNameWithoutExtension);
                if (!patch.IsEmpty)
                {
                    WatermarkRenderer.BlendPatchOntoBuffer(dstPixels, dstWidth, dstHeight, dstStride, format, patch);
                }
            }

            var result = BitmapSource.Create(
                dstWidth,
                dstHeight,
                dpiX,
                dpiY,
                format,
                null,
                dstPixels,
                dstStride);

            result.Freeze();
            return result;
        }

        private static byte[] EncodeColorForFormat(PixelFormat format, RgbColor c)
        {
            if (format == PixelFormats.Bgr24)
                return new[] { c.B, c.G, c.R };

            if (format == PixelFormats.Rgb24)
                return new[] { c.R, c.G, c.B };

            if (format == PixelFormats.Bgra32 || format == PixelFormats.Pbgra32 || format == PixelFormats.Bgr32)
                return new[] { c.B, c.G, c.R, (byte)255 };

            if (format == PixelFormats.Rgb48)
            {
                ushort r = (ushort)(c.R * 257);
                ushort g = (ushort)(c.G * 257);
                ushort b = (ushort)(c.B * 257);
                return new[]
                {
                    (byte)(r & 0xFF), (byte)(r >> 8),
                    (byte)(g & 0xFF), (byte)(g >> 8),
                    (byte)(b & 0xFF), (byte)(b >> 8)
                };
            }

            if (format == PixelFormats.Rgba64 || format == PixelFormats.Prgba64)
            {
                ushort r = (ushort)(c.R * 257);
                ushort g = (ushort)(c.G * 257);
                ushort b = (ushort)(c.B * 257);
                return new[]
                {
                    (byte)(r & 0xFF), (byte)(r >> 8),
                    (byte)(g & 0xFF), (byte)(g >> 8),
                    (byte)(b & 0xFF), (byte)(b >> 8),
                    (byte)0xFF, (byte)0xFF
                };
            }

            if (format == PixelFormats.Gray8)
            {
                byte gray = (byte)Math.Round(0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B);
                return new[] { gray };
            }

            if (format == PixelFormats.Gray16)
            {
                byte gray8 = (byte)Math.Round(0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B);
                ushort gray16 = (ushort)(gray8 * 257);
                return new[] { (byte)(gray16 & 0xFF), (byte)(gray16 >> 8) };
            }

            throw new NotSupportedException($"Unsupported working pixel format: {format}.");
        }

        private static BitmapSource ApplyExifOrientationIfNeeded(BitmapSource frame, BitmapMetadata metadata)
        {
            if (metadata == null)
                return frame;

            string queryUsed = null;
            ushort orientation = 1;

            foreach (var query in new[] { "/app1/ifd/{ushort=274}", "/ifd/{ushort=274}" })
            {
                try
                {
                    if (metadata.ContainsQuery(query))
                    {
                        var val = metadata.GetQuery(query);
                        if (val != null)
                        {
                            orientation = Convert.ToUInt16(val);
                            queryUsed = query;
                            break;
                        }
                    }
                }
                catch
                {
                    // Ignore metadata queries unsupported by this codec (e.g. PNG)
                }
            }

            if (orientation <= 1 || orientation > 8)
                return frame;

            Transform transform = BuildOrientationTransform(orientation);
            if (transform == null)
                return frame;

            var transformed = new TransformedBitmap(frame, transform);
            transformed.Freeze();

            if (!string.IsNullOrEmpty(queryUsed))
            {
                try
                {
                    metadata.SetQuery(queryUsed, (ushort)1);
                }
                catch
                {
                    // Non-fatal if metadata is read-only
                }
            }

            return transformed;
        }

        private static Transform BuildOrientationTransform(ushort orientation)
        {
            switch (orientation)
            {
                case 2:
                    return new ScaleTransform(-1, 1);
                case 3:
                    return new RotateTransform(180);
                case 4:
                    return new ScaleTransform(1, -1);
                case 5:
                {
                    var g = new TransformGroup();
                    g.Children.Add(new RotateTransform(90));
                    g.Children.Add(new ScaleTransform(-1, 1));
                    return g;
                }
                case 6:
                    return new RotateTransform(90);
                case 7:
                {
                    var g = new TransformGroup();
                    g.Children.Add(new RotateTransform(270));
                    g.Children.Add(new ScaleTransform(-1, 1));
                    return g;
                }
                case 8:
                    return new RotateTransform(270);
                default:
                    return null;
            }
        }

        private static TiffCompressOption? TryReadTiffCompression(BitmapMetadata metadata)
        {
            if (metadata == null)
                return null;

            try
            {
                const string query = "/ifd/{ushort=259}";
                if (metadata.ContainsQuery(query))
                {
                    var val = Convert.ToUInt16(metadata.GetQuery(query));
                    switch (val)
                    {
                        case 1:
                            return TiffCompressOption.None;
                        case 5:
                            return TiffCompressOption.Lzw;
                        case 8:
                        case 32946:
                            return TiffCompressOption.Zip;
                    }
                }
            }
            catch
            {
                // Non-TIFF or unreadable tag
            }

            return null;
        }

        private static void SaveImageAtomically(
            string outputPath,
            string extension,
            BitmapSource image,
            BitmapMetadata metadata,
            ReadOnlyCollection<ColorContext> colorContexts,
            int jpegQuality,
            TiffCompressOption? tiffCompression)
        {
            byte[] encodedBytes = EncodeWithMetadataFallback(
                extension,
                image,
                metadata,
                colorContexts,
                jpegQuality,
                tiffCompression);

            WriteBytesAtomically(outputPath, encodedBytes);
        }

        private static byte[] EncodeWithMetadataFallback(
            string extension,
            BitmapSource image,
            BitmapMetadata metadata,
            ReadOnlyCollection<ColorContext> colorContexts,
            int jpegQuality,
            TiffCompressOption? tiffCompression)
        {
            // Attempt 1: Full metadata + ICC color profile
            if (metadata != null)
            {
                try
                {
                    return EncodeToBytes(extension, image, metadata, colorContexts, jpegQuality, tiffCompression);
                }
                catch
                {
                    // Some encoders (especially PNG) reject certain EXIF/IFD blocks; fall back cleanly.
                }
            }

            // Attempt 2: Preserve ICC color profile without incompatible metadata
            if (colorContexts != null && colorContexts.Count > 0)
            {
                try
                {
                    return EncodeToBytes(extension, image, null, colorContexts, jpegQuality, tiffCompression);
                }
                catch
                {
                    // Fall through to plain frame encoding
                }
            }

            // Attempt 3: Plain image frame
            return EncodeToBytes(extension, image, null, null, jpegQuality, tiffCompression);
        }

        private static byte[] EncodeToBytes(
            string extension,
            BitmapSource image,
            BitmapMetadata metadata,
            ReadOnlyCollection<ColorContext> colorContexts,
            int jpegQuality,
            TiffCompressOption? tiffCompression)
        {
            BitmapEncoder encoder = CreateEncoder(extension, jpegQuality, tiffCompression);
            BitmapFrame frame = BitmapFrame.Create(image, null, metadata, colorContexts);
            encoder.Frames.Add(frame);

            using (var ms = new MemoryStream())
            {
                encoder.Save(ms);
                return ms.ToArray();
            }
        }

        private static BitmapEncoder CreateEncoder(string extension, int jpegQuality, TiffCompressOption? tiffCompression)
        {
            var ext = extension.ToLowerInvariant();
            switch (ext)
            {
                case ".jpg":
                case ".jpeg":
                    return new JpegBitmapEncoder
                    {
                        QualityLevel = jpegQuality
                    };

                case ".png":
                    return new PngBitmapEncoder
                    {
                        Interlace = PngInterlaceOption.Off
                    };

                case ".tif":
                case ".tiff":
                    return new TiffBitmapEncoder
                    {
                        Compression = tiffCompression ?? TiffCompressOption.Zip
                    };

                default:
                    throw new NotSupportedException($"Unsupported output extension: '{extension}'.");
            }
        }

        private static void WriteBytesAtomically(string destinationPath, byte[] data)
        {
            var directory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var tempPath = destinationPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(tempPath, data);
                if (File.Exists(destinationPath))
                {
                    File.Replace(tempPath, destinationPath, null);
                }
                else
                {
                    File.Move(tempPath, destinationPath);
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); } catch { }
                }
            }
        }

        private static bool PathsEqual(string pathA, string pathB)
        {
            return string.Equals(
                Path.GetFullPath(pathA),
                Path.GetFullPath(pathB),
                StringComparison.OrdinalIgnoreCase);
        }

        private static int ClampQuality(int quality)
        {
            if (quality < 1) return 1;
            if (quality > 100) return 100;
            return quality;
        }
    }
}
