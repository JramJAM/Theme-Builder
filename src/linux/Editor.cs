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
    internal readonly DropDown LinkField = DropDown.NewFromStrings([]);
    private readonly Label linkLabel = Text("");
    private ThemeLinkChoice[] linkChoices = [];
    internal readonly TextView Description = TextView.New();
    private readonly Dictionary<string, ToggleButton> samples = new();
    private readonly Dictionary<string, Label> swatchNames = new();
    private readonly Dictionary<string, Button> usages = new();
    private readonly Dictionary<string, string> originals = new();
    private readonly Box tabs = Row(4), palette = Column(6), paletteHead = Row();
    private readonly Grid swatches = Grid.New(), properties = Grid.New();
    private readonly Box details = Column(5);
    private readonly Grid detailFields = Grid.New();
    private readonly List<ToggleButton> tabButtons = [];
    private readonly ScrolledWindow description = ScrolledWindow.New();
    private readonly Button togglePicker = Button.New();
    private readonly Separator fieldDivider = Separator.New(Orientation.Vertical);
    internal readonly ColorPicker Picker = new();
    private bool loading, pickerShown = true, narrow, compactPicker;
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
        draftActions.Append(DraftOptions);
        draftActions.Append(Command("Cancel", CancelEdit));
        draftActions.Append(Command("Apply", ApplyDraft, "Apply to the collection (Ctrl+Enter)", true));
        heading.Append(previewTools);
        heading.Append(actions);
        heading.Append(draftActions);
        workspace.Append(heading);
        BuildPreview();

        workspace.Append(tabs);
        ToggleButton? first = null;
        foreach (var (i, label) in new[] { "Colors", "Details", "Color roles  40" }.Index())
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
        properties.Attach(palette, 0, 0, 1, 1);
        palette.Append(paletteHead);
        paletteHead.Append(Text("Colors", "heading", true));
        paletteHead.Append(Picker.Summary);
        palette.Append(swatches);
        swatches.ColumnHomogeneous = true;
        swatches.ColumnSpacing = 6;
        swatches.RowSpacing = 4;
        BuildSwatches();
        palette.Append(Picker.Widget);
        Picker.Changed += color => Fields[current].SetText(color);
        Picker.Reset += () => Fields[current].SetText(originals[current]);
        properties.Attach(fieldDivider, 1, 0, 1, 1);
        properties.Attach(details, 2, 0, 1, 1);
        details.Append(Text("Details", "heading"));
        details.Append(detailFields);
        detailFields.ColumnSpacing = 8;
        AddField(0, "name");
        Description.WrapMode = WrapMode.WordChar;
        Description.Buffer!.OnChanged += (_, _) => Change("description", Description.Buffer.Text ?? "");
        description.Child = Description;
        description.HasFrame = true;
        description.HscrollbarPolicy = PolicyType.Never;
        description.MinContentHeight = 24;
        AddField(1, "description", description);
        AppearanceField.OnNotify += (_, args) =>
        {
            var options = ThemeFields.Choices("appearance");
            if (args.Pspec.GetName() == "selected" && AppearanceField.Selected < options.Length)
                Change("appearance", options[AppearanceField.Selected]);
        };
        AddField(2, "appearance", AppearanceField);
        linkLabel.MnemonicWidget = LinkField;
        LinkField.Hexpand = true;
        LinkField.OnNotify += (_, args) =>
        {
            if (loading || args.Pspec.GetName() != "selected" || LinkField.Selected >= linkChoices.Length) return;
            var id = linkChoices[LinkField.Selected].Id;
            if (ThemeLinks.Same(id, draft.LinkedId)) return;
            draft.LinkedId = id;
            editing = true;
            Announce();
        };
        detailFields.Attach(linkLabel, 0, 3, 1, 1);
        detailFields.Attach(LinkField, 1, 3, 2, 1);
        AddField(4, "scrimOpacity");
        detailFields.Attach(Text("0–1", "dim-label"), 2, 4, 1, 1);
        BuildRoles();
        SelectTab(0);
        Window.OnRealize += (_, _) => Window.GetSurface()!.OnLayout += (_, args) =>
        {
            if (narrow == (args.Width < 1160) && compactPicker == (args.Width < 850)) return;
            narrow = args.Width < 1160;
            compactPicker = args.Width < 850;
            ArrangeEditor();
        };
    }

    private void BuildSwatches()
    {
        ToggleButton? first = null;
        foreach (var (i, key) in ThemeFile.Swatches.Index())
        {
            var row = Row(0);
            row.Valign = Align.End;
            var name = swatchNames[key] = Text("", "swatch-name");
            name.Hexpand = name.Wrap = true;
            name.WrapMode = Pango.WrapMode.WordChar;
            row.Append(name);
            var usage = usages[key] = Command("", () =>
            {
                RoleSearch.SetText("");
                uint index = (uint)Array.IndexOf(ThemeFields.Choices("role"), key) + 1;
                RoleFilter.Selected = RoleFilter.Selected == index && (PreviewWindow != null || Tab == 2) ? 0 : index;
                if (PreviewWindow == null) SelectTab(2);
                RoleSearch.GrabFocus();
            });
            usage.AddCssClass("flat");
            usage.AddCssClass("usage");
            row.Append(usage);
            swatches.Attach(row, i, 0, 1, 1);
            var button = samples[key] = ToggleButton.New();
            if (first == null) first = button;
            else button.Group = first;
            button.AddCssClass("swatch");
            button.Child = Chip(() => draft.Color(key), 30);
            button.Vexpand = true;
            button.OnClicked += (_, _) => ChooseColor(key, true);
            swatches.Attach(button, i, 1, 1, 1);
            var entry = Field(key);
            entry.AddCssClass("monospace");
            var focus = EventControllerFocus.New();
            focus.OnEnter += (_, _) => ChooseColor(key, false);
            entry.AddController(focus);
            swatches.Attach(entry, i, 2, 1, 1);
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
        tabs.Visible = !full;
        properties.Visible = full || Tab != 2;
        palette.Visible = full || Tab == 0;
        details.Visible = full || Tab == 1;
        assignments.Visible = full || Tab == 2;
        fieldDivider.Visible = previewTools.Visible = full;
        togglePicker.Visible = Tab == 0;
        togglePicker.Label = pickerShown ? "Hide picker" : "Show picker";
        Picker.Widget.Visible = full || pickerShown;
        // Reuse the inline comparison at narrow widths so the sliders retain their travel.
        paletteHead.Visible = full || compactPicker && pickerShown;
        paletteHead.GetFirstChild()!.Visible = !compactPicker;
        Picker.Summary.Hexpand = compactPicker;
        Picker.Comparison.Visible = !full && !compactPicker;
        description.HeightRequest = full ? 52 : 78;
        summary.Visible = !full;
        workspace.Spacing = full ? 6 : 8;
        sidebar.WidthRequest = narrow ? 164 : full ? 200 : 220;
        properties.ColumnSpacing = narrow ? 5 : 10;
        foreach (var name in swatchNames.Values)
        {
            var stack = narrow || full;
            ((Box)name.GetParent()!).SetOrientation(stack ? Orientation.Vertical : Orientation.Horizontal);
            name.Xalign = stack ? .5f : 0;
            name.Justify = stack ? Justification.Center : Justification.Left;
        }
        roleGroups.SetOrientation(compactPicker ? Orientation.Vertical : Orientation.Horizontal);
        roleGroups.Homogeneous = !compactPicker;
        foreach (var cell in Cells.Values) cell.WidthRequest = narrow && !compactPicker ? 19 : 27;
        if (narrow) Window.AddCssClass("narrow");
        else Window.RemoveCssClass("narrow");
        swatches.HeightRequest = full ? 88 : 110;
        properties.Vexpand = !full;
        detailFields.RowSpacing = full ? 4 : 8;
        if (full) properties.AddCssClass("compact");
        else properties.RemoveCssClass("compact");
        SyncPreview();
    }

    private void AddField(int row, string key, Widget? control = null)
    {
        var label = Text(key switch
        {
            "appearance" => "Theme appearance",
            "description" => "Description (optional)",
            _ => ThemeFields.Words(key)
        });
        control ??= Field(key);
        control.Hexpand = true;
        label.MnemonicWidget = key == "description" ? Description : control;
        control.TooltipText = key == "scrimOpacity"
            ? $"Dialog background dimming from 0 (transparent) to 1 (opaque). Default {ThemeFields.DefaultOpacity}."
            : ThemeFields.Words(key);
        detailFields.Attach(label, 0, row, 1, 1);
        detailFields.Attach(control, 1, row, key == "scrimOpacity" ? 1 : 2, 1);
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
        if (key == "appearance") RefreshLinks();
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
        Announce();
    }

    private void RefreshLinks()
    {
        linkChoices = draft.LinkChoices(Session);
        linkLabel.SetText(draft.LinkLabel);
        AccessibleName(LinkField, draft.LinkLabel);
        LinkField.TooltipText = draft.LinkHelp(linkChoices.Length);
        // Replacing the model selects the first item before we can restore the draft's link.
        bool wasLoading = loading;
        loading = true;
        LinkField.Model = StringList.New([.. linkChoices.Select(choice => choice.Label)]);
        LinkField.Selected = (uint)Array.FindIndex(linkChoices, choice => ThemeLinks.Same(choice.Id, draft.LinkedId));
        loading = wasLoading;
    }

    private void Populate(JsonObject theme, bool keepTab = false)
    {
        loading = true;
        draft = new ThemeDraft(theme);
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
        RefreshLinks();
        ChooseColor(current, false);
        RefreshRoles();
        if (!keepTab) SelectTab(0);
        loading = false;
        UpdateSample();
    }

    private void ChooseColor(string key, bool reveal)
    {
        current = key;
        samples[key].Active = true;
        Picker.SetName(draft.SwatchName(key), draft.SwatchHint(key));
        Picker.SetColor(originals[key], draft.Color(key));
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
