using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using TrueHDR.Core.Models;
using TrueHDR.Core.Services;
using TrueHDRPhotoConverter.Services;
using TrueHDRPhotoConverter.Views;
using Windows.Graphics;
using Windows.System;
using Windows.UI;
using WinRT.Interop;

namespace TrueHDRPhotoConverter;

public sealed partial class MainWindow : Window
{
    private const int MinWindowWidth = 1280;
    private const int MinWindowHeight = 720;
    private const int DefaultWindowWidth = 1280;
    private const int DefaultWindowHeight = 824;
    private const int MaximizeThresholdHeight = 1080;

    // Regex guards blocking disallowed characters before they can enter TextBoxes
    private static readonly Regex DigitsOnlyRegex = new(@"^[0-9]*$", RegexOptions.Compiled);
    private static readonly Regex InvalidPrefixCharsRegex = new(@"[\\/:*?""<>|\x00-\x1F]", RegexOptions.Compiled);
    private static readonly Regex InvalidPathCharsRegex = new(@"[*?""<>|\x00-\x1F]", RegexOptions.Compiled);

    private enum StatusKind
    {
        Ready,
        CoreMissing,
        SettingsSaved,
        SettingsLoaded,
        Starting,
        Cancelling,
        Progress,
        Completed,
    }

    private readonly NativeCodecEngine _engine = new();
    private readonly LocalizationService _loc = new();
    private readonly string _appIniPath;
    private readonly string _dataCfgPath;
    private AppPreferences _appPrefs;
    private CancellationTokenSource? _cts;
    private ContentDialog? _activeStopConfirmDialog;
    private Task? _stopConfirmTask;
    private FileSystemWatcher? _dirWatcher;
    private string? _watchedDir;
    private Timer? _watcherDebounceTimer;
    private bool _isInitializing = true;
    private bool _maximizeOnFirstActivate;
    private bool _autoHeightApplied;
    private bool _isProcessing;
    private bool _isPromptingStart;

    // Dynamic state retained so instant language switching re-translates 100% of visible UI strings
    private int _detectedGroupCount;
    private StatusKind _statusKind = StatusKind.Ready;
    private string? _statusPathArg;
    private ProgressUpdate? _lastProgress;
    private ProcessingSummary? _lastSummary;
    private UpdateCheckResult? _lastUpdateResult;
    private bool _isCheckingUpdates;

    private static readonly (string Name, string Version, string RoleKey)[] BundledLibraries =
    [
        (".NET Runtime", "10.0", "Lib_DotNet"),
        ("WinUI 3 / Windows App SDK", "2.7.0", "Lib_WinUI"),
        ("TrueHDRCore (C++23)", "1.1.0", "Lib_Core"),
        ("libpng", "1.6.59", "Lib_Png"),
        ("libjpeg-turbo", "3.2.1", "Lib_JpegTurbo"),
        ("jpegli", "0.12 (google/jpegli)", "Lib_Jpegli"),
        ("libultrahdr", "2.0.2", "Lib_UltraHdr"),
        ("libavif", "1.4.2", "Lib_Avif"),
        ("aom (libaom)", "3.15.3", "Lib_Aom"),
        ("dav1d", "1.5.5", "Lib_Dav1d"),
        ("libheif", "1.23.7", "Lib_Heif"),
        ("x265", "4.3 (8+10-bit AVX2)", "Lib_X265"),
        ("libde265", "1.1.3", "Lib_De265"),
        ("libjxl", "0.13.0", "Lib_Jxl"),
        ("OpenEXR", "3.5.5", "Lib_OpenExr"),
        ("OpenJPH", "0.32.0", "Lib_OpenJph"),
        ("Imath", "3.2.3", "Lib_Imath"),
        ("LittleCMS (lcms2)", "2.19.1", "Lib_Lcms"),
    ];

    public MainWindow()
    {
        InitializeComponent();

        SystemBackdrop = new MicaBackdrop { Kind = MicaKind.BaseAlt };
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        ConfigureWindowSizingAndPosition();
        Activated += OnWindowActivated;
        RootGrid.Loaded += OnRootGridLoaded;
        WireNumericAndWheelHandlers();
        RootGrid.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnRootPointerPressed), handledEventsToo: true);
        Closed += (_, _) =>
        {
            try { _cts?.Cancel(); } catch { }
            DisposeDirectoryWatcher();
        };

        // Split config paths in the same settings directory: settings_app.ini + settings_data.cfg
        _appIniPath = SettingsStore.ResolveAppIniPath();
        _dataCfgPath = SettingsStore.ResolveSettingsPath();
        _appPrefs = SettingsStore.LoadAppPreferences(_appIniPath, createIfMissing: true);

        _loc.SetLanguage(_appPrefs.Language);
        PopulateExrCombo();

        ApplySettingsToUi(SettingsStore.Load(_dataCfgPath));
        SyncAppPreferencesControls();
        RootGrid.ActualThemeChanged += (_, _) => UpdateTitleBarCaptionColors(GetRequestedTheme());
        ApplyTheme(_appPrefs.Theme);

        if (!_engine.IsAvailable())
        {
            ProcessActionButton.IsEnabled = false;
            _statusKind = StatusKind.CoreMissing;
        }

        ApplyLocalization();
        _isInitializing = false;
        UpdateDetectedFiles();
        UpdateRenamePreview();
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        if (_maximizeOnFirstActivate)
        {
            _maximizeOnFirstActivate = false;
            if (AppWindow.Presenter is OverlappedPresenter presenter && presenter.State != OverlappedPresenterState.Maximized)
                presenter.Maximize();
        }
    }

    private void OnRootGridLoaded(object sender, RoutedEventArgs e)
    {
        if (_autoHeightApplied || _maximizeOnFirstActivate)
            return;
        _autoHeightApplied = true;
        FitWindowHeightToConverterContent();
    }

    private void FitWindowHeightToConverterContent()
    {
        if (AppWindow.Presenter is OverlappedPresenter presenter && presenter.State == OverlappedPresenterState.Maximized)
            return;

        var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
        if (displayArea is null || displayArea.OuterBounds.Height < MaximizeThresholdHeight)
            return;

        ConverterContentPanel.UpdateLayout();
        double contentH = ConverterContentPanel.ActualHeight;
        if (contentH <= 0)
            return;

        double titleBarH = AppTitleBar.ActualHeight > 0 ? AppTitleBar.ActualHeight : 44.0;
        double topBottomMargins = ConverterContentPanel.Margin.Top + ConverterContentPanel.Margin.Bottom;
        const double shellTopBorder = 1.0;
        double desiredClientDips = titleBarH + shellTopBorder + topBottomMargins + contentH;

        double scale = RootGrid.XamlRoot?.RasterizationScale ?? 1.0;
        int nonClientH = Math.Max(0, AppWindow.Size.Height - AppWindow.ClientSize.Height);
        int desiredWindowH = (int)Math.Ceiling(desiredClientDips * scale) + nonClientH;

        var wa = displayArea.WorkArea;
        int clampedH = Math.Clamp(desiredWindowH, MinWindowHeight, Math.Max(MinWindowHeight, wa.Height));
        int currentW = AppWindow.Size.Width;
        int x = wa.X + Math.Max(0, (wa.Width - currentW) / 2);
        int y = wa.Y + Math.Max(0, (wa.Height - clampedH) / 2);
        AppWindow.MoveAndResize(new RectInt32(x, y, currentW, clampedH));
    }

    private void ConfigureWindowSizingAndPosition()
    {
        var presenter = AppWindow.Presenter as OverlappedPresenter;
        if (presenter is not null)
        {
            presenter.PreferredMinimumWidth = MinWindowWidth;
            presenter.PreferredMinimumHeight = MinWindowHeight;
        }

        var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
        if (displayArea is not null)
        {
            var outer = displayArea.OuterBounds;
            var wa = displayArea.WorkArea;

            if (outer.Height < MaximizeThresholdHeight)
            {
                // Screens shorter than 1080p: configure a clean restored rect, then launch maximized
                int fallbackW = Math.Min(MinWindowWidth, wa.Width);
                int fallbackH = Math.Min(MinWindowHeight, wa.Height);
                int fx = wa.X + Math.Max(0, (wa.Width - fallbackW) / 2);
                int fy = wa.Y + Math.Max(0, (wa.Height - fallbackH) / 2);
                AppWindow.MoveAndResize(new RectInt32(fx, fy, fallbackW, fallbackH));
                _maximizeOnFirstActivate = true;
                presenter?.Maximize();
                return;
            }

            // Screens 1080p and taller: launch windowed (default 1280x960, clamped to work area) centered
            int initialW = Math.Min(Math.Max(MinWindowWidth, DefaultWindowWidth), Math.Max(MinWindowWidth, wa.Width));
            int initialH = Math.Min(Math.Max(MinWindowHeight, DefaultWindowHeight), Math.Max(MinWindowHeight, wa.Height));
            int x = wa.X + Math.Max(0, (wa.Width - initialW) / 2);
            int y = wa.Y + Math.Max(0, (wa.Height - initialH) / 2);
            AppWindow.MoveAndResize(new RectInt32(x, y, initialW, initialH));
        }
        else
        {
            AppWindow.Resize(new SizeInt32(DefaultWindowWidth, DefaultWindowHeight));
        }
    }

    // -----------------------------------------------------------------------
    // Numeric Regex Validation + Hover Mouse-Wheel Scrolling + Outside Click Unfocus
    // -----------------------------------------------------------------------

    private void WireNumericAndWheelHandlers()
    {
        ConfigureNumericBox(StartCounterBox, 0L, AppSettings.MaxStartCounter, defaultVal: 1L, updatesPreview: true);
        ConfigureNumericBox(ZeroFillDigitsBox, 1L, 99L, defaultVal: 1L, updatesPreview: true);
        ConfigureNumericBox(JpegQualityBox, 0L, 100L, defaultVal: 95L, updatesPreview: false);
        ConfigureNumericBox(JxlQualityBox, 0L, 100L, defaultVal: 90L, updatesPreview: false);
        ConfigureNumericBox(HeicQualityBox, 0L, 100L, defaultVal: 85L, updatesPreview: false);
        ConfigureNumericBox(AvifQualityBox, 0L, 100L, defaultVal: 85L, updatesPreview: false);

        ConfigureComboHoverWheel(ZeroFillModeCombo);
        ConfigureComboHoverWheel(JpegEncoderCombo);
        ConfigureComboHoverWheel(ExrCompressionCombo);
        ConfigureComboHoverWheel(ThemeCombo);
        ConfigureComboHoverWheel(LanguageCombo);
    }

    private void ConfigureNumericBox(TextBox box, long min, long max, long defaultVal, bool updatesPreview)
    {
        box.BeforeTextChanging += (_, args) =>
        {
            if (!DigitsOnlyRegex.IsMatch(args.NewText))
            {
                args.Cancel = true;
                return;
            }
            if (args.NewText.Length > 0 && (!long.TryParse(args.NewText, NumberStyles.Integer, CultureInfo.InvariantCulture, out long val) || val > max))
            {
                args.Cancel = true;
            }
        };

        box.TextChanged += (_, _) =>
        {
            if (updatesPreview && !_isInitializing)
                UpdateRenamePreview();
        };

        box.LostFocus += (_, _) =>
        {
            long clamped = ParseClampedLong(box.Text, defaultVal, min, max);
            string norm = clamped.ToString(CultureInfo.InvariantCulture);
            if (box.Text != norm)
                box.Text = norm;
            if (updatesPreview && !_isInitializing)
                UpdateRenamePreview();
        };

        // Hover wheel scrolling WITHOUT needing focus (identical to Qt QSpinBox behavior)
        box.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, e) =>
        {
            if (!box.IsEnabled)
                return;

            int delta = e.GetCurrentPoint(box).Properties.MouseWheelDelta;
            if (delta == 0)
                return;

            long step = delta > 0 ? 1L : -1L;
            long current = ParseClampedLong(box.Text, defaultVal, min, max);
            long next = Math.Clamp(current + step, min, max);
            string nextStr = next.ToString(CultureInfo.InvariantCulture);
            if (box.Text != nextStr)
            {
                box.Text = nextStr;
                if (updatesPreview && !_isInitializing)
                    UpdateRenamePreview();
            }
            e.Handled = true;
        }), handledEventsToo: true);
    }

    private static void ConfigureComboHoverWheel(ComboBox combo)
    {
        combo.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, e) =>
        {
            if (!combo.IsEnabled || combo.IsDropDownOpen || combo.Items.Count == 0)
                return;

            int delta = e.GetCurrentPoint(combo).Properties.MouseWheelDelta;
            if (delta == 0)
                return;

            int current = combo.SelectedIndex < 0 ? 0 : combo.SelectedIndex;
            int next = delta > 0
                ? Math.Max(0, current - 1)
                : Math.Min(combo.Items.Count - 1, current + 1);
            if (next != current)
                combo.SelectedIndex = next;

            e.Handled = true;
        }), handledEventsToo: true);
    }

    private void OnPrefixBeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args)
    {
        if (InvalidPrefixCharsRegex.IsMatch(args.NewText))
            args.Cancel = true;
    }

    private void OnPathBeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args)
    {
        if (InvalidPathCharsRegex.IsMatch(args.NewText))
            args.Cancel = true;
    }

    private void OnInputBoxKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            ClearInputFocus();
            e.Handled = true;
        }
    }

    private void OnRootPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
            return;

        // If user clicked inside an interactive input/button/combo/checkbox, keep its native focus
        DependencyObject? cur = source;
        while (cur is not null)
        {
            if (cur is TextBox or ComboBox or Button or CheckBox or HyperlinkButton)
                return;
            cur = VisualTreeHelper.GetParent(cur);
        }

        // Clicked on background/card/label outside inputs -> immediately unfocus active TextBox
        if (FocusManager.GetFocusedElement(RootGrid.XamlRoot) is TextBox)
            ClearInputFocus();
    }

    private void ClearInputFocus()
    {
        FocusSink.IsTabStop = true;
        FocusSink.Focus(FocusState.Programmatic);
        DispatcherQueue.TryEnqueue(() => FocusSink.IsTabStop = false);
    }

    private static int ParseClampedInt(string? text, int fallback, int min, int max)
    {
        if (int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
            return Math.Clamp(v, min, max);
        return Math.Clamp(fallback, min, max);
    }

    private static long ParseClampedLong(string? text, long fallback, long min, long max)
    {
        if (long.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v))
            return Math.Clamp(v, min, max);
        return Math.Clamp(fallback, min, max);
    }

    private void PopulateExrCombo()
    {
        int prevIndex = ExrCompressionCombo.SelectedIndex;
        ExrCompressionCombo.Items.Clear();
        foreach (var item in CodecCatalog.ExrCompressions)
        {
            ExrCompressionCombo.Items.Add(new ComboBoxItem
            {
                Content = _loc.GetExrCompressionLabel(item.Key),
                Tag = item.Key,
            });
        }
        ExrCompressionCombo.SelectedIndex = prevIndex >= 0 && prevIndex < ExrCompressionCombo.Items.Count
            ? prevIndex
            : ExrCompressionCombo.Items.Count - 1;
    }

    private void PopulateAboutLibraries()
    {
        AboutLibrariesList.Children.Clear();
        foreach (var (name, version, roleKey) in BundledLibraries)
        {
            var row = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition { Width = new GridLength(220) },
                    new ColumnDefinition { Width = new GridLength(160) },
                    new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                },
                ColumnSpacing = 12,
            };

            var nameTb = new TextBlock { Text = name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
            var verTb = new TextBlock { Text = version, IsTextSelectionEnabled = true };
            var roleTb = new TextBlock
            {
                Text = _loc.Get(roleKey),
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.78,
            };
            Grid.SetColumn(verTb, 1);
            Grid.SetColumn(roleTb, 2);

            row.Children.Add(nameTb);
            row.Children.Add(verTb);
            row.Children.Add(roleTb);
            AboutLibrariesList.Children.Add(row);
        }
    }

    // -----------------------------------------------------------------------
    // Sidebar Navigation (Wintoys-style compact icon rail)
    // -----------------------------------------------------------------------

    private void ShowSection(string section)
    {
        ClearInputFocus();

        ViewConverter.Visibility = section == "converter" ? Visibility.Visible : Visibility.Collapsed;
        ViewSettings.Visibility = section == "settings" ? Visibility.Visible : Visibility.Collapsed;
        ViewUpdates.Visibility = section == "updates" ? Visibility.Visible : Visibility.Collapsed;
        ViewHelp.Visibility = section == "help" ? Visibility.Visible : Visibility.Collapsed;
        ViewAbout.Visibility = section == "about" ? Visibility.Visible : Visibility.Collapsed;

        IndicatorConverter.Visibility = ActiveBgConverter.Visibility = section == "converter" ? Visibility.Visible : Visibility.Collapsed;
        IndicatorSettings.Visibility = ActiveBgSettings.Visibility = section == "settings" ? Visibility.Visible : Visibility.Collapsed;
        IndicatorUpdates.Visibility = ActiveBgUpdates.Visibility = section == "updates" ? Visibility.Visible : Visibility.Collapsed;
        IndicatorHelp.Visibility = ActiveBgHelp.Visibility = section == "help" ? Visibility.Visible : Visibility.Collapsed;
        IndicatorAbout.Visibility = ActiveBgAbout.Visibility = section == "about" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnNavConverterClick(object sender, RoutedEventArgs e) => ShowSection("converter");
    private void OnNavSettingsClick(object sender, RoutedEventArgs e) => ShowSection("settings");
    private void OnNavUpdatesClick(object sender, RoutedEventArgs e) => ShowSection("updates");
    private void OnNavHelpClick(object sender, RoutedEventArgs e) => ShowSection("help");
    private void OnNavAboutClick(object sender, RoutedEventArgs e) => ShowSection("about");

    // -----------------------------------------------------------------------
    // Theme & 100% Complete Live Localization (NEVER resets edited values!)
    // -----------------------------------------------------------------------

    private void SyncAppPreferencesControls()
    {
        ThemeCombo.SelectedIndex = _appPrefs.Theme switch
        {
            "light" => 1,
            "dark" => 2,
            _ => 0,
        };
        LanguageCombo.SelectedIndex = _appPrefs.Language switch
        {
            "en" => 1,
            "sk" => 2,
            "cs" => 3,
            _ => 0,
        };
    }

    private ElementTheme GetRequestedTheme() =>
        _appPrefs.Theme switch
        {
            "light" => ElementTheme.Light,
            "dark" => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };

    private void ApplyTheme(string themeSetting)
    {
        ElementTheme requested = themeSetting switch
        {
            "light" => ElementTheme.Light,
            "dark" => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        RootGrid.RequestedTheme = requested;
        UpdateTitleBarCaptionColors(requested);
    }

    private void UpdateTitleBarCaptionColors(ElementTheme requested)
    {
        if (!AppWindowTitleBar.IsCustomizationSupported())
            return;

        bool isDark = requested switch
        {
            ElementTheme.Dark => true,
            ElementTheme.Light => false,
            _ => RootGrid.ActualTheme == ElementTheme.Dark,
        };

        var tb = AppWindow.TitleBar;
        tb.ButtonBackgroundColor = Colors.Transparent;
        tb.ButtonInactiveBackgroundColor = Colors.Transparent;

        if (isDark)
        {
            tb.ButtonForegroundColor = Colors.White;
            tb.ButtonHoverForegroundColor = Colors.White;
            tb.ButtonPressedForegroundColor = Colors.White;
            tb.ButtonInactiveForegroundColor = Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF);
            tb.ButtonHoverBackgroundColor = Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF);
            tb.ButtonPressedBackgroundColor = Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF);
        }
        else
        {
            tb.ButtonForegroundColor = Color.FromArgb(0xFF, 0x1A, 0x1A, 0x1A);
            tb.ButtonHoverForegroundColor = Colors.Black;
            tb.ButtonPressedForegroundColor = Colors.Black;
            tb.ButtonInactiveForegroundColor = Color.FromArgb(0x88, 0x00, 0x00, 0x00);
            tb.ButtonHoverBackgroundColor = Color.FromArgb(0x14, 0x00, 0x00, 0x00);
            tb.ButtonPressedBackgroundColor = Color.FromArgb(0x22, 0x00, 0x00, 0x00);
        }
    }

    private static void RefreshComboDisplay(ComboBox combo)
    {
        int idx = combo.SelectedIndex;
        if (idx >= 0)
        {
            combo.SelectedIndex = -1;
            combo.SelectedIndex = idx;
        }
    }

    private void ApplyLocalization()
    {
        bool prevInit = _isInitializing;
        _isInitializing = true;
        try
        {
            Title = _loc.Get("AppTitle");
            TitleBarText.Text = _loc.Get("AppTitle");

            // Sidebar tooltips
            ToolTipService.SetToolTip(NavConverterBtn, _loc.Get("Nav_Converter"));
            ToolTipService.SetToolTip(NavSettingsBtn, _loc.Get("Nav_Settings"));
            ToolTipService.SetToolTip(NavUpdatesBtn, _loc.Get("Nav_Updates"));
            ToolTipService.SetToolTip(NavHelpBtn, _loc.Get("Nav_Help"));
            ToolTipService.SetToolTip(NavAboutBtn, _loc.Get("Nav_About"));

            // Converter sections (updates labels ONLY — never touches user input values!)
            SecSettingsTitle.Text = _loc.Get("Sec_Settings");
            SecNameTitle.Text = _loc.Get("Sec_Name");
            SecCodecsTitle.Text = _loc.Get("Sec_Codecs");
            SecSdrHdrTitle.Text = _loc.Get("Sec_SdrHdr");
            SecProcessingTitle.Text = _loc.Get("Sec_Processing");

            LoadSettingsButton.Content = _loc.Get("Btn_LoadSettings");
            SaveSettingsButton.Content = _loc.Get("Btn_SaveSettings");
            BrowseButton.Content = _loc.Get("Btn_SelectDirectory");
            OpenOutputButton.Content = _loc.Get("Btn_OpenOutput");
            ToolTipService.SetToolTip(RefreshDirButton, _loc.Get("Tip_RefreshDir"));
            InputDirBox.PlaceholderText = _loc.Get("Ph_InputDir");

            RenameCheck.Content = _loc.Get("Chk_Rename");
            SpaceAfterPrefixCheck.Content = _loc.Get("Chk_AddSpace");
            ToolTipService.SetToolTip(SpaceAfterPrefixCheck, _loc.Get("Tip_AddSpace"));
            CounterCheck.Content = _loc.Get("Chk_Counter");
            ZeroFillCheck.Content = _loc.Get("Chk_Zerofill");
            ZeroFillAutoItem.Content = _loc.Get("Cmb_Auto");
            ZeroFillManualItem.Content = _loc.Get("Cmb_Manual");

            JpegCheck.Content = _loc.Get("Codec_Jpeg");
            ToolTipService.SetToolTip(JpegEncoderCombo, _loc.Get("Tip_JpegEncoder"));
            JxlCheck.Content = _loc.Get("Codec_Jxl");
            HeicCheck.Content = _loc.Get("Codec_Heic");
            AvifCheck.Content = _loc.Get("Codec_Avif");
            ExrCheck.Content = _loc.Get("Codec_Exr");

            // Localize EXR compression labels while keeping exact selection
            foreach (object obj in ExrCompressionCombo.Items)
            {
                if (obj is ComboBoxItem cbi && cbi.Tag is string key)
                    cbi.Content = _loc.GetExrCompressionLabel(key);
            }

            SdrCheck.Content = _loc.Get("Mode_Sdr");
            SdrSuffixCheck.Content = _loc.Get("Chk_SdrSuffix");
            HdrPqCheck.Content = _loc.Get("Mode_HdrPq");
            HdrGmSfCheck.Content = _loc.Get("Mode_HdrGmSf");
            HdrGmHfCheck.Content = _loc.Get("Mode_HdrGmHf");
            ToolTipService.SetToolTip(SdrCheck, _loc.Get("Tip_Sdr"));
            ToolTipService.SetToolTip(SdrSuffixCheck, _loc.Get("Tip_SdrSuffix"));
            ToolTipService.SetToolTip(HdrPqCheck, _loc.Get("Tip_HdrPq"));
            ToolTipService.SetToolTip(HdrGmSfCheck, _loc.Get("Tip_HdrGmSf"));
            ToolTipService.SetToolTip(HdrGmHfCheck, _loc.Get("Tip_HdrGmHf"));

            ProcessActionButton.Content = _loc.Get(_isProcessing ? "Btn_Stop" : "Btn_Process");

            // App Settings view
            AppSettingsHeader.Text = _loc.Get("AppSettings_Title");
            AppThemeTitle.Text = _loc.Get("AppSettings_ThemeTitle");
            AppThemeDesc.Text = _loc.Get("AppSettings_ThemeDesc");
            ThemeSystemItem.Content = _loc.Get("Theme_System");
            ThemeLightItem.Content = _loc.Get("Theme_Light");
            ThemeDarkItem.Content = _loc.Get("Theme_Dark");

            AppLangTitle.Text = _loc.Get("AppSettings_LangTitle");
            AppLangDesc.Text = _loc.Get("AppSettings_LangDesc");
            LangSystemItem.Content = _loc.Get("Lang_System");
            LangEnItem.Content = _loc.Get("Lang_En");
            LangSkItem.Content = _loc.Get("Lang_Sk");
            LangCsItem.Content = _loc.Get("Lang_Cs");

            AppFilesTitle.Text = _loc.Get("AppSettings_FilesTitle");
            AppFilesDesc.Text = _loc.Get("AppSettings_FilesDesc");
            AppIniPathText.Text = $"• {SettingsStore.AppIniFileName}: {_appIniPath}";
            DataCfgPathText.Text = $"• {SettingsStore.DataCfgFileName}: {_dataCfgPath}";
            OpenSettingsFolderBtn.Content = _loc.Get("AppSettings_OpenFolder");

            // Updates view
            UpdatesHeader.Text = _loc.Get("Updates_Title");
            UpdatesDescText.Text = _loc.Get("Updates_Desc");
            UpdatesCurrentText.Text = _loc.Format("Updates_Current", UpdateChecker.AppVersion);
            CheckUpdatesButton.Content = _loc.Get("Updates_BtnCheck");
            OpenReleasesLink.Content = _loc.Get("Updates_OpenReleases");
            RenderUpdateStatusBar();

            // Help view
            HelpHeader.Text = _loc.Get("Help_Title");
            HelpQuickStartTitle.Text = _loc.Get("Help_QuickStartTitle");
            HelpQuickStartBody.Text = _loc.Get("Help_QuickStartBody");
            HelpSuffixTitle.Text = _loc.Get("Help_SuffixTitle");
            HelpSuffixBody.Text = _loc.Get("Help_SuffixBody");
            HelpCodecsTitle.Text = _loc.Get("Help_CodecsTitle");
            HelpCodecsBody.Text = _loc.Get("Help_CodecsBody");

            // About view (clean vertical libraries list, no duplicate horizontal string)
            AboutHeader.Text = _loc.Get("About_Title");
            AboutDescText.Text = _loc.Get("About_Description");
            AboutVersionLabel.Text = _loc.Get("About_VersionLabel");
            AboutVersionValue.Text = $"v{UpdateChecker.AppVersion}";
            AboutWebLabel.Text = _loc.Get("About_WebLabel");
            AboutRepoLabel.Text = _loc.Get("About_RepoLabel");
            AboutLibrariesTitle.Text = _loc.Get("About_LibrariesTitle");
            PopulateAboutLibraries();

            // Re-render current progress status text in the new language
            RenderProgressStatus();

            // Refresh all ComboBox visible display labels cleanly
            RefreshComboDisplay(ZeroFillModeCombo);
            RefreshComboDisplay(JpegEncoderCombo);
            RefreshComboDisplay(ExrCompressionCombo);
            RefreshComboDisplay(ThemeCombo);
            RefreshComboDisplay(LanguageCombo);
        }
        finally
        {
            _isInitializing = prevInit;
        }

        if (!_isInitializing)
        {
            UpdateDetectedFiles();
            UpdateRenamePreview();
        }
    }

    private void RenderProgressStatus()
    {
        ProgressStatusText.Text = _statusKind switch
        {
            StatusKind.Ready => _loc.Get("Status_Ready"),
            StatusKind.CoreMissing => _loc.Get("Status_CoreMissing"),
            StatusKind.SettingsSaved => _loc.Format("Status_SettingsSaved", _statusPathArg ?? _dataCfgPath),
            StatusKind.SettingsLoaded => _loc.Format("Status_SettingsLoaded", _statusPathArg ?? _dataCfgPath),
            StatusKind.Starting => _loc.Get("Status_Starting"),
            StatusKind.Cancelling => _loc.Get("Status_Cancelling"),
            StatusKind.Progress when _lastProgress is not null => FormatProgressLine(_lastProgress),
            StatusKind.Completed when _lastSummary is not null =>
                _loc.Format("Status_CompletedFormat", _loc.GetOutcomeHeadline(_lastSummary.Outcome), _loc.FormatDuration(_lastSummary.Elapsed)),
            _ => _loc.Get("Status_Ready"),
        };
    }

    private string FormatProgressLine(ProgressUpdate p)
    {
        if (p.Stage == ProgressStage.Copying)
            return _loc.Get("Status_Copying");

        if (p.Stage == ProgressStage.Completed || string.IsNullOrEmpty(p.CurrentFile))
            return _loc.Get("Outcome_Clean");

        string stageText = p.Stage == ProgressStage.ProcessingHdr
            ? _loc.Get("Status_ProcessingHdr")
            : _loc.Get("Status_ProcessingSdr");

        int displayOutput = p.CurrentOutput > 0 ? p.CurrentOutput : p.CompletedOutputs;
        string counter = p.TotalOutputs > 0
            ? $"[{p.Completed}/{p.Total} | {displayOutput}/{p.TotalOutputs}]"
            : $"[{p.Completed}/{p.Total}]";

        string files = string.IsNullOrEmpty(p.CurrentOutputFile)
            ? p.CurrentFile
            : $"{p.CurrentFile} | {p.CurrentOutputFile}";

        return $"{counter} {stageText}: {files}";
    }

    private void RenderUpdateStatusBar()
    {
        if (_isCheckingUpdates)
        {
            UpdatesResultBar.IsOpen = true;
            UpdatesResultBar.Severity = InfoBarSeverity.Informational;
            UpdatesResultBar.Title = _loc.Get("Updates_Title");
            UpdatesResultBar.Message = _loc.Get("Updates_Checking");
            return;
        }

        if (_lastUpdateResult is null)
            return;

        UpdatesResultBar.IsOpen = true;
        UpdatesResultBar.Title = _loc.Get("Updates_Title");
        switch (_lastUpdateResult.Status)
        {
            case UpdateStatus.UpToDate:
                UpdatesResultBar.Severity = InfoBarSeverity.Success;
                UpdatesResultBar.Message = _loc.Format("Updates_UpToDate", _lastUpdateResult.CurrentVersion);
                break;
            case UpdateStatus.NewerThanPublished:
                UpdatesResultBar.Severity = InfoBarSeverity.Success;
                UpdatesResultBar.Message = _loc.Format("Updates_NewerLocal", _lastUpdateResult.CurrentVersion, _lastUpdateResult.LatestVersion ?? "");
                break;
            case UpdateStatus.UpdateAvailable:
                UpdatesResultBar.Severity = InfoBarSeverity.Warning;
                UpdatesResultBar.Message = _loc.Format("Updates_Available", _lastUpdateResult.LatestVersion ?? "");
                if (!string.IsNullOrWhiteSpace(_lastUpdateResult.ReleaseUrl) && Uri.TryCreate(_lastUpdateResult.ReleaseUrl, UriKind.Absolute, out var uri))
                    OpenReleasesLink.NavigateUri = uri;
                break;
            case UpdateStatus.NotPublished:
                UpdatesResultBar.Severity = InfoBarSeverity.Informational;
                UpdatesResultBar.Message = _loc.Get("Updates_NotPublished");
                break;
            default:
                UpdatesResultBar.Severity = InfoBarSeverity.Error;
                UpdatesResultBar.Message = _loc.Format("Updates_Error", _lastUpdateResult.ErrorMessage ?? "Unknown error");
                break;
        }
    }

    private void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        string theme = (ThemeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "system";
        _appPrefs.Theme = theme;
        SettingsStore.SaveAppPreferences(_appPrefs, _appIniPath);
        ApplyTheme(_appPrefs.Theme);
    }

    private void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        string lang = (LanguageCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "system";
        _appPrefs.Language = lang;
        SettingsStore.SaveAppPreferences(_appPrefs, _appIniPath);
        _loc.SetLanguage(_appPrefs.Language);
        ApplyLocalization();
    }

    private void OnOpenSettingsFolderClick(object sender, RoutedEventArgs e)
    {
        string? dir = Path.GetDirectoryName(_appIniPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
        }
    }

    // -----------------------------------------------------------------------
    // Check for Updates
    // -----------------------------------------------------------------------

    private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        CheckUpdatesButton.IsEnabled = false;
        UpdatesProgressRing.Visibility = Visibility.Visible;
        UpdatesProgressRing.IsActive = true;
        _isCheckingUpdates = true;
        RenderUpdateStatusBar();

        try
        {
            _lastUpdateResult = await UpdateChecker.CheckAsync();
        }
        finally
        {
            _isCheckingUpdates = false;
            UpdatesProgressRing.IsActive = false;
            UpdatesProgressRing.Visibility = Visibility.Collapsed;
            CheckUpdatesButton.IsEnabled = true;
            RenderUpdateStatusBar();
        }
    }

    // -----------------------------------------------------------------------
    // Converter Settings <-> UI
    // -----------------------------------------------------------------------

    private void ApplySettingsToUi(AppSettings s)
    {
        InputDirBox.Text = s.LastInputDir ?? "";
        SdrCheck.IsChecked = s.SdrEnabled;
        SdrSuffixCheck.IsChecked = s.SdrSuffixEnabled;
        HdrPqCheck.IsChecked = s.HdrPqEnabled;
        HdrGmSfCheck.IsChecked = s.HdrGmEnabled;
        HdrGmHfCheck.IsChecked = s.HdrGmHfEnabled;

        JpegCheck.IsChecked = s.IsCodecEnabled("jpeg");
        JxlCheck.IsChecked = s.IsCodecEnabled("jpegxl");
        HeicCheck.IsChecked = s.IsCodecEnabled("heic");
        AvifCheck.IsChecked = s.IsCodecEnabled("avif");
        ExrCheck.IsChecked = s.IsCodecEnabled("exr");

        JpegQualityBox.Text = s.GetQuality("jpeg", 95).ToString(CultureInfo.InvariantCulture);
        JpegEncoderCombo.SelectedIndex = string.Equals(s.JpegEncoder, "jpegli", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        JxlQualityBox.Text = s.GetQuality("jpegxl", 90).ToString(CultureInfo.InvariantCulture);
        HeicQualityBox.Text = s.GetQuality("heic", 85).ToString(CultureInfo.InvariantCulture);
        AvifQualityBox.Text = s.GetQuality("avif", 85).ToString(CultureInfo.InvariantCulture);

        for (int i = 0; i < ExrCompressionCombo.Items.Count; i++)
        {
            if (ExrCompressionCombo.Items[i] is ComboBoxItem cbi &&
                string.Equals(cbi.Tag as string, s.ExrCompression, StringComparison.OrdinalIgnoreCase))
            {
                ExrCompressionCombo.SelectedIndex = i;
                break;
            }
        }

        RenameCheck.IsChecked = s.RenameEnabled;
        PrefixBox.Text = s.Prefix;
        SpaceAfterPrefixCheck.IsChecked = s.SpaceAfterPrefix;
        CounterCheck.IsChecked = s.CounterEnabled;
        StartCounterBox.Text = s.StartCounter.ToString(CultureInfo.InvariantCulture);
        ZeroFillCheck.IsChecked = s.ZeroFillEnabled;
        ZeroFillModeCombo.SelectedIndex = string.Equals(s.ZeroFillMode, "manual", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        ZeroFillDigitsBox.Text = s.ZeroFillDigits.ToString(CultureInfo.InvariantCulture);

        UpdateRenameControlsEnabled();
    }

    private AppSettings CollectSettingsFromUi()
    {
        string jpegEnc = (JpegEncoderCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "libjpeg-turbo";
        string exrComp = (ExrCompressionCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "lj2k";
        string zfMode = (ZeroFillModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "auto";

        return new AppSettings
        {
            LastInputDir = string.IsNullOrWhiteSpace(InputDirBox.Text) ? null : InputDirBox.Text.Trim(),
            SdrEnabled = SdrCheck.IsChecked == true,
            SdrSuffixEnabled = SdrSuffixCheck.IsChecked == true,
            HdrPqEnabled = HdrPqCheck.IsChecked == true,
            HdrGmEnabled = HdrGmSfCheck.IsChecked == true,
            HdrGmHfEnabled = HdrGmHfCheck.IsChecked == true,
            CodecEnabled = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
            {
                ["jpeg"] = JpegCheck.IsChecked == true,
                ["jpegxl"] = JxlCheck.IsChecked == true,
                ["heic"] = HeicCheck.IsChecked == true,
                ["avif"] = AvifCheck.IsChecked == true,
                ["exr"] = ExrCheck.IsChecked == true,
            },
            CodecQuality = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["jpeg"] = ParseClampedInt(JpegQualityBox.Text, 95, 0, 100),
                ["jpegxl"] = ParseClampedInt(JxlQualityBox.Text, 90, 0, 100),
                ["heic"] = ParseClampedInt(HeicQualityBox.Text, 85, 0, 100),
                ["avif"] = ParseClampedInt(AvifQualityBox.Text, 85, 0, 100),
            },
            JpegEncoder = jpegEnc,
            ExrCompression = exrComp,
            RenameEnabled = RenameCheck.IsChecked == true,
            Prefix = PrefixBox.Text,
            SpaceAfterPrefix = SpaceAfterPrefixCheck.IsChecked == true,
            CounterEnabled = CounterCheck.IsChecked == true,
            StartCounter = ParseClampedLong(StartCounterBox.Text, 1L, 0L, AppSettings.MaxStartCounter),
            ZeroFillEnabled = ZeroFillCheck.IsChecked == true,
            ZeroFillMode = zfMode,
            ZeroFillDigits = ParseClampedInt(ZeroFillDigitsBox.Text, 1, 1, 99),
        }.Normalize();
    }

    private void UpdateRenameControlsEnabled()
    {
        bool renameOn = RenameCheck.IsChecked == true;
        bool counterOn = renameOn && CounterCheck.IsChecked == true;
        bool zfOn = counterOn && ZeroFillCheck.IsChecked == true;
        bool manualZf = zfOn && ZeroFillModeCombo.SelectedIndex == 1;

        PrefixBox.IsEnabled = renameOn;
        SpaceAfterPrefixCheck.IsEnabled = renameOn;
        CounterCheck.IsEnabled = renameOn;
        StartCounterBox.IsEnabled = counterOn;
        ZeroFillCheck.IsEnabled = counterOn;
        ZeroFillModeCombo.IsEnabled = zfOn;
        ZeroFillDigitsBox.IsEnabled = manualZf;
    }

    private void UpdateRenamePreview()
    {
        if (_isInitializing) return;
        UpdateRenameControlsEnabled();
        var s = CollectSettingsFromUi();
        if (!s.RenameEnabled)
        {
            RenamePreviewText.Text = _loc.Get("Preview_Original");
            return;
        }

        // Use the EXACT detected photo group count from the selected folder (matches Python compute_zero_fill 100%!)
        int digits = FileRenamer.ComputeZeroFillDigits(_detectedGroupCount, s);
        string num = s.CounterEnabled ? s.StartCounter.ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0') : "";
        string stem = $"{FileRenamer.FormatPrefix(s)}{num}";
        if (string.IsNullOrWhiteSpace(stem))
            stem = "Image";

        RenamePreviewText.Text = _loc.Format("Preview_Format", $"{stem}.ext");
    }

    private void UpdateDetectedFiles()
    {
        if (_isInitializing) return;
        string dir = InputDirBox.Text.Trim();
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
        {
            UpdateDirectoryWatcher(null);
            _detectedGroupCount = 0;
            DetectedFilesText.Text = _loc.Get("Detected_None");
            UpdateRenamePreview();
            return;
        }
        UpdateDirectoryWatcher(dir);
        var files = FileClassifier.DiscoverAndClassify(dir);
        _detectedGroupCount = files
            .Select(f => f.NormalizedBase)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        int sdrPng = files.Count(f => !f.IsHdr);
        int hdrPng = files.Count(f => f.IsHdr);
        DetectedFilesText.Text = _loc.Format("Detected_Format", files.Count, sdrPng, hdrPng, _detectedGroupCount);
        UpdateRenamePreview();
    }

    private void UpdateDirectoryWatcher(string? dir)
    {
        if (string.Equals(_watchedDir, dir, StringComparison.OrdinalIgnoreCase) && (_dirWatcher is not null || dir is null))
            return;

        DisposeDirectoryWatcher();
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            return;

        try
        {
            _watcherDebounceTimer = new Timer(_ =>
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (!_isInitializing)
                        UpdateDetectedFiles();
                });
            }, null, Timeout.Infinite, Timeout.Infinite);

            var watcher = new FileSystemWatcher(dir, "*.png")
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime,
                EnableRaisingEvents = true,
            };
            watcher.Created += OnWatchedDirChanged;
            watcher.Deleted += OnWatchedDirChanged;
            watcher.Renamed += OnWatchedDirChanged;
            watcher.Error += OnWatchedDirError;

            _dirWatcher = watcher;
            _watchedDir = dir;
        }
        catch
        {
            DisposeDirectoryWatcher();
        }
    }

    private void OnWatchedDirChanged(object sender, FileSystemEventArgs e)
    {
        try { _watcherDebounceTimer?.Change(250, Timeout.Infinite); } catch { /* disposed */ }
    }

    private void OnWatchedDirError(object sender, ErrorEventArgs e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            _watchedDir = null;
            UpdateDetectedFiles();
        });
    }

    private void DisposeDirectoryWatcher()
    {
        if (_dirWatcher is not null)
        {
            _dirWatcher.EnableRaisingEvents = false;
            _dirWatcher.Created -= OnWatchedDirChanged;
            _dirWatcher.Deleted -= OnWatchedDirChanged;
            _dirWatcher.Renamed -= OnWatchedDirChanged;
            _dirWatcher.Error -= OnWatchedDirError;
            _dirWatcher.Dispose();
            _dirWatcher = null;
        }
        _watcherDebounceTimer?.Dispose();
        _watcherDebounceTimer = null;
        _watchedDir = null;
    }

    private void OnRefreshDirClick(object sender, RoutedEventArgs e)
    {
        _watchedDir = null;
        UpdateDetectedFiles();
    }

    private void OnInputDirTextChanged(object sender, TextChangedEventArgs e) => UpdateDetectedFiles();
    private void OnRenameOptionChanged(object sender, object e) => UpdateRenamePreview();

    private async void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        try
        {
            nint hwnd = WindowNative.GetWindowHandle(this);
            string? initial = InputDirBox.Text.Trim();
            string? selected = NativeFolderPicker.PickFolder(hwnd, _loc.Get("Btn_SelectDirectory"), initial);
            if (!string.IsNullOrEmpty(selected))
            {
                InputDirBox.Text = selected;
                UpdateDetectedFiles();
            }
        }
        catch (Exception ex)
        {
            var err = new ContentDialog
            {
                Title = _loc.Get("Dlg_BrowseErrorTitle"),
                Content = ex.Message,
                CloseButtonText = _loc.Get("Dlg_OkBtn"),
                XamlRoot = Content.XamlRoot,
                RequestedTheme = GetRequestedTheme(),
            };
            await err.ShowAsync();
        }
    }

    private void OnOpenOutputClick(object sender, RoutedEventArgs e)
    {
        string dir = InputDirBox.Text.Trim();
        if (string.IsNullOrEmpty(dir)) return;
        string outDir = Path.Combine(dir, "output");
        string target = Directory.Exists(outDir) ? outDir : dir;
        if (Directory.Exists(target))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{target}\"") { UseShellExecute = true });
        }
    }

    private void OnSaveSettingsClick(object sender, RoutedEventArgs e)
    {
        ClearInputFocus();
        SettingsStore.Save(CollectSettingsFromUi(), _dataCfgPath);
        _statusKind = StatusKind.SettingsSaved;
        _statusPathArg = _dataCfgPath;
        RenderProgressStatus();
    }

    private void OnLoadSettingsClick(object sender, RoutedEventArgs e)
    {
        ClearInputFocus();
        _isInitializing = true;
        ApplySettingsToUi(SettingsStore.Load(_dataCfgPath));
        _isInitializing = false;
        UpdateDetectedFiles();
        UpdateRenamePreview();
        _statusKind = StatusKind.SettingsLoaded;
        _statusPathArg = _dataCfgPath;
        RenderProgressStatus();
    }

    private async void OnProcessActionClick(object sender, RoutedEventArgs e)
    {
        if (_isProcessing)
            await PromptStopAsync();
        else
            await StartProcessingAsync();
    }

    private async Task PromptStopAsync()
    {
        if (_cts is null || _cts.IsCancellationRequested || _activeStopConfirmDialog is not null)
            return;

        var confirm = new ContentDialog
        {
            Title = _loc.Get("Dlg_StopTitle"),
            Content = _loc.Get("Dlg_StopMsg"),
            PrimaryButtonText = _loc.Get("Dlg_YesBtn"),
            CloseButtonText = _loc.Get("Dlg_NoBtn"),
            DefaultButton = ContentDialogButton.None,
            XamlRoot = Content.XamlRoot,
            RequestedTheme = GetRequestedTheme(),
        };
        confirm.Resources["ContentDialogMinWidth"] = 440.0;
        confirm.Resources["ContentDialogMaxWidth"] = 440.0;

        _activeStopConfirmDialog = confirm;
        var showTask = confirm.ShowAsync().AsTask();
        _stopConfirmTask = showTask;
        try
        {
            var result = await showTask;
            if (result == ContentDialogResult.Primary && _cts is not null && !_cts.IsCancellationRequested)
            {
                _cts.Cancel();
                ProcessActionButton.IsEnabled = false;
                _statusKind = StatusKind.Cancelling;
                RenderProgressStatus();
            }
        }
        finally
        {
            if (ReferenceEquals(_activeStopConfirmDialog, confirm))
                _activeStopConfirmDialog = null;
            if (ReferenceEquals(_stopConfirmTask, showTask))
                _stopConfirmTask = null;
        }
    }

    private async Task StartProcessingAsync()
    {
        if (_isProcessing || _isPromptingStart)
            return;

        ClearInputFocus();
        var settings = CollectSettingsFromUi();
        if (string.IsNullOrWhiteSpace(settings.LastInputDir) || !Directory.Exists(settings.LastInputDir))
        {
            _isPromptingStart = true;
            try
            {
                var err = new ContentDialog
                {
                    Title = _loc.Get("Dlg_SelectDirTitle"),
                    Content = _loc.Get("Dlg_SelectDirMsg"),
                    CloseButtonText = _loc.Get("Dlg_OkBtn"),
                    XamlRoot = Content.XamlRoot,
                    RequestedTheme = GetRequestedTheme(),
                };
                await err.ShowAsync();
            }
            finally
            {
                _isPromptingStart = false;
            }
            return;
        }

        string outDir = Path.Combine(settings.LastInputDir, "output");
        bool overwrite = false;
        if (Directory.Exists(outDir))
        {
            _isPromptingStart = true;
            try
            {
                var confirm = new ContentDialog
                {
                    Title = _loc.Get("Dlg_OverwriteTitle"),
                    Content = _loc.Format("Dlg_OverwriteMsg", outDir),
                    PrimaryButtonText = _loc.Get("Dlg_OverwriteBtn"),
                    CloseButtonText = _loc.Get("Dlg_CancelBtn"),
                    DefaultButton = ContentDialogButton.Close,
                    XamlRoot = Content.XamlRoot,
                    RequestedTheme = GetRequestedTheme(),
                };
                if (await confirm.ShowAsync() != ContentDialogResult.Primary)
                    return;
                overwrite = true;
            }
            finally
            {
                _isPromptingStart = false;
            }
        }

        _cts = new CancellationTokenSource();
        SetUiRunning(true);

        var progress = new Progress<ProgressUpdate>(p =>
        {
            if (p.TotalOutputs > 0)
            {
                MainProgressBar.Maximum = p.TotalOutputs;
                MainProgressBar.Value = p.CompletedOutputs;
            }
            else
            {
                MainProgressBar.Maximum = Math.Max(1, p.Total);
                MainProgressBar.Value = p.Completed;
            }
            _lastProgress = p;
            _statusKind = StatusKind.Progress;
            RenderProgressStatus();
        });

        try
        {
            // Run native encoding in an isolated hidden worker process so clicking Stop aborts immediately (<50 ms)
            // and removes unfinished temp files without waiting for x265/libaom/libjxl to finish the frame.
            using var workerEngine = new OutOfProcessCodecEngine();
            var processor = new BatchProcessor(workerEngine);
            var summary = await processor.RunAsync(settings.LastInputDir, settings, overwrite, progress, _cts.Token);
            _lastSummary = summary;
            _statusKind = StatusKind.Completed;
            RenderProgressStatus();

            // If the user left the Stop confirmation dialog open when processing finished, dismiss it cleanly first
            if (_activeStopConfirmDialog is not null)
            {
                var pendingConfirm = _stopConfirmTask;
                try { _activeStopConfirmDialog.Hide(); } catch { }
                if (pendingConfirm is not null)
                {
                    try { await pendingConfirm; } catch { }
                }
            }

            await SummaryDialog.ShowAsync(summary, Content.XamlRoot, _loc, GetRequestedTheme());
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
            SetUiRunning(false);
        }
    }

    private void SetUiRunning(bool running)
    {
        _isProcessing = running;
        if (running)
        {
            ProcessActionButton.Content = _loc.Get("Btn_Stop");
            if (RootGrid.Resources.TryGetValue("StopButtonStyle", out object? stopRes) && stopRes is Style stopStyle)
                ProcessActionButton.Style = stopStyle;
            ProcessActionButton.IsEnabled = true;
        }
        else
        {
            ProcessActionButton.Content = _loc.Get("Btn_Process");
            if (Application.Current.Resources.TryGetValue("AccentButtonStyle", out object? accentRes) && accentRes is Style accentStyle)
                ProcessActionButton.Style = accentStyle;
            ProcessActionButton.IsEnabled = _engine.IsAvailable();
        }

        BrowseButton.IsEnabled = !running;
        RefreshDirButton.IsEnabled = !running;
        SaveSettingsButton.IsEnabled = !running;
        LoadSettingsButton.IsEnabled = !running;
        if (running)
        {
            MainProgressBar.Value = 0;
            _statusKind = StatusKind.Starting;
            RenderProgressStatus();
        }
    }
}
