// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    internal PaletteLibrary Palettes { get; private set; } = null!;
    internal AppPalette? AppliedPalette => SystemParameters.HighContrast ? null : Palettes?.Selected;
    private string? appearanceWarning => Palettes.Warning;
    private PaletteResources? colorsInUse;

    internal event Action? EffectiveModeChanged;
    private bool? lastDark;

    internal bool IsDark
    {
        get
        {
            if (AppliedPalette is { } custom) return custom.Dark;
            if (!SystemParameters.HighContrast && Palettes.Mode != AppAppearance.System)
                return Palettes.Mode == AppAppearance.Dark;
            var c = Background is SolidColorBrush brush ? brush.Color : SystemColors.WindowColor;
            return 299 * c.R + 587 * c.G + 114 * c.B < 128000;
        }
    }

    private void WatchAppearance()
    {
        Palettes = new PaletteLibrary(recent);
        Palettes.AppearanceChanging += AppearanceFade.Start;
        Palettes.Changed += PaletteChanged;
        SystemParameters.StaticPropertyChanged += SystemAppearanceChanged;
        Closed += (_, _) =>
        {
            SystemParameters.StaticPropertyChanged -= SystemAppearanceChanged;
            Palettes.Changed -= PaletteChanged;
            if (colorsInUse != null) Application.Current.Resources.MergedDictionaries.Remove(colorsInUse);
        };
        ApplyAppearance();
    }

    private void ToggleAppearance(object sender, RoutedEventArgs e) =>
        ChangeAppearance(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));

    private void ResetAppearance(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        ChangeAppearance(reset: true);
    }

    internal void ChangeAppearance(bool reset) => Palettes.ToggleAppearance(IsDark, reset);

    private void PaletteChanged()
    {
        ApplyAppearance();
        Announce();
    }

    private void SystemAppearanceChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SystemParameters.HighContrast))
            Dispatcher.InvokeAsync(() => { AppearanceFade.Stop(); ApplyAppearance(); });
        else if (args.PropertyName == nameof(SystemParameters.ClientAreaAnimation))
            Dispatcher.InvokeAsync(AppearanceFade.Stop);
    }

    private void ApplyAppearance()
    {
        // Use the matching Fluent base for native controls. Only the editor
        // uses these resources. ThemePreview draws with its draft's own brushes.
        var palette = AppliedPalette;
        var mode = SystemParameters.HighContrast ? AppAppearance.System : palette == null
            ? Palettes.Mode : palette.Dark ? AppAppearance.Dark : AppAppearance.Light;
#pragma warning disable WPF0001
        var nextMode = mode switch
        {
            AppAppearance.Light => ThemeMode.Light,
            AppAppearance.Dark => ThemeMode.Dark,
            _ => ThemeMode.System
        };
        if (Application.Current.ThemeMode != nextMode) Application.Current.ThemeMode = nextMode;
#pragma warning restore WPF0001
        if (colorsInUse?.Theme != palette)
        {
            var next = palette == null ? null : new PaletteResources(palette);
            var resources = Application.Current.Resources.MergedDictionaries;
            if (next != null) resources.Add(next);
            if (colorsInUse != null) resources.Remove(colorsInUse);
            colorsInUse = next;
            Sidebar.Background = next?.Navigation;
            if (next == null)
            {
                Sidebar.ClearValue(TextElement.ForegroundProperty);
                Sidebar.Resources.Remove("ListBoxItemForeground");
                Sidebar.Resources.Remove("FocusStrokeColorOuterBrush");
            }
            else
            {
                Sidebar.SetValue(TextElement.ForegroundProperty, next.NavigationText);
                Sidebar.Resources["ListBoxItemForeground"] = next.NavigationText;
                Sidebar.Resources["FocusStrokeColorOuterBrush"] = next.NavigationFocus;
            }
            string placeholder = next == null ? "TextFillColorSecondaryBrush" : "TextControlPlaceholderForeground";
            ThemeHint.SetResourceReference(ForegroundProperty, placeholder);
            RoleHint.SetResourceReference(ForegroundProperty, placeholder);
            foreach (Window window in Application.Current.Windows) PaletteResources.ApplyCaption(window, next);
        }
        ShowCurrentMode();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        // WPF may still be walking the visual tree to replace system resources.
        // Wait for that walk to finish before moving rows or updating previews.
        if (e.Property == BackgroundProperty && AppearanceButton != null && Palettes != null)
            Dispatcher.InvokeAsync(() => { if (IsLoaded) ShowCurrentMode(); });
    }

    private void ShowCurrentMode()
    {
        bool dark = IsDark;
        AppearanceButton.Content = dark ? "\uE708" : "\uE706";
        string state = dark ? "Dark" : "Light";
        string source = SystemParameters.HighContrast ? "Windows contrast theme"
            : AppliedPalette?.Name ?? (Palettes.Mode == AppAppearance.System ? "System Default" : "Manual");
        string label = $"App appearance: {state} ({source})";
        string help = Palettes.ToggleHelp(dark);
        if (SystemParameters.HighContrast) help += " Windows contrast takes precedence.";
        AppearanceButton.ToolTip = $"{label}\n{help}";
        AutomationProperties.SetName(AppearanceButton, label);
        AutomationProperties.SetHelpText(AppearanceButton, help);
        DisplayStatus();
        if (lastDark == dark) return;
        lastDark = dark;
        SyncSidebarMode();
        EffectiveModeChanged?.Invoke();
    }
}
