using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Tgs.GamepadTracker;

public partial class MainWindow : Window
{
    private OverlayWindow? _overlay;

    public MainWindow()
    {
        InitializeComponent();
    }

    private void Rescan_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "Controller discovery is the next implementation layer. The dashboard is ready for the XInput and HID device providers.",
            "TGS Gamepad Tracker",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void ThemeSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || ThemeSelector.SelectedItem is not ComboBoxItem item)
            return;

        var theme = item.Content?.ToString() ?? "TGS Neon";
        if (_overlay is not null)
            _overlay.SetTheme(theme);
    }

    private void OpenOverlay_Click(object sender, RoutedEventArgs e)
    {
        if (_overlay is null || !_overlay.IsVisible)
        {
            _overlay = new OverlayWindow(ThemeSelector.SelectedItem is ComboBoxItem item
                ? item.Content?.ToString() ?? "TGS Neon"
                : "TGS Neon");
            _overlay.Show();
        }
        else
        {
            _overlay.Activate();
        }

        _overlay.Topmost = AlwaysOnTopToggle.IsChecked == true;
    }
}
