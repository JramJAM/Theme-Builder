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
    private readonly DockPanel nav = new();
    private readonly StackPanel links = new();
    private readonly TextBlock gallery;
    private readonly Border navigation;
    private readonly DockPanel content = new();
    private readonly Border panel;
    private readonly TextBlock edit;
    private bool comparing;
    internal event Action<string>? StateChanged;

    public ThemePreview()
    {
        AutomationProperties.SetName(this, "Sample photo album using the selected theme");
        CornerRadius = new CornerRadius(4);
        BorderThickness = new Thickness(1);
        BorderBrush = ColorFor("decorativeBorder");
        Background = ColorFor("appBackground");
        SizeChanged += (_, _) =>
        {
            Clip = new RectangleGeometry(new Rect(RenderSize), 4, 4);
            ArrangeSample(comparing);
        };

        var layout = new DockPanel();
        Child = layout;
        nav.VerticalAlignment = VerticalAlignment.Top;
        nav.Children.Add(gallery = Label("Gallery", "navigationText", 18, true));
        nav.Children.Add(links);
        links.Children.Add(Navigation("Library", "\uE8B9"));
        links.Children.Add(Navigation("Albums", "\uE8B7", true));
        links.Children.Add(Navigation("Favorites", "\uE734"));
        layout.Children.Add(navigation = new Border { Width = 158, Background = ColorFor("navigationBackground"), Child = nav });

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
        heading.Children.Add(edit = Label("Edit album", "primaryText", 18, true));

        var photo = new DockPanel();
        content.Children.Add(panel = new Border
        {
            Background = ColorFor("surface"), BorderBrush = ColorFor("decorativeBorder"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = photo
        });
        var fields = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
        DockPanel.SetDock(fields, Dock.Bottom);
        photo.Children.Add(fields);
        photo.Children.Add(cover);
        cover.MinHeight = 64;
        fields.Children.Add(Label("Album name", "secondaryText", 13, true));
        fields.Children.Add(new Border
        {
            Background = ColorFor("inputBackground"), BorderBrush = ColorFor("inputBorder"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
            Margin = new Thickness(0, 6, 0, 12), Padding = new Thickness(10, 8, 10, 8),
            Child = Label("Weekend away", "inputText", 14)
        });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        fields.Children.Add(actions);
        var cancel = Label("Cancel", "onSecondaryAction", 13);
        cancel.TextAlignment = TextAlignment.Center;
        actions.Children.Add(new Border
        {
            Background = ColorFor("secondaryAction"), BorderBrush = ColorFor("controlBorder"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5),
            Width = 78, Padding = new Thickness(0, 6, 0, 6), Child = cancel
        });
        primaryLabel = Label("Save", "onPrimaryAction", 13, true);
        primaryLabel.TextAlignment = TextAlignment.Center;
        primary = new Border
        {
            CornerRadius = new CornerRadius(5), Child = primaryLabel,
            Width = 78, BorderThickness = new Thickness(1), Padding = new Thickness(0, 6, 0, 6),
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
        ArrangeSample(false);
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

    internal void ArrangeSample(bool comparison)
    {
        comparing = comparison;
        bool compact = comparison || ActualWidth < 505;
        bool narrow = ActualWidth < 340;
        DockPanel.SetDock(navigation, compact ? Dock.Top : Dock.Left);
        DockPanel.SetDock(gallery, compact ? Dock.Left : Dock.Top);
        navigation.Width = compact ? double.NaN : Math.Clamp(ActualWidth * .23, 136, 180);
        nav.Margin = compact ? new Thickness(9, 6, 9, 6) : new Thickness(10, 18, 10, 10);
        gallery.Margin = compact ? new Thickness(2, 0, 4, 0) : new Thickness(10, 0, 0, 16);
        gallery.FontSize = compact ? 14 : 18;
        gallery.Visibility = ActualWidth < 282 ? Visibility.Collapsed : Visibility.Visible;
        edit.FontSize = compact ? 16 : 18;
        links.Orientation = compact ? Orientation.Horizontal : Orientation.Vertical;
        links.HorizontalAlignment = compact ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        foreach (Border item in links.Children)
        {
            item.Padding = compact ? new Thickness(5, 4, 5, 4) : new Thickness(10, 7, 0, 7);
            var row = (StackPanel)item.Child;
            row.Children[0].Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
            ((TextBlock)row.Children[0]).Margin = new Thickness(0, 0, compact ? 4 : 9, 0);
            ((TextBlock)row.Children[1]).FontSize = compact ? 12 : 13;
        }
        content.Margin = new Thickness(compact ? 11 : 18);
        panel.Padding = new Thickness(compact ? 9 : 13);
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
