using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using C1Border.Models;
using C1Border.Services;
using PhaseOne.Plugin;

namespace C1Border.Tests
{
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
            Run("C1BorderPlugin_EndToEndPublishAndOpenWith", TestPluginEndToEnd);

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
            Assert(publishUi.GetItemById(SettingsKeys.UniformThickness) != null, "uniform field visible");
            Assert(publishUi.GetItemById(SettingsKeys.TopThickness) == null, "custom sides hidden in uniform mode");
            Assert(publishUi.GetItemById(SettingsKeys.CustomHexColor) == null, "custom hex hidden for white preset");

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

                // Create 200x120 solid blue JPEG with 300 DPI + EXIF metadata + sRGB ColorContext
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

                    // Sample border pixel at (5,5) — allow small JPEG tolerance
                    var borderPx = SampleBgr24(frame, 5, 5);
                    Assert(Math.Abs(borderPx.R - 0xF0) <= 3 && Math.Abs(borderPx.G - 0xE0) <= 3 && Math.Abs(borderPx.B - 0xD0) <= 3,
                        $"border color matches #F0E0D0 (got {borderPx})");

                    // Sample center pixel at (120, 80)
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
                    // 120+20 = 140 wide -> 1:1 square = 140x140 (top=30, bottom=30, left=10, right=10)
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

                // Build a 16-bit Rgb48 pixel: R=12345, G=34567, B=54321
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
                opts.ColorPreset = SettingsKeys.ColorWarmWhite; // #F8F6F0

                BorderImageProcessor.AddBorder(inputPath, outputPath, opts);

                using (var fs = File.OpenRead(outputPath))
                {
                    var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    var frame = dec.Frames[0];
                    AssertEqual(PixelFormats.Rgb48, frame.Format, "16-bit TIFF format preserved");
                    AssertEqual(80, frame.PixelWidth, "16-bit TIFF width");
                    AssertEqual(60, frame.PixelHeight, "16-bit TIFF height");

                    // Verify exact 16-bit pixel untouched at (10, 10)
                    byte[] sample = new byte[6];
                    frame.CopyPixels(new System.Windows.Int32Rect(10, 10, 1, 1), sample, 6, 0);
                    ushort r = (ushort)(sample[0] | (sample[1] << 8));
                    ushort g = (ushort)(sample[2] | (sample[3] << 8));
                    ushort b = (ushort)(sample[4] | (sample[5] << 8));
                    AssertEqual((ushort)12345, r, "16-bit R exact");
                    AssertEqual((ushort)34567, g, "16-bit G exact");
                    AssertEqual((ushort)54321, b, "16-bit B exact");

                    // Verify 16-bit border pixel at (0, 0) matches #F8F6F0 * 257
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

                // Neutral white border keeps Gray8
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

                // Chromatic red border promotes to RGB so red border is actually red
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

                // Raw pixels are 100x60 (landscape), EXIF Orientation = 6 (Rotate 90 CW => visually 60x100 portrait)
                var bmp = CreateSolidBitmap(100, 60, PixelFormats.Bgr24, new byte[] { 40, 40, 40 }, 96, 96);
                var meta = new BitmapMetadata("jpg");
                meta.SetQuery("/app1/ifd/{ushort=274}", (ushort)6);

                var enc = new JpegBitmapEncoder { QualityLevel = 100 };
                enc.Frames.Add(BitmapFrame.Create(bmp, null, meta, null));
                using (var fs = File.Create(inputPath))
                    enc.Save(fs);

                // Add thicker bottom border (30px bottom, 10px others)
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
                    // Visual 60x100 + (left 10 + right 10) x (top 10 + bottom 30) => 80x140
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

        private static void TestPluginEndToEnd()
        {
            string tempDir = CreateTempDir();
            try
            {
                var store = new SettingsStore(Path.Combine(tempDir, "c1border.xml"));
                var plugin = new C1BorderPlugin(store);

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
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using (var fs = File.Create(srcImg))
                    enc.Save(fs);

                // 3. Execute Publish task
                string outFolder = Path.Combine(tempDir, "out");
                var task = plugin.GetTasks(pubAction, new[] { srcImg }).Single();
                task.Settings = new Dictionary<string, object>
                {
                    [SettingsKeys.BorderMode] = new ListOption(SettingsKeys.ModeUniform, "Uniform"),
                    [SettingsKeys.BorderUnit] = new ListOption(SettingsKeys.UnitPixels, "Pixels"),
                    [SettingsKeys.UniformThickness] = "15",
                    [SettingsKeys.ColorPreset] = new ListOption(SettingsKeys.ColorBlack, "Black"),
                    [SettingsKeys.OutputFolder] = new[] { outFolder },
                    [SettingsKeys.FilenameSuffix] = "_border",
                    [SettingsKeys.OverwriteExisting] = false,
                    [SettingsKeys.JpegQuality] = "95"
                };

                int progressCalls = 0;
                var pubResult = plugin.StartPublishingTask(task, (cur, max, msg) =>
                {
                    progressCalls++;
                    return false;
                });

                Assert(progressCalls >= 2, "progress reported");
                Assert(pubResult.Uri != null, "publish result URI");
                string expectedOut = Path.Combine(outFolder, "input_border.png");
                Assert(File.Exists(expectedOut), "bordered file created");

                using (var fs = File.OpenRead(expectedOut))
                {
                    var frame = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                    AssertEqual(130, frame.PixelWidth, "published width");
                    AssertEqual(110, frame.PixelHeight, "published height");
                    AssertEqual(new RgbColor(0, 0, 0), SampleBgr24(frame, 1, 1), "black border corner");
                }

                // Second publish with OverwriteExisting=false creates input_border_1.png
                plugin.StartPublishingTask(task, null);
                Assert(File.Exists(Path.Combine(outFolder, "input_border_1.png")), "unique numbered copy created");

                // Cancellation test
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

                // 4. Execute OpenWith in-place via ISettingsPlugin preferences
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

                // 5. Reset defaults button event
                bool refreshed = plugin.HandleEvent(SettingsEvent.ButtonClick, new ButtonItem(SettingsKeys.ResetDefaultsButton, "Reset"));
                Assert(refreshed, "reset button triggers UI refresh");
                AssertEqual(5.0, store.Load().UniformThickness, "thickness reset to default 5");
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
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
