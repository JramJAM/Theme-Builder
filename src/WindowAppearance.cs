// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    // App.xaml uses Fluent ThemeMode.System. Never override it to match the edited palette.
    private void WatchAppearance()
    {
        SystemParameters.StaticPropertyChanged += SystemAppearanceChanged;
        Closed += (_, _) => SystemParameters.StaticPropertyChanged -= SystemAppearanceChanged;
        ShowCurrentMode();
    }

    private void SystemAppearanceChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SystemParameters.HighContrast))
            Dispatcher.InvokeAsync(ShowCurrentMode);
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == BackgroundProperty && SystemMode != null) ShowCurrentMode();
    }

    private void ShowCurrentMode()
    {
        var c = Background is SolidColorBrush brush ? brush.Color : SystemColors.WindowColor;
        SystemMode.Text = SystemParameters.HighContrast ? "System contrast" :
            299 * c.R + 587 * c.G + 114 * c.B < 128000 ? "System dark" : "System light";
    }
}
