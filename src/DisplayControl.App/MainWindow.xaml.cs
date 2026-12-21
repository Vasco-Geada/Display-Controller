using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DisplayControl.Core;
using Microsoft.Win32;

namespace DisplayControl.App;

public partial class MainWindow : Window
{
    private readonly PanelViewModel _panel;
    internal bool Exiting { get; set; }
    internal bool Editing => Editor.Visibility == Visibility.Visible;
    private readonly ProfileCatalog _catalog;
    private (bool Dark, bool Contrast)? _theme;
    internal MainWindow(PanelViewModel panel, bool demo, ProfileCatalog catalog)
    {
        _panel = panel;
        _catalog = catalog;
        InitializeComponent();
        DataContext = panel;
        RefreshPicker();
        _panel.PropertyChanged += PanelChanged;
        Closed += (_, _) => _panel.PropertyChanged -= PanelChanged;
        if (demo) Demo.Visibility = Visibility.Visible;
        UpdateAppearance();
        DpiChanged += (_, _) => Dispatcher.InvokeAsync(Place);
        SourceInitialized += (_, _) => Place();
    }

    internal void UpdateAppearance()
    {
        bool dark = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme", 1) is 0;
        var theme = (dark, SystemParameters.HighContrast);
        if (_theme == theme && !theme.Item2) return;
        _theme = theme;
        void Set(string key, string light, string night, Color accessible)
        {
            var color = SystemParameters.HighContrast ? accessible : (Color)ColorConverter.ConvertFromString(dark ? night : light);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            Resources[key] = brush;
        }
        Set("Surface", "#F2F5FA", "#202328", SystemColors.WindowColor);
        Set("Card", "#FFFFFF", "#2B2F35", SystemColors.WindowColor);
        Set("Ink", "#161E2B", "#F4F7FA", SystemColors.WindowTextColor);
        Set("Muted", "#515F72", "#BBC5D1", SystemColors.WindowTextColor);
        Set("Line", "#DDE3EB", "#42474F", SystemColors.WindowTextColor);
        Set("Track", "#ADB7C4", "#676F7B", SystemColors.GrayTextColor);
        Set("Accent", "#095EBF", "#81CCFF", SystemColors.HotTrackColor);
        Set("Tint", "#E6F1FF", "#223F54", SystemColors.WindowColor);
        Set("Hover", "#DFE7F1", "#39434F", SystemColors.ControlColor);
        Set("Danger", "#BE2030", "#CC3041", SystemColors.HighlightColor);
        Set("DangerText", "#FFFFFF", "#FFFFFF", SystemColors.HighlightTextColor);
        Set("Alert", "#975000", "#FFCA80", SystemColors.WindowTextColor);
    }

    internal void Present()
    {
        UpdateAppearance();
        Place();
        Show();
        Activate();
        Place();
    }

    internal void Place()
    {
        // WPF WorkArea is the primary screen minus its taskbar, in device-independent units.
        var area = SystemParameters.WorkArea;
        const double inset = 12;
        MaxHeight = Math.Max(1, area.Height - 2 * inset);
        Width = Math.Min(386, Math.Max(1, area.Width - 2 * inset));
        Left = area.Right - Width - inset;
        Top = Math.Max(area.Top + inset, area.Bottom - ActualHeight - inset);
    }

    private void WindowResized(object sender, SizeChangedEventArgs e) => Place();
    private async void Reload(object sender, RoutedEventArgs e) => await _panel.RefreshAsync();
    private void Dismiss(object sender, RoutedEventArgs e) => Hide();
    private void LostActivation(object? sender, EventArgs e)
    {
        if (!Exiting && IsVisible) Hide();
    }

    private async void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (ProfilePicker.IsDropDownOpen || Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true }) return;
            if (Confirmation.IsVisible)
            {
                UndoConfirmation(sender, e);
                e.Handled = true;
                return;
            }
            if (Editor.IsVisible) CloseEditor(); else Hide();
            e.Handled = true;
        }
        if (e.Key == Key.F5)
        {
            e.Handled = true;
            await _panel.RefreshAsync();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!Exiting) { e.Cancel = true; Hide(); }
        base.OnClosing(e);
    }
}
