using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using C1Border.Models;
using C1Border.UI;

namespace C1Border.Services
{
    public enum PreviewSessionMode
    {
        Preferences,
        ExportConfirm
    }

    public sealed class PreviewDialogResult
    {
        public bool Confirmed { get; }
        public BorderOptions Options { get; }
        public bool SaveAsDefaults { get; }

        public PreviewDialogResult(bool confirmed, BorderOptions options, bool saveAsDefaults)
        {
            Confirmed = confirmed;
            Options = options;
            SaveAsDefaults = saveAsDefaults;
        }
    }

    public interface IPreviewService
    {
        PreviewDialogResult ShowPreview(
            BorderOptions initialOptions,
            PreviewSessionMode mode,
            IReadOnlyList<string> imageFilePaths,
            string contextTitle);
    }

    public sealed class WpfPreviewService : IPreviewService
    {
        public PreviewDialogResult ShowPreview(
            BorderOptions initialOptions,
            PreviewSessionMode mode,
            IReadOnlyList<string> imageFilePaths,
            string contextTitle)
        {
            if (initialOptions == null)
                throw new ArgumentNullException(nameof(initialOptions));

            var optionsCopy = initialOptions.Clone();
            var filesCopy = imageFilePaths != null
                ? imageFilePaths.Where(p => !string.IsNullOrWhiteSpace(p)).ToArray()
                : Array.Empty<string>();

            PreviewDialogResult result = null;
            Exception capturedException = null;

            // Capture One plugin host invokes plugin methods on WCF worker threads (MTA).
            // Always run the WPF preview window on a dedicated STA thread with its own Dispatcher.
            var staThread = new Thread(() =>
            {
                try
                {
                    var window = new PreviewWindow(optionsCopy, mode, filesCopy, contextTitle);
                    bool? dialogResult = window.ShowDialog();
                    result = new PreviewDialogResult(
                        confirmed: dialogResult == true,
                        options: window.ResultOptions ?? optionsCopy,
                        saveAsDefaults: window.SaveAsDefaults);
                }
                catch (Exception ex)
                {
                    capturedException = ex;
                }
            });

            staThread.SetApartmentState(ApartmentState.STA);
            staThread.IsBackground = false;
            staThread.Name = "C1Border.PreviewWindow";
            staThread.Start();
            staThread.Join();

            if (capturedException != null)
            {
                throw new InvalidOperationException(
                    $"Failed to open C1Border preview window: {capturedException.Message}",
                    capturedException);
            }

            return result ?? new PreviewDialogResult(false, optionsCopy, false);
        }
    }
}
