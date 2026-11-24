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

    public sealed class BorderOptions
    {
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

        public string OutputFolder { get; set; } = "";
        public string FilenameSuffix { get; set; } = "_border";
        public bool OverwriteExisting { get; set; } = false;
        public int JpegQuality { get; set; } = 95;
        public bool OpenWithInPlace { get; set; } = true;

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

        public RgbColor ResolveBorderColor()
        {
            if (ColorParser.TryResolveColor(ColorPreset, CustomHexColor, out var color, out _))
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
