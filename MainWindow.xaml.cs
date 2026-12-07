using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AntiAFK;

public partial class MainWindow : Window
{
    private const int HOTKEY_ID = 0x2026;
    private AppConfig _config = new();
    private readonly KeepAliveEngine _engine = new();
    private readonly Dictionary<string, TextBox> _customHexBoxes = new();
    private readonly Dictionary<string, Border> _customSwatches = new();
    private HwndSource? _hwndSource;
    private bool _isInitializing = true;
    private int _lastExecCount = 0;

    private bool IsZh => _config.Language == "zh";

    public MainWindow()
    {
        InitializeComponent();

        _config = AppConfig.Load();
        _engine.IsZh = IsZh;

        BuildCustomColorRows();
        ApplyConfigToControls();
        ApplyLanguageTexts();
        ThemeEngine.ApplyTheme(Application.Current.Resources, _config.ThemeMode, _config.CustomColors);

        _engine.OnLog += msg => Dispatcher.Invoke(() => AppendLog(msg));
        _engine.OnTick += (rem, _, count) => Dispatcher.Invoke(() => UpdateTelemetry(rem, count));
        _engine.OnStopped += () => Dispatcher.Invoke(OnEngineStopped);

        SourceInitialized += (_, _) =>
        {
            var helper = new WindowInteropHelper(this);
            _hwndSource = HwndSource.FromHwnd(helper.Handle);
            _hwndSource?.AddHook(WndProc);
            RegisterGlobalHotkey(logSuccess: true);
        };

        Closing += (_, _) =>
        {
            SaveCurrentConfig();
            UnregisterGlobalHotkey();
            _engine.Stop();
        };

        RefreshWindows(_config.OnlyRoblox);
        UpdateModeInputStates();
        SetStatusLed(running: false);
        _isInitializing = false;
    }

    // ==================== 無邊框視窗拖曳與 Mac 三色按鈕 ====================
    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
            ToggleMaximize();
        else if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void MinimizeBtn_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeBtn_Click(object sender, RoutedEventArgs e) => ToggleMaximize();

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

    // ==================== 頂部小型 Tab 切換與滑順進入動畫 ====================
    private void TabRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (ViewHub == null || ViewConfig == null || ViewLogs == null || ViewSettings == null)
            return;

        UIElement? targetView = null;
        if (TabHub.IsChecked == true) targetView = ViewHub;
        else if (TabConfig.IsChecked == true) targetView = ViewConfig;
        else if (TabLogs.IsChecked == true) targetView = ViewLogs;
        else if (TabSettings.IsChecked == true) targetView = ViewSettings;

        ViewHub.Visibility = targetView == ViewHub ? Visibility.Visible : Visibility.Collapsed;
        ViewConfig.Visibility = targetView == ViewConfig ? Visibility.Visible : Visibility.Collapsed;
        ViewLogs.Visibility = targetView == ViewLogs ? Visibility.Visible : Visibility.Collapsed;
        ViewSettings.Visibility = targetView == ViewSettings ? Visibility.Visible : Visibility.Collapsed;

        if (targetView != null)
            AnimateViewEntrance(targetView);
    }

    private static void AnimateViewEntrance(UIElement view)
    {
        view.Opacity = 0;
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(210))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        view.BeginAnimation(OpacityProperty, fade);

        if (view.RenderTransform is TranslateTransform tt)
        {
            var slide = new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            tt.BeginAnimation(TranslateTransform.YProperty, slide);
        }
    }

    // ==================== 視窗枚舉與鎖定 ====================
    private void RefreshWindows(bool onlyRoblox)
    {
        var items = NativeWin32.ListVisibleWindows(onlyRoblox ? "Roblox" : "");
        WindowCombo.ItemsSource = items;
        WindowCombo.DisplayMemberPath = nameof(WindowEntry.DisplayLabel);

        if (items.Count > 0)
        {
            WindowCombo.SelectedIndex = 0;
        }
        else
        {
            TargetResText.Text = IsZh ? "未鎖定" : "No Target";
        }
    }

    private void RefreshWindows_Click(object sender, RoutedEventArgs e) =>
        RefreshWindows(OnlyRobloxCheck.IsChecked == true);

    private void OnlyRobloxCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        SaveCurrentConfig();
        RefreshWindows(OnlyRobloxCheck.IsChecked == true);
    }

    private void WindowCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (WindowCombo.SelectedItem is not WindowEntry entry || !NativeWin32.IsWindow(entry.Hwnd))
        {
            TargetResText.Text = IsZh ? "無效" : "Invalid";
            return;
        }

        var size = NativeWin32.GetClientSize(entry.Hwnd);
        TargetResText.Text = size != null
            ? $"{size.Value.Width}×{size.Value.Height}"
            : (IsZh ? "已最小化" : "Minimized");
    }

    // ==================== 滑桿與動態島輸入聯動 ====================
    private void IntervalSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isInitializing || IntervalIslandBox == null) return;
        IntervalIslandBox.Text = ((int)Math.Round(e.NewValue)).ToString();
        SaveCurrentConfig();
    }

    private void JitterSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isInitializing || JitterIslandBox == null) return;
        JitterIslandBox.Text = ((int)Math.Round(e.NewValue)).ToString();
        SaveCurrentConfig();
    }

    private void IslandBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Keyboard.ClearFocus();
            FocusManager.SetFocusedElement(this, this);
        }
    }

    private void IntervalIslandBox_Commit(object sender, RoutedEventArgs e)
    {
        int parsed = ParseNonNegativeInt(IntervalIslandBox.Text, 900);
        IntervalIslandBox.Text = parsed.ToString();
        _isInitializing = true;
        IntervalSlider.Value = Math.Min(1200, parsed);
        _isInitializing = false;
        SaveCurrentConfig();
    }

    private void JitterIslandBox_Commit(object sender, RoutedEventArgs e)
    {
        int parsed = Math.Clamp(ParseNonNegativeInt(JitterIslandBox.Text, 0), 0, 60);
        JitterIslandBox.Text = parsed.ToString();
        _isInitializing = true;
        JitterSlider.Value = parsed;
        _isInitializing = false;
        SaveCurrentConfig();
    }

    private static int ParseNonNegativeInt(string? raw, int fallback)
    {
        if (double.TryParse(raw?.Trim(), out double d))
            return Math.Max(0, (int)Math.Round(d));
        return fallback;
    }

    // ==================== 模式與參數聯動 ====================
    private void DispatchMode_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || ActionClickRadio == null) return;
        if (DispatchFgClickRadio.IsChecked == true)
            ActionClickRadio.IsChecked = true;
        UpdateModeInputStates();
        SaveCurrentConfig();
    }

    private void ActionMode_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || DispatchFgClickRadio == null) return;
        if (DispatchFgClickRadio.IsChecked == true && ActionClickRadio.IsChecked != true)
        {
            ActionClickRadio.IsChecked = true;
            return;
        }
        UpdateModeInputStates();
        SaveCurrentConfig();
    }

    private void UpdateModeInputStates()
    {
        if (DispatchFgClickRadio == null) return;
        bool isFgClick = DispatchFgClickRadio.IsChecked == true;
        bool isClickMode = isFgClick || ActionClickRadio.IsChecked == true;

        MinimizeAfterCheck.IsEnabled = !isFgClick;
        KeyCombo.IsEnabled = !isClickMode;
        HoldMsBox.IsEnabled = !isClickMode;

        XRatioBox.IsEnabled = isClickMode;
        YRatioBox.IsEnabled = isClickMode;
        PickPointBtn.IsEnabled = isClickMode;
    }

    private void ConfigControl_Changed(object sender, EventArgs e)
    {
        if (_isInitializing) return;
        SaveCurrentConfig();
    }

    // ==================== 選取點擊座標 ====================
    private void PickPointBtn_Click(object sender, RoutedEventArgs e)
    {
        if (WindowCombo.SelectedItem is not WindowEntry entry || !NativeWin32.IsWindow(entry.Hwnd))
        {
            MessageBox.Show(this,
                IsZh ? "請先選擇一個有效的目標視窗。" : "Please select a valid target window first.",
                IsZh ? "提示" : "Notice",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        NativeWin32.FocusWindowReliably(entry.Hwnd);
        System.Threading.Thread.Sleep(120);

        var rect = NativeWin32.GetClientScreenRect(entry.Hwnd);
        if (rect == null)
        {
            MessageBox.Show(this,
                IsZh ? "無法取得目標視窗畫面範圍（請確認未最小化）。" : "Cannot get target window bounds (ensure it is not minimized).",
                IsZh ? "提示" : "Notice",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        double curX = double.TryParse(XRatioBox.Text, out double rx) ? Math.Clamp(rx, 0.05, 0.95) : 0.5;
        double curY = double.TryParse(YRatioBox.Text, out double ry) ? Math.Clamp(ry, 0.05, 0.95) : 0.5;

        var picker = new PointPickerWindow(curX, curY, IsZh)
        {
            Left = rect.Value.Left,
            Top = rect.Value.Top,
            Width = rect.Value.Width,
            Height = rect.Value.Height
        };

        if (picker.ShowDialog() == true)
        {
            XRatioBox.Text = picker.SelectedXRatio.ToString("F3", CultureInfo.InvariantCulture);
            YRatioBox.Text = picker.SelectedYRatio.ToString("F3", CultureInfo.InvariantCulture);
            SaveCurrentConfig();
            AppendLog(IsZh
                ? $"已選取位置：({picker.SelectedXRatio:F3}, {picker.SelectedYRatio:F3})"
                : $"Point picked: ({picker.SelectedXRatio:F3}, {picker.SelectedYRatio:F3})");
        }
        Activate();
    }

    // ==================== 全域停止快捷鍵 ====================
    private void HotkeyControl_Changed(object sender, EventArgs e)
    {
        if (_isInitializing) return;
        SaveCurrentConfig();
        RegisterGlobalHotkey(logSuccess: false);
    }

    private void ApplyHotkeyBtn_Click(object sender, RoutedEventArgs e)
    {
        SaveCurrentConfig();
        RegisterGlobalHotkey(logSuccess: true);
    }

    private void RegisterGlobalHotkey(bool logSuccess)
    {
        if (_hwndSource == null) return;
        UnregisterGlobalHotkey();

        uint modMask = NativeWin32.MOD_NOREPEAT;
        var modNames = new List<string>();
        if (ModCtrlCheck.IsChecked == true) { modMask |= NativeWin32.MOD_CONTROL; modNames.Add("Ctrl"); }
        if (ModShiftCheck.IsChecked == true) { modMask |= NativeWin32.MOD_SHIFT; modNames.Add("Shift"); }
        if (ModAltCheck.IsChecked == true) { modMask |= NativeWin32.MOD_ALT; modNames.Add("Alt"); }

        if (modNames.Count == 0)
        {
            _isInitializing = true;
            ModCtrlCheck.IsChecked = true;
            _isInitializing = false;
            modMask |= NativeWin32.MOD_CONTROL;
            modNames.Add("Ctrl");
        }

        string keyText = (HotkeyCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "F8";
        uint vk = keyText switch
        {
            "F6" => 0x75, "F7" => 0x76, "F8" => 0x77, "F9" => 0x78,
            "F10" => 0x79, "F11" => 0x7A, "F12" => 0x7B,
            "Q" => 0x51, "X" => 0x58, "Z" => 0x5A,
            _ => 0x77
        };

        string label = string.Join("+", modNames.Append(keyText));
        HotkeyHintText.Text = label;

        bool ok = NativeWin32.RegisterHotKey(_hwndSource.Handle, HOTKEY_ID, modMask, vk);
        if (!ok)
            AppendLog(IsZh ? $"快捷鍵 [{label}] 註冊失敗。" : $"Failed to register hotkey [{label}].");
        else if (logSuccess)
            AppendLog(IsZh ? $"停止快捷鍵已啟用：[{label}]" : $"Stop hotkey bound: [{label}]");
    }

    private void UnregisterGlobalHotkey()
    {
        if (_hwndSource != null)
            NativeWin32.UnregisterHotKey(_hwndSource.Handle, HOTKEY_ID);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeWin32.WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
        {
            if (_engine.IsRunning)
                StopExecution();
            handled = true;
        }
        return IntPtr.Zero;
    }

    // ==================== 執行與頂部小狀態燈控制（停止綠燈常亮 / 執行紅燈慢速漸變閃爍） ====================
    private (IntPtr hwnd, int interval, int jitter, string dispatchMode, string actionMode, string keyName, double xRatio, double yRatio, int holdMs, bool minimizeAfter) ParseParameters()
    {
        if (WindowCombo.SelectedItem is not WindowEntry entry || !NativeWin32.IsWindow(entry.Hwnd))
            throw new InvalidOperationException(IsZh ? "請先選擇有效的目標視窗。" : "Please select a valid target window.");

        int interval = ParseNonNegativeInt(IntervalIslandBox.Text, 900);
        int jitter = Math.Clamp(ParseNonNegativeInt(JitterIslandBox.Text, 0), 0, 60);

        if (!int.TryParse(HoldMsBox.Text.Trim(), out int holdMs) || holdMs < 20 || holdMs > 2000)
            throw new InvalidOperationException(IsZh ? "按住時間請設在 20~2000 ms。" : "Hold time must be between 20 and 2000 ms.");

        if (!double.TryParse(XRatioBox.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double xRatio) ||
            !double.TryParse(YRatioBox.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double yRatio) ||
            xRatio < 0.05 || xRatio > 0.95 || yRatio < 0.05 || yRatio > 0.95)
        {
            throw new InvalidOperationException(IsZh ? "X / Y 比例需介於 0.05 ~ 0.95。" : "X / Y ratio must be between 0.05 and 0.95.");
        }

        string dispatchMode = DispatchFgClickRadio.IsChecked == true ? "fg_click" : "brief_fg";
        bool minimizeAfter = dispatchMode != "fg_click" && MinimizeAfterCheck.IsChecked == true;
        string actionMode = (dispatchMode == "fg_click" || ActionClickRadio.IsChecked == true) ? "click" : "key";
        string keyName = (KeyCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Space";

        return (entry.Hwnd, interval, jitter, dispatchMode, actionMode, keyName, xRatio, yRatio, holdMs, minimizeAfter);
    }

    private void StartBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var p = ParseParameters();
            SaveCurrentConfig();

            StartBtn.IsEnabled = false;
            StopBtn.IsEnabled = true;
            _lastExecCount = 0;
            UpdateExecCountLabel(0);
            SetStatusLed(running: true);

            _engine.Start(p.hwnd, p.interval, p.jitter, p.dispatchMode, p.actionMode, p.keyName, p.xRatio, p.yRatio, p.holdMs, p.minimizeAfter);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, IsZh ? "錯誤" : "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void StopBtn_Click(object sender, RoutedEventArgs e) => StopExecution();

    private void StopExecution()
    {
        _engine.Stop();
        HeroStateLabel.Text = IsZh ? "正在停止" : "STOPPING";
    }

    private void TestBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var p = ParseParameters();
            _engine.ExecuteTestOnce(p.hwnd, p.dispatchMode, p.actionMode, p.keyName, p.xRatio, p.yRatio, p.holdMs, p.minimizeAfter);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, IsZh ? "錯誤" : "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void UpdateTelemetry(int remainingSec, int execCount)
    {
        _lastExecCount = execCount;
        if (_engine.IsRunning && remainingSec > 0)
        {
            int mins = remainingSec / 60;
            int secs = remainingSec % 60;
            CountdownText.Text = $"{mins:D2} : {secs:D2}";
        }
        else if (_engine.IsRunning)
        {
            CountdownText.Text = "00 : 00";
        }
        else
        {
            CountdownText.Text = "-- : --";
        }
        UpdateExecCountLabel(execCount);
    }

    private void UpdateExecCountLabel(int count)
    {
        ExecCountText.Text = IsZh ? $"{count} 次" : $"{count} pulses";
    }

    private void OnEngineStopped()
    {
        StartBtn.IsEnabled = true;
        StopBtn.IsEnabled = false;
        CountdownText.Text = "-- : --";
        SetStatusLed(running: false);
    }

    private void SetStatusLed(bool running)
    {
        var pulseSb = (Storyboard)FindResource("RedPulseStoryboard");
        if (running)
        {
            // 執行中：頂部小狀態燈變紅並慢速呼吸漸變閃爍
            TopStatusLed.Fill = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
            CenterHaloRing.Stroke = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
            HeroStateLabel.Text = IsZh ? "執行中" : "RUNNING";
            HeroStateLabel.Foreground = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
            pulseSb.Begin(this, true);
        }
        else
        {
            // 停止時：頂部小狀態燈為綠燈常亮
            pulseSb.Stop(this);
            TopStatusLed.Opacity = 1.0;
            TopStatusLed.Fill = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81));
            CenterHaloRing.Opacity = 0.45;
            CenterHaloRing.Stroke = (Brush)Application.Current.Resources["BorderFocusBrush"];
            HeroStateLabel.Text = IsZh ? "待機中" : "STANDBY";
            HeroStateLabel.Foreground = (Brush)Application.Current.Resources["TextSecondaryBrush"];
        }
    }

    private void AppendLog(string message)
    {
        string ts = DateTime.Now.ToString("HH:mm:ss");
        LogTextBox.AppendText($"[{ts}] {message}{Environment.NewLine}");
        LogScrollViewer?.ScrollToEnd();
    }

    private void ClearLogBtn_Click(object sender, RoutedEventArgs e) => LogTextBox.Clear();

    // ==================== 多國語言切換（預設英文 / 繁體中文） ====================
    private void LanguageRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _config.Language = LangZhRadio.IsChecked == true ? "zh" : "en";
        _engine.IsZh = IsZh;

        ApplyLanguageTexts();
        BuildCustomColorRows();
        SaveCurrentConfig();
    }

    private void ApplyLanguageTexts()
    {
        if (IsZh)
        {
            AppTitleText.Text = "防閒置";
            TabHub.Content = "主控";
            TabConfig.Content = "動作";
            TabLogs.Content = "日誌";
            TabSettings.Content = "設定";

            RefreshBtn.Content = "重新整理";
            StartBtn.Content = "▶  開始";
            StopBtn.Content = "■  停止";
            TestBtn.Content = "測試一次";
            HeroStateLabel.Text = _engine.IsRunning ? "執行中" : "待機中";

            TimingSectionTitle.Text = "週期與隨機波動";
            IntervalLabel.Text = "間隔時間";
            JitterLabel.Text = "隨機波動";
            SecUnitLabel.Text = "秒";
            JitterUnitLabel.Text = "±秒";

            ActionSectionTitle.Text = "輸入模擬設定";
            MinimizeAfterCheck.Content = "發送後最小化遊戲視窗";
            DispatchBriefRadio.Content = "瞬切模擬";
            DispatchFgClickRadio.Content = "純點擊";
            ActionKeyRadio.Content = "按鍵";
            ActionClickRadio.Content = "點擊";
            PickPointBtn.Content = "選點";

            HotkeySectionTitle.Text = "停止快捷鍵";
            ApplyHotkeyBtn.Content = "套用";
            SaveStatusText.Text = "已自動儲存";

            ConsoleHeaderText.Text = "活動日誌";
            ClearLogBtn.Content = "清空";

            LanguageTitleText.Text = "介面語言";
            ThemeTitleText.Text = "色彩主題";
            ThemeDarkRadio.Content = "深色（黑白灰預設）";
            ThemeLightRadio.Content = "淺色（黑白灰）";
            ThemeCustomRadio.Content = "自訂色碼";
            CustomColorsTitleText.Text = "自訂主題色碼";
            ResetColorsBtn.Content = "重設預設";
        }
        else
        {
            AppTitleText.Text = "Anti-AFK";
            TabHub.Content = "Hub";
            TabConfig.Content = "Action";
            TabLogs.Content = "Console";
            TabSettings.Content = "Settings";

            RefreshBtn.Content = "Refresh";
            StartBtn.Content = "▶  Start";
            StopBtn.Content = "■  Stop";
            TestBtn.Content = "Test Pulse";
            HeroStateLabel.Text = _engine.IsRunning ? "RUNNING" : "STANDBY";

            TimingSectionTitle.Text = "TIMING & JITTER";
            IntervalLabel.Text = "Interval";
            JitterLabel.Text = "Jitter";
            SecUnitLabel.Text = "s";
            JitterUnitLabel.Text = "±s";

            ActionSectionTitle.Text = "INPUT SIMULATION";
            MinimizeAfterCheck.Content = "Minimize after pulse";
            DispatchBriefRadio.Content = "Pulse Focus";
            DispatchFgClickRadio.Content = "Direct Click";
            ActionKeyRadio.Content = "Key";
            ActionClickRadio.Content = "Click";
            PickPointBtn.Content = "Pick";

            HotkeySectionTitle.Text = "STOP HOTKEY";
            ApplyHotkeyBtn.Content = "Bind";
            SaveStatusText.Text = "Saved";

            ConsoleHeaderText.Text = "ACTIVITY LOG";
            ClearLogBtn.Content = "Clear";

            LanguageTitleText.Text = "LANGUAGE";
            ThemeTitleText.Text = "THEME MODE";
            ThemeDarkRadio.Content = "Dark (Default)";
            ThemeLightRadio.Content = "Light";
            ThemeCustomRadio.Content = "Custom";
            CustomColorsTitleText.Text = "CUSTOM HEX PALETTE";
            ResetColorsBtn.Content = "Reset";
        }

        UpdateExecCountLabel(_lastExecCount);
    }

    // ==================== 主題設定頁面 ====================
    private void BuildCustomColorRows()
    {
        var fields = IsZh
            ? new (string Key, string Label)[]
            {
                ("Primary", "主要強調色"),
                ("Secondary", "次要強調色"),
                ("Accent", "點綴亮色"),
                ("BgRoot", "視窗主背景"),
                ("BgCard", "卡片背景色"),
                ("TextPrimary", "主要文字色")
            }
            : new (string Key, string Label)[]
            {
                ("Primary", "Primary Accent"),
                ("Secondary", "Secondary Surface"),
                ("Accent", "Highlight Tint"),
                ("BgRoot", "Window Background"),
                ("BgCard", "Card Background"),
                ("TextPrimary", "Primary Text")
            };

        CustomColorRowsPanel.Children.Clear();
        foreach (var (key, label) in fields)
        {
            string hex = _config.CustomColors.GetValueOrDefault(key, "#FAFAFA");

            var row = new Border
            {
                Background = (Brush)Application.Current.Resources["BgInputBrush"],
                BorderBrush = (Brush)Application.Current.Resources["BorderSubtleBrush"],
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 6)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var lbl = new TextBlock
            {
                Text = label,
                Foreground = (Brush)Application.Current.Resources["TextPrimaryBrush"],
                FontFamily = new FontFamily("Segoe UI, Microsoft JhengHei UI"),
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(lbl, 0);

            var swatch = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(ThemeEngine.ParseColor(hex)),
                BorderBrush = (Brush)Application.Current.Resources["BorderFocusBrush"],
                BorderThickness = new Thickness(1),
                Margin = new Thickness(8, 0, 8, 0)
            };
            Grid.SetColumn(swatch, 1);

            var box = new TextBox
            {
                Text = hex,
                Width = 84,
                Height = 26,
                TextAlignment = TextAlignment.Center,
                Style = (Style)Application.Current.Resources["ModernTextBox"]
            };
            Grid.SetColumn(box, 2);

            var btn = new Button
            {
                Content = IsZh ? "套用" : "Apply",
                Style = (Style)Application.Current.Resources["SecondaryPillButton"],
                Padding = new Thickness(10, 3, 10, 3),
                Margin = new Thickness(6, 0, 0, 0)
            };
            btn.Click += (_, _) => ApplySingleCustomHex(key);
            Grid.SetColumn(btn, 3);

            box.KeyDown += (_, e) => { if (e.Key == Key.Enter) ApplySingleCustomHex(key); };
            box.LostFocus += (_, _) => ApplySingleCustomHex(key);

            grid.Children.Add(lbl);
            grid.Children.Add(swatch);
            grid.Children.Add(box);
            grid.Children.Add(btn);
            row.Child = grid;

            CustomColorRowsPanel.Children.Add(row);
            _customHexBoxes[key] = box;
            _customSwatches[key] = swatch;
        }
    }

    private void ApplySingleCustomHex(string key)
    {
        if (!_customHexBoxes.TryGetValue(key, out var box)) return;
        string current = _config.CustomColors.GetValueOrDefault(key, "#FAFAFA");
        string normalized = ThemeEngine.NormalizeHex(box.Text, current);
        box.Text = normalized;
        _config.CustomColors[key] = normalized;
        if (_customSwatches.TryGetValue(key, out var swatch))
            swatch.Background = new SolidColorBrush(ThemeEngine.ParseColor(normalized));

        _config.ThemeMode = "custom";
        _isInitializing = true;
        ThemeCustomRadio.IsChecked = true;
        _isInitializing = false;

        ThemeEngine.ApplyTheme(Application.Current.Resources, _config.ThemeMode, _config.CustomColors);
        BuildCustomColorRows();
        SaveCurrentConfig();
    }

    private void ThemeModeRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        if (ThemeDarkRadio.IsChecked == true) _config.ThemeMode = "dark";
        else if (ThemeLightRadio.IsChecked == true) _config.ThemeMode = "light";
        else if (ThemeCustomRadio.IsChecked == true) _config.ThemeMode = "custom";

        ThemeEngine.ApplyTheme(Application.Current.Resources, _config.ThemeMode, _config.CustomColors);
        BuildCustomColorRows();
        SaveCurrentConfig();
    }

    private void ResetThemeColors_Click(object sender, RoutedEventArgs e)
    {
        _config.CustomColors = ThemeEngine.CreateDefaultCustomColors();
        _config.ThemeMode = "dark";
        _isInitializing = true;
        ThemeDarkRadio.IsChecked = true;
        _isInitializing = false;

        ThemeEngine.ApplyTheme(Application.Current.Resources, _config.ThemeMode, _config.CustomColors);
        BuildCustomColorRows();
        SaveCurrentConfig();
    }

    // ==================== 設定讀取與自動儲存 ====================
    private void ApplyConfigToControls()
    {
        if (_config.Language == "zh") LangZhRadio.IsChecked = true;
        else LangEnRadio.IsChecked = true;

        OnlyRobloxCheck.IsChecked = _config.OnlyRoblox;
        MinimizeAfterCheck.IsChecked = _config.MinimizeAfter;

        IntervalIslandBox.Text = _config.IntervalSec.ToString();
        IntervalSlider.Value = Math.Min(1200, _config.IntervalSec);

        JitterIslandBox.Text = _config.JitterSec.ToString();
        JitterSlider.Value = _config.JitterSec;

        if (_config.DispatchMode == "fg_click")
            DispatchFgClickRadio.IsChecked = true;
        else
            DispatchBriefRadio.IsChecked = true;

        if (_config.DispatchMode == "fg_click" || _config.ActionMode == "click")
            ActionClickRadio.IsChecked = true;
        else
            ActionKeyRadio.IsChecked = true;

        foreach (ComboBoxItem item in KeyCombo.Items)
        {
            if (item.Content?.ToString() == _config.KeyName)
            {
                KeyCombo.SelectedItem = item;
                break;
            }
        }

        HoldMsBox.Text = _config.HoldMs.ToString();
        XRatioBox.Text = _config.XRatio.ToString("0.###", CultureInfo.InvariantCulture);
        YRatioBox.Text = _config.YRatio.ToString("0.###", CultureInfo.InvariantCulture);

        ModCtrlCheck.IsChecked = _config.HotkeyModifiers.Contains("Ctrl");
        ModShiftCheck.IsChecked = _config.HotkeyModifiers.Contains("Shift");
        ModAltCheck.IsChecked = _config.HotkeyModifiers.Contains("Alt");

        foreach (ComboBoxItem item in HotkeyCombo.Items)
        {
            if (item.Content?.ToString() == _config.HotkeyKey)
            {
                HotkeyCombo.SelectedItem = item;
                break;
            }
        }

        if (_config.ThemeMode == "light") ThemeLightRadio.IsChecked = true;
        else if (_config.ThemeMode == "custom") ThemeCustomRadio.IsChecked = true;
        else ThemeDarkRadio.IsChecked = true;
    }

    private void SaveCurrentConfig()
    {
        if (_isInitializing) return;

        var mods = new List<string>();
        if (ModCtrlCheck.IsChecked == true) mods.Add("Ctrl");
        if (ModShiftCheck.IsChecked == true) mods.Add("Shift");
        if (ModAltCheck.IsChecked == true) mods.Add("Alt");

        _config.Language = LangZhRadio.IsChecked == true ? "zh" : "en";
        _config.OnlyRoblox = OnlyRobloxCheck.IsChecked == true;
        _config.DispatchMode = DispatchFgClickRadio.IsChecked == true ? "fg_click" : "brief_fg";
        _config.MinimizeAfter = MinimizeAfterCheck.IsChecked == true;
        _config.IntervalSec = ParseNonNegativeInt(IntervalIslandBox.Text, 900);
        _config.JitterSec = Math.Clamp(ParseNonNegativeInt(JitterIslandBox.Text, 0), 0, 60);
        _config.ActionMode = ActionClickRadio.IsChecked == true ? "click" : "key";
        _config.KeyName = (KeyCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Space";
        _config.HoldMs = int.TryParse(HoldMsBox.Text, out int h) ? h : 80;
        _config.XRatio = double.TryParse(XRatioBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double xr) ? xr : 0.5;
        _config.YRatio = double.TryParse(YRatioBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double yr) ? yr : 0.5;
        _config.HotkeyModifiers = mods;
        _config.HotkeyKey = (HotkeyCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "F8";

        _config.Save();
        SaveStatusText.Text = IsZh ? $"已儲存 {DateTime.Now:HH:mm:ss}" : $"Saved {DateTime.Now:HH:mm:ss}";
    }
}
