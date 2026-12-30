using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Tgs.GamepadTracker;

public partial class OverlayWindow : Window
{
    public OverlayWindow(string theme)
    {
        InitializeComponent();
        SetTheme(theme);
    }

    public void SetTheme(string theme)
    {
        ThemeLabel.Text = $"{theme} Theme  •  Waiting for controller";
        var accent = theme switch
        {
            "Xbox" => Color.FromRgb(16, 180, 72),
            "PlayStation" => Color.FromRgb(65, 135, 255),
            "Minimal" => Color.FromRgb(230, 230, 230),
            _ => Color.FromRgb(163, 255, 18)
        };
        var brush = new SolidColorBrush(accent);
        OverlayFrame.BorderBrush = new SolidColorBrush(Color.FromArgb(190, accent.R, accent.G, accent.B));
        LeftStickDot.Fill = brush;
        RightStickDot.Fill = brush;
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (OverlayFrame is not null)
            OverlayFrame.Opacity = e.NewValue;
    }
}
