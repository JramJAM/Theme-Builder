// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace JAMThemeBuilder;

/// <summary>A sample photo workspace. All colors come from the edited theme.</summary>
public class ThemePreview : Border
{
    private readonly Dictionary<string, SolidColorBrush> brushes = new();
    private readonly Border primary;
    private readonly TextBlock primaryLabel;
    private bool underlineHover;
    private bool outlinePressed;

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
        var nav = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9) };
        nav.Children.Add(Label("Gallery", "navigationText", 19, true, new Thickness(11, 0, 0, 16)));
        nav.Children.Add(Navigation("Library", "\uE8B9"));
        nav.Children.Add(Navigation("Albums", "\uE8B7", true));
        nav.Children.Add(Navigation("Favorites", "\uE734"));
        layout.Children.Add(new Border { Width = 132, Background = ColorFor("navigationBackground"), Child = nav });

        var content = new DockPanel { Margin = new Thickness(18, 14, 18, 16) };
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
        heading.Children.Add(Label("Edit album", "primaryText", 21, true));

        var panel = new Grid();
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star), MinWidth = 196 });
        content.Children.Add(new Border
        {
            Background = ColorFor("surface"), BorderBrush = ColorFor("decorativeBorder"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(13), Child = panel
        });
        panel.Children.Add(Landscape());
        var fields = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
        Grid.SetColumn(fields, 1);
        panel.Children.Add(fields);
        fields.Children.Add(Label("Album name", "secondaryText", 13, true));
        fields.Children.Add(new Border
        {
            Background = ColorFor("inputBackground"), BorderBrush = ColorFor("inputBorder"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
            Margin = new Thickness(0, 5, 0, 13), Padding = new Thickness(10, 6, 10, 6),
            Child = Label("Weekend away", "inputText", 14)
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
            CornerRadius = new CornerRadius(5), Margin = new Thickness(8, 0, 0, 0),
            BorderThickness = new Thickness(2), Padding = new Thickness(20, 5, 20, 5),
            Child = primaryLabel, ToolTip = "Sample only. Press and hold to preview the pressed colors."
        };
        actions.Children.Add(primary);
        primary.MouseEnter += (_, _) => ShowAction();
        primary.MouseLeave += (_, _) => ShowAction();
        primary.MouseLeftButtonDown += (_, _) => ShowAction(true);
        primary.MouseLeftButtonUp += (_, _) => ShowAction();
        // Register transient roles before the first palette update.
        ColorFor("primaryHover");
        ColorFor("onPrimaryHover");
        ColorFor("primaryPressed");
        ColorFor("onPrimaryPressed");
        ShowAction();
    }

    private void ShowAction(bool pressed = false)
    {
        bool hovering = !pressed && primary.IsMouseOver;
        primary.Background = ColorFor(pressed ? "primaryPressed" : hovering ? "primaryHover" : "primaryAction");
        primaryLabel.Foreground = ColorFor(pressed ? "onPrimaryPressed" : hovering ? "onPrimaryHover" : "onPrimaryAction");
        primary.BorderBrush = pressed && outlinePressed ? primaryLabel.Foreground : primary.Background;
        primaryLabel.TextDecorations = hovering && underlineHover ? TextDecorations.Underline : null;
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

    private Grid Landscape()
    {
        // Scale each ridge to the cover, keeping the sun circular at any aspect ratio.
        var cover = new Grid { Background = ColorFor("alternateSurface") };
        cover.SizeChanged += (_, _) => cover.Clip = new RectangleGeometry(new Rect(cover.RenderSize), 5, 5);
        cover.Children.Add(new Ellipse
        {
            Width = 44, Height = 44, Fill = ColorFor("graphicAccent"),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 13, 29, 0)
        });
        void Ridge(string path, double top, double opacity) => cover.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(path), Stretch = Stretch.Fill, Margin = new Thickness(0, top, 0, 0),
            Fill = ColorFor("primaryText"), Opacity = opacity
        });
        Ridge("M0,45 L40,0 66,28 85,16 129,56 180,21 200,42 V100 H0 Z", 25, .25);
        Ridge("M0,22 Q40,49 112,14 T200,6 V70 H0 Z", 47, .47);
        Ridge("M0,0 C65,4 120,40 200,11 V45 H0 Z", 72, 1);
        return cover;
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

    public void Update(JsonObject theme)
    {
        underlineHover = theme["treatments"]?["hover"]?.ToString() == "underline";
        outlinePressed = theme["treatments"]?["pressed"]?.ToString() == "inset-outline";
        ShowAction();
        foreach (var (role, brush) in brushes)
        {
            // Retain the last valid color while a hex value is being typed.
            var key = theme["roles"]?[role]?.ToString();
            var hex = key is null ? null : theme["swatches"]?[key]?.ToString();
            if (hex is { Length: 7 } && hex[0] == '#' &&
                uint.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
                brush.Color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        }
    }
}
