// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Text.Json.Nodes;
using Gtk;
using static JAMThemeBuilder.Controls;

namespace JAMThemeBuilder;

internal sealed partial class MainWindow
{
    private ThemeDraft draft = null!;
    private readonly Label title = Text("", "title-1", true), summary = Text("", "dim-label", true);
    private readonly Label appearanceLabel = Text("");
    internal readonly Notebook Tabs = Notebook.New();
    internal readonly AlbumPreview Preview = new();
    internal readonly Dictionary<string, Entry> Fields = new();
    internal readonly Dictionary<string, DropDown> Choices = new();
    internal readonly TextView Description = TextView.New();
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
            button.Child = samples[key] = Chip(() => draft.Color(key), 78);
            button.OnClicked += (_, _) => ChooseColor(key);
            group.Append(button);
            group.Append(Field(key));
            Fields[key].AddCssClass("monospace");
            Fields[key].TooltipText = $"{key} hex color (#RRGGBB)";
            swatches.Append(group);
        }
        palette.Append(swatches);
        palette.Append(Text("Choose a color or type its hex value to update every role using it."));
        Page("Colors", palette);

        var details = Form();
        details.Attach(Field("name"), 0, 0, 3, 1);
        details.Attach(Field("id"), 3, 0, 3, 1);
        Description.WrapMode = WrapMode.WordChar;
        Description.Buffer!.OnChanged += (_, _) => Change("description", Description.Buffer.Text ?? "");
        var description = Scroll(Description);
        description.HasFrame = true;
        description.MinContentHeight = 48;
        details.Attach(Labeled("Description", Description, description), 0, 1, 6, 1);
        details.Attach(Choice("appearance"), 0, 2, 2, 1);
        details.Attach(Field("sourceOrder"), 2, 2, 2, 1);
        details.Attach(Field("collectionVersion"), 4, 2, 2, 1);
        details.Attach(Text("Theme and collection use schema version 2.", "dim-label"), 0, 3, 6, 1);
        Page("Details", details);

        var roles = Form();
        foreach (var (i, key) in ThemeFile.Roles.Index())
            roles.Attach(Choice(key), i % 2, i / 2, 1, 1);
        Page("Color roles", roles);
        var treatments = Form();
        foreach (var (i, key) in ThemeFields.TreatmentFields.Index())
            treatments.Attach(Field(key), i % 3, i / 3, 1, 1);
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

    private Box Field(string key)
    {
        var entry = Fields[key] = Entry.New();
        entry.SetWidthChars(8);
        entry.Hexpand = true;
        entry.OnChanged += (_, _) => Change(key, entry.GetText());
        return Labeled(ThemeFields.Words(key), entry);
    }

    private Box Choice(string key)
    {
        var options = ThemeFields.Choices(key);
        var choice = Choices[key] = DropDown.NewFromStrings(options);
        if (key != "appearance")
        {
            var factory = SignalListItemFactory.New();
            factory.OnBind += (_, args) =>
            {
                var item = (ListItem)args.Object;
                var value = options[item.GetPosition()];
                var row = Row(10);
                var chip = Chip(() => draft.Color(value), 16);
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
                Change(key, options[choice.Selected]);
        };
        return Labeled(ThemeFields.Words(key), choice);
    }

    private void Change(string key, string value)
    {
        if (loading || draft == null) return;
        draft[key] = value;
        if (samples.TryGetValue(key, out var sample)) sample.QueueDraw();
        editing = true;
        UpdateSample();
        Announce(draft.ColorWarning);
    }

    private void Populate(JsonObject theme)
    {
        loading = true;
        draft = new ThemeDraft(Session, theme);
        foreach (var (key, field) in Fields) field.SetText(draft[key]);
        foreach (var sample in samples.Values) sample.QueueDraw();
        Description.Buffer!.Text = draft["description"];
        foreach (var (key, choice) in Choices)
            choice.Selected = (uint)Array.IndexOf(ThemeFields.Choices(key), draft[key]);
        Tabs.Page = 0;
        loading = false;
        UpdateSample();
    }

    private async void ChooseColor(string key)
    {
        var old = draft.Color(key);
        var original = Fields[key].GetText();
        void PreviewColor(string value)
        {
            draft.PreviewColor(key, value);
            samples[key].QueueDraw();
            UpdateSample();
        }
        var picker = new ColorPicker(Window, old, PreviewColor);
        string? accepted = await picker.ShowAsync();
        PreviewColor(old);
        if (accepted != null && accepted != original) Fields[key].SetText(accepted);
    }

    private void UpdateSample()
    {
        title.SetText(draft["name"]);
        summary.SetText(draft["description"].ReplaceLineEndings(" "));
        summary.TooltipText = draft["description"];
        appearanceLabel.SetText(draft.Appearance);
        Preview.Update(draft);
    }
}
