using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using C1Border.Models;
using C1Border.Services;
using Microsoft.Win32;

namespace C1Border.UI
{
    public sealed class PreviewWindow : Window
    {
        private enum BackdropMode
        {
            Dark,
            MidGray,
            Checker
        }

        private static readonly Brush BgWindow = FreezeBrush(Color.FromRgb(26, 26, 29));
        private static readonly Brush BgPanel = FreezeBrush(Color.FromRgb(35, 35, 39));
        private static readonly Brush BgCard = FreezeBrush(Color.FromRgb(44, 44, 49));
        private static readonly Brush BgInput = FreezeBrush(Color.FromRgb(30, 30, 34));
        private static readonly Brush BgButton = FreezeBrush(Color.FromRgb(56, 56, 63));
        private static readonly Brush BgAccent = FreezeBrush(Color.FromRgb(45, 127, 249));
        private static readonly Brush BorderSubtle = FreezeBrush(Color.FromRgb(64, 64, 72));
        private static readonly Brush TextPrimary = FreezeBrush(Color.FromRgb(236, 236, 240));
        private static readonly Brush TextSecondary = FreezeBrush(Color.FromRgb(164, 164, 174));
        private static readonly Brush TextWarn = FreezeBrush(Color.FromRgb(245, 176, 65));

        private static readonly (string Id, string Name, string Hex)[] BorderSwatches =
        {
            (SettingsKeys.ColorWhite, "White", "#FFFFFF"),
            (SettingsKeys.ColorWarmWhite, "Warm White", "#F8F6F0"),
            (SettingsKeys.ColorOffWhite, "Off-White", "#F2F2F2"),
            (SettingsKeys.ColorLightGray, "Light Gray", "#D9D9D9"),
            (SettingsKeys.ColorDarkGray, "Dark Gray", "#262626"),
            (SettingsKeys.ColorBlack, "Black", "#000000")
        };

        private static readonly (string Name, string Hex)[] WatermarkColorSwatches =
        {
            ("White", "#FFFFFF"),
            ("Warm White", "#F8F6F0"),
            ("Light Gray", "#CCCCCC"),
            ("Charcoal", "#333333"),
            ("Black", "#000000")
        };

        private static readonly (string Id, string Label)[] AspectOptions =
        {
            (SettingsKeys.AspectKeep, "Keep Image Aspect"),
            (SettingsKeys.Aspect1x1, "1:1 (Square)"),
            (SettingsKeys.Aspect4x5, "4:5 (Portrait)"),
            (SettingsKeys.Aspect5x4, "5:4 (Landscape)"),
            (SettingsKeys.Aspect3x4, "3:4 (Portrait)"),
            (SettingsKeys.Aspect4x3, "4:3 (Landscape)"),
            (SettingsKeys.Aspect2x3, "2:3 (Portrait)"),
            (SettingsKeys.Aspect3x2, "3:2 (Landscape)"),
            (SettingsKeys.Aspect16x9, "16:9 (Widescreen)"),
            (SettingsKeys.Aspect9x16, "9:16 (Vertical)")
        };

        private static readonly string[] PreferredFonts =
        {
            "Segoe UI",
            "Georgia",
            "Garamond",
            "Cambria",
            "Times New Roman",
            "Calibri",
            "Trebuchet MS",
            "Arial",
            "Consolas",
            "Courier New"
        };

        private readonly PreviewSessionMode _mode;
        private readonly string[] _exportFiles;
        private readonly Dictionary<int, PreviewProxyImage> _exportProxyCache = new Dictionary<int, PreviewProxyImage>();
        private readonly Dictionary<SampleOrientation, SamplePhoto> _sampleCache = new Dictionary<SampleOrientation, SamplePhoto>();
        private readonly BorderOptions _options;
        private readonly DispatcherTimer _renderDebounceTimer;

        private bool _isUpdatingControls;
        private int _currentFileIndex;
        private SampleOrientation _currentSampleOrientation = SampleOrientation.Landscape3x2;
        private PreviewProxyImage _customLoadedPhoto;
        private BackdropMode _backdropMode = BackdropMode.Dark;
        private double _zoomFactor; // 0 => Fit
        private BitmapSource _lastRenderedPreview;

        // Preview pane elements
        private Border _canvasHostBorder;
        private ScrollViewer _previewScrollViewer;
        private Image _previewImage;
        private TextBlock _statusText;
        private TextBlock _fileCounterText;
        private Button _prevFileBtn;
        private Button _nextFileBtn;
        private ComboBox _sampleOrientationCombo;
        private Button _useSampleBtn;
        private ComboBox _backdropCombo;
        private ComboBox _zoomCombo;

        // Border controls
        private ComboBox _borderModeCombo;
        private ComboBox _borderUnitCombo;
        private StackPanel _uniformPanel;
        private StackPanel _customSidesPanel;
        private Slider _uniformSlider;
        private TextBox _uniformBox;
        private Slider _topSlider;
        private TextBox _topBox;
        private Slider _bottomSlider;
        private TextBox _bottomBox;
        private Slider _leftSlider;
        private TextBox _leftBox;
        private Slider _rightSlider;
        private TextBox _rightBox;
        private ComboBox _aspectCombo;
        private readonly Dictionary<string, Button> _borderSwatchButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private TextBox _customHexBox;
        private Border _customHexSwatch;

        // Watermark controls
        private ComboBox _watermarkModeCombo;
        private StackPanel _watermarkCommonPanel;
        private ComboBox _watermarkTargetCombo;
        private readonly Dictionary<WatermarkPosition, Button> _positionButtons = new Dictionary<WatermarkPosition, Button>();
        private TextBlock _positionHintText;
        private StackPanel _textWatermarkPanel;
        private StackPanel _imageWatermarkPanel;
        private TextBox _wmTextBox;
        private ComboBox _wmFontCombo;
        private ToggleButton _wmBoldToggle;
        private ToggleButton _wmItalicToggle;
        private Slider _wmTextSizeSlider;
        private TextBox _wmTextSizeBox;
        private TextBox _wmTextColorBox;
        private Border _wmTextColorSwatch;
        private CheckBox _wmDropShadowCheck;
        private TextBox _wmImagePathBox;
        private TextBlock _wmImageStatusText;
        private Slider _wmImageScaleSlider;
        private TextBox _wmImageScaleBox;
        private Slider _wmOpacitySlider;
        private TextBox _wmOpacityBox;
        private Slider _wmMarginSlider;
        private TextBox _wmMarginBox;
        private Slider _wmRotationSlider;
        private TextBox _wmRotationBox;

        // Footer controls
        private CheckBox _saveAsDefaultsCheck;

        public BorderOptions ResultOptions { get; private set; }
        public bool SaveAsDefaults { get; private set; }

        public PreviewWindow(
            BorderOptions initialOptions,
            PreviewSessionMode mode,
            string[] exportFiles,
            string contextTitle)
        {
            _options = (initialOptions ?? BorderOptions.CreateDefault()).Clone();
            _mode = mode;
            _exportFiles = exportFiles ?? Array.Empty<string>();

            Title = string.IsNullOrWhiteSpace(contextTitle)
                ? (mode == PreviewSessionMode.ExportConfirm ? "C1Border — Export Preview" : "C1Border — Live Border & Watermark Preview")
                : contextTitle;

            Width = 1180;
            Height = 780;
            MinWidth = 900;
            MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = BgWindow;
            Foreground = TextPrimary;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 12;

            _renderDebounceTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(25)
            };
            _renderDebounceTimer.Tick += (s, e) =>
            {
                _renderDebounceTimer.Stop();
                RenderCurrentPreview();
            };

            Content = BuildRootLayout();
            SyncControlsFromOptions();
            ApplyBackdrop();
            UpdateHeaderState();

            ContentRendered += (s, e) =>
            {
                // Pop reliably in front of Capture One when launched from the plugin host process
                Topmost = true;
                Activate();
                Focus();
                Topmost = false;
                RenderCurrentPreview();
            };

            KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    DialogResult = false;
                    Close();
                }
            };
        }

        private UIElement BuildRootLayout()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(54) });

            var header = BuildHeaderBar();
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) });

            var previewPane = BuildPreviewPane();
            Grid.SetColumn(previewPane, 0);
            body.Children.Add(previewPane);

            var inspectorPane = BuildInspectorPane();
            Grid.SetColumn(inspectorPane, 1);
            body.Children.Add(inspectorPane);

            Grid.SetRow(body, 1);
            root.Children.Add(body);

            var footer = BuildFooterBar();
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            return root;
        }

        private UIElement BuildHeaderBar()
        {
            var border = new Border
            {
                Background = BgPanel,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(14, 0, 14, 0)
            };

            var dock = new DockPanel { LastChildFill = false, VerticalAlignment = VerticalAlignment.Center };

            // Left: image source controls
            var leftStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(leftStack, Dock.Left);

            if (_mode == PreviewSessionMode.ExportConfirm && _exportFiles.Length > 0)
            {
                _prevFileBtn = CreateToolbarButton("◀ Prev", () =>
                {
                    if (_currentFileIndex > 0)
                    {
                        _currentFileIndex--;
                        UpdateHeaderState();
                        RenderCurrentPreview();
                    }
                });
                _nextFileBtn = CreateToolbarButton("Next ▶", () =>
                {
                    if (_currentFileIndex < _exportFiles.Length - 1)
                    {
                        _currentFileIndex++;
                        UpdateHeaderState();
                        RenderCurrentPreview();
                    }
                });
                _fileCounterText = new TextBlock
                {
                    Foreground = TextPrimary,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(10, 0, 10, 0),
                    FontWeight = FontWeights.SemiBold
                };

                leftStack.Children.Add(_prevFileBtn);
                leftStack.Children.Add(_fileCounterText);
                leftStack.Children.Add(_nextFileBtn);
            }
            else
            {
                leftStack.Children.Add(new TextBlock
                {
                    Text = "Preview Photo:",
                    Foreground = TextSecondary,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                });

                _sampleOrientationCombo = CreateComboBox(145);
                _sampleOrientationCombo.Items.Add(new ComboBoxItem { Content = "Sample: Landscape (3:2)", Tag = SampleOrientation.Landscape3x2 });
                _sampleOrientationCombo.Items.Add(new ComboBoxItem { Content = "Sample: Portrait (2:3)", Tag = SampleOrientation.Portrait2x3 });
                _sampleOrientationCombo.Items.Add(new ComboBoxItem { Content = "Sample: Square (1:1)", Tag = SampleOrientation.Square1x1 });
                _sampleOrientationCombo.SelectedIndex = 0;
                _sampleOrientationCombo.SelectionChanged += (s, e) =>
                {
                    if (_isUpdatingControls) return;
                    if (_sampleOrientationCombo.SelectedItem is ComboBoxItem item && item.Tag is SampleOrientation orient)
                    {
                        _customLoadedPhoto = null;
                        _currentSampleOrientation = orient;
                        UpdateHeaderState();
                        RenderCurrentPreview();
                    }
                };
                leftStack.Children.Add(_sampleOrientationCombo);

                var loadBtn = CreateToolbarButton("Load Photo…", OnLoadCustomPreviewPhoto);
                loadBtn.Margin = new Thickness(8, 0, 0, 0);
                leftStack.Children.Add(loadBtn);

                _useSampleBtn = CreateToolbarButton("Use Sample", () =>
                {
                    _customLoadedPhoto = null;
                    UpdateHeaderState();
                    RenderCurrentPreview();
                });
                _useSampleBtn.Margin = new Thickness(6, 0, 0, 0);
                _useSampleBtn.Visibility = Visibility.Collapsed;
                leftStack.Children.Add(_useSampleBtn);
            }

            dock.Children.Add(leftStack);

            // Right: backdrop & zoom controls
            var rightStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(rightStack, Dock.Right);

            rightStack.Children.Add(new TextBlock
            {
                Text = "Backdrop:",
                Foreground = TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });

            _backdropCombo = CreateComboBox(95);
            _backdropCombo.Items.Add(new ComboBoxItem { Content = "Dark", Tag = BackdropMode.Dark });
            _backdropCombo.Items.Add(new ComboBoxItem { Content = "Mid Gray", Tag = BackdropMode.MidGray });
            _backdropCombo.Items.Add(new ComboBoxItem { Content = "Checker", Tag = BackdropMode.Checker });
            _backdropCombo.SelectedIndex = 0;
            _backdropCombo.SelectionChanged += (s, e) =>
            {
                if (_backdropCombo.SelectedItem is ComboBoxItem item && item.Tag is BackdropMode bm)
                {
                    _backdropMode = bm;
                    ApplyBackdrop();
                }
            };
            rightStack.Children.Add(_backdropCombo);

            rightStack.Children.Add(new TextBlock
            {
                Text = "Zoom:",
                Foreground = TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 6, 0)
            });

            _zoomCombo = CreateComboBox(82);
            _zoomCombo.Items.Add(new ComboBoxItem { Content = "Fit", Tag = 0.0 });
            _zoomCombo.Items.Add(new ComboBoxItem { Content = "50%", Tag = 0.5 });
            _zoomCombo.Items.Add(new ComboBoxItem { Content = "100%", Tag = 1.0 });
            _zoomCombo.Items.Add(new ComboBoxItem { Content = "150%", Tag = 1.5 });
            _zoomCombo.Items.Add(new ComboBoxItem { Content = "200%", Tag = 2.0 });
            _zoomCombo.SelectedIndex = 0;
            _zoomCombo.SelectionChanged += (s, e) =>
            {
                if (_zoomCombo.SelectedItem is ComboBoxItem item && item.Tag is double z)
                {
                    _zoomFactor = z;
                    ApplyZoomLayout();
                }
            };
            rightStack.Children.Add(_zoomCombo);

            dock.Children.Add(rightStack);
            border.Child = dock;
            return border;
        }

        private UIElement BuildPreviewPane()
        {
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });

            _canvasHostBorder = new Border
            {
                Background = FreezeBrush(Color.FromRgb(18, 18, 20)),
                ClipToBounds = true
            };

            _previewImage = new Image
            {
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(24),
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 18,
                    ShadowDepth = 4,
                    Opacity = 0.55
                }
            };
            RenderOptions.SetBitmapScalingMode(_previewImage, BitmapScalingMode.HighQuality);

            _previewScrollViewer = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _previewImage,
                Background = Brushes.Transparent
            };

            _previewScrollViewer.SizeChanged += (s, e) => ApplyZoomLayout();
            _previewScrollViewer.PreviewMouseWheel += OnPreviewMouseWheel;

            _canvasHostBorder.Child = _previewScrollViewer;
            Grid.SetRow(_canvasHostBorder, 0);
            grid.Children.Add(_canvasHostBorder);

            var statusBar = new Border
            {
                Background = BgPanel,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(12, 0, 12, 0)
            };

            _statusText = new TextBlock
            {
                Foreground = TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 11.5,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            statusBar.Child = _statusText;

            Grid.SetRow(statusBar, 1);
            grid.Children.Add(statusBar);

            return grid;
        }

        private UIElement BuildInspectorPane()
        {
            var outer = new Border
            {
                Background = BgPanel,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1, 0, 0, 0)
            };

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(12)
            };

            var stack = new StackPanel();
            stack.Children.Add(BuildBorderCard());
            stack.Children.Add(BuildWatermarkCard());

            scroll.Content = stack;
            outer.Child = scroll;
            return outer;
        }

        private UIElement BuildBorderCard()
        {
            var body = new StackPanel();

            // Border Mode
            _borderModeCombo = CreateFullWidthComboBox();
            _borderModeCombo.Items.Add(new ComboBoxItem { Content = "Uniform (all sides equal)", Tag = SettingsKeys.ModeUniform });
            _borderModeCombo.Items.Add(new ComboBoxItem { Content = "Custom Sides (T / B / L / R)", Tag = SettingsKeys.ModeCustomSides });
            _borderModeCombo.SelectionChanged += (s, e) =>
            {
                if (_isUpdatingControls) return;
                if (_borderModeCombo.SelectedItem is ComboBoxItem item && item.Tag is string id)
                {
                    _options.ModeId = id;
                    UpdateBorderModeVisibility();
                    SchedulePreviewRender();
                }
            };
            body.Children.Add(CreateLabeledControl("Border Mode", _borderModeCombo));

            // Thickness Unit
            _borderUnitCombo = CreateFullWidthComboBox();
            _borderUnitCombo.Items.Add(new ComboBoxItem { Content = "% of Long Edge", Tag = SettingsKeys.UnitPercentLongEdge });
            _borderUnitCombo.Items.Add(new ComboBoxItem { Content = "% of Short Edge", Tag = SettingsKeys.UnitPercentShortEdge });
            _borderUnitCombo.Items.Add(new ComboBoxItem { Content = "Pixels (px)", Tag = SettingsKeys.UnitPixels });
            _borderUnitCombo.SelectionChanged += (s, e) =>
            {
                if (_isUpdatingControls) return;
                if (_borderUnitCombo.SelectedItem is ComboBoxItem item && item.Tag is string id)
                {
                    _options.UnitId = id;
                    UpdateThicknessSliderRanges();
                    SchedulePreviewRender();
                }
            };
            body.Children.Add(CreateLabeledControl("Thickness Unit", _borderUnitCombo));

            // Uniform thickness
            _uniformPanel = new StackPanel();
            _uniformPanel.Children.Add(CreateSliderRow("Border Thickness", 0, 30, 0.5, out _uniformSlider, out _uniformBox, val =>
            {
                _options.UniformThickness = val;
                SchedulePreviewRender();
            }));
            body.Children.Add(_uniformPanel);

            // Custom sides
            _customSidesPanel = new StackPanel();
            _customSidesPanel.Children.Add(CreateSliderRow("Top", 0, 30, 0.5, out _topSlider, out _topBox, val =>
            {
                _options.TopThickness = val;
                SchedulePreviewRender();
            }));
            _customSidesPanel.Children.Add(CreateSliderRow("Bottom", 0, 30, 0.5, out _bottomSlider, out _bottomBox, val =>
            {
                _options.BottomThickness = val;
                SchedulePreviewRender();
            }));
            _customSidesPanel.Children.Add(CreateSliderRow("Left", 0, 30, 0.5, out _leftSlider, out _leftBox, val =>
            {
                _options.LeftThickness = val;
                SchedulePreviewRender();
            }));
            _customSidesPanel.Children.Add(CreateSliderRow("Right", 0, 30, 0.5, out _rightSlider, out _rightBox, val =>
            {
                _options.RightThickness = val;
                SchedulePreviewRender();
            }));
            body.Children.Add(_customSidesPanel);

            // Target Aspect Ratio
            _aspectCombo = CreateFullWidthComboBox();
            foreach (var opt in AspectOptions)
            {
                _aspectCombo.Items.Add(new ComboBoxItem { Content = opt.Label, Tag = opt.Id });
            }
            _aspectCombo.SelectionChanged += (s, e) =>
            {
                if (_isUpdatingControls) return;
                if (_aspectCombo.SelectedItem is ComboBoxItem item && item.Tag is string id)
                {
                    _options.TargetAspectRatio = id;
                    SchedulePreviewRender();
                }
            };
            body.Children.Add(CreateLabeledControl("Canvas Aspect Ratio", _aspectCombo));

            // Border Color Swatches
            var swatchLabel = new TextBlock
            {
                Text = "Border Color",
                Foreground = TextSecondary,
                Margin = new Thickness(0, 6, 0, 5),
                FontSize = 11.5
            };
            body.Children.Add(swatchLabel);

            var swatchPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var sw in BorderSwatches)
            {
                var swColor = ParseWpfColor(sw.Hex, Colors.White);
                var btn = new Button
                {
                    Width = 32,
                    Height = 26,
                    Margin = new Thickness(0, 0, 6, 4),
                    Background = FreezeBrush(swColor),
                    BorderBrush = BorderSubtle,
                    BorderThickness = new Thickness(2),
                    ToolTip = $"{sw.Name} ({sw.Hex})",
                    Cursor = Cursors.Hand,
                    Content = ""
                };
                string capturedId = sw.Id;
                string capturedHex = sw.Hex;
                btn.Click += (s, e) =>
                {
                    _options.ColorPreset = capturedId;
                    _options.CustomHexColor = capturedHex;
                    _isUpdatingControls = true;
                    _customHexBox.Text = capturedHex;
                    UpdateBorderColorHighlight();
                    _isUpdatingControls = false;
                    SchedulePreviewRender();
                };
                _borderSwatchButtons[sw.Id] = btn;
                swatchPanel.Children.Add(btn);
            }
            body.Children.Add(swatchPanel);

            // Custom Hex row
            var hexRow = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            _customHexSwatch = new Border
            {
                Width = 26,
                Height = 24,
                CornerRadius = new CornerRadius(3),
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 8, 0)
            };
            DockPanel.SetDock(_customHexSwatch, Dock.Left);
            hexRow.Children.Add(_customHexSwatch);

            _customHexBox = CreateTextBox();
            _customHexBox.ToolTip = "Enter custom 3- or 6-digit hex color (e.g. #F5F0E6)";
            _customHexBox.TextChanged += (s, e) =>
            {
                if (_isUpdatingControls) return;
                string text = (_customHexBox.Text ?? "").Trim();
                if (ColorParser.TryParseHex(text, out var parsed))
                {
                    _options.ColorPreset = SettingsKeys.ColorCustom;
                    _options.CustomHexColor = parsed.ToHex();
                    UpdateBorderColorHighlight();
                    SchedulePreviewRender();
                }
            };
            hexRow.Children.Add(_customHexBox);
            body.Children.Add(CreateLabeledControl("Custom Hex Color", hexRow));

            return CreateSectionCard("BORDER & FRAMING", body);
        }

        private UIElement BuildWatermarkCard()
        {
            var body = new StackPanel();

            // Watermark Type
            _watermarkModeCombo = CreateFullWidthComboBox();
            _watermarkModeCombo.Items.Add(new ComboBoxItem { Content = "None", Tag = SettingsKeys.WatermarkModeNone });
            _watermarkModeCombo.Items.Add(new ComboBoxItem { Content = "Text Watermark / Caption", Tag = SettingsKeys.WatermarkModeText });
            _watermarkModeCombo.Items.Add(new ComboBoxItem { Content = "Image / Logo Watermark", Tag = SettingsKeys.WatermarkModeImage });
            _watermarkModeCombo.SelectionChanged += (s, e) =>
            {
                if (_isUpdatingControls) return;
                if (_watermarkModeCombo.SelectedItem is ComboBoxItem item && item.Tag is string id)
                {
                    _options.WatermarkModeId = id;
                    UpdateWatermarkVisibility();
                    SchedulePreviewRender();
                }
            };
            body.Children.Add(CreateLabeledControl("Watermark Type", _watermarkModeCombo));

            _watermarkCommonPanel = new StackPanel();

            // Placement Target
            _watermarkTargetCombo = CreateFullWidthComboBox();
            _watermarkTargetCombo.Items.Add(new ComboBoxItem { Content = "On Photo (inside border)", Tag = SettingsKeys.WatermarkTargetImage });
            _watermarkTargetCombo.Items.Add(new ComboBoxItem { Content = "Full Canvas (photo + border)", Tag = SettingsKeys.WatermarkTargetCanvas });
            _watermarkTargetCombo.Items.Add(new ComboBoxItem { Content = "Bottom Border Mat", Tag = SettingsKeys.WatermarkTargetBottomBorder });
            _watermarkTargetCombo.Items.Add(new ComboBoxItem { Content = "Top Border Mat", Tag = SettingsKeys.WatermarkTargetTopBorder });
            _watermarkTargetCombo.SelectionChanged += (s, e) =>
            {
                if (_isUpdatingControls) return;
                if (_watermarkTargetCombo.SelectedItem is ComboBoxItem item && item.Tag is string id)
                {
                    _options.WatermarkTargetId = id;
                    UpdatePositionGridHighlight();
                    SchedulePreviewRender();
                }
            };
            _watermarkCommonPanel.Children.Add(CreateLabeledControl("Placement Area", _watermarkTargetCombo));

            // 3x3 Position Anchor Grid
            _watermarkCommonPanel.Children.Add(new TextBlock
            {
                Text = "Position",
                Foreground = TextSecondary,
                Margin = new Thickness(0, 6, 0, 4),
                FontSize = 11.5
            });

            var posGrid = new UniformGrid { Rows = 3, Columns = 3, Width = 132, Height = 84, HorizontalAlignment = HorizontalAlignment.Left };
            var posOrder = new[]
            {
                (WatermarkPosition.TopLeft, "↖", "Top Left"),
                (WatermarkPosition.TopCenter, "↑", "Top Center"),
                (WatermarkPosition.TopRight, "↗", "Top Right"),
                (WatermarkPosition.MiddleLeft, "←", "Middle Left"),
                (WatermarkPosition.Center, "•", "Center"),
                (WatermarkPosition.MiddleRight, "→", "Middle Right"),
                (WatermarkPosition.BottomLeft, "↙", "Bottom Left"),
                (WatermarkPosition.BottomCenter, "↓", "Bottom Center"),
                (WatermarkPosition.BottomRight, "↘", "Bottom Right")
            };

            foreach (var p in posOrder)
            {
                var btn = new Button
                {
                    Content = p.Item2,
                    ToolTip = p.Item3,
                    Margin = new Thickness(2),
                    Background = BgButton,
                    Foreground = TextPrimary,
                    BorderBrush = BorderSubtle,
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    FontSize = 12
                };
                WatermarkPosition capturedPos = p.Item1;
                btn.Click += (s, e) =>
                {
                    _options.WatermarkPosition = capturedPos;
                    UpdatePositionGridHighlight();
                    SchedulePreviewRender();
                };
                _positionButtons[p.Item1] = btn;
                posGrid.Children.Add(btn);
            }
            _watermarkCommonPanel.Children.Add(posGrid);

            _positionHintText = new TextBlock
            {
                Foreground = TextSecondary,
                FontSize = 10.5,
                Margin = new Thickness(0, 3, 0, 4),
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed
            };
            _watermarkCommonPanel.Children.Add(_positionHintText);

            // Text watermark section
            _textWatermarkPanel = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };

            _wmTextBox = CreateTextBox();
            _wmTextBox.TextChanged += (s, e) =>
            {
                if (_isUpdatingControls) return;
                _options.WatermarkText = _wmTextBox.Text ?? "";
                SchedulePreviewRender();
            };
            _textWatermarkPanel.Children.Add(CreateLabeledControl("Watermark Text (supports {year}, {filename})", _wmTextBox));

            // Font + Bold + Italic row
            var fontRow = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
            _wmItalicToggle = CreateStyleToggle("I", FontWeights.Normal, FontStyles.Italic, val =>
            {
                _options.WatermarkFontItalic = val;
                SchedulePreviewRender();
            });
            DockPanel.SetDock(_wmItalicToggle, Dock.Right);
            fontRow.Children.Add(_wmItalicToggle);

            _wmBoldToggle = CreateStyleToggle("B", FontWeights.Bold, FontStyles.Normal, val =>
            {
                _options.WatermarkFontBold = val;
                SchedulePreviewRender();
            });
            _wmBoldToggle.Margin = new Thickness(6, 0, 4, 0);
            DockPanel.SetDock(_wmBoldToggle, Dock.Right);
            fontRow.Children.Add(_wmBoldToggle);

            _wmFontCombo = CreateFullWidthComboBox();
            PopulateFontCombo(_wmFontCombo);
            _wmFontCombo.SelectionChanged += (s, e) =>
            {
                if (_isUpdatingControls) return;
                if (_wmFontCombo.SelectedItem is string fontName)
                {
                    _options.WatermarkFontFamily = fontName;
                    SchedulePreviewRender();
                }
            };
            fontRow.Children.Add(_wmFontCombo);
            _textWatermarkPanel.Children.Add(CreateLabeledControl("Font", fontRow));

            _textWatermarkPanel.Children.Add(CreateSliderRow("Text Size (% short edge)", 0.5, 18.0, 0.25, out _wmTextSizeSlider, out _wmTextSizeBox, val =>
            {
                _options.WatermarkTextSize = val;
                SchedulePreviewRender();
            }));

            // Watermark text color swatches + hex
            _textWatermarkPanel.Children.Add(new TextBlock
            {
                Text = "Text Color",
                Foreground = TextSecondary,
                Margin = new Thickness(0, 4, 0, 4),
                FontSize = 11.5
            });

            var wmSwatchRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            foreach (var sw in WatermarkColorSwatches)
            {
                var swBtn = new Button
                {
                    Width = 28,
                    Height = 22,
                    Margin = new Thickness(0, 0, 6, 2),
                    Background = FreezeBrush(ParseWpfColor(sw.Hex, Colors.White)),
                    BorderBrush = BorderSubtle,
                    BorderThickness = new Thickness(1.5),
                    ToolTip = $"{sw.Name} ({sw.Hex})",
                    Cursor = Cursors.Hand
                };
                string hex = sw.Hex;
                swBtn.Click += (s, e) =>
                {
                    _options.WatermarkTextColor = hex;
                    _isUpdatingControls = true;
                    _wmTextColorBox.Text = hex;
                    UpdateWatermarkTextColorSwatch();
                    _isUpdatingControls = false;
                    SchedulePreviewRender();
                };
                wmSwatchRow.Children.Add(swBtn);
            }
            _textWatermarkPanel.Children.Add(wmSwatchRow);

            var wmColorRow = new DockPanel();
            _wmTextColorSwatch = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(3),
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 8, 0)
            };
            DockPanel.SetDock(_wmTextColorSwatch, Dock.Left);
            wmColorRow.Children.Add(_wmTextColorSwatch);

            _wmTextColorBox = CreateTextBox();
            _wmTextColorBox.TextChanged += (s, e) =>
            {
                if (_isUpdatingControls) return;
                string txt = (_wmTextColorBox.Text ?? "").Trim();
                if (ColorParser.TryParseHex(txt, out var parsed))
                {
                    _options.WatermarkTextColor = parsed.ToHex();
                    UpdateWatermarkTextColorSwatch();
                    SchedulePreviewRender();
                }
            };
            wmColorRow.Children.Add(_wmTextColorBox);
            _textWatermarkPanel.Children.Add(wmColorRow);

            _wmDropShadowCheck = new CheckBox
            {
                Content = "Subtle Drop Shadow",
                Foreground = TextPrimary,
                Margin = new Thickness(0, 8, 0, 4)
            };
            _wmDropShadowCheck.Checked += (s, e) => { if (!_isUpdatingControls) { _options.WatermarkDropShadow = true; SchedulePreviewRender(); } };
            _wmDropShadowCheck.Unchecked += (s, e) => { if (!_isUpdatingControls) { _options.WatermarkDropShadow = false; SchedulePreviewRender(); } };
            _textWatermarkPanel.Children.Add(_wmDropShadowCheck);

            _watermarkCommonPanel.Children.Add(_textWatermarkPanel);

            // Image watermark section
            _imageWatermarkPanel = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };

            var logoRow = new DockPanel();
            var browseLogoBtn = CreateToolbarButton("Browse…", OnBrowseWatermarkImage);
            browseLogoBtn.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(browseLogoBtn, Dock.Right);
            logoRow.Children.Add(browseLogoBtn);

            _wmImagePathBox = CreateTextBox();
            _wmImagePathBox.IsReadOnly = true;
            logoRow.Children.Add(_wmImagePathBox);
            _imageWatermarkPanel.Children.Add(CreateLabeledControl("Logo Image (PNG / TIFF / JPG)", logoRow));

            _wmImageStatusText = new TextBlock
            {
                Foreground = TextWarn,
                FontSize = 11,
                Margin = new Thickness(0, 3, 0, 4),
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed
            };
            _imageWatermarkPanel.Children.Add(_wmImageStatusText);

            _imageWatermarkPanel.Children.Add(CreateSliderRow("Logo Width (% photo)", 2.0, 60.0, 1.0, out _wmImageScaleSlider, out _wmImageScaleBox, val =>
            {
                _options.WatermarkImageScale = val;
                SchedulePreviewRender();
            }));

            _watermarkCommonPanel.Children.Add(_imageWatermarkPanel);

            // Shared watermark sliders: Opacity, Margin, Rotation
            _watermarkCommonPanel.Children.Add(CreateSliderRow("Opacity (%)", 0.0, 100.0, 1.0, out _wmOpacitySlider, out _wmOpacityBox, val =>
            {
                _options.WatermarkOpacity = val;
                SchedulePreviewRender();
            }));

            _watermarkCommonPanel.Children.Add(CreateSliderRow("Edge Margin (%)", 0.0, 25.0, 0.5, out _wmMarginSlider, out _wmMarginBox, val =>
            {
                _options.WatermarkMargin = val;
                SchedulePreviewRender();
            }));

            var rotRow = CreateSliderRow("Rotation (°)", -180.0, 180.0, 1.0, out _wmRotationSlider, out _wmRotationBox, val =>
            {
                _options.WatermarkRotation = val;
                SchedulePreviewRender();
            });
            _watermarkCommonPanel.Children.Add(rotRow);

            var resetRotBtn = CreateToolbarButton("Reset Rotation (0°)", () =>
            {
                _options.WatermarkRotation = 0;
                _isUpdatingControls = true;
                _wmRotationSlider.Value = 0;
                _wmRotationBox.Text = "0";
                _isUpdatingControls = false;
                SchedulePreviewRender();
            });
            resetRotBtn.HorizontalAlignment = HorizontalAlignment.Left;
            resetRotBtn.Margin = new Thickness(0, 2, 0, 2);
            _watermarkCommonPanel.Children.Add(resetRotBtn);

            body.Children.Add(_watermarkCommonPanel);

            return CreateSectionCard("WATERMARK", body);
        }

        private UIElement BuildFooterBar()
        {
            var border = new Border
            {
                Background = BgPanel,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(14, 0, 14, 0)
            };

            var dock = new DockPanel { LastChildFill = false, VerticalAlignment = VerticalAlignment.Center };

            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(left, Dock.Left);

            var resetBtn = CreateToolbarButton("Reset Defaults", OnResetDefaults);
            left.Children.Add(resetBtn);

            _saveAsDefaultsCheck = new CheckBox
            {
                Content = "Save tweaks as default settings",
                Foreground = TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 0, 0),
                IsChecked = _mode == PreviewSessionMode.Preferences
            };
            if (_mode == PreviewSessionMode.Preferences)
            {
                _saveAsDefaultsCheck.Visibility = Visibility.Collapsed;
            }
            left.Children.Add(_saveAsDefaultsCheck);
            dock.Children.Add(left);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(right, Dock.Right);

            var cancelBtn = CreateToolbarButton(_mode == PreviewSessionMode.ExportConfirm ? "Cancel Export" : "Close", () =>
            {
                DialogResult = false;
                Close();
            });
            cancelBtn.Padding = new Thickness(16, 7, 16, 7);
            right.Children.Add(cancelBtn);

            string primaryText;
            if (_mode == PreviewSessionMode.ExportConfirm)
            {
                primaryText = _exportFiles.Length == 1
                    ? "Export Image"
                    : $"Export {_exportFiles.Length} Images";
            }
            else
            {
                primaryText = "Save Settings";
            }

            var confirmBtn = new Button
            {
                Content = primaryText,
                Background = BgAccent,
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(20, 7, 20, 7),
                Margin = new Thickness(10, 0, 0, 0),
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
            confirmBtn.Click += (s, e) =>
            {
                ResultOptions = _options.Clone();
                SaveAsDefaults = _mode == PreviewSessionMode.Preferences || (_saveAsDefaultsCheck.IsChecked == true);
                DialogResult = true;
                Close();
            };
            right.Children.Add(confirmBtn);

            dock.Children.Add(right);
            border.Child = dock;
            return border;
        }

        private void SyncControlsFromOptions()
        {
            _isUpdatingControls = true;
            try
            {
                SelectComboByTag(_borderModeCombo, _options.ModeId);
                SelectComboByTag(_borderUnitCombo, _options.UnitId);
                UpdateThicknessSliderRanges();

                SetSliderAndBox(_uniformSlider, _uniformBox, _options.UniformThickness);
                SetSliderAndBox(_topSlider, _topBox, _options.TopThickness);
                SetSliderAndBox(_bottomSlider, _bottomBox, _options.BottomThickness);
                SetSliderAndBox(_leftSlider, _leftBox, _options.LeftThickness);
                SetSliderAndBox(_rightSlider, _rightBox, _options.RightThickness);

                SelectComboByTag(_aspectCombo, _options.TargetAspectRatio);
                _customHexBox.Text = _options.ResolveBorderColor().ToHex();
                UpdateBorderColorHighlight();
                UpdateBorderModeVisibility();

                SelectComboByTag(_watermarkModeCombo, _options.WatermarkModeId);
                SelectComboByTag(_watermarkTargetCombo, _options.WatermarkTargetId);
                _wmTextBox.Text = _options.WatermarkText ?? "";

                SelectFontInCombo(_wmFontCombo, _options.WatermarkFontFamily);
                _wmBoldToggle.IsChecked = _options.WatermarkFontBold;
                _wmItalicToggle.IsChecked = _options.WatermarkFontItalic;
                SetSliderAndBox(_wmTextSizeSlider, _wmTextSizeBox, _options.WatermarkTextSize);
                _wmTextColorBox.Text = _options.ResolveWatermarkTextColor().ToHex();
                UpdateWatermarkTextColorSwatch();
                _wmDropShadowCheck.IsChecked = _options.WatermarkDropShadow;

                _wmImagePathBox.Text = _options.WatermarkImagePath ?? "";
                SetSliderAndBox(_wmImageScaleSlider, _wmImageScaleBox, _options.WatermarkImageScale);

                SetSliderAndBox(_wmOpacitySlider, _wmOpacityBox, _options.WatermarkOpacity);
                SetSliderAndBox(_wmMarginSlider, _wmMarginBox, _options.WatermarkMargin);
                SetSliderAndBox(_wmRotationSlider, _wmRotationBox, _options.WatermarkRotation);

                UpdateWatermarkVisibility();
                UpdatePositionGridHighlight();
            }
            finally
            {
                _isUpdatingControls = false;
            }
        }

        private void UpdateThicknessSliderRanges()
        {
            bool isPixels = _options.Unit == BorderUnit.Pixels;
            double max = isPixels ? 1000.0 : 35.0;
            double step = isPixels ? 5.0 : 0.5;

            foreach (var slider in new[] { _uniformSlider, _topSlider, _bottomSlider, _leftSlider, _rightSlider })
            {
                slider.Maximum = max;
                slider.TickFrequency = step;
                slider.SmallChange = step;
                slider.LargeChange = step * 4;
            }
        }

        private void UpdateBorderModeVisibility()
        {
            bool custom = _options.Mode == BorderMode.CustomSides;
            _uniformPanel.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;
            _customSidesPanel.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateBorderColorHighlight()
        {
            var resolved = _options.ResolveBorderColor();
            _customHexSwatch.Background = FreezeBrush(Color.FromRgb(resolved.R, resolved.G, resolved.B));

            foreach (var kvp in _borderSwatchButtons)
            {
                bool active = string.Equals(_options.ColorPreset, kvp.Key, StringComparison.OrdinalIgnoreCase);
                kvp.Value.BorderBrush = active ? BgAccent : BorderSubtle;
                kvp.Value.BorderThickness = active ? new Thickness(2.5) : new Thickness(1.5);
            }
        }

        private void UpdateWatermarkVisibility()
        {
            bool none = _options.WatermarkMode == WatermarkMode.None;
            bool isText = _options.WatermarkMode == WatermarkMode.Text;
            bool isImage = _options.WatermarkMode == WatermarkMode.Image;

            _watermarkCommonPanel.Visibility = none ? Visibility.Collapsed : Visibility.Visible;
            _textWatermarkPanel.Visibility = isText ? Visibility.Visible : Visibility.Collapsed;
            _imageWatermarkPanel.Visibility = isImage ? Visibility.Visible : Visibility.Collapsed;

            UpdateWatermarkImageStatus();
        }

        private void UpdateWatermarkImageStatus()
        {
            if (_options.WatermarkMode != WatermarkMode.Image)
            {
                _wmImageStatusText.Visibility = Visibility.Collapsed;
                return;
            }

            if (string.IsNullOrWhiteSpace(_options.WatermarkImagePath))
            {
                _wmImageStatusText.Text = "Select a PNG (transparent background recommended), TIFF, or JPEG logo file.";
                _wmImageStatusText.Visibility = Visibility.Visible;
            }
            else if (!File.Exists(_options.WatermarkImagePath))
            {
                _wmImageStatusText.Text = "Logo file not found at the selected path.";
                _wmImageStatusText.Visibility = Visibility.Visible;
            }
            else
            {
                _wmImageStatusText.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdateWatermarkTextColorSwatch()
        {
            var c = _options.ResolveWatermarkTextColor();
            _wmTextColorSwatch.Background = FreezeBrush(Color.FromRgb(c.R, c.G, c.B));
        }

        private void UpdatePositionGridHighlight()
        {
            bool isStrip = _options.WatermarkTarget == WatermarkTarget.BottomBorder ||
                           _options.WatermarkTarget == WatermarkTarget.TopBorder;

            _positionHintText.Visibility = isStrip ? Visibility.Visible : Visibility.Collapsed;
            if (isStrip)
            {
                _positionHintText.Text = "Vertically centered inside the selected border mat; Left / Center / Right columns set horizontal alignment.";
            }

            foreach (var kvp in _positionButtons)
            {
                bool selected = kvp.Key == _options.WatermarkPosition;
                kvp.Value.Background = selected ? BgAccent : BgButton;
                kvp.Value.BorderBrush = selected ? Brushes.White : BorderSubtle;
            }
        }

        private void UpdateHeaderState()
        {
            if (_mode == PreviewSessionMode.ExportConfirm && _exportFiles.Length > 0)
            {
                string fileName = Path.GetFileName(_exportFiles[_currentFileIndex]);
                _fileCounterText.Text = $"{_currentFileIndex + 1} / {_exportFiles.Length}  —  {fileName}";
                _prevFileBtn.IsEnabled = _currentFileIndex > 0;
                _nextFileBtn.IsEnabled = _currentFileIndex < _exportFiles.Length - 1;
            }
            else if (_useSampleBtn != null)
            {
                _useSampleBtn.Visibility = _customLoadedPhoto != null ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void SchedulePreviewRender()
        {
            _renderDebounceTimer.Stop();
            _renderDebounceTimer.Start();
        }

        private void RenderCurrentPreview()
        {
            try
            {
                BitmapSource sourceBitmap;
                int origW;
                int origH;
                string displayName;

                if (_mode == PreviewSessionMode.ExportConfirm && _exportFiles.Length > 0)
                {
                    var proxy = GetOrLoadExportProxy(_currentFileIndex);
                    sourceBitmap = proxy.PreviewBitmap;
                    origW = proxy.OriginalWidth;
                    origH = proxy.OriginalHeight;
                    displayName = proxy.DisplayName;
                }
                else if (_customLoadedPhoto != null)
                {
                    sourceBitmap = _customLoadedPhoto.PreviewBitmap;
                    origW = _customLoadedPhoto.OriginalWidth;
                    origH = _customLoadedPhoto.OriginalHeight;
                    displayName = _customLoadedPhoto.DisplayName;
                }
                else
                {
                    if (!_sampleCache.TryGetValue(_currentSampleOrientation, out var sample))
                    {
                        sample = SampleImageGenerator.Create(_currentSampleOrientation);
                        _sampleCache[_currentSampleOrientation] = sample;
                    }
                    sourceBitmap = sample.PreviewBitmap;
                    origW = sample.SimulatedOriginalWidth;
                    origH = sample.SimulatedOriginalHeight;
                    displayName = sample.DisplayName;
                }

                UpdateWatermarkImageStatus();

                BorderInsets realInsets;
                var rendered = BorderImageProcessor.RenderPreview(
                    sourceBitmap,
                    origW,
                    origH,
                    _options,
                    displayName,
                    out realInsets);

                _lastRenderedPreview = rendered;
                _previewImage.Source = rendered;
                ApplyZoomLayout();

                string wmSummary;
                if (_options.HasActiveWatermark)
                {
                    wmSummary = _options.WatermarkMode == WatermarkMode.Text
                        ? $"Text ({_options.WatermarkTarget}, {_options.WatermarkOpacity:0}%)"
                        : $"Logo ({_options.WatermarkTarget}, {_options.WatermarkOpacity:0}%)";
                }
                else
                {
                    wmSummary = "None";
                }

                _statusText.Text =
                    $"Photo: {origW} × {origH} px   |   Output: {realInsets.FinalWidth} × {realInsets.FinalHeight} px   |   " +
                    $"Border: T {realInsets.Top} · B {realInsets.Bottom} · L {realInsets.Left} · R {realInsets.Right} px   |   " +
                    $"Watermark: {wmSummary}";
            }
            catch (Exception ex)
            {
                _statusText.Text = $"Preview error: {ex.Message}";
            }
        }

        private PreviewProxyImage GetOrLoadExportProxy(int index)
        {
            if (_exportProxyCache.TryGetValue(index, out var cached))
                return cached;

            var loaded = BorderImageProcessor.LoadPreviewProxy(_exportFiles[index], maxLongEdge: 1280);
            _exportProxyCache[index] = loaded;
            return loaded;
        }

        private void ApplyBackdrop()
        {
            if (_canvasHostBorder == null)
                return;

            switch (_backdropMode)
            {
                case BackdropMode.MidGray:
                    _canvasHostBorder.Background = FreezeBrush(Color.FromRgb(108, 108, 114));
                    break;

                case BackdropMode.Checker:
                    _canvasHostBorder.Background = CreateCheckerBrush();
                    break;

                case BackdropMode.Dark:
                default:
                    _canvasHostBorder.Background = FreezeBrush(Color.FromRgb(18, 18, 20));
                    break;
            }
        }

        private void ApplyZoomLayout()
        {
            if (_previewImage == null || _lastRenderedPreview == null)
                return;

            if (_zoomFactor <= 0.0)
            {
                _previewScrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
                _previewScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
                _previewImage.Width = double.NaN;
                _previewImage.Height = double.NaN;
                _previewImage.Stretch = Stretch.Uniform;
            }
            else
            {
                _previewScrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
                _previewScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                _previewImage.Stretch = Stretch.Fill;
                _previewImage.Width = Math.Max(32, _lastRenderedPreview.PixelWidth * _zoomFactor);
                _previewImage.Height = Math.Max(32, _lastRenderedPreview.PixelHeight * _zoomFactor);
            }
        }

        private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
                return;

            e.Handled = true;
            double[] steps = { 0.0, 0.5, 1.0, 1.5, 2.0 };
            int idx = Array.IndexOf(steps, _zoomFactor);
            if (idx < 0) idx = 0;

            idx = e.Delta > 0 ? Math.Min(steps.Length - 1, idx + 1) : Math.Max(0, idx - 1);
            _zoomCombo.SelectedIndex = idx;
        }

        private void OnLoadCustomPreviewPhoto()
        {
            var dlg = new OpenFileDialog
            {
                Title = "Select Photo for Live Preview",
                Filter = "Images (*.jpg;*.jpeg;*.png;*.tif;*.tiff)|*.jpg;*.jpeg;*.png;*.tif;*.tiff|All Files (*.*)|*.*"
            };

            if (dlg.ShowDialog(this) == true)
            {
                try
                {
                    _customLoadedPhoto = BorderImageProcessor.LoadPreviewProxy(dlg.FileName, maxLongEdge: 1280);
                    UpdateHeaderState();
                    RenderCurrentPreview();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, $"Could not load preview image:\n{ex.Message}", "C1Border", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void OnBrowseWatermarkImage()
        {
            var dlg = new OpenFileDialog
            {
                Title = "Select Watermark Logo Image",
                Filter = "Image Files (*.png;*.tif;*.tiff;*.jpg;*.jpeg;*.bmp)|*.png;*.tif;*.tiff;*.jpg;*.jpeg;*.bmp|All Files (*.*)|*.*"
            };

            if (!string.IsNullOrWhiteSpace(_options.WatermarkImagePath))
            {
                try
                {
                    var dir = Path.GetDirectoryName(_options.WatermarkImagePath);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        dlg.InitialDirectory = dir;
                }
                catch { }
            }

            if (dlg.ShowDialog(this) == true)
            {
                _options.WatermarkImagePath = dlg.FileName;
                _wmImagePathBox.Text = dlg.FileName;
                UpdateWatermarkImageStatus();
                SchedulePreviewRender();
            }
        }

        private void OnResetDefaults()
        {
            var fresh = BorderOptions.CreateDefault();
            fresh.OutputFolder = _options.OutputFolder;
            fresh.FilenameSuffix = _options.FilenameSuffix;
            fresh.OverwriteExisting = _options.OverwriteExisting;
            fresh.JpegQuality = _options.JpegQuality;
            fresh.OpenWithInPlace = _options.OpenWithInPlace;
            fresh.ShowPreviewBeforeExport = _options.ShowPreviewBeforeExport;

            _options.Mode = fresh.Mode;
            _options.Unit = fresh.Unit;
            _options.UniformThickness = fresh.UniformThickness;
            _options.TopThickness = fresh.TopThickness;
            _options.BottomThickness = fresh.BottomThickness;
            _options.LeftThickness = fresh.LeftThickness;
            _options.RightThickness = fresh.RightThickness;
            _options.TargetAspectRatio = fresh.TargetAspectRatio;
            _options.ColorPreset = fresh.ColorPreset;
            _options.CustomHexColor = fresh.CustomHexColor;
            _options.WatermarkMode = fresh.WatermarkMode;
            _options.WatermarkTarget = fresh.WatermarkTarget;
            _options.WatermarkPosition = fresh.WatermarkPosition;
            _options.WatermarkText = fresh.WatermarkText;
            _options.WatermarkFontFamily = fresh.WatermarkFontFamily;
            _options.WatermarkFontBold = fresh.WatermarkFontBold;
            _options.WatermarkFontItalic = fresh.WatermarkFontItalic;
            _options.WatermarkTextSize = fresh.WatermarkTextSize;
            _options.WatermarkTextColor = fresh.WatermarkTextColor;
            _options.WatermarkDropShadow = fresh.WatermarkDropShadow;
            _options.WatermarkImagePath = fresh.WatermarkImagePath;
            _options.WatermarkImageScale = fresh.WatermarkImageScale;
            _options.WatermarkOpacity = fresh.WatermarkOpacity;
            _options.WatermarkMargin = fresh.WatermarkMargin;
            _options.WatermarkRotation = fresh.WatermarkRotation;

            SyncControlsFromOptions();
            RenderCurrentPreview();
        }

        private UIElement CreateSectionCard(string headerTitle, UIElement content)
        {
            var card = new Border
            {
                Background = BgCard,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 10, 12, 12),
                Margin = new Thickness(0, 0, 0, 12)
            };

            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = headerTitle,
                Foreground = TextSecondary,
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 8)
            });
            stack.Children.Add(content);
            card.Child = stack;
            return card;
        }

        private UIElement CreateLabeledControl(string label, UIElement control)
        {
            var panel = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };
            panel.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = TextSecondary,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 3)
            });
            panel.Children.Add(control);
            return panel;
        }

        private UIElement CreateSliderRow(
            string label,
            double min,
            double max,
            double step,
            out Slider slider,
            out TextBox box,
            Action<double> onChanged)
        {
            var container = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };

            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
            var lbl = new TextBlock
            {
                Text = label,
                Foreground = TextSecondary,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(lbl, Dock.Left);
            header.Children.Add(lbl);

            var tb = CreateTextBox();
            tb.Width = 56;
            tb.HorizontalContentAlignment = HorizontalAlignment.Right;
            DockPanel.SetDock(tb, Dock.Right);
            header.Children.Add(tb);

            container.Children.Add(header);

            var sl = new Slider
            {
                Minimum = min,
                Maximum = max,
                SmallChange = step,
                LargeChange = step * 4,
                TickFrequency = step,
                IsSnapToTickEnabled = false
            };

            sl.ValueChanged += (s, e) =>
            {
                if (_isUpdatingControls) return;
                double rounded = Math.Round(sl.Value / step) * step;
                _isUpdatingControls = true;
                tb.Text = BorderOptions.FormatNumber(rounded);
                _isUpdatingControls = false;
                onChanged(rounded);
            };

            tb.TextChanged += (s, e) =>
            {
                if (_isUpdatingControls) return;
                if (BorderOptions.TryParseDouble(tb.Text, out double parsed) && parsed >= min)
                {
                    _isUpdatingControls = true;
                    sl.Value = Math.Min(sl.Maximum, Math.Max(sl.Minimum, parsed));
                    _isUpdatingControls = false;
                    onChanged(parsed);
                }
            };

            container.Children.Add(sl);

            slider = sl;
            box = tb;
            return container;
        }

        private static void SetSliderAndBox(Slider slider, TextBox box, double value)
        {
            slider.Value = Math.Min(slider.Maximum, Math.Max(slider.Minimum, value));
            box.Text = BorderOptions.FormatNumber(value);
        }

        private static void SelectComboByTag(ComboBox combo, string tag)
        {
            for (int i = 0; i < combo.Items.Count; i++)
            {
                if (combo.Items[i] is ComboBoxItem item &&
                    item.Tag is string itemTag &&
                    string.Equals(itemTag, tag, StringComparison.OrdinalIgnoreCase))
                {
                    combo.SelectedIndex = i;
                    return;
                }
            }
            if (combo.Items.Count > 0)
                combo.SelectedIndex = 0;
        }

        private static void PopulateFontCombo(ComboBox combo)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in PreferredFonts)
            {
                if (seen.Add(f))
                    combo.Items.Add(f);
            }

            foreach (var sysFont in Fonts.SystemFontFamilies.Select(ff => ff.Source).OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
            {
                if (seen.Add(sysFont))
                    combo.Items.Add(sysFont);
            }
        }

        private static void SelectFontInCombo(ComboBox combo, string fontFamily)
        {
            string target = string.IsNullOrWhiteSpace(fontFamily) ? "Segoe UI" : fontFamily.Trim();
            for (int i = 0; i < combo.Items.Count; i++)
            {
                if (combo.Items[i] is string s && string.Equals(s, target, StringComparison.OrdinalIgnoreCase))
                {
                    combo.SelectedIndex = i;
                    return;
                }
            }
            combo.Items.Insert(0, target);
            combo.SelectedIndex = 0;
        }

        private ToggleButton CreateStyleToggle(string label, FontWeight weight, FontStyle style, Action<bool> onChanged)
        {
            var tb = new ToggleButton
            {
                Content = label,
                Width = 28,
                Height = 26,
                FontWeight = weight,
                FontStyle = style,
                Background = BgButton,
                Foreground = TextPrimary,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            tb.Checked += (s, e) =>
            {
                tb.Foreground = FreezeBrush(Color.FromRgb(20, 20, 24));
                if (!_isUpdatingControls) onChanged(true);
            };
            tb.Unchecked += (s, e) =>
            {
                tb.Foreground = TextPrimary;
                if (!_isUpdatingControls) onChanged(false);
            };
            return tb;
        }

        private static Button CreateToolbarButton(string text, Action onClick)
        {
            var btn = new Button
            {
                Content = text,
                Background = BgButton,
                Foreground = TextPrimary,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 4, 10, 4),
                Cursor = Cursors.Hand
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        private static ComboBox CreateComboBox(double width)
        {
            return new ComboBox
            {
                Width = width,
                Height = 26,
                Foreground = FreezeBrush(Color.FromRgb(24, 24, 28)),
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        private static ComboBox CreateFullWidthComboBox()
        {
            return new ComboBox
            {
                Height = 26,
                Foreground = FreezeBrush(Color.FromRgb(24, 24, 28)),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        private static TextBox CreateTextBox()
        {
            return new TextBox
            {
                Background = BgInput,
                Foreground = TextPrimary,
                CaretBrush = TextPrimary,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 3, 6, 3),
                Height = 25,
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        private static Brush CreateCheckerBrush()
        {
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(
                FreezeBrush(Color.FromRgb(42, 42, 46)),
                null,
                new RectangleGeometry(new Rect(0, 0, 20, 20))));
            group.Children.Add(new GeometryDrawing(
                FreezeBrush(Color.FromRgb(58, 58, 64)),
                null,
                new RectangleGeometry(new Rect(0, 0, 10, 10))));
            group.Children.Add(new GeometryDrawing(
                FreezeBrush(Color.FromRgb(58, 58, 64)),
                null,
                new RectangleGeometry(new Rect(10, 10, 10, 10))));
            group.Freeze();

            var brush = new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 20, 20),
                ViewportUnits = BrushMappingMode.Absolute
            };
            brush.Freeze();
            return brush;
        }

        private static Color ParseWpfColor(string hex, Color fallback)
        {
            if (ColorParser.TryParseHex(hex, out var rgb))
                return Color.FromRgb(rgb.R, rgb.G, rgb.B);
            return fallback;
        }

        private static SolidColorBrush FreezeBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }
}
