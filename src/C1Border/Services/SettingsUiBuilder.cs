using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using C1Border.Models;
using PhaseOne.Plugin;

namespace C1Border.Services
{
    public static class SettingsUiBuilder
    {
        public static IEnumerable<ElementsGroup> BuildPublishActionSettings(BorderOptions options)
        {
            var borderElements = new Element[]
            {
                BuildPublishPreviewGroup(options),
                BuildSizeGroup(options),
                BuildColorGroup(options),
                BuildPublishOutputGroup(options)
            };

            return new[]
            {
                new ElementsGroup(SettingsKeys.BorderTabId, "Border", borderElements)
            };
        }

        public static IEnumerable<ElementsGroup> BuildPluginPreferencesSettings(BorderOptions options)
        {
            var borderElements = new Element[]
            {
                BuildPreferencesPreviewGroup(options),
                BuildSizeGroup(options),
                BuildColorGroup(options),
                BuildPreferencesOutputGroup(options)
            };

            return new[]
            {
                new ElementsGroup(SettingsKeys.BorderTabId, "Border & Preview", borderElements)
            };
        }

        public static bool ShouldRefreshUiOnKeyChange(string key)
        {
            return key == SettingsKeys.BorderMode ||
                   key == SettingsKeys.ColorPreset ||
                   key == SettingsKeys.OpenWithInPlace;
        }

        public static ValidationResult Validate(IDictionary<string, object> rawSettings, BorderOptions fallback, bool requireOutputFolder)
        {
            var result = new ValidationResult();
            var effective = BorderOptions.FromSettingsDictionary(rawSettings, fallback);
            bool isPixels = effective.Unit == BorderUnit.Pixels;
            double maxVal = isPixels ? 20000.0 : 200.0;
            string unitLabel = isPixels ? "px" : "%";

            if (effective.Mode == BorderMode.CustomSides)
            {
                ValidateThickness(rawSettings, SettingsKeys.TopThickness, effective.TopThickness, maxVal, unitLabel, result);
                ValidateThickness(rawSettings, SettingsKeys.BottomThickness, effective.BottomThickness, maxVal, unitLabel, result);
                ValidateThickness(rawSettings, SettingsKeys.LeftThickness, effective.LeftThickness, maxVal, unitLabel, result);
                ValidateThickness(rawSettings, SettingsKeys.RightThickness, effective.RightThickness, maxVal, unitLabel, result);
            }
            else
            {
                ValidateThickness(rawSettings, SettingsKeys.UniformThickness, effective.UniformThickness, maxVal, unitLabel, result);
            }

            if (string.Equals(effective.ColorPreset, SettingsKeys.ColorCustom, StringComparison.OrdinalIgnoreCase))
            {
                string rawHex = rawSettings != null && rawSettings.TryGetValue(SettingsKeys.CustomHexColor, out var hexObj)
                    ? BorderOptions.ExtractString(hexObj)
                    : effective.CustomHexColor;

                if (!ColorParser.TryParseHex(rawHex, out _))
                {
                    result.AddError(SettingsKeys.CustomHexColor, "Enter a valid hex color such as #FFFFFF or #1A1A1A.");
                }
            }

            string rawQuality = rawSettings != null && rawSettings.TryGetValue(SettingsKeys.JpegQuality, out var qualObj)
                ? BorderOptions.ExtractString(qualObj)
                : effective.JpegQuality.ToString(CultureInfo.InvariantCulture);

            if (!BorderOptions.TryParseInt(rawQuality, out int quality) || quality < 1 || quality > 100)
            {
                result.AddError(SettingsKeys.JpegQuality, "JPEG quality must be an integer between 1 and 100.");
            }

            if (rawSettings != null && rawSettings.TryGetValue(SettingsKeys.FilenameSuffix, out var suffixObj))
            {
                string suffix = BorderOptions.ExtractString(suffixObj) ?? "";
                if (suffix.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    result.AddError(SettingsKeys.FilenameSuffix, "Filename suffix contains invalid filename characters.");
                }
            }

            if (requireOutputFolder)
            {
                string folder = rawSettings != null && rawSettings.TryGetValue(SettingsKeys.OutputFolder, out var folderObj)
                    ? BorderOptions.ExtractSinglePath(folderObj)
                    : effective.OutputFolder;

                if (string.IsNullOrWhiteSpace(folder))
                {
                    result.AddError(SettingsKeys.OutputFolder, "Please select an output folder for the bordered images.");
                }
                else if (folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                {
                    result.AddError(SettingsKeys.OutputFolder, "Output folder path contains invalid characters.");
                }
            }

            return result;
        }

        private static void ValidateThickness(
            IDictionary<string, object> rawSettings,
            string key,
            double fallbackValue,
            double maxAllowed,
            string unitLabel,
            ValidationResult result)
        {
            string raw = rawSettings != null && rawSettings.TryGetValue(key, out var obj)
                ? BorderOptions.ExtractString(obj)
                : BorderOptions.FormatNumber(fallbackValue);

            if (!BorderOptions.TryParseDouble(raw, out double value) || value < 0 || value > maxAllowed)
            {
                result.AddError(key, $"Enter a number between 0 and {maxAllowed:0} ({unitLabel}).");
            }
        }

        private static ItemsGroup BuildPublishPreviewGroup(BorderOptions options)
        {
            var items = new Item[]
            {
                new BoolItem(SettingsKeys.ShowPreviewBeforeExport, "Show interactive preview before saving", options.ShowPreviewBeforeExport)
                {
                    InformativeText = "Opens a live preview window with your rendered photo(s) so you can inspect and fine-tune borders and C1Border watermarks before saving."
                }
            };

            return new ItemsGroup(SettingsKeys.PreviewGroupId, "Preview", items);
        }

        private static ItemsGroup BuildPreferencesPreviewGroup(BorderOptions options)
        {
            var items = new Item[]
            {
                new ButtonItem(SettingsKeys.OpenPreviewButton, "Open Live Preview Window...")
                {
                    InformativeText = "Launch the interactive preview window to visually configure borders and watermarks."
                },
                new BoolItem(SettingsKeys.ShowPreviewBeforeExport, "Show interactive preview before saving", options.ShowPreviewBeforeExport)
                {
                    InformativeText = "When enabled, Publish and Export Recipe (Open With) display the live preview window on the actual rendered photo(s) before committing output."
                }
            };

            return new ItemsGroup(SettingsKeys.PreviewGroupId, "Live Preview", items);
        }

        private static ItemsGroup BuildSizeGroup(BorderOptions options)
        {
            var items = new List<Item>
            {
                CreateListItem(
                    SettingsKeys.BorderMode,
                    "Border Mode",
                    new[]
                    {
                        new ListOption(SettingsKeys.ModeUniform, "Uniform (all sides equal)"),
                        new ListOption(SettingsKeys.ModeCustomSides, "Custom sides (Top / Bottom / Left / Right)")
                    },
                    options.ModeId,
                    "Choose equal margins on all sides or set each side independently."),

                CreateListItem(
                    SettingsKeys.BorderUnit,
                    "Thickness Unit",
                    new[]
                    {
                        new ListOption(SettingsKeys.UnitPercentLongEdge, "% of Long Edge"),
                        new ListOption(SettingsKeys.UnitPercentShortEdge, "% of Short Edge"),
                        new ListOption(SettingsKeys.UnitPixels, "Pixels (px)")
                    },
                    options.UnitId,
                    "Percentage scales consistently across different export resolutions.")
            };

            if (options.Mode == BorderMode.CustomSides)
            {
                items.Add(CreateTextItem(SettingsKeys.TopThickness, "Top", BorderOptions.FormatNumber(options.TopThickness)));
                items.Add(CreateTextItem(SettingsKeys.BottomThickness, "Bottom", BorderOptions.FormatNumber(options.BottomThickness)));
                items.Add(CreateTextItem(SettingsKeys.LeftThickness, "Left", BorderOptions.FormatNumber(options.LeftThickness)));
                items.Add(CreateTextItem(SettingsKeys.RightThickness, "Right", BorderOptions.FormatNumber(options.RightThickness)));
            }
            else
            {
                items.Add(CreateTextItem(
                    SettingsKeys.UniformThickness,
                    "Border Thickness",
                    BorderOptions.FormatNumber(options.UniformThickness),
                    "Border width applied to each side in the selected unit."));
            }

            items.Add(CreateListItem(
                SettingsKeys.TargetAspectRatio,
                "Canvas Aspect Ratio",
                new[]
                {
                    new ListOption(SettingsKeys.AspectKeep, "Keep Image Aspect"),
                    new ListOption(SettingsKeys.Aspect1x1, "1:1 (Square)"),
                    new ListOption(SettingsKeys.Aspect4x5, "4:5 (Portrait)"),
                    new ListOption(SettingsKeys.Aspect5x4, "5:4 (Landscape)"),
                    new ListOption(SettingsKeys.Aspect3x4, "3:4 (Portrait)"),
                    new ListOption(SettingsKeys.Aspect4x3, "4:3 (Landscape)"),
                    new ListOption(SettingsKeys.Aspect2x3, "2:3 (Portrait)"),
                    new ListOption(SettingsKeys.Aspect3x2, "3:2 (Landscape)"),
                    new ListOption(SettingsKeys.Aspect16x9, "16:9 (Widescreen)"),
                    new ListOption(SettingsKeys.Aspect9x16, "9:16 (Vertical)")
                },
                options.TargetAspectRatio,
                "Optionally pad the border symmetrically to match a target frame aspect ratio."));

            return new ItemsGroup(SettingsKeys.SizeGroupId, "Border Size & Framing", items.ToArray());
        }

        private static ItemsGroup BuildColorGroup(BorderOptions options)
        {
            var items = new List<Item>
            {
                CreateListItem(
                    SettingsKeys.ColorPreset,
                    "Border Color",
                    new[]
                    {
                        new ListOption(SettingsKeys.ColorWhite, "White (#FFFFFF)"),
                        new ListOption(SettingsKeys.ColorWarmWhite, "Warm White / Gallery (#F8F6F0)"),
                        new ListOption(SettingsKeys.ColorOffWhite, "Off-White (#F2F2F2)"),
                        new ListOption(SettingsKeys.ColorLightGray, "Light Gray (#D9D9D9)"),
                        new ListOption(SettingsKeys.ColorDarkGray, "Dark Gray (#262626)"),
                        new ListOption(SettingsKeys.ColorBlack, "Black (#000000)"),
                        new ListOption(SettingsKeys.ColorCustom, "Custom Hex Color...")
                    },
                    options.ColorPreset,
                    "Select a preset border color or choose Custom Hex Color.")
            };

            if (string.Equals(options.ColorPreset, SettingsKeys.ColorCustom, StringComparison.OrdinalIgnoreCase))
            {
                items.Add(CreateTextItem(
                    SettingsKeys.CustomHexColor,
                    "Custom Hex Color",
                    string.IsNullOrWhiteSpace(options.CustomHexColor) ? "#FFFFFF" : options.CustomHexColor,
                    "Enter a 3- or 6-digit hex color code (e.g. #FFFFFF, #F5F0E6, #1A1A1A)."));
            }

            return new ItemsGroup(SettingsKeys.ColorGroupId, "Border Color", items.ToArray());
        }

        private static ItemsGroup BuildPublishOutputGroup(BorderOptions options)
        {
            string defaultDir = !string.IsNullOrWhiteSpace(options.OutputFolder) && Directory.Exists(options.OutputFolder)
                ? options.OutputFolder
                : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

            var folderItem = new FileItem(SettingsKeys.OutputFolder, "Output Folder")
            {
                IsFolderSelector = true,
                AllowsMultipleSelections = false,
                InitialDirectory = defaultDir,
                Placeholder = "Choose destination folder...",
                InformativeText = "Folder where the bordered images will be saved."
            };

            if (!string.IsNullOrWhiteSpace(options.OutputFolder))
            {
                folderItem.Value = new[] { options.OutputFolder };
            }

            var items = new Item[]
            {
                folderItem,
                CreateTextItem(
                    SettingsKeys.FilenameSuffix,
                    "Filename Suffix",
                    options.FilenameSuffix ?? "_border",
                    "Appended before the file extension (leave blank to keep original name)."),
                new BoolItem(SettingsKeys.OverwriteExisting, "Overwrite existing files", options.OverwriteExisting)
                {
                    InformativeText = "When unchecked, numeric suffixes (_1, _2, ...) prevent overwriting."
                },
                CreateTextItem(
                    SettingsKeys.JpegQuality,
                    "JPEG Quality (1-100)",
                    options.JpegQuality.ToString(CultureInfo.InvariantCulture),
                    "Used when saving JPEG files. For zero double-compression, choose TIFF or PNG in Capture One's Format tab.")
            };

            return new ItemsGroup(SettingsKeys.OutputGroupId, "Output", items);
        }

        private static ItemsGroup BuildPreferencesOutputGroup(BorderOptions options)
        {
            var items = new List<Item>
            {
                new LabelItem(SettingsKeys.InfoLabel, "Usage")
                {
                    Value = "These settings are used automatically when C1Border is chosen in an Export Recipe's 'Open With' dropdown, and act as defaults for Publish > Export with Border. Watermark settings are configured inside the Live Preview Window."
                },
                new BoolItem(SettingsKeys.OpenWithInPlace, "Modify Export Recipe files in-place", options.OpenWithInPlace)
                {
                    InformativeText = "When enabled, Open With adds the border/watermark directly to the exported file. When disabled, it saves a copy with the filename suffix."
                }
            };

            if (!options.OpenWithInPlace)
            {
                items.Add(CreateTextItem(
                    SettingsKeys.FilenameSuffix,
                    "Filename Suffix",
                    options.FilenameSuffix ?? "_border",
                    "Suffix added to bordered copies created by Export Recipe Open With."));
            }

            items.Add(CreateTextItem(
                SettingsKeys.JpegQuality,
                "JPEG Quality (1-100)",
                options.JpegQuality.ToString(CultureInfo.InvariantCulture),
                "Compression quality (1-100) used when saving JPEG images with a border."));

            items.Add(new ButtonItem(SettingsKeys.ResetDefaultsButton, "Reset to Defaults")
            {
                InformativeText = "Restore all border and watermark settings to their initial values."
            });

            return new ItemsGroup(SettingsKeys.OutputGroupId, "Export Recipe (Open With) & Quality", items.ToArray());
        }

        private static ListItem CreateListItem(string id, string title, ListOption[] options, string selectedId, string informativeText = null)
        {
            var selected = options.FirstOrDefault(o => string.Equals(o.Id, selectedId, StringComparison.OrdinalIgnoreCase))
                           ?? options[0];

            var item = new ListItem(id, title, options)
            {
                Value = selected
            };

            if (!string.IsNullOrEmpty(informativeText))
                item.InformativeText = informativeText;

            return item;
        }

        private static TextItem CreateTextItem(string id, string title, string value, string informativeText = null)
        {
            var item = new TextItem(id, title)
            {
                Value = value ?? ""
            };

            if (!string.IsNullOrEmpty(informativeText))
                item.InformativeText = informativeText;

            return item;
        }
    }
}
