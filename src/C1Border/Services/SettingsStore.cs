using System;
using System.Globalization;
using System.IO;
using System.Xml.Linq;
using C1Border.Models;

namespace C1Border.Services
{
    public sealed class SettingsStore
    {
        private readonly string _settingsFilePath;
        private readonly object _syncLock = new object();

        public SettingsStore()
            : this(GetDefaultSettingsPath())
        {
        }

        public SettingsStore(string settingsFilePath)
        {
            if (string.IsNullOrWhiteSpace(settingsFilePath))
                throw new ArgumentNullException(nameof(settingsFilePath));

            _settingsFilePath = settingsFilePath;
        }

        public string SettingsFilePath => _settingsFilePath;

        public static string GetDefaultSettingsPath()
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "C1Border", "settings.xml");
        }

        public BorderOptions Load()
        {
            lock (_syncLock)
            {
                var defaults = BorderOptions.CreateDefault();
                if (!File.Exists(_settingsFilePath))
                    return defaults;

                try
                {
                    var doc = XDocument.Load(_settingsFilePath);
                    var root = doc.Root;
                    if (root == null)
                        return defaults;

                    // Border
                    defaults.ModeId = ReadString(root, SettingsKeys.BorderMode, defaults.ModeId);
                    defaults.UnitId = ReadString(root, SettingsKeys.BorderUnit, defaults.UnitId);
                    defaults.UniformThickness = ReadDouble(root, SettingsKeys.UniformThickness, defaults.UniformThickness);
                    defaults.TopThickness = ReadDouble(root, SettingsKeys.TopThickness, defaults.TopThickness);
                    defaults.BottomThickness = ReadDouble(root, SettingsKeys.BottomThickness, defaults.BottomThickness);
                    defaults.LeftThickness = ReadDouble(root, SettingsKeys.LeftThickness, defaults.LeftThickness);
                    defaults.RightThickness = ReadDouble(root, SettingsKeys.RightThickness, defaults.RightThickness);
                    defaults.TargetAspectRatio = ReadString(root, SettingsKeys.TargetAspectRatio, defaults.TargetAspectRatio);
                    defaults.ColorPreset = ReadString(root, SettingsKeys.ColorPreset, defaults.ColorPreset);
                    defaults.CustomHexColor = ReadString(root, SettingsKeys.CustomHexColor, defaults.CustomHexColor);

                    // Watermark
                    defaults.WatermarkModeId = ReadString(root, SettingsKeys.WatermarkMode, defaults.WatermarkModeId);
                    defaults.WatermarkTargetId = ReadString(root, SettingsKeys.WatermarkTarget, defaults.WatermarkTargetId);
                    defaults.WatermarkPositionId = ReadString(root, SettingsKeys.WatermarkPosition, defaults.WatermarkPositionId);
                    defaults.WatermarkText = ReadString(root, SettingsKeys.WatermarkText, defaults.WatermarkText);
                    defaults.WatermarkFontFamily = ReadString(root, SettingsKeys.WatermarkFontFamily, defaults.WatermarkFontFamily);
                    defaults.WatermarkFontBold = ReadBool(root, SettingsKeys.WatermarkFontBold, defaults.WatermarkFontBold);
                    defaults.WatermarkFontItalic = ReadBool(root, SettingsKeys.WatermarkFontItalic, defaults.WatermarkFontItalic);
                    defaults.WatermarkTextSize = ReadDouble(root, SettingsKeys.WatermarkTextSize, defaults.WatermarkTextSize);
                    defaults.WatermarkTextColor = ReadString(root, SettingsKeys.WatermarkTextColor, defaults.WatermarkTextColor);
                    defaults.WatermarkDropShadow = ReadBool(root, SettingsKeys.WatermarkDropShadow, defaults.WatermarkDropShadow);
                    defaults.WatermarkImagePath = ReadString(root, SettingsKeys.WatermarkImagePath, defaults.WatermarkImagePath);
                    defaults.WatermarkImageScale = ReadDouble(root, SettingsKeys.WatermarkImageScale, defaults.WatermarkImageScale);
                    defaults.WatermarkOpacity = ReadDouble(root, SettingsKeys.WatermarkOpacity, defaults.WatermarkOpacity);
                    defaults.WatermarkMargin = ReadDouble(root, SettingsKeys.WatermarkMargin, defaults.WatermarkMargin);
                    defaults.WatermarkRotation = ReadDouble(root, SettingsKeys.WatermarkRotation, defaults.WatermarkRotation);

                    // Preview & Output
                    defaults.ShowPreviewBeforeExport = ReadBool(root, SettingsKeys.ShowPreviewBeforeExport, defaults.ShowPreviewBeforeExport);
                    defaults.OutputFolder = ReadString(root, SettingsKeys.OutputFolder, defaults.OutputFolder);
                    defaults.FilenameSuffix = ReadString(root, SettingsKeys.FilenameSuffix, defaults.FilenameSuffix);
                    defaults.OverwriteExisting = ReadBool(root, SettingsKeys.OverwriteExisting, defaults.OverwriteExisting);
                    defaults.JpegQuality = ClampQuality(ReadInt(root, SettingsKeys.JpegQuality, defaults.JpegQuality));
                    defaults.OpenWithInPlace = ReadBool(root, SettingsKeys.OpenWithInPlace, defaults.OpenWithInPlace);
                    return defaults;
                }
                catch
                {
                    return BorderOptions.CreateDefault();
                }
            }
        }

        public void Save(BorderOptions options)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));

            lock (_syncLock)
            {
                var directory = Path.GetDirectoryName(_settingsFilePath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                var doc = new XDocument(
                    new XDeclaration("1.0", "utf-8", "yes"),
                    new XElement("C1BorderSettings",
                        // Border
                        new XElement(SettingsKeys.BorderMode, options.ModeId),
                        new XElement(SettingsKeys.BorderUnit, options.UnitId),
                        new XElement(SettingsKeys.UniformThickness, BorderOptions.FormatNumber(options.UniformThickness)),
                        new XElement(SettingsKeys.TopThickness, BorderOptions.FormatNumber(options.TopThickness)),
                        new XElement(SettingsKeys.BottomThickness, BorderOptions.FormatNumber(options.BottomThickness)),
                        new XElement(SettingsKeys.LeftThickness, BorderOptions.FormatNumber(options.LeftThickness)),
                        new XElement(SettingsKeys.RightThickness, BorderOptions.FormatNumber(options.RightThickness)),
                        new XElement(SettingsKeys.TargetAspectRatio, options.TargetAspectRatio ?? SettingsKeys.AspectKeep),
                        new XElement(SettingsKeys.ColorPreset, options.ColorPreset ?? SettingsKeys.ColorWhite),
                        new XElement(SettingsKeys.CustomHexColor, options.CustomHexColor ?? "#FFFFFF"),

                        // Watermark
                        new XElement(SettingsKeys.WatermarkMode, options.WatermarkModeId),
                        new XElement(SettingsKeys.WatermarkTarget, options.WatermarkTargetId),
                        new XElement(SettingsKeys.WatermarkPosition, options.WatermarkPositionId),
                        new XElement(SettingsKeys.WatermarkText, options.WatermarkText ?? ""),
                        new XElement(SettingsKeys.WatermarkFontFamily, options.WatermarkFontFamily ?? "Segoe UI"),
                        new XElement(SettingsKeys.WatermarkFontBold, options.WatermarkFontBold ? "true" : "false"),
                        new XElement(SettingsKeys.WatermarkFontItalic, options.WatermarkFontItalic ? "true" : "false"),
                        new XElement(SettingsKeys.WatermarkTextSize, BorderOptions.FormatNumber(options.WatermarkTextSize)),
                        new XElement(SettingsKeys.WatermarkTextColor, options.WatermarkTextColor ?? "#FFFFFF"),
                        new XElement(SettingsKeys.WatermarkDropShadow, options.WatermarkDropShadow ? "true" : "false"),
                        new XElement(SettingsKeys.WatermarkImagePath, options.WatermarkImagePath ?? ""),
                        new XElement(SettingsKeys.WatermarkImageScale, BorderOptions.FormatNumber(options.WatermarkImageScale)),
                        new XElement(SettingsKeys.WatermarkOpacity, BorderOptions.FormatNumber(options.WatermarkOpacity)),
                        new XElement(SettingsKeys.WatermarkMargin, BorderOptions.FormatNumber(options.WatermarkMargin)),
                        new XElement(SettingsKeys.WatermarkRotation, BorderOptions.FormatNumber(options.WatermarkRotation)),

                        // Preview & Output
                        new XElement(SettingsKeys.ShowPreviewBeforeExport, options.ShowPreviewBeforeExport ? "true" : "false"),
                        new XElement(SettingsKeys.OutputFolder, options.OutputFolder ?? ""),
                        new XElement(SettingsKeys.FilenameSuffix, options.FilenameSuffix ?? ""),
                        new XElement(SettingsKeys.OverwriteExisting, options.OverwriteExisting ? "true" : "false"),
                        new XElement(SettingsKeys.JpegQuality, ClampQuality(options.JpegQuality).ToString(CultureInfo.InvariantCulture)),
                        new XElement(SettingsKeys.OpenWithInPlace, options.OpenWithInPlace ? "true" : "false")
                    )
                );

                var tempPath = _settingsFilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    doc.Save(tempPath);
                    if (File.Exists(_settingsFilePath))
                    {
                        File.Replace(tempPath, _settingsFilePath, null);
                    }
                    else
                    {
                        File.Move(tempPath, _settingsFilePath);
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
        }

        private static string ReadString(XElement root, string name, string fallback)
        {
            var el = root.Element(name);
            return el != null ? el.Value : fallback;
        }

        private static double ReadDouble(XElement root, string name, double fallback)
        {
            var el = root.Element(name);
            if (el != null && BorderOptions.TryParseDouble(el.Value, out double value))
                return value;
            return fallback;
        }

        private static int ReadInt(XElement root, string name, int fallback)
        {
            var el = root.Element(name);
            if (el != null && BorderOptions.TryParseInt(el.Value, out int value))
                return value;
            return fallback;
        }

        private static bool ReadBool(XElement root, string name, bool fallback)
        {
            var el = root.Element(name);
            if (el != null && bool.TryParse(el.Value, out bool value))
                return value;
            return fallback;
        }

        private static int ClampQuality(int quality)
        {
            if (quality < 1) return 1;
            if (quality > 100) return 100;
            return quality;
        }
    }
}
