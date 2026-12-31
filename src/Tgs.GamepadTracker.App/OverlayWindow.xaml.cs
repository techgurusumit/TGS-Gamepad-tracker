using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Tgs.GamepadTracker.Services;

namespace Tgs.GamepadTracker;

public partial class OverlayWindow : Window
{
    private readonly TrackerSettings _settings;
    private ControllerSkinRenderer? _skinRenderer;
    private ControllerInputState? _lastInput;

    public OverlayWindow(TrackerSettings settings)
    {
        _settings = settings;
        InitializeComponent();

        AllowsTransparency = settings.TransparentBackground;
        WindowStyle = settings.TransparentBackground || settings.Borderless
            ? WindowStyle.None
            : WindowStyle.SingleBorderWindow;
        ResizeMode = ResizeMode.CanResize;
        Topmost = settings.AlwaysOnTop;
        Width = Math.Clamp(settings.OverlayWidth, 620, 1600);
        Height = Math.Clamp(settings.OverlayHeight, 430, 1000);
        Left = settings.OverlayLeft;
        Top = settings.OverlayTop;
        Opacity = Math.Clamp(settings.OverlayOpacity, 0.15, 1);

        var background = ParseColor(settings.BackgroundColor, Color.FromRgb(16, 19, 24));
        Background = settings.TransparentBackground ? Brushes.Transparent : new SolidColorBrush(background);
        OverlayFrame.Background = settings.TransparentBackground ? Brushes.Transparent : new SolidColorBrush(background);
        OverlayFrame.BorderBrush = settings.Borderless ? Brushes.Transparent : new SolidColorBrush(Color.FromArgb(210, 130, 145, 165));
        OverlayFrame.BorderThickness = settings.Borderless ? new Thickness(0) : new Thickness(1);

        ApplyTheme(settings.Theme);
    }

    public void ApplyTheme(string theme)
    {
        _settings.Theme = theme;
        ThemeLabel.Text = $"{theme} controller skin • Live input";
        _skinRenderer = ControllerSkinRenderer.Create(SkinCanvas, theme);
        _skinRenderer.UpdateInput(_lastInput);
    }

    public void UpdateInput(ControllerInputState? input)
    {
        _lastInput = input;
        _skinRenderer?.UpdateInput(input);

        if (input is null)
        {
            DeviceStatus.Text = "WAITING FOR CONTROLLER";
            InputSummary.Text = "L1 —  L2 0%  L3 —     R3 —  R1 —  R2 0%";
            DpadSummary.Text = "D-PAD —";
            return;
        }

        DeviceStatus.Text = input.DisplayName;
        var buttons = input.Buttons;
        var dpad = new List<string>();
        if (buttons.HasFlag(GamepadButtons.DPadUp)) dpad.Add("UP");
        if (buttons.HasFlag(GamepadButtons.DPadDown)) dpad.Add("DOWN");
        if (buttons.HasFlag(GamepadButtons.DPadLeft)) dpad.Add("LEFT");
        if (buttons.HasFlag(GamepadButtons.DPadRight)) dpad.Add("RIGHT");
        DpadSummary.Text = dpad.Count == 0 ? "D-PAD —" : $"D-PAD {string.Join(" + ", dpad)}";
        InputSummary.Text =
            $"L1 {(buttons.HasFlag(GamepadButtons.LeftShoulder) ? "●" : "—")}  L2 {input.LeftTrigger:P0}  " +
            $"L3 {(buttons.HasFlag(GamepadButtons.LeftThumb) ? "●" : "—")}     " +
            $"R3 {(buttons.HasFlag(GamepadButtons.RightThumb) ? "●" : "—")}  " +
            $"R1 {(buttons.HasFlag(GamepadButtons.RightShoulder) ? "●" : "—")}  R2 {input.RightTrigger:P0}";
    }

    private static Color ParseColor(string value, Color fallback)
    {
        try { return (Color)ColorConverter.ConvertFromString(value); }
        catch { return fallback; }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch (InvalidOperationException) { }
        }
    }

    private void ResizeGrip_DragDelta(object sender, DragDeltaEventArgs e)
    {
        Width = Math.Clamp(Width + e.HorizontalChange, MinWidth, 1600);
        Height = Math.Clamp(Height + e.VerticalChange, MinHeight, 1000);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}