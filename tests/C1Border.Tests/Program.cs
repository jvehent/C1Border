using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using C1Border.Models;
using C1Border.Services;
using C1Border.UI;
using PhaseOne.Plugin;

namespace C1Border.Tests
{
    internal sealed class StubPreviewService : IPreviewService
    {
        public int CallCount { get; private set; }
        public PreviewSessionMode LastMode { get; private set; }
        public IReadOnlyList<string> LastFiles { get; private set; }
        public Func<BorderOptions, PreviewSessionMode, IReadOnlyList<string>, PreviewDialogResult> Handler { get; set; }

        public PreviewDialogResult ShowPreview(
            BorderOptions initialOptions,
            PreviewSessionMode mode,
            IReadOnlyList<string> imageFilePaths,
            string contextTitle)
        {
            CallCount++;
            LastMode = mode;
            LastFiles = imageFilePaths;
            if (Handler != null)
                return Handler(initialOptions, mode, imageFilePaths);

            return new PreviewDialogResult(true, initialOptions.Clone(), false);
        }
    }

    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        [STAThread]
        private static int Main()
        {
            Run("ColorParser_PresetsAndHex", TestColorParser);
            Run("BorderGeometry_UniformAndCustomAndAspectRatio", TestBorderGeometry);
            Run("SettingsStore_RoundTripAndDefaults", TestSettingsStore);
            Run("SettingsUiBuilder_DynamicControlsAndValidation", TestSettingsUiAndValidation);
            Run("BorderImageProcessor_JpegWithExifDpiAndIcc", TestJpegProcessing);
            Run("BorderImageProcessor_PngWithAspectRatio", TestPngWithAspectRatio);
            Run("BorderImageProcessor_16BitTiffPreservesBitDepth", Test16BitTiff);
            Run("BorderImageProcessor_GrayscaleNeutralVsChromatic", TestGrayscale);
            Run("BorderImageProcessor_ExifOrientation6", TestExifOrientation);
            Run("WatermarkRenderer_TextOnPhotoAndBottomBorderMat", TestWatermarkTextOnPhotoAndBottomBorder);
            Run("WatermarkRenderer_ImageLogoWithAlphaAndRotation", TestWatermarkImageLogoWithAlpha);
            Run("WatermarkRenderer_16BitTiffPreservesDepth", TestWatermarkOn16BitTiff);
            Run("PreviewRendering_ProxyScalingAndSamples", TestPreviewRenderingAndScaling);
            Run("PreviewWindow_InstantiatesCleanly", TestPreviewWindowInstantiation);
            Run("C1BorderPlugin_EndToEndPublishOpenWithAndPreview", TestPluginEndToEnd);

            Console.WriteLine();
            Console.WriteLine($"Tests completed: {_passed} passed, {_failed} failed.");
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine($"[PASS] {name}");
            }
            catch (Exception ex)
            {
                _failed++;
                Console.Error.WriteLine($"[FAIL] {name}: {ex.Message}");
                Console.Error.WriteLine(ex.StackTrace);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new Exception("Assertion failed: " + message);
        }

        private static void AssertEqual<T>(T expected, T actual, string label)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception($"Assertion failed ({label}): expected '{expected}', got '{actual}'.");
        }

        private static void TestColorParser()
        {
            Assert(ColorParser.TryParseHex("#FFFFFF", out var c1) && c1.Equals(new RgbColor(255, 255, 255)), "#FFFFFF");
            Assert(ColorParser.TryParseHex("1a2B3c", out var c2) && c2.Equals(new RgbColor(0x1A, 0x2B, 0x3C)), "1a2B3c");
            Assert(ColorParser.TryParseHex(" #0F8 ", out var c3) && c3.Equals(new RgbColor(0x00, 0xFF, 0x88)), "#0F8");
            Assert(!ColorParser.TryParseHex("#12345", out _), "5-digit hex rejected");
            Assert(!ColorParser.TryParseHex("ZZZZZZ", out _), "non-hex rejected");

            Assert(ColorParser.TryResolveColor(SettingsKeys.ColorWarmWhite, "", out var warm, out _), "warm white");
            AssertEqual("#F8F6F0", warm.ToHex(), "warm white hex");

            Assert(ColorParser.TryParseHex("bad", out var cBad) && cBad.Equals(new RgbColor(0xBB, 0xAA, 0xDD)), "3-digit hex 'bad' => #BBAADD");
            Assert(!ColorParser.TryResolveColor(SettingsKeys.ColorCustom, "xyz", out _, out var err) && !string.IsNullOrEmpty(err), "invalid custom hex error");
            Assert(ColorParser.TryResolveColor(SettingsKeys.ColorCustom, "#204060", out var custom, out _), "valid custom hex");
            AssertEqual("#204060", custom.ToHex(), "custom hex value");
        }

        private static void TestBorderGeometry()
        {
            // Uniform 5% of long edge on 3000x2000 => 150px each side
            var opt = BorderOptions.CreateDefault();
            opt.Mode = BorderMode.Uniform;
            opt.Unit = BorderUnit.PercentLongEdge;
            opt.UniformThickness = 5.0;
            var insets = BorderGeometry.Calculate(3000, 2000, opt);
            AssertEqual(150, insets.Top, "long edge top");
            AssertEqual(150, insets.Bottom, "long edge bottom");
            AssertEqual(3300, insets.FinalWidth, "long edge final width");
            AssertEqual(2300, insets.FinalHeight, "long edge final height");

            // 5% of short edge on 3000x2000 => 100px each side
            opt.Unit = BorderUnit.PercentShortEdge;
            insets = BorderGeometry.Calculate(3000, 2000, opt);
            AssertEqual(100, insets.Left, "short edge left");
            AssertEqual(3200, insets.FinalWidth, "short edge final width");
            AssertEqual(2200, insets.FinalHeight, "short edge final height");

            // Custom sides in pixels (Polaroid style)
            opt.Mode = BorderMode.CustomSides;
            opt.Unit = BorderUnit.Pixels;
            opt.TopThickness = 40;
            opt.BottomThickness = 140;
            opt.LeftThickness = 40;
            opt.RightThickness = 40;
            insets = BorderGeometry.Calculate(1000, 800, opt);
            AssertEqual(1080, insets.FinalWidth, "polaroid width");
            AssertEqual(980, insets.FinalHeight, "polaroid height");
            AssertEqual(140, insets.Bottom, "polaroid bottom");

            // Target Aspect Ratio 1:1 on 3000x2000 + 5% long edge (3300x2300 -> 3300x3300)
            opt = BorderOptions.CreateDefault();
            opt.UniformThickness = 5.0;
            opt.TargetAspectRatio = SettingsKeys.Aspect1x1;
            insets = BorderGeometry.Calculate(3000, 2000, opt);
            AssertEqual(3300, insets.FinalWidth, "1:1 width");
            AssertEqual(3300, insets.FinalHeight, "1:1 height");
            AssertEqual(650, insets.Top, "1:1 top");
            AssertEqual(650, insets.Bottom, "1:1 bottom");
            AssertEqual(150, insets.Left, "1:1 left");
            AssertEqual(150, insets.Right, "1:1 right");

            // Target Aspect Ratio 4:5 on 2000x3000 + 5% long edge (2300x3300 -> 2640x3300)
            opt.TargetAspectRatio = SettingsKeys.Aspect4x5;
            insets = BorderGeometry.Calculate(2000, 3000, opt);
            AssertEqual(2640, insets.FinalWidth, "4:5 width");
            AssertEqual(3300, insets.FinalHeight, "4:5 height");
            AssertEqual(320, insets.Left, "4:5 left");
            AssertEqual(320, insets.Right, "4:5 right");

            // Zero border
            opt = BorderOptions.CreateDefault();
            opt.UniformThickness = 0;
            insets = BorderGeometry.Calculate(100, 100, opt);
            Assert(insets.IsZero, "zero border");
        }

        private static void TestSettingsStore()
        {
            string tempDir = CreateTempDir();
            try
            {
                string file = Path.Combine(tempDir, "settings.xml");
                var store = new SettingsStore(file);

                var initial = store.Load();
                AssertEqual(5.0, initial.UniformThickness, "default thickness");
                AssertEqual(95, initial.JpegQuality, "default quality");
                AssertEqual(true, initial.ShowPreviewBeforeExport, "default show preview");
                AssertEqual(WatermarkMode.None, initial.WatermarkMode, "default watermark mode");

                var updated = BorderOptions.CreateDefault();
                updated.Mode = BorderMode.CustomSides;
                updated.Unit = BorderUnit.Pixels;
                updated.TopThickness = 20;
                updated.BottomThickness = 60;
                updated.LeftThickness = 25;
                updated.RightThickness = 25;
                updated.TargetAspectRatio = SettingsKeys.Aspect4x5;
                updated.ColorPreset = SettingsKeys.ColorCustom;
                updated.CustomHexColor = "#123456";
                updated.WatermarkMode = WatermarkMode.Text;
                updated.WatermarkTarget = WatermarkTarget.BottomBorder;
                updated.WatermarkPosition = WatermarkPosition.BottomCenter;
                updated.WatermarkText = "© Studio {year}";
                updated.WatermarkFontFamily = "Georgia";
                updated.WatermarkFontBold = true;
                updated.WatermarkFontItalic = true;
                updated.WatermarkTextSize = 4.5;
                updated.WatermarkTextColor = "#222222";
                updated.WatermarkDropShadow = false;
                updated.WatermarkOpacity = 85;
                updated.WatermarkMargin = 4.0;
                updated.WatermarkRotation = -12;
                updated.ShowPreviewBeforeExport = false;
                updated.JpegQuality = 92;
                updated.OutputFolder = tempDir;
                updated.FilenameSuffix = "_framed";
                updated.OverwriteExisting = true;
                updated.OpenWithInPlace = false;

                store.Save(updated);
                var reloaded = store.Load();

                AssertEqual(BorderMode.CustomSides, reloaded.Mode, "reloaded mode");
                AssertEqual(BorderUnit.Pixels, reloaded.Unit, "reloaded unit");
                AssertEqual(60.0, reloaded.BottomThickness, "reloaded bottom");
                AssertEqual(SettingsKeys.Aspect4x5, reloaded.TargetAspectRatio, "reloaded aspect");
                AssertEqual("#123456", reloaded.CustomHexColor, "reloaded hex");
                AssertEqual(WatermarkMode.Text, reloaded.WatermarkMode, "reloaded wm mode");
                AssertEqual(WatermarkTarget.BottomBorder, reloaded.WatermarkTarget, "reloaded wm target");
                AssertEqual(WatermarkPosition.BottomCenter, reloaded.WatermarkPosition, "reloaded wm position");
                AssertEqual("© Studio {year}", reloaded.WatermarkText, "reloaded wm text");
                AssertEqual("Georgia", reloaded.WatermarkFontFamily, "reloaded wm font");
                AssertEqual(true, reloaded.WatermarkFontBold, "reloaded wm bold");
                AssertEqual(true, reloaded.WatermarkFontItalic, "reloaded wm italic");
                AssertEqual(4.5, reloaded.WatermarkTextSize, "reloaded wm text size");
                AssertEqual("#222222", reloaded.WatermarkTextColor, "reloaded wm color");
                AssertEqual(false, reloaded.WatermarkDropShadow, "reloaded wm shadow");
                AssertEqual(85.0, reloaded.WatermarkOpacity, "reloaded wm opacity");
                AssertEqual(4.0, reloaded.WatermarkMargin, "reloaded wm margin");
                AssertEqual(-12.0, reloaded.WatermarkRotation, "reloaded wm rotation");
                AssertEqual(false, reloaded.ShowPreviewBeforeExport, "reloaded show preview");
                AssertEqual(92, reloaded.JpegQuality, "reloaded quality");
                AssertEqual(tempDir, reloaded.OutputFolder, "reloaded folder");
                AssertEqual("_framed", reloaded.FilenameSuffix, "reloaded suffix");
                AssertEqual(true, reloaded.OverwriteExisting, "reloaded overwrite");
                AssertEqual(false, reloaded.OpenWithInPlace, "reloaded in-place");
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        private static void TestSettingsUiAndValidation()
        {
            var opts = BorderOptions.CreateDefault();
            var publishUi = SettingsUiBuilder.BuildPublishActionSettings(opts).ToArray();
            AssertEqual(1, publishUi.Length, "publish UI has only Border tab (watermarks live in preview pane)");
            Assert(publishUi.GetItemById(SettingsKeys.ShowPreviewBeforeExport) != null, "preview checkbox visible");
            Assert(publishUi.GetItemById(SettingsKeys.UniformThickness) != null, "uniform field visible");
            Assert(publishUi.GetItemById(SettingsKeys.TopThickness) == null, "custom sides hidden in uniform mode");
            Assert(publishUi.GetItemById(SettingsKeys.CustomHexColor) == null, "custom hex hidden for white preset");
            Assert(publishUi.GetItemById(SettingsKeys.WatermarkMode) == null, "watermark controls omitted from Capture One tab");

            var prefsUi = SettingsUiBuilder.BuildPluginPreferencesSettings(opts).ToArray();
            AssertEqual(1, prefsUi.Length, "preferences UI has only Border & Preview tab");
            Assert(prefsUi.GetItemById(SettingsKeys.OpenPreviewButton) != null, "preferences has Open Preview button");
            Assert(prefsUi.GetItemById(SettingsKeys.WatermarkMode) == null, "watermark controls omitted from Preferences tab");

            opts.Mode = BorderMode.CustomSides;
            opts.ColorPreset = SettingsKeys.ColorCustom;
            publishUi = SettingsUiBuilder.BuildPublishActionSettings(opts).ToArray();
            Assert(publishUi.GetItemById(SettingsKeys.UniformThickness) == null, "uniform hidden in custom mode");
            Assert(publishUi.GetItemById(SettingsKeys.TopThickness) != null, "top visible in custom mode");
            Assert(publishUi.GetItemById(SettingsKeys.CustomHexColor) != null, "custom hex visible for custom preset");

            // Validation failures
            var badDict = new Dictionary<string, object>
            {
                [SettingsKeys.BorderMode] = new ListOption(SettingsKeys.ModeUniform, "Uniform"),
                [SettingsKeys.BorderUnit] = new ListOption(SettingsKeys.UnitPixels, "Pixels"),
                [SettingsKeys.UniformThickness] = "-5",
                [SettingsKeys.ColorPreset] = new ListOption(SettingsKeys.ColorCustom, "Custom"),
                [SettingsKeys.CustomHexColor] = "not-a-color",
                [SettingsKeys.JpegQuality] = "150",
                [SettingsKeys.OutputFolder] = new string[0]
            };
            var badRes = SettingsUiBuilder.Validate(badDict, BorderOptions.CreateDefault(), requireOutputFolder: true);
            Assert(badRes.HasErrors, "validation catches errors");
            Assert(badRes.Errors.ContainsKey(SettingsKeys.UniformThickness), "thickness error");
            Assert(badRes.Errors.ContainsKey(SettingsKeys.CustomHexColor), "hex error");
            Assert(badRes.Errors.ContainsKey(SettingsKeys.JpegQuality), "quality error");
            Assert(badRes.Errors.ContainsKey(SettingsKeys.OutputFolder), "folder error");

            // Valid dictionary
            var goodDict = new Dictionary<string, object>
            {
                [SettingsKeys.BorderMode] = new ListOption(SettingsKeys.ModeUniform, "Uniform"),
                [SettingsKeys.BorderUnit] = new ListOption(SettingsKeys.UnitPixels, "Pixels"),
                [SettingsKeys.UniformThickness] = "50",
                [SettingsKeys.ColorPreset] = new ListOption(SettingsKeys.ColorWhite, "White"),
                [SettingsKeys.JpegQuality] = "95",
                [SettingsKeys.OutputFolder] = new[] { @"C:\Temp" }
            };
            var goodRes = SettingsUiBuilder.Validate(goodDict, BorderOptions.CreateDefault(), requireOutputFolder: true);
            Assert(!goodRes.HasErrors, "valid settings pass validation");
        }

        private static void TestJpegProcessing()
        {
            string tempDir = CreateTempDir();
            try
            {
                string inputPath = Path.Combine(tempDir, "photo.jpg");
                string outputPath = Path.Combine(tempDir, "photo_border.jpg");

                var bmp = CreateSolidBitmap(200, 120, PixelFormats.Bgr24, new byte[] { 200, 80, 30 }, 300, 300);
                var meta = new BitmapMetadata("jpg");
                meta.CameraManufacturer = "PhaseOneTest";
                meta.Copyright = "TestCopyright2026";
                var srgb = new ColorContext(PixelFormats.Bgr24);

                var enc = new JpegBitmapEncoder { QualityLevel = 100 };
                enc.Frames.Add(BitmapFrame.Create(bmp, null, meta, new ReadOnlyCollection<ColorContext>(new[] { srgb })));
                using (var fs = File.Create(inputPath))
                    enc.Save(fs);

                var opts = BorderOptions.CreateDefault();
                opts.Unit = BorderUnit.Pixels;
                opts.UniformThickness = 20;
                opts.ColorPreset = SettingsKeys.ColorCustom;
                opts.CustomHexColor = "#F0E0D0";
                opts.JpegQuality = 95;

                BorderImageProcessor.AddBorder(inputPath, outputPath, opts);

                using (var fs = File.OpenRead(outputPath))
                {
                    var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    var frame = dec.Frames[0];
                    AssertEqual(240, frame.PixelWidth, "jpeg width");
                    AssertEqual(160, frame.PixelHeight, "jpeg height");
                    Assert(Math.Abs(frame.DpiX - 300.0) < 1.0, "jpeg DPI X preserved");
                    Assert(Math.Abs(frame.DpiY - 300.0) < 1.0, "jpeg DPI Y preserved");

                    var outMeta = frame.Metadata as BitmapMetadata;
                    Assert(outMeta != null, "jpeg metadata preserved");
                    AssertEqual("PhaseOneTest", outMeta.CameraManufacturer, "EXIF camera manufacturer preserved");
                    AssertEqual("TestCopyright2026", outMeta.Copyright, "EXIF copyright preserved");
                    Assert(frame.ColorContexts != null && frame.ColorContexts.Count > 0, "ICC color context preserved");

                    var borderPx = SampleBgr24(frame, 5, 5);
                    Assert(Math.Abs(borderPx.R - 0xF0) <= 3 && Math.Abs(borderPx.G - 0xE0) <= 3 && Math.Abs(borderPx.B - 0xD0) <= 3,
                        $"border color matches #F0E0D0 (got {borderPx})");

                    var centerPx = SampleBgr24(frame, 120, 80);
                    Assert(Math.Abs(centerPx.R - 30) <= 3 && Math.Abs(centerPx.G - 80) <= 3 && Math.Abs(centerPx.B - 200) <= 3,
                        $"center color preserved (got {centerPx})");
                }
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        private static void TestPngWithAspectRatio()
        {
            string tempDir = CreateTempDir();
            try
            {
                string inputPath = Path.Combine(tempDir, "shot.png");
                string outputPath = Path.Combine(tempDir, "shot_square.png");

                var bmp = CreateSolidBitmap(120, 80, PixelFormats.Bgra32, new byte[] { 10, 120, 220, 255 }, 96, 96);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using (var fs = File.Create(inputPath))
                    enc.Save(fs);

                var opts = BorderOptions.CreateDefault();
                opts.Unit = BorderUnit.Pixels;
                opts.UniformThickness = 10;
                opts.TargetAspectRatio = SettingsKeys.Aspect1x1;
                opts.ColorPreset = SettingsKeys.ColorWhite;

                BorderImageProcessor.AddBorder(inputPath, outputPath, opts);

                using (var fs = File.OpenRead(outputPath))
                {
                    var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    var frame = dec.Frames[0];
                    AssertEqual(140, frame.PixelWidth, "png square width");
                    AssertEqual(140, frame.PixelHeight, "png square height");

                    var corner = SampleBgr24(frame, 2, 2);
                    AssertEqual(new RgbColor(255, 255, 255), corner, "png white corner");

                    var inside = SampleBgr24(frame, 10, 30);
                    AssertEqual(new RgbColor(220, 120, 10), inside, "png exact top-left image pixel");
                }
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        private static void Test16BitTiff()
        {
            string tempDir = CreateTempDir();
            try
            {
                string inputPath = Path.Combine(tempDir, "master16.tif");
                string outputPath = Path.Combine(tempDir, "master16_border.tif");

                byte[] px16 = new byte[]
                {
                    (byte)(12345 & 0xFF), (byte)(12345 >> 8),
                    (byte)(34567 & 0xFF), (byte)(34567 >> 8),
                    (byte)(54321 & 0xFF), (byte)(54321 >> 8)
                };
                var bmp = CreateSolidBitmap(60, 40, PixelFormats.Rgb48, px16, 300, 300);

                var enc = new TiffBitmapEncoder { Compression = TiffCompressOption.Zip };
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using (var fs = File.Create(inputPath))
                    enc.Save(fs);

                var opts = BorderOptions.CreateDefault();
                opts.Unit = BorderUnit.Pixels;
                opts.UniformThickness = 10;
                opts.ColorPreset = SettingsKeys.ColorWarmWhite;

                BorderImageProcessor.AddBorder(inputPath, outputPath, opts);

                using (var fs = File.OpenRead(outputPath))
                {
                    var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    var frame = dec.Frames[0];
                    AssertEqual(PixelFormats.Rgb48, frame.Format, "16-bit TIFF format preserved");
                    AssertEqual(80, frame.PixelWidth, "16-bit TIFF width");
                    AssertEqual(60, frame.PixelHeight, "16-bit TIFF height");

                    byte[] sample = new byte[6];
                    frame.CopyPixels(new System.Windows.Int32Rect(10, 10, 1, 1), sample, 6, 0);
                    ushort r = (ushort)(sample[0] | (sample[1] << 8));
                    ushort g = (ushort)(sample[2] | (sample[3] << 8));
                    ushort b = (ushort)(sample[4] | (sample[5] << 8));
                    AssertEqual((ushort)12345, r, "16-bit R exact");
                    AssertEqual((ushort)34567, g, "16-bit G exact");
                    AssertEqual((ushort)54321, b, "16-bit B exact");

                    frame.CopyPixels(new System.Windows.Int32Rect(0, 0, 1, 1), sample, 6, 0);
                    ushort br = (ushort)(sample[0] | (sample[1] << 8));
                    ushort bg = (ushort)(sample[2] | (sample[3] << 8));
                    ushort bb = (ushort)(sample[4] | (sample[5] << 8));
                    AssertEqual((ushort)(0xF8 * 257), br, "16-bit border R");
                    AssertEqual((ushort)(0xF6 * 257), bg, "16-bit border G");
                    AssertEqual((ushort)(0xF0 * 257), bb, "16-bit border B");
                }
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        private static void TestGrayscale()
        {
            string tempDir = CreateTempDir();
            try
            {
                string inputPath = Path.Combine(tempDir, "bw.png");
                string neutralOut = Path.Combine(tempDir, "bw_white.png");
                string colorOut = Path.Combine(tempDir, "bw_red.png");

                var bmp = CreateSolidBitmap(50, 50, PixelFormats.Gray8, new byte[] { 100 }, 96, 96);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using (var fs = File.Create(inputPath))
                    enc.Save(fs);

                var whiteOpts = BorderOptions.CreateDefault();
                whiteOpts.Unit = BorderUnit.Pixels;
                whiteOpts.UniformThickness = 5;
                whiteOpts.ColorPreset = SettingsKeys.ColorWhite;
                BorderImageProcessor.AddBorder(inputPath, neutralOut, whiteOpts);

                using (var fs = File.OpenRead(neutralOut))
                {
                    var frame = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                    AssertEqual(PixelFormats.Gray8, frame.Format, "grayscale stays Gray8 for white border");
                    AssertEqual(60, frame.PixelWidth, "grayscale width");
                }

                var redOpts = BorderOptions.CreateDefault();
                redOpts.Unit = BorderUnit.Pixels;
                redOpts.UniformThickness = 5;
                redOpts.ColorPreset = SettingsKeys.ColorCustom;
                redOpts.CustomHexColor = "#FF0000";
                BorderImageProcessor.AddBorder(inputPath, colorOut, redOpts);

                using (var fs = File.OpenRead(colorOut))
                {
                    var frame = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                    var corner = SampleBgr24(frame, 1, 1);
                    AssertEqual(new RgbColor(255, 0, 0), corner, "chromatic red border on grayscale source");
                }
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        private static void TestExifOrientation()
        {
            string tempDir = CreateTempDir();
            try
            {
                string inputPath = Path.Combine(tempDir, "rotated.jpg");
                string outputPath = Path.Combine(tempDir, "rotated_border.jpg");

                var bmp = CreateSolidBitmap(100, 60, PixelFormats.Bgr24, new byte[] { 40, 40, 40 }, 96, 96);
                var meta = new BitmapMetadata("jpg");
                meta.SetQuery("/app1/ifd/{ushort=274}", (ushort)6);

                var enc = new JpegBitmapEncoder { QualityLevel = 100 };
                enc.Frames.Add(BitmapFrame.Create(bmp, null, meta, null));
                using (var fs = File.Create(inputPath))
                    enc.Save(fs);

                var opts = BorderOptions.CreateDefault();
                opts.Mode = BorderMode.CustomSides;
                opts.Unit = BorderUnit.Pixels;
                opts.TopThickness = 10;
                opts.BottomThickness = 30;
                opts.LeftThickness = 10;
                opts.RightThickness = 10;

                BorderImageProcessor.AddBorder(inputPath, outputPath, opts);

                using (var fs = File.OpenRead(outputPath))
                {
                    var frame = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                    AssertEqual(80, frame.PixelWidth, "oriented width");
                    AssertEqual(140, frame.PixelHeight, "oriented height");

                    var outMeta = frame.Metadata as BitmapMetadata;
                    Assert(outMeta != null, "oriented metadata");
                    ushort outOrient = Convert.ToUInt16(outMeta.GetQuery("/app1/ifd/{ushort=274}"));
                    AssertEqual((ushort)1, outOrient, "EXIF orientation reset to 1");
                }
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        private static void TestWatermarkTextOnPhotoAndBottomBorder()
        {
            AssertEqual($"Photo_{DateTime.Now.Year}", WatermarkRenderer.ResolveTokens("{filename}_{year}", "Photo"), "token resolution");

            string tempDir = CreateTempDir();
            try
            {
                string inputPath = Path.Combine(tempDir, "sunset.png");
                string matOutPath = Path.Combine(tempDir, "sunset_mat.png");
                string zeroBorderOutPath = Path.Combine(tempDir, "sunset_zero.png");

                // Dark gray 400x300 photo
                var bmp = CreateSolidBitmap(400, 300, PixelFormats.Bgr24, new byte[] { 30, 30, 30 }, 96, 96);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using (var fs = File.Create(inputPath))
                    enc.Save(fs);

                // 1. Dark text watermark centered in a thick white bottom border mat
                var opts = BorderOptions.CreateDefault();
                opts.Mode = BorderMode.CustomSides;
                opts.Unit = BorderUnit.Pixels;
                opts.TopThickness = 20;
                opts.BottomThickness = 80;
                opts.LeftThickness = 20;
                opts.RightThickness = 20;
                opts.ColorPreset = SettingsKeys.ColorWhite;
                opts.WatermarkMode = WatermarkMode.Text;
                opts.WatermarkTarget = WatermarkTarget.BottomBorder;
                opts.WatermarkPosition = WatermarkPosition.BottomCenter;
                opts.WatermarkText = "GALLERY {filename}";
                opts.WatermarkTextSize = 8.0;
                opts.WatermarkTextColor = "#111111";
                opts.WatermarkDropShadow = false;
                opts.WatermarkOpacity = 100.0;

                BorderImageProcessor.AddBorder(inputPath, matOutPath, opts);

                using (var fs = File.OpenRead(matOutPath))
                {
                    var frame = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                    AssertEqual(440, frame.PixelWidth, "mat width");
                    AssertEqual(400, frame.PixelHeight, "mat height");

                    // Bottom border band is y=320..399; verify dark text pixels exist in bottom mat
                    int darkPixelsInBottomMat = CountPixelsMatching(frame, 40, 320, 360, 80, c => c.R < 180 && c.G < 180 && c.B < 180);
                    Assert(darkPixelsInBottomMat > 100, $"expected dark watermark text in bottom border mat, found {darkPixelsInBottomMat}");

                    // Top border should remain pure white
                    AssertEqual(new RgbColor(255, 255, 255), SampleBgr24(frame, 220, 10), "top border untouched white");
                }

                // 2. Zero border + bright text watermark centered on photo (ensures zero-border fast path does NOT skip watermark)
                var zeroOpts = BorderOptions.CreateDefault();
                zeroOpts.Unit = BorderUnit.Pixels;
                zeroOpts.UniformThickness = 0;
                zeroOpts.WatermarkMode = WatermarkMode.Text;
                zeroOpts.WatermarkTarget = WatermarkTarget.Image;
                zeroOpts.WatermarkPosition = WatermarkPosition.Center;
                zeroOpts.WatermarkText = "WATERMARK";
                zeroOpts.WatermarkTextSize = 10.0;
                zeroOpts.WatermarkTextColor = "#FFFFFF";
                zeroOpts.WatermarkOpacity = 100.0;

                BorderImageProcessor.AddBorder(inputPath, zeroBorderOutPath, zeroOpts);

                using (var fs = File.OpenRead(zeroBorderOutPath))
                {
                    var frame = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                    AssertEqual(400, frame.PixelWidth, "zero border width preserved");
                    AssertEqual(300, frame.PixelHeight, "zero border height preserved");
                    int brightPixels = CountPixelsMatching(frame, 40, 80, 320, 140, c => c.R > 200 && c.G > 200 && c.B > 200);
                    Assert(brightPixels > 100, $"expected bright watermark text on photo with zero border, found {brightPixels}");
                }
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        private static void TestWatermarkImageLogoWithAlpha()
        {
            string tempDir = CreateTempDir();
            try
            {
                string inputPath = Path.Combine(tempDir, "bg.png");
                string logoPath = Path.Combine(tempDir, "logo.png");
                string outputPath = Path.Combine(tempDir, "bg_logo.png");

                // Solid dark background 400x300 (RGB = 20, 20, 20)
                var bg = CreateSolidBitmap(400, 300, PixelFormats.Bgr24, new byte[] { 20, 20, 20 }, 96, 96);
                SavePng(bg, inputPath);

                // Solid bright green opaque PNG logo 80x40 (BGRA = 0, 255, 0, 255)
                var logo = CreateSolidBitmap(80, 40, PixelFormats.Bgra32, new byte[] { 0, 255, 0, 255 }, 96, 96);
                SavePng(logo, logoPath);

                var opts = BorderOptions.CreateDefault();
                opts.Unit = BorderUnit.Pixels;
                opts.UniformThickness = 20;
                opts.ColorPreset = SettingsKeys.ColorBlack;
                opts.WatermarkMode = WatermarkMode.Image;
                opts.WatermarkTarget = WatermarkTarget.Image;
                opts.WatermarkPosition = WatermarkPosition.Center;
                opts.WatermarkImagePath = logoPath;
                opts.WatermarkImageScale = 25.0; // 100px wide centered on 400x300 photo
                opts.WatermarkOpacity = 50.0;    // 50% alpha blend

                BorderImageProcessor.AddBorder(inputPath, outputPath, opts);

                using (var fs = File.OpenRead(outputPath))
                {
                    var frame = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                    AssertEqual(440, frame.PixelWidth, "logo output width");
                    AssertEqual(340, frame.PixelHeight, "logo output height");

                    // Center pixel (220, 170) should be 50% green blended onto (20, 20, 20) => ~(10, 138, 10)
                    var center = SampleBgr24(frame, 220, 170);
                    Assert(center.G >= 125 && center.G <= 150 && center.R <= 20 && center.B <= 20,
                        $"expected ~50% blended green logo at center, got {center}");

                    // Corner border stays black
                    AssertEqual(new RgbColor(0, 0, 0), SampleBgr24(frame, 5, 5), "corner remains black");
                }
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        private static void TestWatermarkOn16BitTiff()
        {
            string tempDir = CreateTempDir();
            try
            {
                string inputPath = Path.Combine(tempDir, "fineart16.tif");
                string outputPath = Path.Combine(tempDir, "fineart16_wm.tif");

                byte[] px16 = new byte[]
                {
                    (byte)(10000 & 0xFF), (byte)(10000 >> 8),
                    (byte)(20000 & 0xFF), (byte)(20000 >> 8),
                    (byte)(30000 & 0xFF), (byte)(30000 >> 8)
                };
                var bmp = CreateSolidBitmap(240, 180, PixelFormats.Rgb48, px16, 300, 300);
                var enc = new TiffBitmapEncoder { Compression = TiffCompressOption.Zip };
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using (var fs = File.Create(inputPath))
                    enc.Save(fs);

                var opts = BorderOptions.CreateDefault();
                opts.Unit = BorderUnit.Pixels;
                opts.UniformThickness = 20;
                opts.ColorPreset = SettingsKeys.ColorWhite;
                opts.WatermarkMode = WatermarkMode.Text;
                opts.WatermarkTarget = WatermarkTarget.Image;
                opts.WatermarkPosition = WatermarkPosition.Center;
                opts.WatermarkText = "16BIT";
                opts.WatermarkTextSize = 12.0;
                opts.WatermarkTextColor = "#FFFFFF";
                opts.WatermarkOpacity = 100.0;

                BorderImageProcessor.AddBorder(inputPath, outputPath, opts);

                using (var fs = File.OpenRead(outputPath))
                {
                    var frame = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                    AssertEqual(PixelFormats.Rgb48, frame.Format, "16-bit TIFF preserves Rgb48 with watermark");

                    // Pixel near top-left of photo (22, 22) untouched exact 16-bit
                    byte[] sample = new byte[6];
                    frame.CopyPixels(new System.Windows.Int32Rect(22, 22, 1, 1), sample, 6, 0);
                    AssertEqual((ushort)10000, (ushort)(sample[0] | (sample[1] << 8)), "16-bit untouched R");
                    AssertEqual((ushort)20000, (ushort)(sample[2] | (sample[3] << 8)), "16-bit untouched G");
                    AssertEqual((ushort)30000, (ushort)(sample[4] | (sample[5] << 8)), "16-bit untouched B");

                    // Center region should contain bright watermark pixels
                    int bright = CountPixelsMatching(frame, 60, 60, 160, 100, c => c.R > 220 && c.G > 220 && c.B > 220);
                    Assert(bright > 50, $"expected bright watermark text on 16-bit TIFF, found {bright}");
                }
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        private static void TestPreviewRenderingAndScaling()
        {
            // Verify all sample orientations render cleanly
            foreach (var orient in new[] { SampleOrientation.Landscape3x2, SampleOrientation.Portrait2x3, SampleOrientation.Square1x1 })
            {
                var sample = SampleImageGenerator.Create(orient);
                Assert(sample.PreviewBitmap != null && sample.PreviewBitmap.PixelWidth > 0 && sample.PreviewBitmap.PixelHeight > 0, $"sample {orient} bitmap");

                var opts = BorderOptions.CreateDefault();
                opts.Unit = BorderUnit.Pixels;
                opts.UniformThickness = 300; // 300px on 6000x4000 => 5% of width => 48px on 960px preview
                opts.WatermarkMode = WatermarkMode.Text;
                opts.WatermarkText = "© Preview Test";
                opts.WatermarkTarget = WatermarkTarget.BottomBorder;
                opts.WatermarkPosition = WatermarkPosition.BottomCenter;
                opts.WatermarkTextColor = "#222222";

                BorderInsets realInsets;
                var rendered = BorderImageProcessor.RenderPreview(
                    sample.PreviewBitmap,
                    sample.SimulatedOriginalWidth,
                    sample.SimulatedOriginalHeight,
                    opts,
                    sample.DisplayName,
                    out realInsets);

                AssertEqual(300, realInsets.Top, $"real inset top for {orient}");
                Assert(rendered.PixelWidth > sample.PreviewBitmap.PixelWidth, $"preview width expanded for {orient}");
                // Check proportional pixel scaling on Landscape (960 / 6000 = 0.16 => 300 * 0.16 = 48px each side => 1056px wide)
                if (orient == SampleOrientation.Landscape3x2)
                {
                    AssertEqual(960 + 48 * 2, rendered.PixelWidth, "proportional px border scaling in preview");
                }
            }
        }

        private static void TestPreviewWindowInstantiation()
        {
            var opts = BorderOptions.CreateDefault();
            opts.WatermarkMode = WatermarkMode.Text;
            opts.WatermarkText = "© Test";
            var window = new PreviewWindow(opts, PreviewSessionMode.Preferences, Array.Empty<string>(), "Test Preview");
            Assert(window.Content != null, "PreviewWindow built visual tree cleanly");
        }

        private static void TestPluginEndToEnd()
        {
            string tempDir = CreateTempDir();
            try
            {
                var store = new SettingsStore(Path.Combine(tempDir, "c1border.xml"));
                var previewStub = new StubPreviewService();
                var plugin = new C1BorderPlugin(store, previewStub);

                // 1. Publishing actions & IVariantProcessing
                AssertEqual(0, plugin.GetPublishingActions(0).Count(), "0 files => no publish action");
                var pubActions = plugin.GetPublishingActions(2).ToArray();
                AssertEqual(1, pubActions.Length, "publish action count");
                var pubAction = pubActions[0];

                AssertEqual(ProcessingSettingsVisibility.ShowAll, plugin.GetProcessingSettingsVisibilityForAction(pubAction), "ShowAll visibility");
                var procSettings = plugin.GetProcessingSettingsForAction(pubAction);
                Assert(procSettings.ContainsKey(ProcessSettings.COSupportedFileFormatsKey), "supported formats key");

                // 2. OpenWith actions only for PostProcessOutput
                AssertEqual(0, plugin.GetOpenWithActions(null, OpenWithPluginRole.OpenWithPluginRoleOpenOriginal).Count(), "no OpenOriginal");
                AssertEqual(0, plugin.GetOpenWithActions(null, OpenWithPluginRole.OpenWithPluginRolePostProcessInDocument).Count(), "no EditWith");
                var owActions = plugin.GetOpenWithActions(new Dictionary<string, int> { ["jpg"] = 1 }, OpenWithPluginRole.OpenWithPluginRolePostProcessOutput).ToArray();
                AssertEqual(1, owActions.Length, "OpenWith PostProcessOutput action count");
                var owAction = owActions[0];

                // Create source image
                string srcImg = Path.Combine(tempDir, "input.png");
                var bmp = CreateSolidBitmap(100, 80, PixelFormats.Bgr24, new byte[] { 50, 100, 150 }, 96, 96);
                SavePng(bmp, srcImg);

                // 3. Execute Publish task WITH preview confirmation & user tweaks inside preview
                string outFolder = Path.Combine(tempDir, "out");
                var task = plugin.GetTasks(pubAction, new[] { srcImg }).Single();
                task.Settings = new Dictionary<string, object>
                {
                    [SettingsKeys.BorderMode] = new ListOption(SettingsKeys.ModeUniform, "Uniform"),
                    [SettingsKeys.BorderUnit] = new ListOption(SettingsKeys.UnitPixels, "Pixels"),
                    [SettingsKeys.UniformThickness] = "15",
                    [SettingsKeys.ColorPreset] = new ListOption(SettingsKeys.ColorBlack, "Black"),
                    [SettingsKeys.ShowPreviewBeforeExport] = true,
                    [SettingsKeys.OutputFolder] = new[] { outFolder },
                    [SettingsKeys.FilenameSuffix] = "_border",
                    [SettingsKeys.OverwriteExisting] = false,
                    [SettingsKeys.JpegQuality] = "95"
                };

                previewStub.Handler = (initial, mode, files) =>
                {
                    AssertEqual(PreviewSessionMode.ExportConfirm, mode, "publish preview mode");
                    AssertEqual(1, files.Count, "publish preview received real file");
                    var tweaked = initial.Clone();
                    tweaked.UniformThickness = 20; // user bumped border from 15 -> 20 in preview!
                    return new PreviewDialogResult(true, tweaked, saveAsDefaults: true);
                };

                int progressCalls = 0;
                var pubResult = plugin.StartPublishingTask(task, (cur, max, msg) =>
                {
                    progressCalls++;
                    return false;
                });

                AssertEqual(1, previewStub.CallCount, "preview called once");
                AssertEqual(20.0, store.Load().UniformThickness, "saveAsDefaults persisted preview tweak");
                Assert(progressCalls >= 2, "progress reported");
                Assert(pubResult.Uri != null, "publish result URI");

                string expectedOut = Path.Combine(outFolder, "input_border.png");
                Assert(File.Exists(expectedOut), "bordered file created");

                using (var fs = File.OpenRead(expectedOut))
                {
                    var frame = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                    AssertEqual(140, frame.PixelWidth, "published width uses preview-tweaked 20px border");
                    AssertEqual(120, frame.PixelHeight, "published height uses preview-tweaked 20px border");
                    AssertEqual(new RgbColor(0, 0, 0), SampleBgr24(frame, 1, 1), "black border corner");
                }

                // 4. Publish preview CANCELLED throws PluginOperationCancelled and writes NO new file
                previewStub.Handler = (initial, mode, files) => new PreviewDialogResult(false, initial, false);
                bool previewCancelThrown = false;
                try
                {
                    plugin.StartPublishingTask(task, null);
                }
                catch (PluginOperationCancelled)
                {
                    previewCancelThrown = true;
                }
                Assert(previewCancelThrown, "preview cancel throws PluginOperationCancelled");
                Assert(!File.Exists(Path.Combine(outFolder, "input_border_1.png")), "no file written when preview cancelled");

                // 5. Publish with preview disabled skips preview and creates numbered copy
                task.Settings[SettingsKeys.ShowPreviewBeforeExport] = false;
                int countBefore = previewStub.CallCount;
                plugin.StartPublishingTask(task, null);
                AssertEqual(countBefore, previewStub.CallCount, "preview skipped when ShowPreviewBeforeExport=false");
                Assert(File.Exists(Path.Combine(outFolder, "input_border_1.png")), "unique numbered copy created");

                // Progress cancellation test
                bool cancelledThrown = false;
                try
                {
                    plugin.StartPublishingTask(task, (cur, max, msg) => true);
                }
                catch (PluginOperationCancelled)
                {
                    cancelledThrown = true;
                }
                Assert(cancelledThrown, "cancellation throws PluginOperationCancelled");

                // 6. Preferences OpenPreviewButton event saves updated settings
                previewStub.Handler = (initial, mode, files) =>
                {
                    AssertEqual(PreviewSessionMode.Preferences, mode, "preferences preview mode");
                    var tweaked = initial.Clone();
                    tweaked.WatermarkMode = WatermarkMode.Text;
                    tweaked.WatermarkText = "© SavedFromPreview";
                    return new PreviewDialogResult(true, tweaked, saveAsDefaults: true);
                };
                bool previewRefreshed = plugin.HandleEvent(SettingsEvent.ButtonClick, new ButtonItem(SettingsKeys.OpenPreviewButton, "Open Preview"));
                Assert(previewRefreshed, "OpenPreviewButton save triggers UI refresh");
                AssertEqual(WatermarkMode.Text, store.Load().WatermarkMode, "watermark mode persisted from preferences preview");
                AssertEqual("© SavedFromPreview", store.Load().WatermarkText, "watermark text persisted from preferences preview");

                // 7. Execute OpenWith in-place via ISettingsPlugin preferences (preview disabled)
                plugin.UpdateSettings(SettingsKeys.ShowPreviewBeforeExport, false);
                plugin.UpdateSettings(SettingsKeys.WatermarkMode, new ListOption(SettingsKeys.WatermarkModeNone, "None"));
                plugin.UpdateSettings(SettingsKeys.BorderUnit, new ListOption(SettingsKeys.UnitPixels, "Pixels"));
                plugin.UpdateSettings(SettingsKeys.UniformThickness, "25");
                plugin.UpdateSettings(SettingsKeys.ColorPreset, new ListOption(SettingsKeys.ColorWhite, "White"));
                plugin.UpdateSettings(SettingsKeys.OpenWithInPlace, true);

                var owTask = plugin.GetTasks(owAction, new[] { srcImg }).Single();
                var owResult = plugin.StartOpenWithTask(owTask, null);
                Assert(owResult.Status, "OpenWith status true");

                using (var fs = File.OpenRead(srcImg))
                {
                    var frame = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                    AssertEqual(150, frame.PixelWidth, "in-place width updated");
                    AssertEqual(130, frame.PixelHeight, "in-place height updated");
                    AssertEqual(new RgbColor(255, 255, 255), SampleBgr24(frame, 2, 2), "in-place white border");
                }

                // 8. Reset defaults button event
                bool refreshed = plugin.HandleEvent(SettingsEvent.ButtonClick, new ButtonItem(SettingsKeys.ResetDefaultsButton, "Reset"));
                Assert(refreshed, "reset button triggers UI refresh");
                AssertEqual(5.0, store.Load().UniformThickness, "thickness reset to default 5");
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        private static int CountPixelsMatching(BitmapSource source, int x, int y, int width, int height, Func<RgbColor, bool> predicate)
        {
            BitmapSource bgr = source.Format == PixelFormats.Bgr24
                ? source
                : new FormatConvertedBitmap(source, PixelFormats.Bgr24, null, 0);

            int stride = width * 3;
            byte[] buf = new byte[stride * height];
            bgr.CopyPixels(new System.Windows.Int32Rect(x, y, width, height), buf, stride, 0);

            int count = 0;
            for (int row = 0; row < height; row++)
            {
                int rowOff = row * stride;
                for (int col = 0; col < width; col++)
                {
                    int idx = rowOff + col * 3;
                    if (predicate(new RgbColor(buf[idx + 2], buf[idx + 1], buf[idx])))
                        count++;
                }
            }
            return count;
        }

        private static void SavePng(BitmapSource bitmap, string path)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bitmap));
            using (var fs = File.Create(path))
                enc.Save(fs);
        }

        private static BitmapSource CreateSolidBitmap(int width, int height, PixelFormat format, byte[] pixelBytes, double dpiX, double dpiY)
        {
            int bpp = pixelBytes.Length;
            int stride = width * bpp;
            byte[] data = new byte[stride * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Buffer.BlockCopy(pixelBytes, 0, data, y * stride + x * bpp, bpp);
                }
            }
            var bmp = BitmapSource.Create(width, height, dpiX, dpiY, format, null, data, stride);
            bmp.Freeze();
            return bmp;
        }

        private static RgbColor SampleBgr24(BitmapSource source, int x, int y)
        {
            BitmapSource bgr = source.Format == PixelFormats.Bgr24
                ? source
                : new FormatConvertedBitmap(source, PixelFormats.Bgr24, null, 0);
            byte[] px = new byte[3];
            bgr.CopyPixels(new System.Windows.Int32Rect(x, y, 1, 1), px, 3, 0);
            return new RgbColor(px[2], px[1], px[0]);
        }

        private static string CreateTempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "c1border_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }
    }
}
