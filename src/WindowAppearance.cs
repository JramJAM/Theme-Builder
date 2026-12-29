// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private AppAppearance appAppearance;
    private string? appearanceWarning;
    private bool IsDark
    {
        get
        {
            var c = Background is SolidColorBrush brush ? brush.Color : SystemColors.WindowColor;
            return 299 * c.R + 587 * c.G + 114 * c.B < 128000;
        }
    }

    private void WatchAppearance()
    {
        appAppearance = recent.LoadAppearance();
        SystemParameters.StaticPropertyChanged += SystemAppearanceChanged;
        Closed += (_, _) => SystemParameters.StaticPropertyChanged -= SystemAppearanceChanged;
        ApplyAppearance();
    }

    private void ToggleAppearance(object sender, RoutedEventArgs e) =>
        ChangeAppearance(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));

    internal void ChangeAppearance(bool reset)
    {
        appAppearance = reset ? AppAppearance.System : IsDark ? AppAppearance.Light : AppAppearance.Dark;
        ApplyAppearance();
        appearanceWarning = recent.SaveAppearance(appAppearance) ? null
            : "Could not remember this appearance. The change applies only to this session.";
        Announce();
    }

    private void SystemAppearanceChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SystemParameters.HighContrast))
            Dispatcher.InvokeAsync(ApplyAppearance);
    }

    private void ApplyAppearance()
    {
        // WPF Fluent updates all editor windows and follows Windows changes in System mode.
#pragma warning disable WPF0001
        Application.Current.ThemeMode = (SystemParameters.HighContrast ? AppAppearance.System : appAppearance) switch
        {
            AppAppearance.Light => ThemeMode.Light,
            AppAppearance.Dark => ThemeMode.Dark,
            _ => ThemeMode.System
        };
#pragma warning restore WPF0001
        ShowCurrentMode();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == BackgroundProperty && AppearanceButton != null) ShowCurrentMode();
    }

    private void ShowCurrentMode()
    {
        bool dark = IsDark;
        AppearanceButton.Content = dark ? "\uE708" : "\uE706";
        string state = dark ? "Dark" : "Light";
        string source = SystemParameters.HighContrast ? "Windows contrast theme"
            : appAppearance == AppAppearance.System ? "System Default" : "Manual";
        string label = $"App appearance: {state} ({source})";
        string target = dark ? "light" : "dark";
        string help = $"Click to switch to {target} mode. Shift-click to restore System Default.";
        if (SystemParameters.HighContrast) help += " Windows contrast takes precedence.";
        AppearanceButton.ToolTip = $"{label}\n{help}";
        AutomationProperties.SetName(AppearanceButton, label);
        AutomationProperties.SetHelpText(AppearanceButton, help);
        DisplayStatus();
    }
}
