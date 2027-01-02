// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace JAMThemeBuilder;

// The active and reference panes are views only. Each renders a draft supplied
// by the editor, including its last valid colors while a hex value is incomplete.
internal sealed class WorkstationPreview : Border
{
    internal readonly ThemePreview Sample = new();
    internal readonly List<TextBlock> Readings = new();
    internal readonly Button Edit = new() { Padding = new Thickness(8, 2, 8, 2), MinHeight = 28, MinWidth = 0 };
    private readonly DockPanel heading = new() { Margin = new Thickness(0, 0, 0, 9), MinHeight = 28 };
    private readonly TextBlock icon = Glyph(), title = Label(15, true), pending = Label(11, true);
    private readonly DockPanel strip = new() { Margin = new Thickness(0, 14, 0, 14) };
    private readonly UniformGrid swatches = new() { Rows = 1 };
    private readonly TextBlock hex = Label(12, true);
    private readonly Border footer = new();
    private readonly TextBlock caption = Label(12, true);
    private readonly UniformGrid ratios = new();
    private readonly bool reference;
    private ThemeDraft? theme;
    private bool comparing;

    internal WorkstationPreview(bool reference)
    {
        this.reference = reference;
        var body = new DockPanel();
        Child = body;
        CornerRadius = new CornerRadius(6);
        DockPanel.SetDock(heading, Dock.Top);
        body.Children.Add(heading);
        var status = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(status, Dock.Right);
        heading.Children.Add(status);
        status.Children.Add(Glyph(reference ? "\uE72E" : "\uE70F"));
        var mode = Label(reference ? 12 : 13);
        mode.Text = reference ? "Reference" : "Editing";
        status.Children.Add(mode);
        if (reference)
        {
            Cursor = Cursors.Hand;
            Sample.IsHitTestVisible = false;
            Sample.IsEnabled = false;
            Edit.Margin = new Thickness(6, 0, 0, 0);
            status.Children.Add(Edit);
        }
        var identity = new StackPanel { Orientation = Orientation.Horizontal };
        heading.Children.Add(identity);
        identity.Children.Add(icon);
        identity.Children.Add(title);
        identity.Children.Add(pending);

        DockPanel.SetDock(footer, Dock.Bottom);
        body.Children.Add(footer);
        var readings = new DockPanel();
        footer.Child = readings;
        caption.Text = "CONTRAST";
        caption.Margin = new Thickness(0, 0, 12, 0);
        readings.Children.Add(caption);
        readings.Children.Add(ratios);
        foreach (string text in new[] { "Body text", "Save label", "Selection" })
        {
            var item = new DockPanel { MinHeight = 21 };
            var name = Label(12);
            name.Text = text;
            name.Margin = new Thickness(0, 0, 6, 0);
            var pair = new StackPanel { Orientation = Orientation.Horizontal };
            var value = Label(12, true);
            Readings.Add(value);
            pair.Children.Add(value);
            DockPanel.SetDock(pair, Dock.Right);
            item.Children.Add(pair);
            item.Children.Add(name);
            ratios.Children.Add(item);
        }
        DockPanel.SetDock(strip, Dock.Bottom);
        body.Children.Add(strip);
        DockPanel.SetDock(hex, Dock.Right);
        hex.Margin = new Thickness(8, 0, 0, 0);
        strip.Children.Add(hex);
        strip.Children.Add(swatches);
        foreach (string key in ThemeFile.Swatches)
        {
            var chip = new Border { CornerRadius = new CornerRadius(3), Margin = new Thickness(1, 0, 1, 0),
                Height = 21, BorderThickness = new Thickness(1), Background = new SolidColorBrush() };
            chip.SetResourceReference(BorderBrushProperty, "ControlStrokeColorDefaultBrush");
            swatches.Children.Add(chip);
        }
        body.Children.Add(Sample);
        Sample.StateChanged += UpdateContrast;
        SizeChanged += (_, _) => ArrangeReadings();
        SetComparison(false);
    }

    private static TextBlock Label(double size, bool bold = false) => new()
    {
        FontSize = size, VerticalAlignment = VerticalAlignment.Center,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal
    };

    private static TextBlock Glyph(string text = "") => new()
    {
        Text = text, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets")
    };

    internal void SetComparison(bool enabled)
    {
        comparing = enabled;
        heading.Visibility = strip.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        BorderThickness = new Thickness(enabled ? reference ? 1 : 2 : 0);
        Padding = new Thickness(enabled ? reference ? 11 : 10 : 0);
        SetResourceReference(BorderBrushProperty, reference ? "ControlStrokeColorDefaultBrush" : "AccentFillColorDefaultBrush");
        if (enabled)
        {
            SetResourceReference(BackgroundProperty, "CardBackgroundFillColorDefaultBrush");
            footer.ClearValue(BackgroundProperty);
        }
        else
        {
            ClearValue(BackgroundProperty);
            footer.SetResourceReference(BackgroundProperty, "CardBackgroundFillColorDefaultBrush");
        }
        footer.SetResourceReference(BorderBrushProperty, "DividerStrokeColorDefaultBrush");
        footer.BorderThickness = enabled ? new Thickness(0, 1, 0, 0) : new Thickness(1);
        footer.Margin = enabled ? new Thickness(0) : new Thickness(0, 14, 0, 0);
        footer.Padding = enabled ? new Thickness(4, 10, 4, 0) : new Thickness(12, 11, 12, 11);
        Sample.ArrangeSample(enabled);
        ArrangeReadings();
    }

    private void ArrangeReadings()
    {
        bool stack = comparing || ActualWidth < 415;
        ratios.Columns = stack ? 1 : 3;
        caption.Visibility = !comparing && ActualWidth >= 520 ? Visibility.Visible : Visibility.Collapsed;
        foreach (DockPanel item in ratios.Children)
            item.HorizontalAlignment = stack ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
    }

    internal void Display(ThemeDraft draft, bool dirty, string selected)
    {
        theme = draft;
        Sample.Update(draft);
        string variant = draft["appearance"];
        AutomationProperties.SetName(Sample, $"{draft["name"]} {variant} gallery preview");
        if (!comparing) return;
        icon.Text = variant == "light" ? "\uE706" : "\uE708";
        title.Text = variant == "light" ? "Light" : "Dark";
        pending.Text = dirty ? "  · Draft" : "";
        Edit.Content = $"Edit {variant}";
        Edit.ToolTip = $"Switch to {draft["name"]} ({variant}) and keep the current draft.";
        AutomationProperties.SetName(Edit, $"Edit {variant} theme, {draft["name"]}");
        int index = 0;
        foreach (string key in ThemeFile.Swatches)
        {
            var chip = (Border)swatches.Children[index++];
            string color = draft.Color(key);
            ((SolidColorBrush)chip.Background).Color = (Color)ColorConverter.ConvertFromString(color);
            chip.ToolTip = $"{draft.SwatchName(key)} · {key.ToUpperInvariant()} · {color}";
        }
        ShowSelected(selected);
    }

    internal void ShowSelected(string key)
    {
        if (theme == null) return;
        hex.Text = theme.Color(key);
        hex.ToolTip = $"{theme.SwatchName(key)} · {key.ToUpperInvariant()}";
        AutomationProperties.SetName(hex, $"{hex.ToolTip}, {hex.Text}");
    }

    private void UpdateContrast(string state)
    {
        if (theme == null) return;
        var (bg, fg) = EditorLayout.ButtonRoles(state);
        void Show(int i, string label, string foreground, string background)
        {
            double ratio = EditorLayout.Contrast(theme.RoleHex(foreground), theme.RoleHex(background));
            var value = Readings[i];
            value.Text = $"{ratio:F1}:1  {(ratio >= 4.5 ? "✓" : "⚠")}";
            string detail = $"{ThemeFields.Words(foreground)} on {ThemeFields.Words(background)}" +
                (ratio >= 4.5 ? " · At least 4.5 to 1" : " · Below 4.5 to 1");
            ((StackPanel)value.Parent).ToolTip = detail;
            AutomationProperties.SetName(value, $"{theme.Appearance}, {label} {ratio:F1} to 1. {detail}");
        }
        Show(0, "Body text", "primaryText", "appBackground");
        Show(1, "Save label", fg, bg);
        Show(2, "Selection", "selectedForeground", "selectedBackground");
    }
}
