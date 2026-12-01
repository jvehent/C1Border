using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using C1Border.Models;
using C1Border.Services;
using PhaseOne.Plugin;

namespace C1Border
{
    public sealed class C1BorderPlugin :
        IPublishingPlugin,
        IOpenWithPlugin,
        IVariantProcessing,
        IActionSettings,
        ISettingsPlugin
    {
        private readonly SettingsStore _settingsStore;
        private readonly IPreviewService _previewService;
        private readonly PluginAction _publishAction;
        private readonly PluginAction _openWithAction;
        private BorderOptions _preferencesCache;

        public C1BorderPlugin()
            : this(new SettingsStore(), new WpfPreviewService())
        {
        }

        public C1BorderPlugin(SettingsStore settingsStore)
            : this(settingsStore, new WpfPreviewService())
        {
        }

        public C1BorderPlugin(SettingsStore settingsStore, IPreviewService previewService)
        {
            _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
            _previewService = previewService ?? new WpfPreviewService();
            _preferencesCache = _settingsStore.Load();

            var actionIcon = TryLoadActionIcon();

            _publishAction = new PluginAction(
                "Export with Border...",
                SettingsKeys.PublishExportWithBorderActionId)
            {
                Image = actionIcon
            };

            _openWithAction = new PluginAction(
                "C1Border: Add Border",
                SettingsKeys.OpenWithAddBorderActionId)
            {
                Image = actionIcon
            };
        }

        #region IPublishingPlugin

        public IEnumerable<PluginAction> GetPublishingActions(int argFilesAmount)
        {
            return argFilesAmount <= 0
                ? Enumerable.Empty<PluginAction>()
                : new[] { _publishAction };
        }

        public PluginActionPublishResult StartPublishingTask(FileHandlingPluginTask argPluginTask, ReportProgress argProgress)
        {
            if (argPluginTask == null)
                throw new ArgumentNullException(nameof(argPluginTask));
            if (argPluginTask.PluginAction == null ||
                argPluginTask.PluginAction.Identifier != _publishAction.Identifier)
            {
                throw new PluginException("Unknown C1Border publish action.");
            }

            var files = (argPluginTask.Files ?? Enumerable.Empty<string>()).ToArray();
            if (files.Length == 0)
                throw new PluginException("No files were provided to C1Border.");

            foreach (var sourceFile in files)
            {
                if (!BorderImageProcessor.IsSupportedExtension(sourceFile))
                {
                    throw new PluginException(
                        $"Unsupported file format '{Path.GetExtension(sourceFile)}' for '{Path.GetFileName(sourceFile)}'. Please select JPEG, PNG, or TIFF in the Format tab.");
                }
            }

            var defaults = _settingsStore.Load();
            var options = BorderOptions.FromSettingsDictionary(argPluginTask.Settings, defaults);

            string outputFolder = options.OutputFolder;
            if (string.IsNullOrWhiteSpace(outputFolder) &&
                argPluginTask.Environment != null &&
                argPluginTask.Environment.TryGetValue(PluginTaskEnvironmentKey.PluginTaskDestinationFolder, out var envDest))
            {
                outputFolder = envDest;
            }

            if (string.IsNullOrWhiteSpace(outputFolder))
                throw new PluginException("Please select an output folder in the Border tab.");

            outputFolder = Path.GetFullPath(outputFolder);
            options.OutputFolder = outputFolder;

            if (options.ShowPreviewBeforeExport)
            {
                if (argProgress != null && argProgress(0, files.Length, "Opening live preview window..."))
                    throw new PluginOperationCancelled();

                var previewResult = _previewService.ShowPreview(
                    options,
                    PreviewSessionMode.ExportConfirm,
                    files,
                    "C1Border — Publish Preview");

                if (!previewResult.Confirmed)
                    throw new PluginOperationCancelled();

                options = previewResult.Options ?? options;
                if (previewResult.SaveAsDefaults)
                {
                    var toSave = options.Clone();
                    toSave.OpenWithInPlace = defaults.OpenWithInPlace;
                    _settingsStore.Save(toSave);
                    _preferencesCache = toSave.Clone();
                    defaults = toSave;
                }
            }

            Directory.CreateDirectory(outputFolder);
            Console.Out.WriteLine($"[C1Border] Publish starting: {files.Length} file(s) -> '{outputFolder}' (mode={options.Mode}, unit={options.Unit}, color={options.ResolveBorderColor().ToHex()}, watermark={options.WatermarkMode})");

            // Remember last-used output folder for convenience
            if (!string.Equals(defaults.OutputFolder, outputFolder, StringComparison.OrdinalIgnoreCase))
            {
                defaults.OutputFolder = outputFolder;
                _settingsStore.Save(defaults);
                _preferencesCache = defaults.Clone();
            }

            int total = files.Length;
            for (int i = 0; i < total; i++)
            {
                string sourceFile = files[i];
                string fileName = Path.GetFileName(sourceFile);

                if (argProgress != null && argProgress(i, total, $"Rendering {fileName} ({i + 1}/{total})..."))
                    throw new PluginOperationCancelled();

                string destinationPath = ResolveDestinationPath(
                    outputFolder,
                    sourceFile,
                    options.FilenameSuffix,
                    options.OverwriteExisting);

                try
                {
                    BorderImageProcessor.AddBorder(sourceFile, destinationPath, options);
                }
                catch (PluginOperationCancelled)
                {
                    throw;
                }
                catch (PluginException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    throw new PluginException($"Failed to process '{fileName}': {ex.Message}");
                }
            }

            argProgress?.Invoke(total, total, $"Exported {total} image(s).");

            var resultUri = new Uri(outputFolder);
            var message = total == 1
                ? $"Exported 1 image with border to {outputFolder}"
                : $"Exported {total} images with border to {outputFolder}";

            return new PluginActionPublishResult(resultUri, message);
        }

        #endregion

        #region IOpenWithPlugin

        public IEnumerable<PluginAction> GetOpenWithActions(IDictionary<string, int> argInfo, OpenWithPluginRole argRole)
        {
            // Only appear inside Export Recipes ("Open With" post-processing), not on raw Open With / Edit With menus.
            if (argRole != OpenWithPluginRole.OpenWithPluginRolePostProcessOutput)
                return Enumerable.Empty<PluginAction>();

            if (argInfo != null && argInfo.Count > 0)
            {
                bool hasSupported = argInfo.Keys.Any(BorderImageProcessor.IsSupportedExtensionName);
                if (!hasSupported)
                    return Enumerable.Empty<PluginAction>();
            }

            return new[] { _openWithAction };
        }

        public PluginActionOpenWithResult StartOpenWithTask(FileHandlingPluginTask argTask, ReportProgress argProgress)
        {
            if (argTask == null)
                throw new ArgumentNullException(nameof(argTask));
            if (argTask.PluginAction == null ||
                argTask.PluginAction.Identifier != _openWithAction.Identifier)
            {
                throw new PluginException("Unknown C1Border Open With action.");
            }

            var files = (argTask.Files ?? Enumerable.Empty<string>()).ToArray();
            if (files.Length == 0)
                return new PluginActionOpenWithResult(true);

            foreach (var sourceFile in files)
            {
                if (!BorderImageProcessor.IsSupportedExtension(sourceFile))
                {
                    throw new PluginException(
                        $"C1Border supports JPEG, PNG, and TIFF exports, but received '{Path.GetFileName(sourceFile)}'. Please set your Export Recipe format to JPEG, PNG, or TIFF.");
                }
            }

            // Always reload persisted settings because Capture One plugin host invocations may be stateless.
            var options = _settingsStore.Load();

            if (options.ShowPreviewBeforeExport)
            {
                if (argProgress != null && argProgress(0, files.Length, "Opening live preview window..."))
                    throw new PluginOperationCancelled();

                var previewResult = _previewService.ShowPreview(
                    options,
                    PreviewSessionMode.ExportConfirm,
                    files,
                    "C1Border — Export Recipe Preview");

                if (!previewResult.Confirmed)
                    throw new PluginOperationCancelled();

                options = previewResult.Options ?? options;
                if (previewResult.SaveAsDefaults)
                {
                    _settingsStore.Save(options);
                    _preferencesCache = options.Clone();
                }
            }

            Console.Out.WriteLine($"[C1Border] OpenWith starting: {files.Length} file(s) (inPlace={options.OpenWithInPlace}, mode={options.Mode}, unit={options.Unit}, color={options.ResolveBorderColor().ToHex()}, watermark={options.WatermarkMode})");

            int total = files.Length;
            for (int i = 0; i < total; i++)
            {
                string sourceFile = files[i];
                string fileName = Path.GetFileName(sourceFile);

                if (argProgress != null && argProgress(i, total, $"Rendering {fileName} ({i + 1}/{total})..."))
                    throw new PluginOperationCancelled();

                string destinationPath;
                if (options.OpenWithInPlace)
                {
                    destinationPath = sourceFile;
                }
                else
                {
                    var dir = Path.GetDirectoryName(sourceFile) ?? "";
                    var suffix = string.IsNullOrEmpty(options.FilenameSuffix) ? "_border" : options.FilenameSuffix;
                    destinationPath = ResolveDestinationPath(dir, sourceFile, suffix, overwriteExisting: false);
                }

                try
                {
                    BorderImageProcessor.AddBorder(sourceFile, destinationPath, options);
                }
                catch (PluginOperationCancelled)
                {
                    throw;
                }
                catch (PluginException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    throw new PluginException($"Failed to process '{fileName}': {ex.Message}");
                }
            }

            argProgress?.Invoke(total, total, $"Processed {total} image(s).");
            return new PluginActionOpenWithResult(true);
        }

        #endregion

        #region IFileHandlingPlugin

        public IEnumerable<FileHandlingPluginTask> GetTasks(PluginAction argPluginAction, IEnumerable<string> argFiles)
        {
            if (argPluginAction == null)
                throw new ArgumentNullException(nameof(argPluginAction));

            var fileList = (argFiles ?? Enumerable.Empty<string>()).ToArray();
            return new[]
            {
                new FileHandlingPluginTask(Guid.NewGuid(), argPluginAction, fileList)
            };
        }

        #endregion

        #region IVariantProcessing

        public IDictionary<string, object> GetProcessingSettingsForAction(PluginAction argAction)
        {
            return new Dictionary<string, object>
            {
                [ProcessSettings.COSupportedFileFormatsKey] = new[]
                {
                    ProcessSettings.COProcessFileFormat.COProcessFileFormatJPEG,
                    ProcessSettings.COProcessFileFormat.COProcessFileFormatPNG,
                    ProcessSettings.COProcessFileFormat.COProcessFileFormatTIFF
                },
                [ProcessSettings.COProcessFileFormatKey] = ProcessSettings.COProcessFileFormat.COProcessFileFormatJPEG,
                [ProcessSettings.COProcessJpegQualityKey] = (uint)100,
                [ProcessSettings.COProcessResolutionKey] = (uint)300,
                [ProcessSettings.COProcessResolutionUnitKey] = ProcessSettings.COProcessResolutionUnit.COProcessResolutionUnitInch,
                [ProcessSettings.COProcessScaleMethodKey] = ProcessSettings.COProcessScaleMethod.COProcessScaleMethodFixed,
                [ProcessSettings.COProcessFixedScaleKey] = new Dictionary<string, object>
                {
                    [ProcessSettings.COProcessScaleAmountKey] = (uint)100
                },
                [ProcessSettings.COProcessOutputProfileKey] = ProcessSettings.COProcessICCProfileSRGB,
                [ProcessSettings.COProcessIncludeCopyrightMetadataKey] = true,
                [ProcessSettings.COProcessIncludeCameraMetadataKey] = true,
                [ProcessSettings.COProcessIncludeRatingMetadataKey] = true,
                [ProcessSettings.COProcessIncludeAllOtherMetadataKey] = true,
                [ProcessSettings.COProcessIncludeKeywordsMetadataKey] = ProcessSettings.COProcessMetadataIncludeKeywords.COProcessMetadataIncludeKeywordsIncludeAll
            };
        }

        public ProcessingSettingsVisibility GetProcessingSettingsVisibilityForAction(PluginAction argAction)
        {
            return ProcessingSettingsVisibility.ShowAll;
        }

        #endregion

        #region IActionSettings

        public IEnumerable<ElementsGroup> GetSettings(PluginAction argAction, IDictionary<string, object> argCurrentValues)
        {
            var defaults = _settingsStore.Load();
            var effective = BorderOptions.FromSettingsDictionary(argCurrentValues, defaults);
            return SettingsUiBuilder.BuildPublishActionSettings(effective);
        }

        public bool UpdateSettings(
            PluginAction argAction,
            IDictionary<string, object> argCurrentValues,
            string argUpdatedKey,
            object argUpdatedValue)
        {
            return SettingsUiBuilder.ShouldRefreshUiOnKeyChange(argUpdatedKey);
        }

        public ValidationResult ValidateSettings(PluginAction argAction, IDictionary<string, object> argSettings)
        {
            var defaults = _settingsStore.Load();
            return SettingsUiBuilder.Validate(argSettings, defaults, requireOutputFolder: true);
        }

        #endregion

        #region ISettingsPlugin

        public IEnumerable<ElementsGroup> GetSettings()
        {
            _preferencesCache = _settingsStore.Load();
            return SettingsUiBuilder.BuildPluginPreferencesSettings(_preferencesCache);
        }

        public bool UpdateSettings(string argKey, object argValue)
        {
            _preferencesCache = _settingsStore.Load();
            BorderOptions.ApplySetting(_preferencesCache, argKey, argValue);
            _settingsStore.Save(_preferencesCache);
            return SettingsUiBuilder.ShouldRefreshUiOnKeyChange(argKey);
        }

        public bool HandleEvent(SettingsEvent argSettingsEvent, Item argItem)
        {
            if (argSettingsEvent != SettingsEvent.ButtonClick || !(argItem is ButtonItem button))
                return false;

            if (button.Id == SettingsKeys.ResetDefaultsButton)
            {
                _preferencesCache = BorderOptions.CreateDefault();
                _settingsStore.Save(_preferencesCache);
                return true;
            }

            if (button.Id == SettingsKeys.OpenPreviewButton)
            {
                _preferencesCache = _settingsStore.Load();
                var result = _previewService.ShowPreview(
                    _preferencesCache,
                    PreviewSessionMode.Preferences,
                    Array.Empty<string>(),
                    "C1Border — Live Border & Watermark Preview");

                if (result.Confirmed && result.Options != null)
                {
                    _preferencesCache = result.Options.Clone();
                    _settingsStore.Save(_preferencesCache);
                    return true;
                }

                return false;
            }

            return false;
        }

        #endregion

        #region Helpers

        public static string ResolveDestinationPath(
            string outputFolder,
            string sourceFilePath,
            string suffix,
            bool overwriteExisting)
        {
            string baseName = Path.GetFileNameWithoutExtension(sourceFilePath);
            string ext = Path.GetExtension(sourceFilePath);
            string safeSuffix = suffix ?? "";

            string candidate = Path.Combine(outputFolder, baseName + safeSuffix + ext);
            if (overwriteExisting || !File.Exists(candidate))
                return candidate;

            int counter = 1;
            while (true)
            {
                string numbered = Path.Combine(outputFolder, $"{baseName}{safeSuffix}_{counter}{ext}");
                if (!File.Exists(numbered))
                    return numbered;
                counter++;
            }
        }

        private static BitmapImage TryLoadActionIcon()
        {
            try
            {
                var asmDir = Path.GetDirectoryName(typeof(C1BorderPlugin).Assembly.Location);
                if (string.IsNullOrEmpty(asmDir))
                    return null;

                var iconPath = Path.Combine(asmDir, "actionIcon.png");
                if (!File.Exists(iconPath))
                    return null;

                var img = new BitmapImage();
                using (var stream = new FileStream(iconPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.StreamSource = stream;
                    img.EndInit();
                }
                img.Freeze();
                return img;
            }
            catch
            {
                return null;
            }
        }

        #endregion
    }
}
