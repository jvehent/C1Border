# C1Border

A Capture One plugin for Windows that adds customizable solid borders and optional aspect-ratio framing to exported images, while preserving 8-bit/16-bit depth, DPI, ICC color profiles, and EXIF/IPTC/XMP metadata.

## How It Integrates with Capture One

Capture One's Plugin SDK does not allow injecting a custom UI section directly into the built-in Export panel, so **C1Border** supports both native Capture One plugin workflows:

1. **Publish → Export with Border…** (`IPublishingPlugin` + `IVariantProcessing` + `IActionSettings`)
   - Select one or more images, then go to **File → Publish → Export with Border…** (or right-click → **Publish → Export with Border…**).
   - Capture One opens its native variant processing dialog, giving you full access to Capture One's built-in **Format, Scale/Size, Resolution, Color Profile, Crop, Output Sharpening, and Metadata** controls alongside C1Border's **Border** tab.
   - Configure border thickness, color, aspect ratio, output folder, suffix, and JPEG quality directly in the **Border** tab.

2. **Native Export Recipe → Open With → C1Border: Add Border** (`IOpenWithPlugin` + `ISettingsPlugin`)
   - In Capture One's standard **Export** dialog, choose **C1Border: Add Border** in your Export Recipe's **Open With** dropdown (supports JPEG, PNG, and TIFF recipes).
   - Capture One exports using all of your normal Export Recipe settings (naming, subfolders, scale, format, quality, sharpening), then automatically hands the exported files to C1Border to add the border in-place (or as a suffixed copy).
   - Configure the border settings used by Export Recipes in **Edit → Preferences → Plugins → C1Border**.

## Features

- **Border sizing**: Uniform border or independent Top / Bottom / Left / Right margins (e.g., gallery/Polaroid mats) in `% of Long Edge`, `% of Short Edge`, or exact `Pixels (px)`.
- **Canvas aspect ratio framing**: Keep original aspect ratio or symmetrically pad the border to `1:1`, `4:5`, `5:4`, `3:4`, `4:3`, `2:3`, `3:2`, `16:9`, or `9:16` without ever shrinking below your minimum border thickness.
- **Border color**: Presets (White `#FFFFFF`, Warm White `#F8F6F0`, Off-White `#F2F2F2`, Light Gray `#D9D9D9`, Dark Gray `#262626`, Black `#000000`) plus any 3- or 6-digit custom hex color.
- **Lossless pixel compositing**: Copies the original image pixels untouched into the bordered canvas using Windows Imaging Component (WIC), preserving 16-bit TIFF (`Rgb48`), ICC color profiles, DPI, EXIF orientation, and metadata.
- **Format & quality**: Matches Capture One's exported format (JPEG, PNG, TIFF) with configurable JPEG quality (1–100, default 95). For zero double-compression, select TIFF or PNG in Capture One's Format tab.

## Build, Test, Install & Package

### Prerequisites
- Windows with Visual Studio or Visual Studio Build Tools (`MSBuild`)
- Capture One installed in the default location (`C:\Program Files\Capture One\Capture One\PluginHost\PhaseOne.Plugin.dll`), **or** `PhaseOne.Plugin.dll` from the Capture One Plugin SDK placed in `lib\` (see `lib/README.md`)

### Build and run tests
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1 -Configuration Release
```

### Install directly into Capture One
```powershell
# Standard install (copies to %LOCALAPPDATA%\CaptureOne\Plugins\com.c1border.plugin)
powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1

# Or live-link Debug output via directory junction for active development
powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1 -Configuration Debug -Junction
```

### Create a `.coplugin` package (for Capture One's Plugin Manager)
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\package.ps1
```
This builds Release, runs all tests, and outputs `dist\C1Border.coplugin`, which can be installed via **Edit → Preferences → Plugins → +**.

## Logs & Settings

- **Persisted settings**: `%LOCALAPPDATA%\C1Border\settings.xml`
- **Capture One plugin log**: `%LOCALAPPDATA%\CaptureOne\Logs\Plugin.com.c1border.plugin.log`
