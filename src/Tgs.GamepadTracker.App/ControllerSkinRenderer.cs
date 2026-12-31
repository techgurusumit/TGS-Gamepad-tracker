using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Tgs.GamepadTracker.Services;

namespace Tgs.GamepadTracker;

/// <summary>
/// One renderer is shared by the dashboard preview and the transparent overlay.
/// Each supported controller family has its own shell geometry and control coordinates.
/// </summary>
public sealed class ControllerSkinRenderer
{
    private sealed record Skin(
        string Name, string Body, string Fill, string Outline, string Trim,
        string Dark, string Accent, string A, string B, string X, string Y,
        string LabelA, string LabelB, string LabelX, string LabelY,
        Point Dpad, Point LeftStick, Point RightStick, Point Face,
        Point LeftShoulder, Point RightShoulder, bool PlayStation,
        bool CircularDpad, string Description);

    private readonly Canvas _canvas;
    private readonly Skin _skin;
    private readonly Dictionary<string, (Border Border, TextBlock Text)> _parts = new(StringComparer.OrdinalIgnoreCase);
    private Ellipse? _leftDot;
    private Ellipse? _rightDot;

    private ControllerSkinRenderer(Canvas canvas, string theme)
    {
        _canvas = canvas;
        _skin = GetSkin(theme);
        Build();
    }

    public string Description => _skin.Description;
    public static ControllerSkinRenderer Create(Canvas canvas, string theme) => new(canvas, theme);

    public void UpdateInput(ControllerInputState? input)
    {
        var buttons = input?.Buttons ?? GamepadButtons.None;
        Set("A", buttons.HasFlag(GamepadButtons.A));
        Set("B", buttons.HasFlag(GamepadButtons.B));
        Set("X", buttons.HasFlag(GamepadButtons.X));
        Set("Y", buttons.HasFlag(GamepadButtons.Y));
        Set("L1", buttons.HasFlag(GamepadButtons.LeftShoulder));
        Set("R1", buttons.HasFlag(GamepadButtons.RightShoulder));
        Set("L3", buttons.HasFlag(GamepadButtons.LeftThumb));
        Set("R3", buttons.HasFlag(GamepadButtons.RightThumb));
        Set("BACK", buttons.HasFlag(GamepadButtons.Back));
        Set("START", buttons.HasFlag(GamepadButtons.Start));
        Set("UP", buttons.HasFlag(GamepadButtons.DPadUp));
        Set("DOWN", buttons.HasFlag(GamepadButtons.DPadDown));
        Set("LEFT", buttons.HasFlag(GamepadButtons.DPadLeft));
        Set("RIGHT", buttons.HasFlag(GamepadButtons.DPadRight));
        SetTrigger("L2", input?.LeftTrigger ?? 0);
        SetTrigger("R2", input?.RightTrigger ?? 0);
        MoveStick(_leftDot, input?.LeftStick.X ?? 0, input?.LeftStick.Y ?? 0, _skin.LeftStick);
        MoveStick(_rightDot, input?.RightStick.X ?? 0, input?.RightStick.Y ?? 0, _skin.RightStick);
    }

    private void Build()
    {
        _canvas.Children.Clear();
        _parts.Clear();
        _leftDot = null;
        _rightDot = null;
        _canvas.Width = 900;
        _canvas.Height = 500;

        var shell = new Path
        {
            Data = Geometry.Parse(_skin.Body),
            Fill = Brush(_skin.Fill),
            Stroke = Brush(_skin.Outline),
            StrokeThickness = 9,
            StrokeLineJoin = PenLineJoin.Round
        };
        _canvas.Children.Add(shell);

        // Model-specific grip panels and edge accents.
        AddPanel(75, 245, 150, 145, _skin.Dark, _skin.Trim, 46, 0.42);
        AddPanel(675, 245, 150, 145, _skin.Dark, _skin.Trim, 46, 0.42);
        AddText(_skin.Name.ToUpperInvariant(), 375, 155, 150, 18, _skin.Trim, 11, true);

        if (_skin.PlayStation)
        {
            AddPanel(350, 178, 200, 76, _skin.Dark, _skin.Trim, 17, 0.96);
            AddText("TOUCH PAD", 385, 205, 130, 18, "#E9EDF4", 11, true);
            AddRoundButton("PS", 450, 287, 25, "#151922", _skin.Trim, "#F4F6FA", 14, "GUIDE");
        }
        else if (_skin.Name == "Xbox 360")
        {
            AddRoundButton("X", 450, 230, 33, "#141A21", _skin.Trim, "#EDEFF2", 18, "GUIDE");
            AddText("XBOX 360", 386, 280, 128, 18, _skin.Trim, 10, true);
        }
        else
        {
            AddRoundButton("TGS", 450, 230, 29, _skin.Dark, _skin.Trim, _skin.Accent, 12, "GUIDE");
            AddText("GAMEPAD TRACKER", 380, 270, 140, 17, "#DDE4EA", 10, true);
        }

        // Distinct shoulder buttons and analog triggers.
        AddButton("L2", "LT", _skin.LeftShoulder.X, _skin.LeftShoulder.Y, 72, 30, _skin.Dark, 11);
        AddButton("L1", _skin.PlayStation ? "L1" : "LB", _skin.LeftShoulder.X + 73, _skin.LeftShoulder.Y + 35, 65, 29, _skin.Dark, 11);
        AddButton("R1", _skin.PlayStation ? "R1" : "RB", _skin.RightShoulder.X - 138, _skin.RightShoulder.Y + 35, 65, 29, _skin.Dark, 11);
        AddButton("R2", "RT", _skin.RightShoulder.X - 72, _skin.RightShoulder.Y, 72, 30, _skin.Dark, 11);

        AddDpad(_skin.Dpad);
        AddStick("L STICK", _skin.LeftStick, "L3", out _leftDot);
        AddStick("R STICK", _skin.RightStick, "R3", out _rightDot);
        AddFaceButtons(_skin.Face);

        AddButton("BACK", _skin.PlayStation ? "SHARE" : "VIEW", 390, 330, 72, 27, _skin.Dark, 9);
        AddButton("START", _skin.PlayStation ? "OPTIONS" : "MENU", 478, 330, 72, 27, _skin.Dark, 9);
        AddText(_skin.Description, 235, 455, 430, 20, "#AAB4C0", 10, false);
        UpdateInput(null);
    }

    private void AddDpad(Point center)
    {
        if (_skin.CircularDpad)
        {
            var disc = new Ellipse { Width = 112, Height = 112, Fill = Brush(_skin.Dark), Stroke = Brush(_skin.Trim), StrokeThickness = 3 };
            Canvas.SetLeft(disc, center.X - 56); Canvas.SetTop(disc, center.Y - 56); _canvas.Children.Add(disc);
        }
        AddButton("UP", "▲", center.X - 17, center.Y - 49, 34, 36, _skin.Dark, 18);
        AddButton("DOWN", "▼", center.X - 17, center.Y + 13, 34, 36, _skin.Dark, 18);
        AddButton("LEFT", "◀", center.X - 49, center.Y - 17, 36, 34, _skin.Dark, 18);
        AddButton("RIGHT", "▶", center.X + 13, center.Y - 17, 36, 34, _skin.Dark, 18);
        AddText("D-PAD", center.X - 48, center.Y + 61, 96, 14, _skin.Trim, 9, true);
    }

    private void AddStick(string title, Point center, string key, out Ellipse dot)
    {
        var ring = new Ellipse
        {
            Width = 104, Height = 104, Fill = Brush("#111820"),
            Stroke = Brush(_skin.Trim), StrokeThickness = 5
        };
        Canvas.SetLeft(ring, center.X - 52); Canvas.SetTop(ring, center.Y - 52); _canvas.Children.Add(ring);
        dot = new Ellipse
        {
            Width = 38, Height = 38, Fill = Brush(_skin.Accent),
            Stroke = Brush("#E8EDF3"), StrokeThickness = 2
        };
        Canvas.SetLeft(dot, center.X - 19); Canvas.SetTop(dot, center.Y - 19); _canvas.Children.Add(dot);
        AddText(title, center.X - 58, center.Y - 73, 116, 16, _skin.Trim, 9, true);
        AddText(key, center.X - 18, center.Y + 55, 36, 13, "#E5EAF0", 9, true);
        _parts[key] = (new Border { Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(0) }, new TextBlock());
    }

    private void AddFaceButtons(Point center)
    {
        AddFace("Y", _skin.LabelY, center.X, center.Y - 49, _skin.Y);
        AddFace("B", _skin.LabelB, center.X + 49, center.Y, _skin.B);
        AddFace("X", _skin.LabelX, center.X - 49, center.Y, _skin.X);
        AddFace("A", _skin.LabelA, center.X, center.Y + 49, _skin.A);
    }

    private void AddFace(string key, string label, double x, double y, string color) =>
        AddButton(key, label, x - 23, y - 23, 46, 46, color, label.Length > 1 ? 16 : 19, true);

    private void AddRoundButton(string label, double x, double y, double radius, string fill,
        string outline, string foreground, double font, string key)
    {
        var border = new Border
        {
            Width = radius * 2, Height = radius * 2, CornerRadius = new CornerRadius(radius),
            Background = Brush(fill), BorderBrush = Brush(outline), BorderThickness = new Thickness(2),
            Child = new TextBlock
            {
                Text = label, Foreground = Brush(foreground), FontSize = font, FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center
            }
        };
        Canvas.SetLeft(border, x - radius); Canvas.SetTop(border, y - radius); _canvas.Children.Add(border);
        _parts[key] = (border, (TextBlock)border.Child);
    }

    private void AddButton(string key, string label, double x, double y, double width, double height,
        string color, double fontSize, bool circular = false)
    {
        var text = new TextBlock
        {
            Text = label, Foreground = Brush("#F5F7FA"), FontSize = fontSize, FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };
        var border = new Border
        {
            Width = width, Height = height,
            CornerRadius = new CornerRadius(circular ? width / 2 : Math.Min(11, height / 2)),
            Background = Brush(color), BorderBrush = Brush(_skin.Trim),
            BorderThickness = new Thickness(2), Child = text
        };
        Canvas.SetLeft(border, x); Canvas.SetTop(border, y); _canvas.Children.Add(border);
        _parts[key] = (border, text);
    }

    private void AddPanel(double x, double y, double width, double height, string fill,
        string outline, double radius, double opacity)
    {
        var border = new Border
        {
            Width = width, Height = height, CornerRadius = new CornerRadius(radius),
            Background = Brush(fill), BorderBrush = Brush(outline), BorderThickness = new Thickness(2),
            Opacity = opacity
        };
        Canvas.SetLeft(border, x); Canvas.SetTop(border, y); _canvas.Children.Add(border);
    }

    private void AddText(string value, double x, double y, double width, double height,
        string color, double fontSize, bool bold)
    {
        var label = new TextBlock
        {
            Text = value, Width = width, Height = height, Foreground = Brush(color),
            FontSize = fontSize, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
        };
        Canvas.SetLeft(label, x); Canvas.SetTop(label, y); _canvas.Children.Add(label);
    }

    private void Set(string key, bool pressed)
    {
        if (!_parts.TryGetValue(key, out var part)) return;
        var normal = key switch
        {
            "A" => _skin.A, "B" => _skin.B, "X" => _skin.X, "Y" => _skin.Y,
            "UP" or "DOWN" or "LEFT" or "RIGHT" => _skin.Dark,
            "L1" or "R1" or "L3" or "R3" or "BACK" or "START" => _skin.Dark,
            _ => _skin.Dark
        };
        part.Border.Background = Brush(pressed ? _skin.Accent : normal);
        part.Border.BorderBrush = Brush(pressed ? "#FFFFFF" : _skin.Trim);
        part.Border.BorderThickness = pressed ? new Thickness(4) : new Thickness(2);
        part.Text.Foreground = Brush(pressed ? "#101318" :
            key is "A" or "B" or "X" or "Y" ? (_skin.PlayStation ? "#FFFFFF" : "#101318") : "#F5F7FA");
    }

    private void SetTrigger(string key, double value)
    {
        if (!_parts.TryGetValue(key, out var part)) return;
        var pct = Math.Clamp(value, 0, 1);
        part.Text.Text = $"{(key == "L2" ? (_skin.PlayStation ? "L2" : "LT") : (_skin.PlayStation ? "R2" : "RT"))} {pct:P0}";
        part.Border.Background = Brush(pct > .02 ? _skin.Accent : _skin.Dark);
        part.Border.BorderBrush = Brush(pct > .02 ? "#FFFFFF" : _skin.Trim);
        part.Border.BorderThickness = pct > .02 ? new Thickness(4) : new Thickness(2);
    }

    private void MoveStick(Ellipse? dot, double x, double y, Point center)
    {
        if (dot is null) return;
        Canvas.SetLeft(dot, center.X - 19 + Math.Clamp(x, -1, 1) * 31);
        Canvas.SetTop(dot, center.Y - 19 - Math.Clamp(y, -1, 1) * 31);
    }

    private static Skin GetSkin(string theme)
    {
        const string xbox = "M 170,175 C 125,105 65,120 45,205 L 14,333 C 0,393 52,428 116,389 L 236,316 C 310,354 590,354 664,316 L 784,389 C 848,428 900,393 886,333 L 855,205 C 835,120 775,105 730,175 C 630,126 270,126 170,175 Z";
        const string xboxBlack = "M 166,169 C 120,104 63,126 42,214 L 12,335 C 0,394 58,430 122,386 L 235,311 C 318,360 582,360 665,311 L 778,386 C 842,430 900,394 888,335 L 858,214 C 837,126 780,104 734,169 C 642,116 258,116 166,169 Z";
        const string ps = "M 178,174 C 139,112 91,125 63,205 L 18,332 C 1,386 48,425 105,396 L 230,326 C 300,355 600,355 670,326 L 795,396 C 852,425 899,386 882,332 L 837,205 C 809,125 761,112 722,174 C 650,125 250,125 178,174 Z";
        const string xbox360 = "M 165,188 C 118,108 57,133 42,225 L 16,344 C 5,398 63,424 130,379 L 235,310 C 310,357 590,357 665,310 L 770,379 C 837,424 895,398 884,344 L 858,225 C 843,133 782,108 735,188 C 645,142 255,142 165,188 Z";
        const string monster = "M 180,164 L 116,112 Q 70,95 48,180 L 12,330 Q 0,397 72,418 L 220,328 Q 292,370 450,346 Q 608,370 680,328 L 828,418 Q 900,397 888,330 L 852,180 Q 830,95 784,112 L 720,164 Q 630,112 450,132 Q 270,112 180,164 Z";
        return theme switch
        {
            "PlayStation" or "DualSense" => new(theme, ps, "#202D4B", "#7799D6", "#94B5F4", "#172238", "#E35C79", "#E95C72", "#55B9EC", "#8D79D8", "#E5A8C5", "×", "○", "□", "△",
                new(190, 270), new(340, 322), new(560, 322), new(710, 270), new(205, 120), new(695, 120), true, false, "PlayStation DualShock layout • touch pad, offset controls and PS symbols"),
            "Xbox Black" => new(theme, xboxBlack, "#151A21", "#7D8896", "#A5AFBB", "#252C35", "#A3FF12", "#24A148", "#E65A68", "#478CE6", "#E4C34B", "A", "B", "X", "Y",
                new(192, 279), new(338, 284), new(565, 300), new(713, 266), new(196, 115), new(704, 115), false, false, "Xbox controller • black finish and offset sticks"),
            "Xbox 360" => new(theme, xbox360, "#C8CDD3", "#596574", "#9DA7B2", "#303741", "#7EBB42", "#22A447", "#E65A68", "#478CE6", "#E4C34B", "A", "B", "X", "Y",
                new(190, 267), new(318, 306), new(558, 306), new(710, 265), new(190, 118), new(710, 118), false, true, "Xbox 360 layout • circular D-pad and classic guide button"),
            "Monster" => new(theme, monster, "#20242A", "#D4474E", "#F05C67", "#171B21", "#A3FF12", "#A3FF12", "#F35F75", "#4E9DFF", "#F2C14E", "A", "B", "X", "Y",
                new(202, 276), new(340, 300), new(564, 300), new(710, 276), new(205, 113), new(695, 113), false, false, "Monster gaming controller • angular shell and neon detailing"),
            _ => new(theme, xbox, "#EEF1F5", "#394553", "#AAB5C2", "#222A34", "#43C56E", "#22A447", "#E65A68", "#478CE6", "#E4C34B", "A", "B", "X", "Y",
                new(192, 278), new(338, 284), new(565, 284), new(713, 266), new(196, 115), new(704, 115), false, false, "Xbox controller • classic asymmetrical stick layout")
        };
    }

    private static SolidColorBrush Brush(string value) =>
        new((Color)ColorConverter.ConvertFromString(value));
}
