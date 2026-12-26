// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private ThemeDraft draft = null!;
    private TextBox nameField = null!;
    private readonly Dictionary<string, SolidColorBrush> colors = new();
    private static SolidColorBrush BrushFor(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    private void Populate(JsonObject theme)
    {
        draft = new ThemeDraft(Session, theme);
        Tabs.SelectedIndex = 0;
        foreach (Panel panel in new Panel[] { Palette, Identity, DescriptionPanel, Metadata, Roles, Treatments })
            panel.Children.Clear();
        colors.Clear();
        foreach (string key in ThemeFile.Swatches) AddSwatch(key);

        nameField = Field(Identity, "name");
        Field(Identity, "id");
        var description = Field(DescriptionPanel, "description");
        description.TextWrapping = TextWrapping.Wrap;
        description.MaxLines = 3;
        description.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Choice(Metadata, "appearance");
        Field(Metadata, "sourceOrder");
        Field(Metadata, "collectionVersion");
        foreach (string key in ThemeFile.Roles) Choice(Roles, key);
        foreach (string key in ThemeFields.TreatmentFields) Field(Treatments, key);
        UpdateSample();
    }

    private void UpdateSample()
    {
        ThemeName.Text = draft["name"];
        Summary.Text = draft["description"];
        Summary.ToolTip = Summary.Text;
        Appearance.Text = draft.Appearance;
        Preview.Update(draft);
    }

    private void Changed()
    {
        editing = true;
        Announce(draft.ColorWarning);
        UpdateSample();
    }

    private static void Labeled(Panel parent, string label, Control input)
    {
        var group = new StackPanel { Margin = new Thickness(6, 2, 6, 8) };
        group.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 4) });
        AutomationProperties.SetName(input, label);
        group.Children.Add(input);
        parent.Children.Add(group);
    }

    private TextBox Field(Panel parent, string key)
    {
        var box = new TextBox { Text = draft[key], MinHeight = 32 };
        Labeled(parent, ThemeFields.Words(key), box);
        box.TextChanged += (_, _) => { draft[key] = box.Text; Changed(); };
        return box;
    }

    private void Choice(Panel parent, string key)
    {
        var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 32 };
        foreach (var option in ThemeFields.Choices(key))
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            if (colors.TryGetValue(option, out var brush))
                row.Children.Add(new Border { Width = 32, Height = 16, Background = brush,
                    CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 10, 0) });
            row.Children.Add(new TextBlock { Text = option });
            var item = new ComboBoxItem { Content = row, Tag = option };
            AutomationProperties.SetName(item, option);
            combo.Items.Add(item);
            if (option == draft[key]) combo.SelectedItem = item;
        }
        Labeled(parent, ThemeFields.Words(key), combo);
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is ComboBoxItem item) { draft[key] = (string)item.Tag; Changed(); }
        };
    }

    private void AddSwatch(string key)
    {
        var group = new StackPanel { Margin = new Thickness(5, 0, 5, 0) };
        Palette.Children.Add(group);
        var hex = draft[key];
        var brush = colors[key] = BrushFor(hex);
        var sample = new Border { Height = 84, CornerRadius = new CornerRadius(5), Background = brush };
        var button = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch, Content = sample, Padding = new Thickness(2), Margin = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch, ToolTip = $"Choose color for {key}"
        };
        AutomationProperties.SetName(button, $"Choose color for {key}");
        group.Children.Add(button);
        group.Children.Add(new TextBlock { Text = key, Margin = new Thickness(1, 5, 0, 4), FontWeight = FontWeights.SemiBold });
        var box = new TextBox { Text = hex, FontFamily = new FontFamily("Consolas"), FontSize = 14,
            Padding = new Thickness(6, 5, 4, 5), MinHeight = 32, ToolTip = "Enter #RRGGBB" };
        AutomationProperties.SetName(box, $"{key} hex color");
        group.Children.Add(box);

        box.TextChanged += (_, _) =>
        {
            draft[key] = box.Text;
            brush.Color = BrushFor(draft.Color(key)).Color;
            Changed();
        };
        button.Click += (_, _) =>
        {
            var old = draft.Color(key);
            void PreviewColor(string value)
            {
                draft.PreviewColor(key, value);
                brush.Color = BrushFor(value).Color;
                UpdateSample();
            }
            var picker = new ColorPicker(old, PreviewColor) { Owner = this };
            bool accepted = picker.ShowDialog() == true;
            PreviewColor(old);
            if (accepted) box.Text = picker.Hex;
        };
    }
}
