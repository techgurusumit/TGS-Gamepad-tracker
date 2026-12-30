using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Tgs.GamepadTracker.Services;

namespace Tgs.GamepadTracker;

public partial class OverlayWindow : Window
{
    private readonly TrackerSettings _settings;

    public OverlayWindow(TrackerSettings settings)
    {
        _settings = settings;
        InitializeComponent();

        AllowsTransparency = settings.TransparentBackground;
        WindowStyle = settings.TransparentBackground || settings.Borderless
            ? System.Windows.WindowStyle.None
            : System.Windows.WindowStyle.SingleBorderWindow;
        ResizeMode = ResizeMode.CanResize;
        Topmost = settings.AlwaysOnTop;
        Width = Math.Clamp(settings.OverlayWidth, 420, 1600);
        Height = Math.Clamp(settings.OverlayHeight, 260, 1000);
        Left = settings.OverlayLeft;
        Top = settings.OverlayTop;
        Opacity = Math.Clamp(settings.OverlayOpacity, 0.15, 1);

        var bg = ParseColor(settings.BackgroundColor, Color.FromRgb(16, 19, 24));
        Background = settings.TransparentBackground ? Brushes.Transparent : new SolidColorBrush(bg);
        var alpha = settings.TransparentBackground ? (byte)205 : (byte)255;
        OverlayFrame.Background = new SolidColorBrush(Color.FromArgb(alpha, bg.R, bg.G, bg.B));

        ApplyTheme(settings.Theme);
    }

    public void ApplyTheme(string theme)
    {
        var p = GetPalette(theme);
        ThemeLabel.Text = $"{theme} skin • Live controller input";
        OverlayFrame.BorderBrush = Brush(p.Outline);
        FaceLabelA.Text = p.LabelA; FaceLabelB.Text = p.LabelB;
        FaceLabelX.Text = p.LabelX; FaceLabelY.Text = p.LabelY;
        FaceA.Background = Brush(p.A); FaceB.Background = Brush(p.B);
        FaceX.Background = Brush(p.X); FaceY.Background = Brush(p.Y);
        LeftStickDot.Fill = Brush(p.Outline);
        RightStickDot.Fill = Brush(p.Outline);
    }

    public void UpdateInput(ControllerInputState? input)
    {
        if (input is null)
        {
            DeviceStatus.Text = "WAITING FOR CONTROLLER";
            ButtonStatus.Text = "BUTTONS: —";
            TriggerText.Text = "LT 0%   RT 0%";
            LeftStickText.Text = "X 0.00  Y 0.00";
            RightStickText.Text = "X 0.00  Y 0.00";
            DpadText.Text = "D-PAD: —";
            var p0 = GetPalette(_settings.Theme);
            SetFace(FaceA, false, p0.A); SetFace(FaceB, false, p0.B);
            SetFace(FaceX, false, p0.X); SetFace(FaceY, false, p0.Y);
            MoveStick(LeftStickDot, 0, 0); MoveStick(RightStickDot, 0, 0);
            return;
        }

        DeviceStatus.Text = input.DisplayName;
        LeftStickText.Text = $"X {input.LeftStick.X:+0.00;-0.00;0.00}  Y {input.LeftStick.Y:+0.00;-0.00;0.00}";
        RightStickText.Text = $"X {input.RightStick.X:+0.00;-0.00;0.00}  Y {input.RightStick.Y:+0.00;-0.00;0.00}";
        TriggerText.Text = $"LT {input.LeftTrigger:P0}   RT {input.RightTrigger:P0}";
        MoveStick(LeftStickDot, input.LeftStick.X, input.LeftStick.Y);
        MoveStick(RightStickDot, input.RightStick.X, input.RightStick.Y);

        var p = GetPalette(_settings.Theme);
        var a = input.Buttons.HasFlag(GamepadButtons.A);
        var b = input.Buttons.HasFlag(GamepadButtons.B);
        var x = input.Buttons.HasFlag(GamepadButtons.X);
        var y = input.Buttons.HasFlag(GamepadButtons.Y);
        SetFace(FaceA, a, p.A); SetFace(FaceB, b, p.B);
        SetFace(FaceX, x, p.X); SetFace(FaceY, y, p.Y);

        var active = new List<string>();
        if (a) active.Add(p.LabelA);
        if (b) active.Add(p.LabelB);
        if (x) active.Add(p.LabelX);
        if (y) active.Add(p.LabelY);
        if (input.Buttons.HasFlag(GamepadButtons.LeftShoulder)) active.Add("LB");
        if (input.Buttons.HasFlag(GamepadButtons.RightShoulder)) active.Add("RB");
        if (input.Buttons.HasFlag(GamepadButtons.Start)) active.Add("START");
        if (input.Buttons.HasFlag(GamepadButtons.Back)) active.Add("BACK");
        ButtonStatus.Text = active.Count == 0 ? "BUTTONS: —" : $"BUTTONS: {string.Join("  ", active)}";

        var dpad = new List<string>();
        if (input.Buttons.HasFlag(GamepadButtons.DPadUp)) dpad.Add("UP");
        if (input.Buttons.HasFlag(GamepadButtons.DPadDown)) dpad.Add("DOWN");
        if (input.Buttons.HasFlag(GamepadButtons.DPadLeft)) dpad.Add("LEFT");
        if (input.Buttons.HasFlag(GamepadButtons.DPadRight)) dpad.Add("RIGHT");
        DpadText.Text = dpad.Count == 0 ? "D-PAD: —" : $"D-PAD: {string.Join(" + ", dpad)}";
    }

    private static void MoveStick(Ellipse dot, double x, double y)
    {
        Canvas.SetLeft(dot, 43 + Math.Clamp(x, -1, 1) * 30);
        Canvas.SetTop(dot, 43 - Math.Clamp(y, -1, 1) * 30);
    }

    private static void SetFace(Border border, bool pressed, string normal)
    {
        border.Background = Brush(pressed ? "#FFFFFF" : normal);
        border.BorderBrush = pressed ? Brush("#A3FF12") : Brushes.Transparent;
        border.BorderThickness = pressed ? new Thickness(3) : new Thickness(0);
    }

    private static (string Outline, string A, string B, string X, string Y,
        string LabelA, string LabelB, string LabelX, string LabelY) GetPalette(string theme) =>
        theme switch
        {
            "Xbox" => ("#55C878", "#22A447", "#E65A68", "#478CE6", "#E4C34B", "A", "B", "X", "Y"),
            "PlayStation" or "DualSense" => ("#7194D5", "#E95C72", "#55B9EC", "#8D79D8", "#E5A8C5", "×", "○", "□", "△"),
            "Cosmic Byte" => ("#8E71D8", "#A3FF12", "#F35F75", "#4E9DFF", "#F2C14E", "A", "B", "X", "Y"),
            "EvoFox" => ("#E59A45", "#ECA83D", "#E85F67", "#55A0E8", "#7CCB91", "A", "B", "X", "Y"),
            "Minimal" => ("#B8C0CC", "#D5D9DF", "#D5D9DF", "#D5D9DF", "#D5D9DF", "A", "B", "X", "Y"),
            _ => ("#A3FF12", "#F2C14E", "#F35F75", "#4E9DFF", "#A3FF12", "A", "B", "X", "Y")
        };

    private static Color ParseColor(string value, Color fallback)
    {
        try { return (Color)ColorConverter.ConvertFromString(value); }
        catch { return fallback; }
    }

    private static SolidColorBrush Brush(string value) =>
        new((Color)ColorConverter.ConvertFromString(value));

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
