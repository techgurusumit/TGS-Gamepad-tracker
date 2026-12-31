using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Tgs.GamepadTracker.Services;

namespace Tgs.GamepadTracker;

public partial class OverlayWindow : Window
{
    private readonly TrackerSettings _settings;
    private readonly Dictionary<string, (Border Border, TextBlock Text)> _indicators = new(StringComparer.OrdinalIgnoreCase);
    private Ellipse? _leftStickDot;
    private Ellipse? _rightStickDot;
    private double _leftStickCenterX = 305;
    private double _leftStickCenterY = 292;
    private double _rightStickCenterX = 540;
    private double _rightStickCenterY = 292;
    private ControllerInputState? _lastInput;

    private sealed record SkinPalette(
        string Shell, string Outline, string Accent, string Secondary,
        string A, string B, string X, string Y,
        string LabelA, string LabelB, string LabelX, string LabelY,
        bool IsPlayStation, string Description);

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
        Width = Math.Clamp(settings.OverlayWidth, 620, 1600);
        Height = Math.Clamp(settings.OverlayHeight, 430, 1000);
        Left = settings.OverlayLeft;
        Top = settings.OverlayTop;
        Opacity = Math.Clamp(settings.OverlayOpacity, 0.15, 1);

        var background = ParseColor(settings.BackgroundColor, Color.FromRgb(16, 19, 24));
        Background = settings.TransparentBackground ? Brushes.Transparent : new SolidColorBrush(background);
        OverlayFrame.Background = settings.TransparentBackground
            ? Brushes.Transparent
            : new SolidColorBrush(background);
        OverlayFrame.BorderBrush = settings.Borderless
            ? Brushes.Transparent
            : new SolidColorBrush(Color.FromArgb(210, 130, 145, 165));
        OverlayFrame.BorderThickness = settings.Borderless ? new Thickness(0) : new Thickness(1);

        ApplyTheme(settings.Theme);
    }

    public void ApplyTheme(string theme)
    {
        _settings.Theme = theme;
        var palette = GetPalette(theme);
        ThemeLabel.Text = $"{theme} controller skin  •  Live input";
        BuildControllerSkin(palette);
        UpdateInput(_lastInput);
    }

    private void BuildControllerSkin(SkinPalette p)
    {
        SkinCanvas.Children.Clear();
        _indicators.Clear();
        _leftStickDot = null;
        _rightStickDot = null;

        // Full controller body silhouette — the geometry/layout changes for PlayStation-style skins.
        var xboxBody = "M 160,205 C 122,145 70,145 48,224 L 10,355 C -3,414 42,448 94,421 L 196,355 C 264,399 636,399 704,355 L 806,421 C 858,448 903,414 890,355 L 852,224 C 830,145 778,145 740,205 C 650,145 250,145 160,205 Z";
        var psBody = "M 160,205 C 144,155 188,136 258,160 L 350,194 L 550,194 L 642,160 C 712,136 756,155 740,205 L 794,352 C 813,409 764,447 716,413 L 620,345 C 550,372 350,372 280,345 L 184,413 C 136,447 87,409 106,352 Z";
        var shell = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(p.IsPlayStation ? psBody : xboxBody),
            Fill = Brush(p.Shell),
            Stroke = Brush(p.Outline),
            StrokeThickness = 8,
            StrokeLineJoin = PenLineJoin.Round
        };
        SkinCanvas.Children.Add(shell);

        // Grip panels, shoulder rails and center plate.
        AddRoundedPanel(100, 275, 105, 126, p.Secondary, p.Outline, 28, 0.45);
        AddRoundedPanel(695, 275, 105, 126, p.Secondary, p.Outline, 28, 0.45);

        if (p.IsPlayStation)
        {
            AddRoundedPanel(350, 180, 200, 72, "#252A33", p.Outline, 15, 0.95);
            AddText("TOUCH PAD", 400, 205, 100, 18, "#DDE4ED", 10, true);
            AddCircle("PS", 450, 286, 25, "#101318", p.Outline, "#FFFFFF", 12);
        }
        else
        {
            AddRoundedPanel(365, 185, 170, 72, "#161B22", p.Outline, 30, 0.95);
            AddCircle("TGS", 450, 220, 26, p.Accent, p.Outline, "#101318", 11);
            AddText("GAMEPAD TRACKER", 395, 258, 110, 16, "#DDE4ED", 9, true);
        }

        // L2 / L1 and R1 / R2 are separate physical inputs and always have their own live indicators.
        AddIndicator("L2", "L2 0%", 112, 74, 132, 38, p);
        AddIndicator("L1", "L1", 180, 121, 92, 34, p);
        AddIndicator("R1", "R1", 628, 121, 92, 34, p);
        AddIndicator("R2", "R2 0%", 656, 74, 132, 38, p);

        // D-pad: four independently rendered directions, not one generic D-PAD badge.
        var dpadX = p.IsPlayStation ? 188d : 182d;
        var dpadY = p.IsPlayStation ? 264d : 266d;
        AddIndicator("DPAD_UP", "▲", dpadX + 31, dpadY - 2, 30, 30, p);
        AddIndicator("DPAD_DOWN", "▼", dpadX + 31, dpadY + 62, 30, 30, p);
        AddIndicator("DPAD_LEFT", "◀", dpadX - 2, dpadY + 31, 30, 30, p);
        AddIndicator("DPAD_RIGHT", "▶", dpadX + 64, dpadY + 31, 30, 30, p);

        // Analog stick rings with movable centers.
        var leftCenter = p.IsPlayStation ? (345d, 345d) : (305d, 292d);
        var rightCenter = p.IsPlayStation ? (555d, 345d) : (540d, 292d);
        _leftStickCenterX = leftCenter.Item1; _leftStickCenterY = leftCenter.Item2;
        _rightStickCenterX = rightCenter.Item1; _rightStickCenterY = rightCenter.Item2;
        AddStick("LEFT STICK", leftCenter.Item1, leftCenter.Item2, "L3", "L3", p, out _leftStickDot);
        AddStick("RIGHT STICK", rightCenter.Item1, rightCenter.Item2, "R3", "R3", p, out _rightStickDot);

        // Face buttons use platform legends but keep the same normalized XInput positions.
        var faceY = p.IsPlayStation ? 266d : 248d;
        var faceX = 690d;
        AddFaceButton("Y", p.LabelY, faceX, faceY - 47, p.Y, p);
        AddFaceButton("B", p.LabelB, faceX + 47, faceY, p.B, p);
        AddFaceButton("X", p.LabelX, faceX - 47, faceY, p.X, p);
        AddFaceButton("A", p.LabelA, faceX, faceY + 47, p.A, p);

        AddIndicator("L3", "L3", leftCenter.Item1 - 34, leftCenter.Item2 + 62, 68, 27, p);
        AddIndicator("R3", "R3", rightCenter.Item1 - 34, rightCenter.Item2 + 62, 68, 27, p);
        AddIndicator("VIEW", p.IsPlayStation ? "SHARE" : "VIEW", 365, 315, 76, 30, p);
        AddIndicator("START", p.IsPlayStation ? "OPTIONS" : "MENU", 459, 315, 76, 30, p);

        AddText(p.Description, 265, 442, 370, 20, "#AAB4C0", 10, false);
    }

    private void AddStick(string title, double centerX, double centerY, string key, string label,
        SkinPalette p, out Ellipse dot)
    {
        var ring = new Ellipse
        {
            Width = 92, Height = 92,
            Fill = Brush("#151A21"),
            Stroke = Brush("#7E8A99"),
            StrokeThickness = 5,
            Opacity = 0.98
        };
        Canvas.SetLeft(ring, centerX - 46);
        Canvas.SetTop(ring, centerY - 46);
        SkinCanvas.Children.Add(ring);

        dot = new Ellipse
        {
            Width = 30, Height = 30,
            Fill = Brush(p.Accent),
            Stroke = Brush("#E4EAF2"),
            StrokeThickness = 1.5
        };
        Canvas.SetLeft(dot, centerX - 15);
        Canvas.SetTop(dot, centerY - 15);
        SkinCanvas.Children.Add(dot);

        AddText(title, centerX - 65, centerY - 68, 130, 15, p.Accent, 10, true);
    }

    private void AddFaceButton(string key, string label, double centerX, double centerY,
        string color, SkinPalette p)
    {
        var border = new Border
        {
            Width = 48, Height = 48,
            CornerRadius = new CornerRadius(24),
            Background = Brush(color),
            BorderBrush = Brush("#19202A"),
            BorderThickness = new Thickness(3),
            Child = new TextBlock
            {
                Text = label,
                Foreground = Brush(p.IsPlayStation ? "#FFFFFF" : "#11151B"),
                FontSize = label.Length > 1 ? 15 : 20,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center
            }
        };
        Canvas.SetLeft(border, centerX - 24);
        Canvas.SetTop(border, centerY - 24);
        SkinCanvas.Children.Add(border);
        _indicators[key] = (border, (TextBlock)border.Child);
    }

    private void AddIndicator(string key, string label, double x, double y,
        double width, double height, SkinPalette p)
    {
        var text = new TextBlock
        {
            Text = label,
            Foreground = Brush("#F5F7FA"),
            FontWeight = FontWeights.Bold,
            FontSize = height <= 30 ? 10 : 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };
        var border = new Border
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(height / 2),
            Background = Brush("#303946"),
            BorderBrush = Brush(p.Outline),
            BorderThickness = new Thickness(1.5),
            Child = text,
            Opacity = 0.95
        };
        Canvas.SetLeft(border, x);
        Canvas.SetTop(border, y);
        SkinCanvas.Children.Add(border);
        _indicators[key] = (border, text);
    }

    private void AddRoundedPanel(double x, double y, double width, double height,
        string fill, string outline, double radius, double opacity)
    {
        var panel = new Border
        {
            Width = width,
            Height = height,
            Background = Brush(fill),
            BorderBrush = Brush(outline),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(radius),
            Opacity = opacity
        };
        Canvas.SetLeft(panel, x);
        Canvas.SetTop(panel, y);
        SkinCanvas.Children.Add(panel);
    }

    private void AddCircle(string label, double centerX, double centerY, double size,
        string fill, string outline, string foreground, double fontSize)
    {
        var circle = new Border
        {
            Width = size * 2,
            Height = size * 2,
            CornerRadius = new CornerRadius(size),
            Background = Brush(fill),
            BorderBrush = Brush(outline),
            BorderThickness = new Thickness(2),
            Child = new TextBlock
            {
                Text = label,
                Foreground = Brush(foreground),
                FontSize = fontSize,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        Canvas.SetLeft(circle, centerX - size);
        Canvas.SetTop(circle, centerY - size);
        SkinCanvas.Children.Add(circle);
    }

    private void AddText(string value, double x, double y, double width,
        double height, string color, double fontSize, bool bold)
    {
        var text = new TextBlock
        {
            Text = value,
            Width = width,
            Height = height,
            Foreground = Brush(color),
            FontSize = fontSize,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Canvas.SetLeft(text, x);
        Canvas.SetTop(text, y);
        SkinCanvas.Children.Add(text);
    }

    public void UpdateInput(ControllerInputState? input)
    {
        _lastInput = input;
        if (input is null)
        {
            DeviceStatus.Text = "WAITING FOR CONTROLLER";
            InputSummary.Text = "L1 —  L2 0%  L3 —     R3 —  R1 —  R2 0%";
            DpadSummary.Text = "D-PAD —";
            SetIndicator("L1", false); SetIndicator("R1", false);
            SetIndicator("L3", false); SetIndicator("R3", false);
            SetIndicator("VIEW", false); SetIndicator("START", false);
            SetIndicator("DPAD_UP", false); SetIndicator("DPAD_DOWN", false);
            SetIndicator("DPAD_LEFT", false); SetIndicator("DPAD_RIGHT", false);
            SetTrigger("L2", 0); SetTrigger("R2", 0);
            SetFace("A", false); SetFace("B", false); SetFace("X", false); SetFace("Y", false);
            MoveStick(_leftStickDot, 0, 0, true);
            MoveStick(_rightStickDot, 0, 0, false);
            return;
        }

        DeviceStatus.Text = input.DisplayName;
        var l1 = input.Buttons.HasFlag(GamepadButtons.LeftShoulder);
        var r1 = input.Buttons.HasFlag(GamepadButtons.RightShoulder);
        var l3 = input.Buttons.HasFlag(GamepadButtons.LeftThumb);
        var r3 = input.Buttons.HasFlag(GamepadButtons.RightThumb);
        var view = input.Buttons.HasFlag(GamepadButtons.Back);
        var start = input.Buttons.HasFlag(GamepadButtons.Start);
        SetIndicator("L1", l1); SetIndicator("R1", r1);
        SetIndicator("L3", l3); SetIndicator("R3", r3);
        SetIndicator("VIEW", view); SetIndicator("START", start);
        SetTrigger("L2", input.LeftTrigger);
        SetTrigger("R2", input.RightTrigger);

        var a = input.Buttons.HasFlag(GamepadButtons.A);
        var b = input.Buttons.HasFlag(GamepadButtons.B);
        var x = input.Buttons.HasFlag(GamepadButtons.X);
        var y = input.Buttons.HasFlag(GamepadButtons.Y);
        SetFace("A", a); SetFace("B", b); SetFace("X", x); SetFace("Y", y);

        var up = input.Buttons.HasFlag(GamepadButtons.DPadUp);
        var down = input.Buttons.HasFlag(GamepadButtons.DPadDown);
        var left = input.Buttons.HasFlag(GamepadButtons.DPadLeft);
        var right = input.Buttons.HasFlag(GamepadButtons.DPadRight);
        var dpad = new List<string>();
        if (up) dpad.Add("UP");
        if (down) dpad.Add("DOWN");
        if (left) dpad.Add("LEFT");
        if (right) dpad.Add("RIGHT");
        var dpadText = dpad.Count == 0 ? "—" : string.Join(" + ", dpad);
        DpadSummary.Text = $"D-PAD {dpadText}";
        SetIndicator("DPAD_UP", up); SetIndicator("DPAD_DOWN", down);
        SetIndicator("DPAD_LEFT", left); SetIndicator("DPAD_RIGHT", right);

        InputSummary.Text =
            $"L1 {(l1 ? "●" : "—")}  L2 {input.LeftTrigger:P0}  L3 {(l3 ? "●" : "—")}     " +
            $"R3 {(r3 ? "●" : "—")}  R1 {(r1 ? "●" : "—")}  R2 {input.RightTrigger:P0}";

        MoveStick(_leftStickDot, input.LeftStick.X, input.LeftStick.Y, true);
        MoveStick(_rightStickDot, input.RightStick.X, input.RightStick.Y, false);
    }

    private void SetIndicator(string key, bool active)
    {
        if (!_indicators.TryGetValue(key, out var pair)) return;
        var palette = GetPalette(_settings.Theme);
        pair.Border.Background = Brush(active ? palette.Accent : "#303946");
        pair.Border.BorderBrush = Brush(active ? "#FFFFFF" : palette.Outline);
        pair.Border.BorderThickness = active ? new Thickness(3) : new Thickness(1.5);
        pair.Text.Foreground = Brush(active ? "#101318" : "#F5F7FA");
    }

    private void SetTrigger(string key, double value)
    {
        if (!_indicators.TryGetValue(key, out var pair)) return;
        var palette = GetPalette(_settings.Theme);
        var pct = Math.Clamp(value, 0, 1);
        pair.Text.Text = $"{key} {pct:P0}";
        pair.Border.Background = Brush(pct > 0.02 ? palette.Accent : "#303946");
        pair.Border.BorderBrush = Brush(pct > 0.02 ? "#FFFFFF" : palette.Outline);
        pair.Border.BorderThickness = pct > 0.02 ? new Thickness(3) : new Thickness(1.5);
        pair.Text.Foreground = Brush(pct > 0.02 ? "#101318" : "#F5F7FA");
    }

    private void SetFace(string key, bool active)
    {
        if (!_indicators.TryGetValue(key, out var pair)) return;
        var palette = GetPalette(_settings.Theme);
        var normal = key switch
        {
            "A" => palette.A, "B" => palette.B, "X" => palette.X, _ => palette.Y
        };
        pair.Border.Background = Brush(active ? "#FFFFFF" : normal);
        pair.Border.BorderBrush = Brush(active ? palette.Accent : "#19202A");
        pair.Border.BorderThickness = active ? new Thickness(5) : new Thickness(3);
        pair.Text.Foreground = Brush(active ? "#101318" : palette.IsPlayStation ? "#FFFFFF" : "#11151B");
    }

    private void MoveStick(Ellipse? dot, double x, double y, bool left)
    {
        if (dot is null) return;
        var centerX = left ? _leftStickCenterX : _rightStickCenterX;
        var centerY = left ? _leftStickCenterY : _rightStickCenterY;
        var nx = centerX + Math.Clamp(x, -1, 1) * 29;
        var ny = centerY - Math.Clamp(y, -1, 1) * 29;
        Canvas.SetLeft(dot, nx - 15);
        Canvas.SetTop(dot, ny - 15);
    }

    private static SkinPalette GetPalette(string theme) => theme switch
    {
        "Xbox Black" => new("#12151A", "#7D8896", "#91D96B", "#252B34", "#24A148", "#E65A68", "#478CE6", "#E4C34B", "A", "B", "X", "Y", false, "Xbox layout • black controller skin"),
        "Xbox 360" => new("#20252D", "#8994A2", "#38A95B", "#252B34", "#22A447", "#E65A68", "#478CE6", "#E4C34B", "A", "B", "X", "Y", false, "Xbox 360 classic controller theme"),
        "Monster" => new("#17191F", "#D4474E", "#E34D5B", "#292D35", "#A3FF12", "#F35F75", "#4E9DFF", "#F2C14E", "A", "B", "X", "Y", false, "Monster black and red controller theme"),
        "Xbox" or "Xbox White" => new("#F0F2F5", "#343C47", "#38A95B", "#252A32", "#22A447", "#E65A68", "#478CE6", "#E4C34B", "A", "B", "X", "Y", false, "Xbox layout • white controller skin"),
        "PlayStation" or "DualSense" => new("#F0F1F4", "#343A45", "#E94B58", "#262B34", "#E95C72", "#55B9EC", "#8D79D8", "#E5A8C5", "×", "○", "□", "△", true, "PlayStation layout • Cross, Circle, Square and Triangle"),
        "Cosmic Byte" => new("#252733", "#8E71D8", "#B18BFF", "#171B24", "#A3FF12", "#F35F75", "#4E9DFF", "#F2C14E", "A", "B", "X", "Y", false, "Cosmic Byte inspired controller layout"),
        "EvoFox" => new("#27292D", "#E59A45", "#FFB44D", "#15191F", "#ECA83D", "#E85F67", "#55A0E8", "#7CCB91", "A", "B", "X", "Y", false, "EvoFox inspired controller layout"),
        "TGS Custom" or "TGS Neon" => new("#11151A", "#E34D5B", "#A3FF12", "#242A32", "#A3FF12", "#F35F75", "#4E9DFF", "#F2C14E", "A", "B", "X", "Y", false, "TGS custom controller layout"),
        "Minimal" => new("#25282C", "#B8C0CC", "#E6ECF3", "#171B20", "#D5D9DF", "#D5D9DF", "#D5D9DF", "#D5D9DF", "A", "B", "X", "Y", false, "Minimal controller layout"),
        _ => new("#F0F2F5", "#343C47", "#38A95B", "#252A32", "#22A447", "#E65A68", "#478CE6", "#E4C34B", "A", "B", "X", "Y", false, "Xbox layout")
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
