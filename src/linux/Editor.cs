// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Text.Json.Nodes;
using Gtk;
using static JAMThemeBuilder.Controls;

namespace JAMThemeBuilder;

internal sealed partial class MainWindow
{
    private JsonObject draft = null!;
    private readonly Label title = Text("", "title-1", true), summary = Text("", "dim-label", true);
    private readonly Label appearanceLabel = Text("");
    internal readonly Notebook Tabs = Notebook.New();
    internal readonly AlbumPreview Preview = new();
    internal readonly Dictionary<string, Entry> Fields = new();
    internal readonly Dictionary<string, DropDown> Choices = new();
    internal readonly TextView Description = TextView.New();
    private readonly Dictionary<string, string> colors = new();
    private readonly Dictionary<string, DrawingArea> samples = new();
    private bool loading;

    private void BuildEditor()
    {
        var heading = Row();
        var info = Column(3);
        info.Append(title);
        info.Append(summary);
        heading.Append(info);
        actions.Append(Command("Edit", Edit));
        actions.Append(Command("Remove", Remove));
        draftActions.Append(Command("Cancel", CancelEdit));
        draftActions.Append(Command("Apply", ApplyDraft, "Apply to the collection (Ctrl+Enter)", true));
        heading.Append(actions);
        heading.Append(draftActions);
        workspace.Append(heading);
        var caption = Row();
        caption.Append(Text("Live preview", "heading", true));
        caption.Append(appearanceLabel);
        workspace.Append(caption);
        Preview.Widget.Vexpand = false;
        workspace.Append(Preview.Widget);
        Tabs.Vexpand = true;
        Tabs.Scrollable = true;
        Tabs.HeightRequest = 188;
        workspace.Append(Tabs);
        var palette = Column(14);
        var swatches = Row(10);
        swatches.Homogeneous = true;
        foreach (var key in ThemeFile.Swatches)
        {
            var group = Column(6);
            var button = Button.New();
            button.TooltipText = $"Choose color for {key}";
            button.Child = samples[key] = Chip(() => colors[key], 78);
            button.OnClicked += (_, _) => ChooseColor(key);
            group.Append(button);
            group.Append(Field(key, key, value =>
            {
                draft["swatches"]![key] = value;
                if (ThemeFields.IsHex(value)) ShowColor(key, value);
            }));
            Fields[key].AddCssClass("monospace");
            Fields[key].TooltipText = $"{key} hex color (#RRGGBB)";
            swatches.Append(group);
        }
        palette.Append(swatches);
        palette.Append(Text("Choose a color or type its hex value to update every role using it."));
        Page("Colors", palette);

        var details = Form();
        details.Attach(Field("name", "Name", value => draft["name"] = value), 0, 0, 3, 1);
        details.Attach(Field("id", "Unique ID", value => draft["id"] = value), 3, 0, 3, 1);
        Description.WrapMode = WrapMode.WordChar;
        Description.Buffer!.OnChanged += (_, _) => Change(() => draft["description"] = Description.Buffer.Text);
        var description = Scroll(Description);
        description.HasFrame = true;
        description.MinContentHeight = 48;
        details.Attach(Labeled("Description", Description, description), 0, 1, 6, 1);
        details.Attach(Choice("appearance", "Appearance", ["light", "dark"],
            value => draft["appearance"] = value), 0, 2, 2, 1);
        details.Attach(Field("sourceOrder", "Source order",
            value => draft["sourceOrder"] = ThemeFields.SourceOrder(value)), 2, 2, 2, 1);
        details.Attach(Field("collectionVersion", "Collection version", _ => { }), 4, 2, 2, 1);
        details.Attach(Text("Theme and collection use schema version 2.", "dim-label"), 0, 3, 6, 1);
        Page("Details", details);

        var roles = Form();
        foreach (var (i, key) in ThemeFile.Roles.Index())
            roles.Attach(Choice(key, ThemeFields.Words(key), ThemeFile.Swatches.ToArray(),
                value => draft["roles"]![key] = value), i % 2, i / 2, 1, 1);
        Page("Color roles", roles);
        var treatments = Form();
        foreach (var (i, key) in ThemeFields.Treatments.Index())
            treatments.Attach(Field(key, ThemeFields.Words(key), value => draft["treatments"]![key] = value),
                i % 3, i / 3, 1, 1);
        treatments.Attach(Field("scrimOpacity", "Scrim opacity (0–1)",
            value => draft["treatments"]!["scrimOpacity"] = ThemeFields.Opacity(value)), 2, 1, 1, 1);
        Page("Treatments", treatments);
    }

    private static Grid Form()
    {
        var grid = Grid.New();
        grid.ColumnHomogeneous = true;
        grid.ColumnSpacing = 14;
        grid.RowSpacing = 10;
        return grid;
    }

    private void Page(string label, Widget content)
    {
        content.Valign = Align.Start;
        Tabs.AppendPage(Scroll(content.Inset(14)), Text(label));
    }

    private static Box Labeled(string label, Widget widget, Widget? container = null)
    {
        var group = Column(4);
        var caption = Text(label);
        caption.MnemonicWidget = widget;
        group.Append(caption);
        group.Append(container ?? widget);
        return group;
    }

    private Box Field(string key, string label, Action<string> set)
    {
        var entry = Fields[key] = Entry.New();
        entry.SetWidthChars(8);
        entry.Hexpand = true;
        entry.OnChanged += (_, _) => Change(() => set(entry.GetText()));
        return Labeled(label, entry);
    }

    private Box Choice(string key, string name, string[] options, Action<string> set)
    {
        var choice = Choices[key] = DropDown.NewFromStrings(options);
        if (key != "appearance")
        {
            var factory = SignalListItemFactory.New();
            factory.OnBind += (_, args) =>
            {
                var item = (ListItem)args.Object;
                var value = options[item.GetPosition()];
                var row = Row(10);
                var chip = Chip(() => colors[value], 16);
                chip.Hexpand = false;
                chip.WidthRequest = 32;
                row.Append(chip);
                row.Append(Text(value));
                item.Child = row;
            };
            choice.Factory = factory;
        }
        choice.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() == "selected" && choice.Selected < options.Length)
                Change(() => set(options[choice.Selected]));
        };
        return Labeled(name, choice);
    }

    private void Change(Action change)
    {
        if (loading || draft == null) return;
        change();
        editing = true;
        UpdateSample();
        string? bad = ThemeFile.Swatches.FirstOrDefault(key => !ThemeFields.IsHex(Fields[key].GetText()));
        Announce(bad == null ? null : $"Enter a six-digit hex color for {bad}, such as #2266CC.");
    }

    private void Populate(JsonObject theme)
    {
        loading = true;
        draft = theme;
        foreach (var key in ThemeFile.Swatches)
        {
            var hex = theme["swatches"]![key]!.ToString();
            Fields[key].SetText(hex);
            ShowColor(key, hex);
        }
        foreach (var key in new[] { "name", "id", "sourceOrder" }) Fields[key].SetText(theme[key]!.ToString());
        Description.Buffer!.Text = theme["description"]!.ToString();
        Fields["collectionVersion"].SetText(Session.Document["collectionVersion"]!.ToString());
        Choices["appearance"].Selected = theme["appearance"]!.ToString() == "dark" ? 1u : 0u;
        foreach (var key in ThemeFile.Roles)
            Choices[key].Selected = (uint)(theme["roles"]![key]!.ToString()[1] - '1');
        foreach (var key in ThemeFields.Treatments.Append("scrimOpacity"))
            Fields[key].SetText(theme["treatments"]![key]!.ToString());
        Tabs.Page = 0;
        loading = false;
        UpdateSample();
    }

    private void ShowColor(string key, string hex)
    {
        colors[key] = hex;
        samples[key].QueueDraw();
    }

    private async void ChooseColor(string key)
    {
        var old = colors[key];
        var original = Fields[key].GetText();
        void PreviewColor(string value)
        {
            draft["swatches"]![key] = value;
            ShowColor(key, value);
            UpdateSample();
        }
        var picker = new ColorPicker(Window, old, PreviewColor);
        string? accepted = await picker.ShowAsync();
        PreviewColor(old);
        draft["swatches"]![key] = original;
        if (accepted != null && accepted != original) Fields[key].SetText(accepted);
    }

    private void UpdateSample()
    {
        title.SetText(draft["name"]!.ToString());
        summary.SetText(draft["description"]!.ToString().ReplaceLineEndings(" "));
        summary.TooltipText = draft["description"]!.ToString();
        appearanceLabel.SetText(draft["appearance"]!.ToString() == "light" ? "Light theme" : "Dark theme");
        Preview.Update(draft);
    }
}
