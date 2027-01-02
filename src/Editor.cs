// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private ThemeDraft draft = null!;
    internal ComboBox LinkField { get; private set; } = null!;
    private TextBox nameField = null!;
    private readonly Dictionary<string, SolidColorBrush> colors = new();
    private readonly Dictionary<string, string> originals = new();
    private readonly Dictionary<string, Button> usage = new();
    private readonly Dictionary<string, TextBlock> swatchLabels = new();
    private readonly Dictionary<string, Button> swatchButtons = new();
    private readonly Dictionary<string, Border> chips = new();
    internal readonly Dictionary<string, TextBox> Inputs = new();
    private string selectedColor = "s3";
    private bool sliding;
    private static SolidColorBrush BrushFor(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    private static Visibility VisibleWhen(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private void Populate(JsonObject theme) => Populate(new ThemeDraft(theme), reset: true);

    private void Populate(ThemeDraft active, bool reset = false)
    {
        draft = active;
        if (reset) variants.Reset(Session, creating ? -1 : Index, draft);
        Palette.Children.Clear();
        Identity.Children.Clear();
        Inputs.Clear();
        foreach (string key in ThemeFile.Swatches) AddSwatch(key);
        nameField = Field(Identity, "name");
        var description = Field(Identity, "description");
        description.TextWrapping = TextWrapping.Wrap;
        description.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        var appearance = new ComboBox
        {
            ItemsSource = new[] { "Light", "Dark" }, SelectedIndex = draft["appearance"] == "light" ? 0 : 1,
            MinHeight = 25, Padding = new Thickness(6, 1, 6, 1), FontSize = 13,
            VerticalContentAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Stretch
        };
        Labeled(Identity, "Theme appearance", appearance);
        LinkField = new ComboBox
        {
            DisplayMemberPath = nameof(ThemeLinkChoice.Label), MinHeight = 25,
            Padding = new Thickness(6, 1, 6, 1), FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center
        };
        var linkLabel = Labeled(Identity, "", LinkField);
        void RefreshLinks()
        {
            var choices = draft.LinkChoices(Session);
            linkLabel.Text = draft.LinkLabel;
            string help = draft.LinkHelp(choices.Length);
            LinkField.ToolTip = help;
            AutomationProperties.SetName(LinkField, linkLabel.Text);
            AutomationProperties.SetHelpText(LinkField, help);
            LinkField.ItemsSource = choices;
            LinkField.SelectedIndex = Array.FindIndex(choices, c => ThemeLinks.Same(c.Id, draft.LinkedId));
        }
        RefreshLinks();
        appearance.IsEnabled = LinkField.IsEnabled = !PartnerPending;
        if (PartnerPending)
        {
            appearance.ToolTip = LinkField.ToolTip = "Finish the other variant before changing this link.";
            ToolTipService.SetShowOnDisabled(appearance, true);
            ToolTipService.SetShowOnDisabled(LinkField, true);
        }
        LinkField.SelectionChanged += (_, _) =>
        {
            if (LinkField.SelectedItem is not ThemeLinkChoice choice || ThemeLinks.Same(choice.Id, draft.LinkedId)) return;
            draft.LinkedId = choice.Id;
            Changed();
        };
        appearance.SelectionChanged += (_, _) =>
        {
            if (appearance.SelectedItem is not string value) return;
            draft["appearance"] = value.ToLowerInvariant();
            RefreshLinks();
            Changed();
        };
        var dimming = Field(Identity, "scrimOpacity");
        const string guidance = "Enter a number from 0 (clear) to 1 (opaque). The default is " + ThemeFields.DefaultOpacity + ".";
        dimming.ToolTip = guidance;
        AutomationProperties.SetHelpText(dimming, guidance);
        SelectColor(reset ? "s3" : selectedColor);
        SelectTab(reset ? 0 : tab);
        if (reset) ClearRoles(this, new RoutedEventArgs());
        UpdateAssignments();
        UpdateSample();
    }

    private void UpdateSample()
    {
        ThemeName.Text = draft["name"];
        ThemeName.ToolTip = ThemeName.Text;
        Summary.Text = draft["description"];
        Summary.ToolTip = Summary.Text;
        Appearance.Text = draft.Appearance;
        RefreshComparison();
        UpdatePreviewWindow();
    }

    private void Changed()
    {
        editing = true;
        Announce();
        UpdateSample();
    }

    private static TextBlock Labeled(Panel parent, string label, Control input)
    {
        var group = new Grid { Margin = new Thickness(1, 1, 9, 1) };
        group.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(154) });
        group.ColumnDefinitions.Add(new ColumnDefinition());
        var text = new TextBlock { Text = label, FontSize = 12, Margin = new Thickness(0, 0, 5, 0),
            TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        text.SetResourceReference(ForegroundProperty, "TextFillColorSecondaryBrush");
        group.Children.Add(text);
        AutomationProperties.SetName(input, label);
        input.MaxHeight = 32;
        input.VerticalAlignment = VerticalAlignment.Stretch;
        Grid.SetColumn(input, 1);
        group.Children.Add(input);
        parent.Children.Add(group);
        return text;
    }

    private TextBox Field(Panel parent, string key)
    {
        var box = Inputs[key] = new TextBox { Text = draft[key], FontSize = 13, MinHeight = 25,
            VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 1, 5, 1) };
        Labeled(parent, key switch
        {
            "scrimOpacity" => ThemeFields.Words(key) + " (0–1)",
            "description" => "Description (optional)",
            _ => ThemeFields.Words(key)
        }, box);
        if (key == "description") box.ToolTip = box.Text;
        box.TextChanged += (_, _) =>
        {
            draft[key] = box.Text;
            if (key == "description") box.ToolTip = box.Text;
            Changed();
        };
        return box;
    }

    private void AddSwatch(string key)
    {
        var group = new DockPanel { Margin = new Thickness(1, 0, 1, 0) };
        Palette.Children.Add(group);
        string hex = draft[key];
        originals[key] = creating ? hex : Session.Themes[Index]!["swatches"]![key]!.ToString();
        var brush = colors[key];
        brush.Color = BrushFor(draft.Color(key)).Color;
        var title = new DockPanel { Margin = new Thickness(4, 0, 2, 0) };
        DockPanel.SetDock(title, Dock.Top);
        group.Children.Add(title);
        var roles = usage[key] = new Button { Padding = new Thickness(1, 0, 1, 0), Margin = new Thickness(0),
            MinHeight = 19, FontSize = 11, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Right };
        DockPanel.SetDock(roles, Dock.Right);
        title.Children.Add(roles);
        var label = swatchLabels[key] = new TextBlock { FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 3, 0), VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(label);
        roles.Click += (_, _) =>
        {
            SelectTab(2);
            FindRole.Clear();
            if (RoleFilter.SelectedValue as string == key) RoleFilter.SelectedIndex = 0;
            else RoleFilter.SelectedValue = key;
        };
        var box = Inputs[key] = new TextBox { Text = hex, FontFamily = new FontFamily("Consolas"), FontSize = 12,
            VerticalContentAlignment = VerticalAlignment.Center, MinWidth = 0, Margin = new Thickness(3, 0, 3, 0),
            Padding = new Thickness(4, 1, 1, 1), MinHeight = 25 };
        DockPanel.SetDock(box, Dock.Bottom);
        group.Children.Add(box);
        var sample = chips[key] = new Border { CornerRadius = new CornerRadius(4), Background = brush };
        var button = swatchButtons[key] = new Button { Style = (Style)FindResource("Chip"), Content = sample,
            HorizontalAlignment = HorizontalAlignment.Stretch };
        group.Children.Add(button);
        box.GotKeyboardFocus += (_, _) => SelectColor(key);
        box.TextChanged += (_, _) =>
        {
            draft[key] = box.Text;
            brush.Color = BrushFor(draft.Color(key)).Color;
            if (!sliding) SelectColor(key);
            else UpdateCompare();
            UpdateCellContrast(key);
            Changed();
        };
        button.Click += (_, _) =>
        {
            if (!Detached && !pickerVisible) ToggleInline(this, new RoutedEventArgs());
            SelectColor(key);
            Picker.Hue.Focus();
        };
    }

    private void SelectColor(string key)
    {
        selectedColor = key;
        foreach (var (swatch, chip) in chips)
        {
            var group = (DockPanel)swatchButtons[swatch].Parent;
            if (swatch == key) group.SetResourceReference(Panel.BackgroundProperty, "SubtleFillColorSecondaryBrush");
            else group.ClearValue(Panel.BackgroundProperty);
            chip.BorderThickness = new Thickness(swatch == key ? 2 : 0);
            chip.SetResourceReference(Border.BorderBrushProperty, "AccentTextFillColorPrimaryBrush");
        }
        Picker.SetColor(draft.Color(key));
        RefreshSwatchLabels();
        UpdateCompare();
    }

    private void UpdateCompare()
    {
        SwatchTitle.Text = swatchLabels[selectedColor].Text;
        SwatchTitle.ToolTip = swatchLabels[selectedColor].ToolTip;
        BeforeChip.Background = BrushFor(originals[selectedColor]);
        AfterChip.Background = colors[selectedColor];
        BeforeChip.ToolTip = BeforeValue.Text = originals[selectedColor];
        AfterChip.ToolTip = AfterValue.Text = draft.Color(selectedColor);
        ResetButton.IsEnabled = !string.Equals(originals[selectedColor], draft[selectedColor], StringComparison.OrdinalIgnoreCase);
    }

    private void ResetColor(object sender, RoutedEventArgs e) => Inputs[selectedColor].Text = originals[selectedColor];
}
