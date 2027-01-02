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
    private readonly Box canvas = Column(10).Inset(14), inspector = Column(8).Inset(12);
    private readonly Box tabs = Row(4), palette = Column(6), properties = Row(12);
    private readonly Box swatches = Column(2);
    private readonly Separator divider = Separator.New(Orientation.Vertical);
    private readonly Box details = Column(5);
    private readonly Grid detailFields = Grid.New();
    private readonly List<ToggleButton> tabButtons = [];
    private readonly ScrolledWindow description = ScrolledWindow.New();
    private readonly Button togglePicker = Button.New();
    internal readonly ColorPicker Picker = new();
    private bool loading, pickerShown = true, compact;
    private string current = "s3";
    internal int Tab { get; private set; }

    private void BuildEditor()
    {
        workspace.Append(canvas);
        canvas.Hexpand = true;
        workspace.Append(divider);
        workspace.Append(inspector);
        var heading = Row();
        heading.Append(title);
        title.Hexpand = false;
        title.MaxWidthChars = 28;
        appearanceLabel.Hexpand = true;
        heading.Append(appearanceLabel);
        heading.Append(resumeDraft = Command("", SwitchVariant));
        heading.Append(DraftOptions);
        heading.Append(previewTools);
        canvas.Append(heading);
        canvas.Append(Separator.New(Orientation.Horizontal));
        BuildPreview(heading);
        inspector.Append(tabs);
        ToggleButton? first = null;
        foreach (var (i, label) in new[] { "Colors", "Details", "Color roles  40" }.Index())
        {
            var tab = ToggleButton.NewWithLabel(label);
            if (first == null) first = tab;
            else tab.Group = first;
            tab.OnToggled += (_, _) => { if (tab.Active) SelectTab(i); };
            tab.Hexpand = true;
            tab.AddCssClass("flat");
            tabs.Append(tab);
            tabButtons.Add(tab);
        }
        inspector.Append(Separator.New(Orientation.Horizontal));
        inspector.Append(properties);
        properties.Hexpand = false;
        properties.Vexpand = true;
        properties.Append(palette);
        palette.WidthRequest = 304;
        palette.Append(swatches);
        BuildSwatches();
        palette.Append(Separator.New(Orientation.Horizontal));
        togglePicker.OnClicked += (_, _) => { pickerShown = !pickerShown; ArrangeEditor(); };
        Picker.Summary.InsertChildAfter(togglePicker, Picker.Summary.GetFirstChild());
        palette.Append(Picker.Summary);
        palette.Append(Picker.Widget);
        Picker.Changed += color => Fields[current].SetText(color);
        Picker.Reset += () => Fields[current].SetText(originals[current]);
        properties.Append(details);
        details.Append(Text("Details", "heading"));
        details.Append(detailFields);
        detailFields.ColumnSpacing = 8;
        detailFields.RowSpacing = 6;
        description.HeightRequest = 110;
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
        detailFields.Attach(linkLabel, 0, 6, 2, 1);
        detailFields.Attach(LinkField, 0, 7, 2, 1);
        AddField(4, "scrimOpacity");
        detailFields.Attach(Text("0–1", "dim-label"), 1, 9, 1, 1);
        BuildRoles();
        inspector.Append(Separator.New(Orientation.Horizontal));
        actions.Homogeneous = draftActions.Homogeneous = true;
        actions.Append(Command("Remove", Remove));
        actions.Append(Command("Edit", Edit));
        draftActions.Append(Command("Cancel", CancelEdit, "Discard edits to the active version"));
        draftActions.Append(Command("Apply", ApplyDraft, "Apply the active version (Ctrl+Enter)", true));
        inspector.Append(actions);
        inspector.Append(draftActions);
        SelectTab(0);
        Window.OnRealize += (_, _) => Window.GetSurface()!.OnLayout += (_, args) =>
        {
            if (compact == (args.Width < 990)) return;
            compact = args.Width < 990;
            ArrangeEditor();
        };
    }

    private void BuildSwatches()
    {
        ToggleButton? first = null;
        foreach (var key in ThemeFile.Swatches)
        {
            var strip = Row(8).Inset(4);
            strip.AddCssClass("swatch-row");
            swatches.Append(strip);
            var row = Column(0);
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
            usage.Halign = Align.Start;
            usage.AddCssClass("flat");
            usage.AddCssClass("usage");
            row.Append(usage);
            var button = samples[key] = ToggleButton.New();
            if (first == null) first = button;
            else button.Group = first;
            button.AddCssClass("swatch");
            button.Child = Chip(() => draft.Color(key), 27);
            button.WidthRequest = 36;
            button.Hexpand = false;
            button.Valign = Align.Center;
            button.OnClicked += (_, _) => ChooseColor(key, true);
            strip.Append(button);
            strip.Append(row);
            var entry = Field(key);
            entry.AddCssClass("monospace");
            entry.Hexpand = false;
            entry.Valign = Align.Center;
            entry.SetWidthChars(8);
            entry.SetMaxWidthChars(8);
            var focus = EventControllerFocus.New();
            focus.OnEnter += (_, _) => ChooseColor(key, false);
            entry.AddController(focus);
            strip.Append(entry);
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
        palette.Visible = full || Tab == 0;
        details.Visible = full || Tab == 1;
        assignments.Visible = full || Tab == 2;
        previewTools.Visible = full;
        togglePicker.Visible = !full;
        togglePicker.Label = pickerShown ? "Hide picker" : "Show picker";
        Picker.Widget.Visible = full || pickerShown;
        bool stack = full || compact;
        workspace.SetOrientation(stack ? Orientation.Vertical : Orientation.Horizontal);
        divider.SetOrientation(stack ? Orientation.Horizontal : Orientation.Vertical);
        canvas.Vexpand = !full;
        inspector.Hexpand = stack;
        palette.Hexpand = !full;
        inspector.WidthRequest = full ? -1 : 304;
        sidebar.WidthRequest = compact ? 162 : 194;
        properties.SetOrientation(full && compact ? Orientation.Vertical : Orientation.Horizontal);
        if (compact) Window.AddCssClass("narrow");
        else Window.RemoveCssClass("narrow");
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
        detailFields.Attach(label, 0, row * 2, 2, 1);
        detailFields.Attach(control, 0, row * 2 + 1, key == "scrimOpacity" ? 1 : 2, 1);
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
            sample.Child!.QueueDraw();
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
        var next = new ThemeDraft(theme);
        variants.Reset(Session, creating ? -1 : index, next);
        LoadDraft(next, keepTab);
    }

    private void LoadDraft(ThemeDraft next, bool keepTab)
    {
        loading = true;
        draft = next;
        foreach (var (key, field) in Fields)
        {
            field.SetText(draft[key]);
            if (ThemeFile.Swatches.Contains(key) && !ThemeFields.IsHex(draft[key])) field.AddCssClass("error");
            else field.RemoveCssClass("error");
        }
        foreach (var (key, sample) in samples)
        {
            originals[key] = creating ? draft.Color(key) : Session.Themes[index]!["swatches"]![key]!.ToString();
            sample.Child!.QueueDraw();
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
        foreach (var (id, button) in samples)
            if (id == key) button.GetParent()!.AddCssClass("chosen");
            else button.GetParent()!.RemoveCssClass("chosen");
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
        summary.SetText(draft["description"].ReplaceLineEndings(" "));
        description.TooltipText = summary.TooltipText = draft["description"];
        appearanceLabel.SetText(draft.Appearance);
        title.TooltipText = $"{draft["name"]}\n{summary.GetText()}";
        UpdatePreviewTitle();
    }
}
