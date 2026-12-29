// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace JAMThemeBuilder;

/// <summary>A sample photo workspace. All colors come from the edited theme.</summary>
public class ThemePreview : Border
{
    private readonly Dictionary<string, SolidColorBrush> brushes = new();
    private readonly Border primary;
    private readonly TextBlock primaryLabel;
    private readonly Border focusRing;
    private Brush focusEdge = Brushes.Black;
    private string state = "Normal";
    private readonly AlbumCover cover = new();
    private readonly Grid panel = new();
    private readonly Grid fields = new();
    private readonly Border navigation;
    internal event Action<string>? StateChanged;

    public ThemePreview()
    {
        AutomationProperties.SetName(this, "Sample photo album using the selected theme");
        CornerRadius = new CornerRadius(9);
        BorderThickness = new Thickness(1);
        BorderBrush = ColorFor("decorativeBorder");
        Background = ColorFor("appBackground");
        SizeChanged += (_, _) => Clip = new RectangleGeometry(new Rect(RenderSize), 9, 9);

        var layout = new DockPanel();
        Child = layout;
        var nav = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(9, 23, 9, 9) };
        nav.Children.Add(Label("Gallery", "navigationText", 19, true, new Thickness(11, 0, 0, 16)));
        nav.Children.Add(Navigation("Library", "\uE8B9"));
        nav.Children.Add(Navigation("Albums", "\uE8B7", true));
        nav.Children.Add(Navigation("Favorites", "\uE734"));
        layout.Children.Add(navigation = new Border { Width = 158, Background = ColorFor("navigationBackground"), Child = nav });

        var content = new DockPanel { Margin = new Thickness(15, 12, 15, 14) };
        layout.Children.Add(content);
        var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(heading, Dock.Top);
        content.Children.Add(heading);
        var status = new Border
        {
            Background = ColorFor("successBackground"), CornerRadius = new CornerRadius(12),
            Padding = new Thickness(10, 4, 10, 4), VerticalAlignment = VerticalAlignment.Center,
            Child = Label("✓  Synced", "successForeground", 12, true)
        };
        DockPanel.SetDock(status, Dock.Right);
        heading.Children.Add(status);
        heading.Children.Add(Label("Edit album", "primaryText", 18, true));

        panel.ColumnDefinitions.Add(new ColumnDefinition());
        panel.ColumnDefinitions.Add(new ColumnDefinition());
        panel.RowDefinitions.Add(new RowDefinition());
        panel.RowDefinitions.Add(new RowDefinition());
        content.Children.Add(new Border
        {
            Background = ColorFor("surface"), BorderBrush = ColorFor("decorativeBorder"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(8), Child = panel
        });
        panel.Children.Add(cover);
        panel.Children.Add(fields);
        fields.ColumnDefinitions.Add(new ColumnDefinition());
        fields.ColumnDefinitions.Add(new ColumnDefinition());
        fields.ColumnDefinitions.Add(new ColumnDefinition());
        fields.RowDefinitions.Add(new RowDefinition());
        fields.RowDefinitions.Add(new RowDefinition());
        fields.RowDefinitions.Add(new RowDefinition());
        fields.Children.Add(Label("Album name", "secondaryText", 13, true));
        fields.Children.Add(new Border
        {
            Background = ColorFor("inputBackground"), BorderBrush = ColorFor("inputBorder"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10, 6, 10, 6), Child = Label("Weekend away", "inputText", 14)
        });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        fields.Children.Add(actions);
        actions.Children.Add(new Border
        {
            Background = ColorFor("secondaryAction"), BorderBrush = ColorFor("controlBorder"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5),
            Padding = new Thickness(16, 6, 16, 6), Child = Label("Cancel", "onSecondaryAction", 13)
        });
        primaryLabel = Label("Save", "onPrimaryAction", 13, true);
        primary = new Border
        {
            CornerRadius = new CornerRadius(5), Child = primaryLabel,
            BorderThickness = new Thickness(1), Padding = new Thickness(21, 6, 21, 6),
            ToolTip = "Sample only. Press and hold to preview the pressed colors."
        };
        primary.Focusable = true;
        AutomationProperties.SetName(primary, "Sample Save button");
        primary.GotKeyboardFocus += (_, _) => ShowAction();
        primary.LostKeyboardFocus += (_, _) => ShowAction();
        primary.KeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.None || e.Key is not (Key.Space or Key.Enter)) return;
            ShowAction(true);
            e.Handled = true;
        };
        primary.KeyUp += (_, e) =>
        {
            if (e.Key is Key.Space or Key.Enter) ShowAction();
        };
        // Leave a contrasting gap even when the ring shares the button's color.
        focusRing = new Border
        {
            Child = primary, CornerRadius = new CornerRadius(9), Margin = new Thickness(4, -4, -4, -4),
            BorderThickness = new Thickness(2), Padding = new Thickness(2)
        };
        actions.Children.Add(focusRing);
        primary.MouseEnter += (_, _) => ShowAction();
        primary.MouseLeave += (_, _) => ShowAction();
        primary.MouseLeftButtonDown += (_, _) => ShowAction(true);
        primary.MouseLeftButtonUp += (_, _) => ShowAction();
        SizeChanged += (_, _) => ArrangeSample();
        foreach (var mode in EditorLayout.States)
        {
            var (bg, fg) = EditorLayout.ButtonRoles(mode);
            ColorFor(bg);
            ColorFor(fg);
        }
        ColorFor("focusIndicator");
        ShowAction();
    }

    internal void SetState(string mode)
    {
        state = mode;
        primary.IsEnabled = state != "Disabled";
        ShowAction();
    }

    private void ArrangeSample()
    {
        bool stacked = Window.GetWindow(this) is PreviewWindow || ActualWidth < 650;
        bool compact = ActualWidth < 600;
        navigation.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        navigation.Width = ActualWidth < 850 ? 134 : 164;
        panel.RowDefinitions[1].Height = stacked ? GridLength.Auto : new(0);
        panel.ColumnDefinitions[1].Width = stacked ? new(0) : new(1.1, GridUnitType.Star);
        Grid.SetRow(fields, stacked ? 1 : 0);
        Grid.SetColumn(fields, stacked ? 0 : 1);
        fields.Margin = stacked ? new Thickness(0, 10, 0, 0) : new Thickness(16, 0, 0, 0);
        fields.VerticalAlignment = VerticalAlignment.Center;
        for (int i = 0; i < 3; i++)
        {
            var item = (FrameworkElement)fields.Children[i];
            bool line = stacked && !compact;
            Grid.SetRow(item, line ? 0 : i);
            Grid.SetColumn(item, line ? i : 0);
            fields.RowDefinitions[i].Height = GridLength.Auto;
            fields.ColumnDefinitions[i].Width = line ? (i == 1 ? new(1, GridUnitType.Star) : GridLength.Auto) :
                i == 0 ? new(1, GridUnitType.Star) : new(0);
            if (i == 1) item.Margin = line ? new Thickness(12, 0, 12, 0) : new Thickness(0, 4, 0, 9);
        }
    }

    private void ShowAction(bool pressed = false)
    {
        string actual = state == "Disabled" ? state : pressed || state == "Pressed" ? "Pressed" :
            primary.IsMouseOver ? "Hover" : primary.IsKeyboardFocused ? "Focus" : state;
        var (bg, fg) = EditorLayout.ButtonRoles(actual);
        primary.Background = ColorFor(bg);
        primaryLabel.Foreground = ColorFor(fg);
        primary.BorderBrush = actual switch
        {
            "Hover" or "Pressed" => primaryLabel.Foreground,
            "Disabled" => ColorFor("controlBorder"),
            _ => primary.Background
        };
        primaryLabel.RenderTransform = actual == "Pressed" ? new TranslateTransform(0, 1) : Transform.Identity;
        bool focused = state == "Focus" || primary.IsKeyboardFocused;
        focusRing.BorderBrush = focused ? ColorFor("focusIndicator") : null;
        focusRing.Background = focused ? focusEdge : null;
        StateChanged?.Invoke(actual);
    }

    private Border Navigation(string title, string glyph, bool selected = false)
    {
        var role = selected ? "selectedForeground" : "navigationText";
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var icon = Label(glyph, role, 14, false, new Thickness(0, 0, 9, 0));
        icon.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        row.Children.Add(icon);
        row.Children.Add(Label(title, role, 13, selected));
        return new Border
        {
            Background = selected ? ColorFor("selectedBackground") : null,
            BorderBrush = selected ? ColorFor("selectedBorder") : null,
            CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 2, 0, 2), Padding = new Thickness(10, 7, 0, 7), Child = row
        };
    }

    private TextBlock Label(string text, string role, double size, bool bold = false, Thickness margin = default) =>
        new()
        {
            Text = text, Foreground = ColorFor(role), FontSize = size, Margin = margin,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center
        };

    private SolidColorBrush ColorFor(string role)
    {
        if (!brushes.TryGetValue(role, out var brush))
            brushes.Add(role, brush = new SolidColorBrush());
        return brush;
    }

    internal void Update(ThemeDraft theme)
    {
        cover.Update(theme);
        focusEdge = EditorLayout.Contrast(theme.RoleHex("focusIndicator"), "#000000") >= 4.5
            ? Brushes.Black : Brushes.White;
        ShowAction();
        foreach (var (role, brush) in brushes)
        {
            var hex = theme.RoleHex(role);
            var rgb = uint.Parse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            brush.Color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        }
    }
}
