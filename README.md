# C1Border

A Capture One plugin for Windows that adds customizable solid borders, aspect-ratio framing, text/image watermarks, and an interactive live preview window to exported images — while preserving 8-bit/16-bit depth, DPI, ICC color profiles, and EXIF/IPTC/XMP metadata.

## How It Integrates with Capture One

Capture One's Plugin SDK does not allow embedding a custom image canvas directly inside Capture One's Export or Publish dialogs, so **C1Border** pairs both native Capture One plugin workflows with a dedicated interactive **WPF Live Preview & Adjust window**:

1. **Publish → Export with Border…** (`IPublishingPlugin` + `IVariantProcessing` + `IActionSettings`)
   - Select one or more images, then go to **File → Publish → Export with Border…** (or right-click → **Publish → Export with Border…**).
   - Capture One opens its native variant processing dialog alongside C1Border's **Border** tab.
   - When **Show interactive preview before saving** is checked (default), Capture One renders the actual edited photo(s) and C1Border opens its live preview window so you can inspect and fine-tune borders and C1Border watermarks before clicking **Export** (or **Cancel Export** without writing any output files).

2. **Native Export Recipe → Open With → C1Border: Add Border** (`IOpenWithPlugin` + `ISettingsPlugin`)
   - In Capture One's standard **Export** dialog, choose **C1Border: Add Border** in your Export Recipe's **Open With** dropdown (supports JPEG, PNG, and TIFF recipes).
   - Configure defaults or click **Open Live Preview Window…** in **Edit → Preferences → Plugins → C1Border** to design your border and watermark preset live against a built-in sample photo (Landscape / Portrait / Square) or any local image file.
   - If **Show interactive preview before saving** is enabled, the preview window also opens on the real exported image(s) (including any Capture One built-in watermark) before applying C1Border's border/watermark.

## Features

- **Interactive Live Preview Window**:
  - Real-time rendering of borders, aspect-ratio framing, and text/logo watermarks using the exact export rendering engine.
  - Batch navigation (`Prev` / `Next`) across real Capture One exports, or sample photo orientation switcher + custom photo loader in Preferences.
  - Backdrop switcher (`Dark`, `Mid Gray`, `Checker`), `Fit` / `50%`–`200%` zoom (`Ctrl+Wheel`), live pixel-accurate output dimension readout, and one-click `Save tweaks as default settings`.
- **Border sizing & aspect-ratio framing**:
  - Uniform border or independent Top / Bottom / Left / Right margins (e.g., gallery/Polaroid mats) in `% of Long Edge`, `% of Short Edge`, or exact `Pixels (px)`.
  - Optional symmetric aspect-ratio padding to `1:1`, `4:5`, `5:4`, `3:4`, `4:3`, `2:3`, `3:2`, `16:9`, or `9:16`.
  - Preset colors (White, Warm White, Off-White, Light Gray, Dark Gray, Black) plus any 3- or 6-digit custom hex color.
- **Text & Image Watermarks**:
  - Place watermarks **On Photo**, across the **Full Canvas**, or vertically centered inside the **Bottom Border Mat** or **Top Border Mat** with a 9-point anchor grid.
  - **Text watermarks**: Custom font family, Bold/Italic, proportional sizing, custom hex color, optional subtle drop shadow, opacity, margin, rotation, and dynamic `{year}` / `{filename}` tokens.
  - **Image/Logo watermarks**: PNG (with alpha transparency), TIFF, JPEG, or BMP logos with proportional width scaling, opacity, margin, and rotation.
- **Lossless pixel compositing**: Copies the original image pixels untouched into the bordered canvas using Windows Imaging Component (WIC), preserving 16-bit TIFF (`Rgb48`), ICC color profiles, DPI, EXIF orientation, and metadata.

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
