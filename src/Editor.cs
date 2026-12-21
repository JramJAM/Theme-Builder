// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private JsonObject draft = null!;
    private string version = "";
    private TextBox nameField = null!;
    private readonly Dictionary<string, SolidColorBrush> colors = new();
    private static SolidColorBrush BrushFor(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    private void Populate(JsonObject theme)
    {
        draft = theme;
        version = Session.Document["collectionVersion"]!.ToString();
        Tabs.SelectedIndex = 0;
        foreach (Panel panel in new Panel[] { Palette, Identity, DescriptionPanel, Metadata, Roles, Treatments })
            panel.Children.Clear();
        colors.Clear();
        foreach (string key in ThemeFile.Swatches) AddSwatch(key);

        nameField = Field(Identity, "Name", draft["name"]!, text => draft["name"] = text);
        Field(Identity, "Unique ID", draft["id"]!, text => draft["id"] = text);
        var description = Field(DescriptionPanel, "Description", draft["description"]!, text => draft["description"] = text);
        description.TextWrapping = TextWrapping.Wrap;
        description.MaxLines = 3;
        description.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Choice(Metadata, "Appearance", ["light", "dark"], draft["appearance"]!.ToString(), text => draft["appearance"] = text);
        Field(Metadata, "Source order", draft["sourceOrder"]!, text =>
            draft["sourceOrder"] = int.TryParse(text, out var order) ? JsonValue.Create(order) : JsonValue.Create(text));
        Field(Metadata, "Collection version", version, text => version = text);

        var roles = draft["roles"]!.AsObject();
        foreach (string key in ThemeFile.Roles)
            Choice(Roles, Words(key), ThemeFile.Swatches, roles[key]!.ToString(), text => roles[key] = text);
        var treatments = draft["treatments"]!.AsObject();
        foreach (string key in new[] { "hover", "pressed", "selected", "focus", "disabled" })
            Field(Treatments, Words(key), treatments[key]!, text => treatments[key] = text);
        Field(Treatments, "Scrim opacity (0–1)", treatments["scrimOpacity"]!, text =>
            treatments["scrimOpacity"] = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var opacity)
                ? JsonValue.Create(opacity) : JsonValue.Create(text));
        UpdateSample();
    }

    private static string Words(string key) =>
        char.ToUpperInvariant(key[0]) + Regex.Replace(key[1..], "[A-Z]", m => " " + m.Value.ToLowerInvariant());

    private void UpdateSample()
    {
        ThemeName.Text = draft["name"]!.ToString();
        Summary.Text = draft["description"]!.ToString();
        Summary.ToolTip = Summary.Text;
        Appearance.Text = draft["appearance"]!.ToString() == "light" ? "Light theme" : "Dark theme";
        Preview.Update(draft);
    }

    private void Changed()
    {
        editing = true;
        Announce();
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

    private TextBox Field(Panel parent, string label, JsonNode value, Action<string> set)
    {
        var box = new TextBox { Text = value.ToString(), MinHeight = 32 };
        Labeled(parent, label, box);
        box.TextChanged += (_, _) => { set(box.Text); Changed(); };
        return box;
    }

    private void Choice(Panel parent, string label, IReadOnlyList<string> options, string current, Action<string> set)
    {
        var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 32 };
        foreach (var option in options)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            if (colors.TryGetValue(option, out var brush))
                row.Children.Add(new Border { Width = 32, Height = 16, Background = brush,
                    CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 10, 0) });
            row.Children.Add(new TextBlock { Text = option });
            var item = new ComboBoxItem { Content = row, Tag = option };
            AutomationProperties.SetName(item, option);
            combo.Items.Add(item);
            if (option == current) combo.SelectedItem = item;
        }
        Labeled(parent, label, combo);
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is ComboBoxItem item) { set((string)item.Tag); Changed(); }
        };
    }

    private void AddSwatch(string key)
    {
        var group = new StackPanel { Margin = new Thickness(5, 0, 5, 0) };
        Palette.Children.Add(group);
        var swatches = draft["swatches"]!.AsObject();
        var hex = swatches[key]!.ToString();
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
            swatches[key] = box.Text;
            bool valid = Regex.IsMatch(box.Text, @"\A#[0-9a-fA-F]{6}\z");
            if (valid) brush.Color = BrushFor(box.Text).Color;
            Changed();
            if (!valid) Announce($"Enter a six-digit hex color for {key}, such as #2266CC.");
        };
        button.Click += (_, _) =>
        {
            var original = box.Text;
            var oldColor = brush.Color;
            var picker = new ColorPicker($"#{oldColor.R:X2}{oldColor.G:X2}{oldColor.B:X2}", value =>
            {
                swatches[key] = value;
                brush.Color = BrushFor(value).Color;
                UpdateSample();
            }) { Owner = this };
            bool accepted = picker.ShowDialog() == true;
            swatches[key] = original;
            brush.Color = oldColor;
            UpdateSample();
            if (accepted) box.Text = picker.Hex;
        };
    }
}
