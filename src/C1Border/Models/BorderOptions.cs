using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PhaseOne.Plugin;

namespace C1Border.Models
{
    public enum BorderMode
    {
        Uniform,
        CustomSides
    }

    public enum BorderUnit
    {
        PercentLongEdge,
        PercentShortEdge,
        Pixels
    }

    public enum WatermarkMode
    {
        None,
        Text,
        Image
    }

    public enum WatermarkTarget
    {
        Image,
        Canvas,
        BottomBorder,
        TopBorder
    }

    public enum WatermarkPosition
    {
        TopLeft,
        TopCenter,
        TopRight,
        MiddleLeft,
        Center,
        MiddleRight,
        BottomLeft,
        BottomCenter,
        BottomRight
    }

    public sealed class BorderOptions
    {
        // Border settings
        public BorderMode Mode { get; set; } = BorderMode.Uniform;
        public BorderUnit Unit { get; set; } = BorderUnit.PercentLongEdge;

        public double UniformThickness { get; set; } = 5.0;
        public double TopThickness { get; set; } = 5.0;
        public double BottomThickness { get; set; } = 5.0;
        public double LeftThickness { get; set; } = 5.0;
        public double RightThickness { get; set; } = 5.0;

        public string TargetAspectRatio { get; set; } = SettingsKeys.AspectKeep;

        public string ColorPreset { get; set; } = SettingsKeys.ColorWhite;
        public string CustomHexColor { get; set; } = "#FFFFFF";

        // Watermark settings
        public WatermarkMode WatermarkMode { get; set; } = WatermarkMode.None;
        public WatermarkTarget WatermarkTarget { get; set; } = WatermarkTarget.Image;
        public WatermarkPosition WatermarkPosition { get; set; } = WatermarkPosition.BottomRight;

        public string WatermarkText { get; set; } = "© Photography";
        public string WatermarkFontFamily { get; set; } = "Segoe UI";
        public bool WatermarkFontBold { get; set; } = false;
        public bool WatermarkFontItalic { get; set; } = false;
        public double WatermarkTextSize { get; set; } = 3.5; // % of photo short edge
        public string WatermarkTextColor { get; set; } = "#FFFFFF";
        public bool WatermarkDropShadow { get; set; } = true;

        public string WatermarkImagePath { get; set; } = "";
        public double WatermarkImageScale { get; set; } = 18.0; // % of target width

        public double WatermarkOpacity { get; set; } = 75.0; // 0-100%
        public double WatermarkMargin { get; set; } = 3.0;   // % of photo short edge
        public double WatermarkRotation { get; set; } = 0.0; // -180 to 180 degrees

        // Preview & Output settings
        public bool ShowPreviewBeforeExport { get; set; } = true;
        public string OutputFolder { get; set; } = "";
        public string FilenameSuffix { get; set; } = "_border";
        public bool OverwriteExisting { get; set; } = false;
        public int JpegQuality { get; set; } = 95;
        public bool OpenWithInPlace { get; set; } = true;

        public bool HasActiveWatermark
        {
            get
            {
                if (WatermarkOpacity <= 0)
                    return false;

                if (WatermarkMode == WatermarkMode.Text)
                    return !string.IsNullOrWhiteSpace(WatermarkText);

                if (WatermarkMode == WatermarkMode.Image)
                    return !string.IsNullOrWhiteSpace(WatermarkImagePath);

                return false;
            }
        }

        public static BorderOptions CreateDefault()
        {
            return new BorderOptions();
        }

        public BorderOptions Clone()
        {
            return new BorderOptions
            {
                Mode = Mode,
                Unit = Unit,
                UniformThickness = UniformThickness,
                TopThickness = TopThickness,
                BottomThickness = BottomThickness,
                LeftThickness = LeftThickness,
                RightThickness = RightThickness,
                TargetAspectRatio = TargetAspectRatio,
                ColorPreset = ColorPreset,
                CustomHexColor = CustomHexColor,
                WatermarkMode = WatermarkMode,
                WatermarkTarget = WatermarkTarget,
                WatermarkPosition = WatermarkPosition,
                WatermarkText = WatermarkText,
                WatermarkFontFamily = WatermarkFontFamily,
                WatermarkFontBold = WatermarkFontBold,
                WatermarkFontItalic = WatermarkFontItalic,
                WatermarkTextSize = WatermarkTextSize,
                WatermarkTextColor = WatermarkTextColor,
                WatermarkDropShadow = WatermarkDropShadow,
                WatermarkImagePath = WatermarkImagePath,
                WatermarkImageScale = WatermarkImageScale,
                WatermarkOpacity = WatermarkOpacity,
                WatermarkMargin = WatermarkMargin,
                WatermarkRotation = WatermarkRotation,
                ShowPreviewBeforeExport = ShowPreviewBeforeExport,
                OutputFolder = OutputFolder,
                FilenameSuffix = FilenameSuffix,
                OverwriteExisting = OverwriteExisting,
                JpegQuality = JpegQuality,
                OpenWithInPlace = OpenWithInPlace
            };
        }

        public string ModeId
        {
            get => Mode == BorderMode.CustomSides ? SettingsKeys.ModeCustomSides : SettingsKeys.ModeUniform;
            set => Mode = string.Equals(value, SettingsKeys.ModeCustomSides, StringComparison.OrdinalIgnoreCase)
                ? BorderMode.CustomSides
                : BorderMode.Uniform;
        }

        public string UnitId
        {
            get
            {
                switch (Unit)
                {
                    case BorderUnit.PercentShortEdge:
                        return SettingsKeys.UnitPercentShortEdge;
                    case BorderUnit.Pixels:
                        return SettingsKeys.UnitPixels;
                    default:
                        return SettingsKeys.UnitPercentLongEdge;
                }
            }
            set
            {
                if (string.Equals(value, SettingsKeys.UnitPercentShortEdge, StringComparison.OrdinalIgnoreCase))
                    Unit = BorderUnit.PercentShortEdge;
                else if (string.Equals(value, SettingsKeys.UnitPixels, StringComparison.OrdinalIgnoreCase))
                    Unit = BorderUnit.Pixels;
                else
                    Unit = BorderUnit.PercentLongEdge;
            }
        }

        public string WatermarkModeId
        {
            get
            {
                switch (WatermarkMode)
                {
                    case WatermarkMode.Text:
                        return SettingsKeys.WatermarkModeText;
                    case WatermarkMode.Image:
                        return SettingsKeys.WatermarkModeImage;
                    default:
                        return SettingsKeys.WatermarkModeNone;
                }
            }
            set
            {
                if (string.Equals(value, SettingsKeys.WatermarkModeText, StringComparison.OrdinalIgnoreCase))
                    WatermarkMode = WatermarkMode.Text;
                else if (string.Equals(value, SettingsKeys.WatermarkModeImage, StringComparison.OrdinalIgnoreCase))
                    WatermarkMode = WatermarkMode.Image;
                else
                    WatermarkMode = WatermarkMode.None;
            }
        }

        public string WatermarkTargetId
        {
            get
            {
                switch (WatermarkTarget)
                {
                    case WatermarkTarget.Canvas:
                        return SettingsKeys.WatermarkTargetCanvas;
                    case WatermarkTarget.BottomBorder:
                        return SettingsKeys.WatermarkTargetBottomBorder;
                    case WatermarkTarget.TopBorder:
                        return SettingsKeys.WatermarkTargetTopBorder;
                    default:
                        return SettingsKeys.WatermarkTargetImage;
                }
            }
            set
            {
                if (string.Equals(value, SettingsKeys.WatermarkTargetCanvas, StringComparison.OrdinalIgnoreCase))
                    WatermarkTarget = WatermarkTarget.Canvas;
                else if (string.Equals(value, SettingsKeys.WatermarkTargetBottomBorder, StringComparison.OrdinalIgnoreCase))
                    WatermarkTarget = WatermarkTarget.BottomBorder;
                else if (string.Equals(value, SettingsKeys.WatermarkTargetTopBorder, StringComparison.OrdinalIgnoreCase))
                    WatermarkTarget = WatermarkTarget.TopBorder;
                else
                    WatermarkTarget = WatermarkTarget.Image;
            }
        }

        public string WatermarkPositionId
        {
            get
            {
                switch (WatermarkPosition)
                {
                    case WatermarkPosition.TopLeft: return SettingsKeys.PositionTopLeft;
                    case WatermarkPosition.TopCenter: return SettingsKeys.PositionTopCenter;
                    case WatermarkPosition.TopRight: return SettingsKeys.PositionTopRight;
                    case WatermarkPosition.MiddleLeft: return SettingsKeys.PositionMiddleLeft;
                    case WatermarkPosition.Center: return SettingsKeys.PositionCenter;
                    case WatermarkPosition.MiddleRight: return SettingsKeys.PositionMiddleRight;
                    case WatermarkPosition.BottomLeft: return SettingsKeys.PositionBottomLeft;
                    case WatermarkPosition.BottomCenter: return SettingsKeys.PositionBottomCenter;
                    default: return SettingsKeys.PositionBottomRight;
                }
            }
            set
            {
                if (string.Equals(value, SettingsKeys.PositionTopLeft, StringComparison.OrdinalIgnoreCase))
                    WatermarkPosition = WatermarkPosition.TopLeft;
                else if (string.Equals(value, SettingsKeys.PositionTopCenter, StringComparison.OrdinalIgnoreCase))
                    WatermarkPosition = WatermarkPosition.TopCenter;
                else if (string.Equals(value, SettingsKeys.PositionTopRight, StringComparison.OrdinalIgnoreCase))
                    WatermarkPosition = WatermarkPosition.TopRight;
                else if (string.Equals(value, SettingsKeys.PositionMiddleLeft, StringComparison.OrdinalIgnoreCase))
                    WatermarkPosition = WatermarkPosition.MiddleLeft;
                else if (string.Equals(value, SettingsKeys.PositionCenter, StringComparison.OrdinalIgnoreCase))
                    WatermarkPosition = WatermarkPosition.Center;
                else if (string.Equals(value, SettingsKeys.PositionMiddleRight, StringComparison.OrdinalIgnoreCase))
                    WatermarkPosition = WatermarkPosition.MiddleRight;
                else if (string.Equals(value, SettingsKeys.PositionBottomLeft, StringComparison.OrdinalIgnoreCase))
                    WatermarkPosition = WatermarkPosition.BottomLeft;
                else if (string.Equals(value, SettingsKeys.PositionBottomCenter, StringComparison.OrdinalIgnoreCase))
                    WatermarkPosition = WatermarkPosition.BottomCenter;
                else
                    WatermarkPosition = WatermarkPosition.BottomRight;
            }
        }

        public RgbColor ResolveBorderColor()
        {
            if (ColorParser.TryResolveColor(ColorPreset, CustomHexColor, out var color, out _))
                return color;
            return new RgbColor(255, 255, 255);
        }

        public RgbColor ResolveWatermarkTextColor()
        {
            if (ColorParser.TryParseHex(WatermarkTextColor, out var color))
                return color;
            return new RgbColor(255, 255, 255);
        }

        public static BorderOptions FromSettingsDictionary(IDictionary<string, object> settings, BorderOptions fallback)
        {
            var result = (fallback ?? CreateDefault()).Clone();
            if (settings == null || settings.Count == 0)
                return result;

            foreach (var kvp in settings)
            {
                ApplySetting(result, kvp.Key, kvp.Value);
            }

            return result;
        }

        public static void ApplySetting(BorderOptions options, string key, object value)
        {
            if (options == null || string.IsNullOrEmpty(key))
                return;

            switch (key)
            {
                case SettingsKeys.BorderMode:
                    var modeId = ExtractOptionId(value);
                    if (!string.IsNullOrEmpty(modeId))
                        options.ModeId = modeId;
                    break;

                case SettingsKeys.BorderUnit:
                    var unitId = ExtractOptionId(value);
                    if (!string.IsNullOrEmpty(unitId))
                        options.UnitId = unitId;
                    break;

                case SettingsKeys.UniformThickness:
                    if (TryParseDouble(ExtractString(value), out double uniform))
                        options.UniformThickness = uniform;
                    break;

                case SettingsKeys.TopThickness:
                    if (TryParseDouble(ExtractString(value), out double top))
                        options.TopThickness = top;
                    break;

                case SettingsKeys.BottomThickness:
                    if (TryParseDouble(ExtractString(value), out double bottom))
                        options.BottomThickness = bottom;
                    break;

                case SettingsKeys.LeftThickness:
                    if (TryParseDouble(ExtractString(value), out double left))
                        options.LeftThickness = left;
                    break;

                case SettingsKeys.RightThickness:
                    if (TryParseDouble(ExtractString(value), out double right))
                        options.RightThickness = right;
                    break;

                case SettingsKeys.TargetAspectRatio:
                    var aspectId = ExtractOptionId(value);
                    if (!string.IsNullOrEmpty(aspectId))
                        options.TargetAspectRatio = aspectId;
                    break;

                case SettingsKeys.ColorPreset:
                    var colorId = ExtractOptionId(value);
                    if (!string.IsNullOrEmpty(colorId))
                        options.ColorPreset = colorId;
                    break;

                case SettingsKeys.CustomHexColor:
                    options.CustomHexColor = (ExtractString(value) ?? "").Trim();
                    break;

                case SettingsKeys.WatermarkMode:
                    var wmModeId = ExtractOptionId(value);
                    if (!string.IsNullOrEmpty(wmModeId))
                        options.WatermarkModeId = wmModeId;
                    break;

                case SettingsKeys.WatermarkTarget:
                    var wmTargetId = ExtractOptionId(value);
                    if (!string.IsNullOrEmpty(wmTargetId))
                        options.WatermarkTargetId = wmTargetId;
                    break;

                case SettingsKeys.WatermarkPosition:
                    var wmPosId = ExtractOptionId(value);
                    if (!string.IsNullOrEmpty(wmPosId))
                        options.WatermarkPositionId = wmPosId;
                    break;

                case SettingsKeys.WatermarkText:
                    options.WatermarkText = ExtractString(value) ?? "";
                    break;

                case SettingsKeys.WatermarkFontFamily:
                    var fontId = ExtractOptionId(value);
                    if (!string.IsNullOrWhiteSpace(fontId))
                        options.WatermarkFontFamily = fontId;
                    break;

                case SettingsKeys.WatermarkFontBold:
                    if (TryParseBool(value, out bool bold))
                        options.WatermarkFontBold = bold;
                    break;

                case SettingsKeys.WatermarkFontItalic:
                    if (TryParseBool(value, out bool italic))
                        options.WatermarkFontItalic = italic;
                    break;

                case SettingsKeys.WatermarkTextSize:
                    if (TryParseDouble(ExtractString(value), out double textSize))
                        options.WatermarkTextSize = textSize;
                    break;

                case SettingsKeys.WatermarkTextColor:
                    options.WatermarkTextColor = (ExtractString(value) ?? "").Trim();
                    break;

                case SettingsKeys.WatermarkDropShadow:
                    if (TryParseBool(value, out bool dropShadow))
                        options.WatermarkDropShadow = dropShadow;
                    break;

                case SettingsKeys.WatermarkImagePath:
                    options.WatermarkImagePath = ExtractSinglePath(value) ?? "";
                    break;

                case SettingsKeys.WatermarkImageScale:
                    if (TryParseDouble(ExtractString(value), out double imgScale))
                        options.WatermarkImageScale = imgScale;
                    break;

                case SettingsKeys.WatermarkOpacity:
                    if (TryParseDouble(ExtractString(value), out double opacity))
                        options.WatermarkOpacity = opacity;
                    break;

                case SettingsKeys.WatermarkMargin:
                    if (TryParseDouble(ExtractString(value), out double margin))
                        options.WatermarkMargin = margin;
                    break;

                case SettingsKeys.WatermarkRotation:
                    if (TryParseDouble(ExtractString(value), out double rotation))
                        options.WatermarkRotation = rotation;
                    break;

                case SettingsKeys.ShowPreviewBeforeExport:
                    if (TryParseBool(value, out bool showPreview))
                        options.ShowPreviewBeforeExport = showPreview;
                    break;

                case SettingsKeys.OutputFolder:
                    options.OutputFolder = ExtractSinglePath(value) ?? "";
                    break;

                case SettingsKeys.FilenameSuffix:
                    options.FilenameSuffix = ExtractString(value) ?? "";
                    break;

                case SettingsKeys.OverwriteExisting:
                    if (TryParseBool(value, out bool overwrite))
                        options.OverwriteExisting = overwrite;
                    break;

                case SettingsKeys.JpegQuality:
                    if (TryParseInt(ExtractString(value), out int quality))
                        options.JpegQuality = quality;
                    break;

                case SettingsKeys.OpenWithInPlace:
                    if (TryParseBool(value, out bool inPlace))
                        options.OpenWithInPlace = inPlace;
                    break;
            }
        }

        public static string ExtractOptionId(object value)
        {
            if (value == null)
                return null;
            if (value is ListOption option)
                return option.Id;
            if (value is string s)
                return s.Trim();
            return value.ToString()?.Trim();
        }

        public static string ExtractString(object value)
        {
            if (value == null)
                return null;
            if (value is string s)
                return s;
            if (value is ListOption option)
                return option.Id;
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        public static string ExtractSinglePath(object value)
        {
            if (value == null)
                return null;
            if (value is string s)
                return s.Trim();
            if (value is IEnumerable<string> strings)
                return strings.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p))?.Trim();
            if (value is IEnumerable enumerable)
            {
                foreach (var item in enumerable)
                {
                    if (item is string str && !string.IsNullOrWhiteSpace(str))
                        return str.Trim();
                }
            }
            return null;
        }

        public static bool TryParseBool(object value, out bool result)
        {
            if (value is bool b)
            {
                result = b;
                return true;
            }
            if (value is string s && bool.TryParse(s.Trim(), out result))
                return true;

            result = false;
            return false;
        }

        public static bool TryParseDouble(string text, out double value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            var normalized = text.Trim();
            if (double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                return !double.IsNaN(value) && !double.IsInfinity(value);

            // Allow comma decimal separator cleanly for European locales
            if (normalized.Contains(",") && !normalized.Contains("."))
            {
                var dotNormalized = normalized.Replace(',', '.');
                if (double.TryParse(dotNormalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                    return !double.IsNaN(value) && !double.IsInfinity(value);
            }

            return false;
        }

        public static bool TryParseInt(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            return int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        public static string FormatNumber(double value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
