using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Tgs.GamepadTracker.Services;

namespace Tgs.GamepadTracker;

public partial class MainWindow : Window
{
    private static readonly string[] ThemeNames =
        ["Xbox White", "Xbox Black", "PlayStation", "Xbox 360", "Monster", "TGS Neon", "TGS Custom", "DualSense", "Cosmic Byte", "EvoFox", "Minimal"];

    private readonly ObservableCollection<ControllerDevice> _devices = [];
    private readonly ConcurrentDictionary<string, ControllerInputState> _latestInputs = new(StringComparer.OrdinalIgnoreCase);
    private readonly SettingsService _settingsService = new();
    private readonly XInputControllerProvider _xinput = new();
    private readonly DirectInputControllerProvider _directInput = new();
    private readonly ControllerService _controllerService;
    private readonly CancellationTokenSource _shutdown = new();
    private readonly System.Windows.Threading.DispatcherTimer _scanTimer = new() { Interval = TimeSpan.FromSeconds(2) };

    private TrackerSettings _settings = new();
    private OverlayWindow? _overlay;
    private bool _scanInProgress;
    private bool _syncingControls;
    private bool _trackingStarted;

    public MainWindow()
    {
        InitializeComponent();
        _controllerService = new ControllerService([_xinput, _directInput]);
        ControllerSelector.ItemsSource = _devices;
        DevicesList.ItemsSource = _devices;
        QuickThemeSelector.ItemsSource = ThemeNames;
        ThemeTabChoice.ItemsSource = ThemeNames;
        DisplayModeChoice.ItemsSource = new[] { "All Controllers", "Selected Controller" };
        _scanTimer.Tick += async (_, _) => await ScanDevicesAsync();
        OverlayOpacitySlider.ValueChanged += (_, e) =>
        {
            if (OpacityValueText is not null) OpacityValueText.Text = $"{e.NewValue:P0}";
        };
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _settings = await _settingsService.LoadAsync(_shutdown.Token);
        LoadSettingsIntoControls();
        ApplyTheme(_settings.Theme);
        await ScanDevicesAsync();
        StartInputReader();
        _scanTimer.Start();
    }

    private void LoadSettingsIntoControls()
    {
        _syncingControls = true;
        try
        {
            QuickThemeSelector.SelectedItem = _settings.Theme;
            ThemeTabChoice.SelectedItem = _settings.Theme;
            OverlayTopmostCheck.IsChecked = _settings.AlwaysOnTop;
            OverlayBorderlessCheck.IsChecked = _settings.Borderless;
            OverlayTransparentCheck.IsChecked = _settings.TransparentBackground;
            OverlayOpacitySlider.Value = Math.Clamp(_settings.OverlayOpacity, 0.15, 1);
            BackgroundHexBox.Text = _settings.BackgroundColor;
            OverlayWidthBox.Text = Math.Clamp(_settings.OverlayWidth, 420, 1600).ToString("0");
            OverlayHeightBox.Text = Math.Clamp(_settings.OverlayHeight, 260, 1000).ToString("0");
            DisplayModeChoice.SelectedItem = _settings.DisplayMode == "Selected" ? "Selected Controller" : "All Controllers";
            DashboardTopmostCheck.IsChecked = Topmost;
        }
        finally { _syncingControls = false; }
    }

    private void StartInputReader()
    {
        if (_trackingStarted) return;
        _trackingStarted = true;
        _ = Task.Run(async () =>
        {
            try
            {
                await foreach (var input in _controllerService.ReadAllAsync(_shutdown.Token))
                {
                    _latestInputs[input.DeviceId] = input;
                    await Dispatcher.InvokeAsync(RefreshLivePreview);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                await Dispatcher.InvokeAsync(() => InputStatusText.Text = $"INPUT ERROR: {ex.Message}");
            }
        }, _shutdown.Token);
    }

    private async Task ScanDevicesAsync()
    {
        if (_scanInProgress || _shutdown.IsCancellationRequested) return;
        _scanInProgress = true;
        try
        {
            var found = await _controllerService.DiscoverAllAsync(_shutdown.Token);
            var ids = found.Select(d => d.DeviceId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var old in _devices.Where(d => !ids.Contains(d.DeviceId)).ToArray())
            {
                _devices.Remove(old);
                _latestInputs.TryRemove(old.DeviceId, out _);
            }
            foreach (var device in found)
                if (!_devices.Any(d => d.DeviceId.Equals(device.DeviceId, StringComparison.OrdinalIgnoreCase)))
                    _devices.Add(device);

            DeviceCountText.Text = $"{_devices.Count} device(s) detected";
            ConnectionStatus.Text = _devices.Count == 0 ? "●  NO CONTROLLER CONNECTED" : $"●  {_devices.Count} CONTROLLER(S) CONNECTED";
            ScanInfoText.Text = $"Last scan: {DateTime.Now:T}  •  Auto scan every 2 seconds";

            if (ControllerSelector.SelectedItem is null && _devices.Count > 0)
                ControllerSelector.SelectedItem = _devices.FirstOrDefault(d => d.DeviceId == _settings.SelectedDeviceId) ?? _devices[0];

            if (_devices.Count == 0)
            {
                DeviceNameText.Text = "Waiting for device";
                DeviceInfoText.Text = "No supported controller found. Try USB, Bluetooth, or the controller's XInput / DInput mode.";
                InputStatusText.Text = "INPUT: WAITING FOR CONTROLLER";
            }
            RefreshLivePreview();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ScanInfoText.Text = $"Scan failed: {ex.Message}"; }
        finally { _scanInProgress = false; }
    }

    private void Rescan_Click(object sender, RoutedEventArgs e) => _ = ScanDevicesAsync();

    private void ControllerSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingControls) return;
        if (ControllerSelector.SelectedItem is ControllerDevice device)
        {
            _settings.SelectedDeviceId = device.DeviceId;
            DeviceNameText.Text = device.DisplayName;
            DeviceInfoText.Text = $"Provider: {device.Provider}\nID: {device.DeviceId}";
            RefreshLivePreview();
            _ = SaveSettingsAsync();
        }
    }

    private void DevicesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DevicesList.SelectedItem is ControllerDevice device)
            ControllerSelector.SelectedItem = _devices.FirstOrDefault(d => d.DeviceId == device.DeviceId);
    }

    private void DisplayMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _syncingControls) return;
        _settings.DisplayMode = DisplayModeChoice.SelectedItem as string == "Selected Controller" ? "Selected" : "All";
        RefreshLivePreview();
        _ = SaveSettingsAsync();
    }

    private void Theme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingControls || !IsLoaded) return;
        var theme = (sender as ComboBox)?.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(theme)) return;
        _settings.Theme = theme;
        _syncingControls = true;
        try
        {
            if (!ReferenceEquals(sender, QuickThemeSelector)) QuickThemeSelector.SelectedItem = theme;
            if (!ReferenceEquals(sender, ThemeTabChoice)) ThemeTabChoice.SelectedItem = theme;
        }
        finally { _syncingControls = false; }
        ApplyTheme(theme);
        _overlay?.ApplyTheme(theme);
        _ = SaveSettingsAsync();
    }

    private void ApplyTheme(string theme)
    {
        var p = GetPalette(theme);
        ControllerShell.Fill = Brush(p.Body);
        ControllerShell.Stroke = Brush(p.Outline);
        FaceLabelA.Text = p.LabelA; FaceLabelB.Text = p.LabelB;
        FaceLabelX.Text = p.LabelX; FaceLabelY.Text = p.LabelY;
        FaceButtonA.Background = Brush(p.A); FaceButtonB.Background = Brush(p.B);
        FaceButtonX.Background = Brush(p.X); FaceButtonY.Background = Brush(p.Y);
        ThemeDetails.Text = $"{theme}: {p.Description}";
        PreviewSubtitle.Text = $"{theme} skin • live controller inputs are highlighted when pressed.";
    }

    private static (string Body, string Outline, string A, string B, string X, string Y,
        string LabelA, string LabelB, string LabelX, string LabelY, string Description) GetPalette(string theme) =>
        theme switch
        {
            "Xbox" or "Xbox White" => ("#F0F2F5", "#343C47", "#22A447", "#E65A68", "#478CE6", "#E4C34B", "A", "B", "X", "Y", "Xbox white controller skin with ABXY legends."),
            "Xbox Black" => ("#12151A", "#7D8896", "#24A148", "#E65A68", "#478CE6", "#E4C34B", "A", "B", "X", "Y", "Xbox black controller skin with ABXY legends."),
            "Xbox 360" => ("#20252D", "#8994A2", "#22A447", "#E65A68", "#478CE6", "#E4C34B", "A", "B", "X", "Y", "Xbox 360 controller theme with its own classic button legends."),
            "Monster" => ("#17191F", "#D4474E", "#E34D5B", "#292D35", "#A3FF12", "#F35F75", "#4E9DFF", "#F2C14E", "A", "B", "X", "Y", "Monster black and red controller theme."),
            "PlayStation" => ("#242E48", "#7194D5", "#E95C72", "#55B9EC", "#8D79D8", "#E5A8C5", "×", "○", "□", "△", "PlayStation blue shell with Cross, Circle, Square and Triangle labels."),
            "DualSense" => ("#30343D", "#DCE4EE", "#E95C72", "#55B9EC", "#8D79D8", "#E5A8C5", "×", "○", "□", "△", "DualSense white-and-black look with PlayStation legends."),
            "Cosmic Byte" => ("#252A38", "#8E71D8", "#A3FF12", "#F35F75", "#4E9DFF", "#F2C14E", "A", "B", "X", "Y", "Purple Cosmic Byte inspired shell and bright button highlights."),
            "EvoFox" => ("#292B30", "#E59A45", "#ECA83D", "#E85F67", "#55A0E8", "#7CCB91", "A", "B", "X", "Y", "EvoFox inspired graphite shell with orange trim."),
            "TGS Custom" => ("#11151A", "#E34D5B", "#A3FF12", "#F35F75", "#4E9DFF", "#F2C14E", "A", "B", "X", "Y", "TGS custom controller skin with red and neon accents."),
            "Minimal" => ("#25282C", "#B8C0CC", "#D5D9DF", "#D5D9DF", "#D5D9DF", "#D5D9DF", "A", "B", "X", "Y", "Low-contrast monochrome controller skin."),
            _ => ("#303B49", "#A3FF12", "#F2C14E", "#F35F75", "#4E9DFF", "#A3FF12", "A", "B", "X", "Y", "TGS neon shell with lime accent and bright face buttons.")
        };

    private static SolidColorBrush Brush(string value) => new((Color)ColorConverter.ConvertFromString(value));

    private void RefreshLivePreview()
    {
        if (!IsLoaded) return;
        var selected = ControllerSelector.SelectedItem as ControllerDevice;
        ControllerInputState? state = null;
        if (DisplayModeChoice.SelectedItem as string == "Selected Controller")
        {
            if (selected is not null) _latestInputs.TryGetValue(selected.DeviceId, out state);
        }
        else
        {
            state = _latestInputs.Values.OrderByDescending(x => x.CapturedAt).FirstOrDefault();
        }

        if (state is null)
        {
            InputStatusText.Text = "INPUT: WAITING";
            ButtonValue.Text = "RELEASED";
            LeftStickValue.Text = "X 0.00  Y 0.00";
            RightStickValue.Text = "X 0.00  Y 0.00";
            TriggerValue.Text = "LT 0%  RT 0%";
            var p0 = GetPalette(_settings.Theme);
            SetFaceButton(FaceButtonA, false, p0.A);
            SetFaceButton(FaceButtonB, false, p0.B);
            SetFaceButton(FaceButtonX, false, p0.X);
            SetFaceButton(FaceButtonY, false, p0.Y);
            Canvas.SetLeft(LeftStickDot, 197); Canvas.SetTop(LeftStickDot, 224);
            Canvas.SetLeft(RightStickDot, 447); Canvas.SetTop(RightStickDot, 224);
            if (_overlay?.IsVisible == true) _overlay.UpdateInput(null);
            return;
        }

        DeviceNameText.Text = state.DisplayName;
        DeviceInfoText.Text = $"Provider: {_devices.FirstOrDefault(d => d.DeviceId == state.DeviceId)?.Provider ?? "Controller"}\nLive input stream active";
        var p = GetPalette(_settings.Theme);
        SetFaceButton(FaceButtonA, state.Buttons.HasFlag(GamepadButtons.A), p.A);
        SetFaceButton(FaceButtonB, state.Buttons.HasFlag(GamepadButtons.B), p.B);
        SetFaceButton(FaceButtonX, state.Buttons.HasFlag(GamepadButtons.X), p.X);
        SetFaceButton(FaceButtonY, state.Buttons.HasFlag(GamepadButtons.Y), p.Y);

        var active = new List<string>();
        foreach (var item in new[] {
            (GamepadButtons.A, p.LabelA), (GamepadButtons.B, p.LabelB), (GamepadButtons.X, p.LabelX), (GamepadButtons.Y, p.LabelY),
            (GamepadButtons.LeftShoulder, "LB"), (GamepadButtons.RightShoulder, "RB"),
            (GamepadButtons.Start, "START"), (GamepadButtons.Back, "BACK"),
            (GamepadButtons.DPadUp, "UP"), (GamepadButtons.DPadDown, "DOWN"),
            (GamepadButtons.DPadLeft, "LEFT"), (GamepadButtons.DPadRight, "RIGHT")
        })
            if (state.Buttons.HasFlag(item.Item1)) active.Add(item.Item2);

        ButtonValue.Text = active.Count == 0 ? "RELEASED" : string.Join("  ", active);
        LeftStickValue.Text = $"X {state.LeftStick.X:+0.00;-0.00;0.00}  Y {state.LeftStick.Y:+0.00;-0.00;0.00}";
        RightStickValue.Text = $"X {state.RightStick.X:+0.00;-0.00;0.00}  Y {state.RightStick.Y:+0.00;-0.00;0.00}";
        Canvas.SetLeft(LeftStickDot, 197 + Math.Clamp(state.LeftStick.X, -1, 1) * 30);
        Canvas.SetTop(LeftStickDot, 224 - Math.Clamp(state.LeftStick.Y, -1, 1) * 30);
        Canvas.SetLeft(RightStickDot, 447 + Math.Clamp(state.RightStick.X, -1, 1) * 30);
        Canvas.SetTop(RightStickDot, 224 - Math.Clamp(state.RightStick.Y, -1, 1) * 30);
        TriggerValue.Text = $"LT {state.LeftTrigger:P0}  RT {state.RightTrigger:P0}";
        InputStatusText.Text = $"INPUT: LIVE  •  {state.DisplayName}";
        if (_overlay?.IsVisible == true) _overlay.UpdateInput(state);
    }

    private static void SetFaceButton(Border button, bool pressed, string normalColor)
    {
        button.Background = Brush(pressed ? "#FFFFFF" : normalColor);
        button.BorderBrush = pressed ? Brush("#A3FF12") : Brushes.Transparent;
        button.BorderThickness = pressed ? new Thickness(3) : new Thickness(0);
        button.Opacity = pressed ? 1 : 0.9;
    }

    private async void ApplySettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _settings.AlwaysOnTop = OverlayTopmostCheck.IsChecked == true;
            _settings.Borderless = OverlayBorderlessCheck.IsChecked == true;
            _settings.TransparentBackground = OverlayTransparentCheck.IsChecked == true;
            _settings.OverlayOpacity = OverlayOpacitySlider.Value;
            _settings.BackgroundColor = BackgroundHexBox.Text.Trim();
            _settings.OverlayWidth = ParseDimension(OverlayWidthBox.Text, 760, 420, 1600);
            _settings.OverlayHeight = ParseDimension(OverlayHeightBox.Text, 430, 260, 1000);
            _settings.DisplayMode = DisplayModeChoice.SelectedItem as string == "Selected Controller" ? "Selected" : "All";
            if (_settings.TransparentBackground && !_settings.Borderless)
            {
                _settings.Borderless = true;
                OverlayBorderlessCheck.IsChecked = true;
            }
            _ = ColorConverter.ConvertFromString(_settings.BackgroundColor);
            await SaveSettingsAsync();

            var wasOpen = _overlay?.IsVisible == true;
            if (wasOpen) _overlay?.Close();
            _overlay = null;
            if (wasOpen) OpenOverlay_Click(sender, e);
            RefreshLivePreview();
            MessageBox.Show("Overlay settings saved.", "TGS Gamepad Tracker", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Please check the overlay settings.\n{ex.Message}", "Invalid settings", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static double ParseDimension(string text, double fallback, double min, double max) =>
        double.TryParse(text, out var value) ? Math.Clamp(value, min, max) : fallback;

    private async void ResetSettings_Click(object sender, RoutedEventArgs e)
    {
        _settings = new TrackerSettings();
        LoadSettingsIntoControls();
        ApplyTheme(_settings.Theme);
        await SaveSettingsAsync();
        if (_overlay?.IsVisible == true) { _overlay.Close(); _overlay = null; }
    }

    private void DashboardTopmost_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _syncingControls) return;
        Topmost = DashboardTopmostCheck.IsChecked == true;
    }

    private void OpenOverlay_Click(object sender, RoutedEventArgs e)
    {
        if (_overlay?.IsVisible == true) { _overlay.Activate(); return; }
        _overlay = new OverlayWindow(_settings);
        _overlay.Closed += (_, _) => _overlay = null;
        _overlay.Show();
        RefreshLivePreview();
    }

    private async Task SaveSettingsAsync()
    {
        try { await _settingsService.SaveAsync(_settings, _shutdown.Token); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ScanInfoText.Text = $"Settings save failed: {ex.Message}"; }
    }

    private async void MainWindow_Closed(object? sender, EventArgs e)
    {
        _scanTimer.Stop();
        _shutdown.Cancel();
        try { if (_overlay?.IsVisible == true) _overlay.Close(); } catch { }
        await SaveSettingsAsync();
        await _directInput.DisposeAsync();
        await _xinput.DisposeAsync();
        _shutdown.Dispose();
    }
}
