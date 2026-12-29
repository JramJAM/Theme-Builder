// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Text.Json.Nodes;
using Gtk;
using static JAMThemeBuilder.Controls;

namespace JAMThemeBuilder;

internal sealed partial class MainWindow
{
    private ThemeDraft draft = null!;
    private readonly Label title = Text("", "title-2", true), summary = Text("", "dim-label", true);
    private readonly Label appearanceLabel = Text("", "dim-label");
    internal readonly AlbumPreview Preview = new();
    internal readonly Dictionary<string, Entry> Fields = new();
    internal readonly DropDown AppearanceField = DropDown.NewFromStrings(ThemeFields.Choices("appearance"));
    internal readonly TextView Description = TextView.New();
    private readonly Dictionary<string, ToggleButton> samples = new();
    private readonly Dictionary<string, Button> usages = new();
    private readonly Dictionary<string, string> originals = new();
    private readonly Box tabs = Row(4), palette = Column(6), swatches = Row(6), paletteHead = Row();
    private readonly Box properties = Row(10), details = Column(5), treatments = Column(5);
    private readonly Box detailFields = Column(4), effectFields = Column(4);
    private readonly List<ToggleButton> tabButtons = [];
    private readonly ScrolledWindow description = ScrolledWindow.New();
    private readonly Button togglePicker = Button.New();
    private readonly Separator fieldDivider = Separator.New(Orientation.Vertical);
    internal readonly ColorPicker Picker = new();
    private readonly List<Label> fieldLabels = [];
    private bool loading, pickerShown = true, narrow;
    private string current = "s3";
    internal int Tab { get; private set; }

    private void BuildEditor()
    {
        var heading = Row();
        var info = Column(3);
        var identity = Row();
        identity.Append(title);
        identity.Append(appearanceLabel);
        info.Append(identity);
        info.Append(summary);
        heading.Append(info);
        actions.Append(Command("Edit", Edit));
        actions.Append(Command("Remove", Remove));
        draftActions.Append(Command("Cancel", CancelEdit));
        draftActions.Append(Command("Apply", ApplyDraft, "Apply to the collection (Ctrl+Enter)", true));
        heading.Append(previewTools);
        heading.Append(actions);
        heading.Append(draftActions);
        workspace.Append(heading);
        BuildPreview();

        workspace.Append(tabs);
        ToggleButton? first = null;
        foreach (var (i, label) in new[] { "Colors", "Details", "Color roles  40", "Treatments" }.Index())
        {
            var tab = ToggleButton.NewWithLabel(label);
            if (first == null) first = tab;
            else tab.Group = first;
            tab.OnToggled += (_, _) => { if (tab.Active) SelectTab(i); };
            tabs.Append(tab);
            tabButtons.Add(tab);
        }
        tabs.Append(Text("", null, true));
        togglePicker.OnClicked += (_, _) => { pickerShown = !pickerShown; ArrangeEditor(); };
        tabs.Append(togglePicker);
        workspace.Append(Separator.New(Orientation.Horizontal));
        workspace.Append(properties);
        properties.Append(palette);
        palette.Append(paletteHead);
        paletteHead.Append(Text("Colors", "heading", true));
        paletteHead.Append(Picker.Summary);
        palette.Append(swatches);
        swatches.Homogeneous = true;
        BuildSwatches();
        palette.Append(Picker.Widget);
        Picker.Changed += color => Fields[current].SetText(color);
        Picker.Reset += () => Fields[current].SetText(originals[current]);
        properties.Append(fieldDivider);
        properties.Append(details);
        details.Append(Text("Details", "heading"));
        details.Append(detailFields);
        AddField(detailFields, "name");
        AddField(detailFields, "id");
        Description.WrapMode = WrapMode.WordChar;
        Description.Buffer!.OnChanged += (_, _) => Change("description", Description.Buffer.Text ?? "");
        description.Child = Description;
        description.HasFrame = true;
        description.HscrollbarPolicy = PolicyType.Never;
        description.MinContentHeight = 24;
        AddField(detailFields, "description", description);
        AppearanceField.OnNotify += (_, args) =>
        {
            var options = ThemeFields.Choices("appearance");
            if (args.Pspec.GetName() == "selected" && AppearanceField.Selected < options.Length)
                Change("appearance", options[AppearanceField.Selected]);
        };
        AddField(detailFields, "appearance", AppearanceField);
        AddField(detailFields, "sourceOrder");
        AddField(detailFields, "collectionVersion");
        properties.Append(effectDivider);
        properties.Append(treatments);
        treatments.Append(Text("Treatments", "heading"));
        treatments.Append(effectFields);
        foreach (var key in ThemeFields.TreatmentFields) AddField(effectFields, key);
        BuildRoles();
        workspace.Append(contrast);
        SelectTab(0);
        Window.OnRealize += (_, _) => Window.GetSurface()!.OnLayout += (_, args) =>
        {
            if (narrow == (args.Width < 1160)) return;
            narrow = args.Width < 1160;
            ArrangeEditor();
        };
    }

    private readonly Separator effectDivider = Separator.New(Orientation.Vertical);

    private void BuildSwatches()
    {
        ToggleButton? first = null;
        foreach (var key in ThemeFile.Swatches)
        {
            var group = Column(4);
            var row = Row(2);
            row.Append(Text(key, "heading"));
            row.Append(Text("", null, true));
            row.Spacing = 0;
            var usage = usages[key] = Command("", () =>
            {
                RoleSearch.SetText("");
                uint index = (uint)Array.IndexOf(ThemeFields.Choices("role"), key) + 1;
                RoleFilter.Selected = RoleFilter.Selected == index && (PreviewWindow != null || Tab == 2) ? 0 : index;
                if (PreviewWindow == null) SelectTab(2);
                RoleSearch.GrabFocus();
            }, $"Find roles assigned to {key}");
            usage.AddCssClass("flat");
            usage.AddCssClass("usage");
            row.Append(usage);
            group.Append(row);
            var button = samples[key] = ToggleButton.New();
            if (first == null) first = button;
            else button.Group = first;
            button.TooltipText = $"Choose color for {key}";
            button.AddCssClass("swatch");
            button.Child = Chip(() => draft.Color(key), 30);
            button.Vexpand = true;
            button.OnClicked += (_, _) => ChooseColor(key, true);
            group.Append(button);
            var entry = Field(key);
            entry.AddCssClass("monospace");
            entry.TooltipText = $"{key} hex color (#RRGGBB)";
            var focus = EventControllerFocus.New();
            focus.OnEnter += (_, _) => ChooseColor(key, false);
            entry.AddController(focus);
            group.Append(entry);
            swatches.Append(group);
        }
    }

    internal void SelectTab(int page)
    {
        Tab = page;
        if (!tabButtons[page].Active) tabButtons[page].Active = true;
        ArrangeEditor();
    }

    private void ArrangeEditor()
    {
        bool full = PreviewWindow != null;
        tabs.Visible = dockedPreview.Visible = !full;
        properties.Visible = full || Tab != 2;
        palette.Visible = full || Tab == 0;
        details.Visible = full || Tab == 1;
        treatments.Visible = full || Tab == 3;
        assignments.Visible = full || Tab == 2;
        fieldDivider.Visible = effectDivider.Visible = paletteHead.Visible = previewTools.Visible = full;
        togglePicker.Visible = Tab == 0;
        togglePicker.Label = pickerShown ? "Hide picker" : "Show picker";
        Picker.Widget.Visible = full || pickerShown;
        Picker.Comparison.Visible = !full;
        description.HeightRequest = full ? 26 : 78;
        summary.Visible = !full;
        workspace.Spacing = full ? 6 : 8;
        sidebar.WidthRequest = narrow ? 164 : full ? 200 : 220;
        properties.Spacing = narrow ? 5 : 10;
        foreach (var label in fieldLabels) label.WidthRequest = full && narrow ? 88 : 118;
        foreach (var cell in Cells.Values) cell.WidthRequest = narrow ? 19 : 27;
        foreach (var label in roleLabels) label.WidthRequest = narrow ? 19 : 27;
        if (narrow) Window.AddCssClass("narrow");
        else Window.RemoveCssClass("narrow");
        swatches.HeightRequest = full ? 88 : 110;
        properties.Vexpand = !full;
        detailFields.Spacing = effectFields.Spacing = full ? 4 : 8;
        if (full) properties.AddCssClass("compact");
        else properties.RemoveCssClass("compact");
        SyncPreview();
    }

    private void AddField(Box box, string key, Widget? control = null)
    {
        var row = Row(4);
        var label = Text(key switch
        {
            "appearance" => "Theme appearance",
            "scrimOpacity" => "Scrim opacity",
            _ => ThemeFields.Words(key)
        });
        fieldLabels.Add(label);
        control ??= Field(key);
        control.Hexpand = true;
        label.MnemonicWidget = key == "description" ? Description : control;
        control.TooltipText = ThemeFields.Words(key);
        row.Append(label);
        row.Append(control);
        box.Append(row);
    }

    private Entry Field(string key)
    {
        var entry = Fields[key] = Entry.New();
        entry.SetWidthChars(7);
        entry.SetMaxWidthChars(9);
        entry.Hexpand = true;
        entry.OnChanged += (_, _) => Change(key, entry.GetText());
        return entry;
    }

    private void Change(string key, string value)
    {
        if (loading || draft == null || draft[key] == value) return;
        draft[key] = value;
        if (samples.TryGetValue(key, out var sample))
        {
            sample.QueueDraw();
            if (ThemeFields.IsHex(value)) Fields[key].RemoveCssClass("error");
            else Fields[key].AddCssClass("error");
            if (current == key) ChooseColor(key, false);
            RefreshCells(key);
        }
        if (ThemeFile.Roles.Contains(key)) RefreshRoles();
        editing = true;
        UpdateSample();
        Announce(draft.ColorWarning);
    }

    private void Populate(JsonObject theme)
    {
        loading = true;
        draft = new ThemeDraft(Session, theme);
        foreach (var (key, field) in Fields)
        {
            field.SetText(draft[key]);
            field.RemoveCssClass("error");
        }
        foreach (var (key, sample) in samples)
        {
            originals[key] = draft.Color(key);
            sample.QueueDraw();
        }
        Description.Buffer!.Text = draft["description"];
        AppearanceField.Selected = (uint)Array.IndexOf(ThemeFields.Choices("appearance"), draft["appearance"]);
        ChooseColor(current, false);
        RefreshCells(null);
        RefreshRoles();
        SelectTab(0);
        loading = false;
        UpdateSample();
    }

    private void ChooseColor(string key, bool reveal)
    {
        current = key;
        samples[key].Active = true;
        Picker.SetColor(key, originals[key], draft.Color(key));
        if (reveal)
        {
            pickerShown = true;
            ArrangeEditor();
        }
    }

    private void UpdateSample()
    {
        title.SetText(draft["name"]);
        title.TooltipText = draft["name"];
        summary.SetText(draft["description"].ReplaceLineEndings(" "));
        description.TooltipText = summary.TooltipText = draft["description"];
        appearanceLabel.SetText(draft.Appearance);
        Preview.Update(draft);
        SyncPreview();
    }
}
