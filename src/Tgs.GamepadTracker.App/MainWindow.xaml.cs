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
    private ControllerSkinRenderer? _dashboardSkin;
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
        _dashboardSkin = ControllerSkinRenderer.Create(DashboardSkinCanvas, theme);
        ThemeDetails.Text = $"{theme}: {_dashboardSkin.Description}";
        PreviewSubtitle.Text = $"{theme} skin • live controller inputs are highlighted when pressed.";
    }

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
            _dashboardSkin?.UpdateInput(null);
            if (_overlay?.IsVisible == true) _overlay.UpdateInput(null);
            return;
        }

        DeviceNameText.Text = state.DisplayName;
        DeviceInfoText.Text = $"Provider: {_devices.FirstOrDefault(d => d.DeviceId == state.DeviceId)?.Provider ?? "Controller"}\nLive input stream active";
        _dashboardSkin?.UpdateInput(state);

        var active = new List<string>();
        var faceLabels = _settings.Theme is "PlayStation" or "DualSense"
            ? ("×", "○", "□", "△")
            : ("A", "B", "X", "Y");
        foreach (var item in new[] {
            (GamepadButtons.A, faceLabels.Item1), (GamepadButtons.B, faceLabels.Item2), (GamepadButtons.X, faceLabels.Item3), (GamepadButtons.Y, faceLabels.Item4),
            (GamepadButtons.LeftShoulder, "LB"), (GamepadButtons.RightShoulder, "RB"),
            (GamepadButtons.Start, "START"), (GamepadButtons.Back, "BACK"),
            (GamepadButtons.DPadUp, "UP"), (GamepadButtons.DPadDown, "DOWN"),
            (GamepadButtons.DPadLeft, "LEFT"), (GamepadButtons.DPadRight, "RIGHT")
        })
            if (state.Buttons.HasFlag(item.Item1)) active.Add(item.Item2);

        ButtonValue.Text = active.Count == 0 ? "RELEASED" : string.Join("  ", active);
        LeftStickValue.Text = $"X {state.LeftStick.X:+0.00;-0.00;0.00}  Y {state.LeftStick.Y:+0.00;-0.00;0.00}";
        RightStickValue.Text = $"X {state.RightStick.X:+0.00;-0.00;0.00}  Y {state.RightStick.Y:+0.00;-0.00;0.00}";
        TriggerValue.Text = $"LT {state.LeftTrigger:P0}  RT {state.RightTrigger:P0}";
        InputStatusText.Text = $"INPUT: LIVE  •  {state.DisplayName}";
        if (_overlay?.IsVisible == true) _overlay.UpdateInput(state);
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
