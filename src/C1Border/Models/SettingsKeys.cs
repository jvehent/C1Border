namespace C1Border.Models
{
    public static class SettingsKeys
    {
        // Plugin Action Identifiers
        public const string PublishExportWithBorderActionId = "com.c1border.action.publishExportWithBorder";
        public const string OpenWithAddBorderActionId = "com.c1border.action.openWithAddBorder";

        // Tab & Group IDs
        public const string BorderTabId = "c1border.tab.border";
        public const string WatermarkTabId = "c1border.tab.watermark";
        public const string PreviewGroupId = "c1border.group.preview";
        public const string SizeGroupId = "c1border.group.size";
        public const string ColorGroupId = "c1border.group.color";
        public const string WatermarkGroupId = "c1border.group.watermark";
        public const string OutputGroupId = "c1border.group.output";

        // Setting Item IDs — Border
        public const string BorderMode = "border_mode";
        public const string BorderUnit = "border_unit";
        public const string UniformThickness = "uniform_thickness";
        public const string TopThickness = "top_thickness";
        public const string BottomThickness = "bottom_thickness";
        public const string LeftThickness = "left_thickness";
        public const string RightThickness = "right_thickness";
        public const string TargetAspectRatio = "target_aspect_ratio";
        public const string ColorPreset = "color_preset";
        public const string CustomHexColor = "custom_hex_color";

        // Setting Item IDs — Watermark
        public const string WatermarkMode = "watermark_mode";
        public const string WatermarkTarget = "watermark_target";
        public const string WatermarkPosition = "watermark_position";
        public const string WatermarkText = "watermark_text";
        public const string WatermarkFontFamily = "watermark_font_family";
        public const string WatermarkFontBold = "watermark_font_bold";
        public const string WatermarkFontItalic = "watermark_font_italic";
        public const string WatermarkTextSize = "watermark_text_size";
        public const string WatermarkTextColor = "watermark_text_color";
        public const string WatermarkDropShadow = "watermark_drop_shadow";
        public const string WatermarkImagePath = "watermark_image_path";
        public const string WatermarkImageScale = "watermark_image_scale";
        public const string WatermarkOpacity = "watermark_opacity";
        public const string WatermarkMargin = "watermark_margin";
        public const string WatermarkRotation = "watermark_rotation";

        // Setting Item IDs — Preview & Output
        public const string ShowPreviewBeforeExport = "show_preview_before_export";
        public const string OpenPreviewButton = "open_preview_button";
        public const string OutputFolder = "output_folder";
        public const string FilenameSuffix = "filename_suffix";
        public const string OverwriteExisting = "overwrite_existing";
        public const string JpegQuality = "jpeg_quality";
        public const string OpenWithInPlace = "open_with_in_place";
        public const string InfoLabel = "info_label";
        public const string ResetDefaultsButton = "reset_defaults_button";

        // Border Mode Option IDs
        public const string ModeUniform = "uniform";
        public const string ModeCustomSides = "custom_sides";

        // Border Unit Option IDs
        public const string UnitPercentLongEdge = "percent_long_edge";
        public const string UnitPercentShortEdge = "percent_short_edge";
        public const string UnitPixels = "pixels";

        // Target Aspect Ratio Option IDs
        public const string AspectKeep = "keep";
        public const string Aspect1x1 = "1:1";
        public const string Aspect4x5 = "4:5";
        public const string Aspect5x4 = "5:4";
        public const string Aspect3x4 = "3:4";
        public const string Aspect4x3 = "4:3";
        public const string Aspect2x3 = "2:3";
        public const string Aspect3x2 = "3:2";
        public const string Aspect16x9 = "16:9";
        public const string Aspect9x16 = "9:16";

        // Color Preset Option IDs
        public const string ColorWhite = "white";
        public const string ColorWarmWhite = "warm_white";
        public const string ColorOffWhite = "off_white";
        public const string ColorLightGray = "light_gray";
        public const string ColorDarkGray = "dark_gray";
        public const string ColorBlack = "black";
        public const string ColorCustom = "custom";

        // Watermark Mode Option IDs
        public const string WatermarkModeNone = "none";
        public const string WatermarkModeText = "text";
        public const string WatermarkModeImage = "image";

        // Watermark Target Option IDs
        public const string WatermarkTargetImage = "image";
        public const string WatermarkTargetCanvas = "canvas";
        public const string WatermarkTargetBottomBorder = "bottom_border";
        public const string WatermarkTargetTopBorder = "top_border";

        // Watermark Position Option IDs
        public const string PositionTopLeft = "top_left";
        public const string PositionTopCenter = "top_center";
        public const string PositionTopRight = "top_right";
        public const string PositionMiddleLeft = "middle_left";
        public const string PositionCenter = "center";
        public const string PositionMiddleRight = "middle_right";
        public const string PositionBottomLeft = "bottom_left";
        public const string PositionBottomCenter = "bottom_center";
        public const string PositionBottomRight = "bottom_right";
    }
}
