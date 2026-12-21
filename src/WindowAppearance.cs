// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private bool contrastActive;
#pragma warning disable WPF0001
    private ThemeMode preferredMode = ThemeMode.System;

    private void WatchAppearance()
    {
        SystemParameters.StaticPropertyChanged += SystemAppearanceChanged;
        Closed += (_, _) => SystemParameters.StaticPropertyChanged -= SystemAppearanceChanged;
        RespectContrast(SystemParameters.HighContrast);
    }

    private void SystemAppearanceChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SystemParameters.HighContrast))
            Dispatcher.InvokeAsync(() => RespectContrast(SystemParameters.HighContrast));
    }

    internal void RespectContrast(bool active)
    {
        contrastActive = active;
        Application.Current.ThemeMode = active ? ThemeMode.System : preferredMode;
        ShowCurrentMode();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        // The Windows Fluent background changes with system mode and app overrides.
        if (e.Property == BackgroundProperty && Moon != null) ShowCurrentMode();
    }

    private void ShowCurrentMode()
    {
        Color color = !contrastActive && Background is SolidColorBrush brush ? brush.Color : SystemColors.WindowColor;
        bool dark = 299 * color.R + 587 * color.G + 114 * color.B < 128000;
        Moon.Visibility = dark ? Visibility.Visible : Visibility.Collapsed;
        Sun.Visibility = dark ? Visibility.Collapsed : Visibility.Visible;
        ModeButton.IsEnabled = !contrastActive;
        string hint = contrastActive ? "Windows contrast theme is active"
            : dark ? "Dark mode. Switch to light mode" : "Light mode. Switch to dark mode";
        ModeButton.ToolTip = hint;
        AutomationProperties.SetName(ModeButton, hint);
    }

    private void ToggleMode(object sender, RoutedEventArgs e)
    {
        if (contrastActive || SystemParameters.HighContrast) return;
        preferredMode = Moon.Visibility == Visibility.Visible ? ThemeMode.Light : ThemeMode.Dark;
        Application.Current.ThemeMode = preferredMode;
#pragma warning restore WPF0001
        ShowCurrentMode();
    }
}
