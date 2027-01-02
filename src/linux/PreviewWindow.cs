// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;
using static JAMThemeBuilder.Controls;

namespace JAMThemeBuilder;

internal sealed partial class MainWindow
{
    private WindowSettings windows;
    private readonly WindowPlacement mainPlacement;
    private WindowPlacement? previewPlacement;
    internal Gtk.Window? PreviewWindow { get; private set; }
    private readonly Box previewPanel = Column(6), previewTools = Row(4);
    private readonly Box detachedLayout = Column(8).Inset(12);
    private readonly Box stateButtons = Row(0), gallery = Row(12);
    private readonly ScrolledWindow galleryScroll = ScrolledWindow.New();
    private readonly Label previewEmpty = Text("Select one theme to preview it", "title-3");
    private readonly PreviewCard activeCard = new(true), reference = new(false);
    internal AlbumPreview Preview => activeCard.Sample;
    internal Label SaveContrast => activeCard.SaveContrast;
    internal readonly Switch Compare = Switch.New();
    internal Button EditReference => reference.Edit;
    internal readonly Dictionary<string, ToggleButton> States = [];
    private readonly Button dockEmpty;
    private Button popOut = null!, dock = null!, resumeDraft = null!;

    // Let GTK measure actual labels, ratios and desktop fonts before wrapping
    // groups. Keep keyboard focus on the controls, not the layout containers.
    private static FlowBox WrapHeader(Widget left, Widget right)
    {
        var flow = FlowBox.New();
        flow.MinChildrenPerLine = 1;
        flow.MaxChildrenPerLine = 2;
        flow.SelectionMode = SelectionMode.None;
        flow.ColumnSpacing = 10;
        flow.RowSpacing = 5;
        flow.AddCssClass("preview-header");
        right.Halign = Align.End;
        right.Hexpand = true;
        foreach (var group in new[] { left, right })
        {
            var child = FlowBoxChild.New();
            child.Focusable = false;
            child.Child = group;
            flow.Append(child);
        }
        return flow;
    }

    private sealed class PreviewCard
    {
        internal readonly AlbumPreview Sample = new();
        internal readonly Box Panel = Column(10), Heading = Row(6), Palette = Row(4);
        internal readonly Button Edit = Button.New();
        internal readonly Label SaveContrast = Text("");
        private readonly Label body = Text(""), selection = Text(""), accent = Text("", "monospace");
        private readonly Label mode = Text("", "heading", true);
        private readonly List<DrawingArea> swatches = [];
        private readonly Image icon = Image.New();
        private readonly Box contrast = Row(10);
        private readonly Label label = Text("Contrast", "heading");
        private ThemeDraft? theme;
        private readonly bool active;

        internal PreviewCard(bool active)
        {
            this.active = active;
            Panel.Hexpand = true;
            Panel.Append(Heading);
            Heading.Append(icon);
            Heading.Append(mode);
            Heading.Append(Text(active ? "Editing" : "Reference", "dim-label"));
            if (!active) Heading.Append(Edit);
            Panel.Append(Sample.Widget);
            Panel.Append(Palette);
            var chips = Row(3);
            chips.Homogeneous = true;
            foreach (var key in ThemeFile.Swatches)
            {
                var chip = Chip(() => theme!.Color(key), 18);
                chips.Append(chip);
                swatches.Add(chip);
            }
            Palette.Append(chips);
            Palette.Append(accent);
            Panel.Append(contrast);
            contrast.AddCssClass("compact");
            contrast.AddCssClass("readings");
            contrast.Append(label);
            foreach (var reading in new[] { body, SaveContrast, selection })
            {
                reading.Hexpand = true;
                reading.Xalign = .5f;
                contrast.Append(reading);
            }
            Sample.StateChanged += UpdateContrast;
        }

        internal void Layout(bool compare, bool small)
        {
            Heading.Visible = Palette.Visible = compare;
            label.Visible = !compare;
            contrast.SetOrientation(compare ? Orientation.Vertical : Orientation.Horizontal);
            contrast.Spacing = compare ? 3 : 10;
            Sample.Compact(compare || small);
            if (compare) Panel.AddCssClass(active ? "editing-card" : "reference-card");
            else Panel.RemoveCssClass(active ? "editing-card" : "reference-card");
        }

        internal void Render(ThemeDraft draft, bool pending)
        {
            theme = draft;
            bool dark = draft["appearance"] == "dark";
            string version = dark ? "Dark" : "Light";
            mode.SetText(pending ? $"{version} · Draft" : version);
            icon.IconName = dark ? "weather-clear-night-symbolic" : "weather-clear-symbolic";
            Heading.TooltipText = $"{draft["name"]} · {draft.Appearance}";
            if (!active)
            {
                Edit.Label = dark ? "Edit dark" : "Edit light";
                AccessibleName(Edit, $"Edit {draft["name"]} ({version})");
            }
            accent.SetText(draft.Color("s3"));
            foreach (var chip in swatches) chip.QueueDraw();
            Sample.Update(draft);
        }

        private void UpdateContrast(string state)
        {
            if (theme == null) return;
            void Pair(Label reading, string text, string fg, string bg)
            {
                double ratio = EditorLayout.Contrast(theme.RoleHex(fg), theme.RoleHex(bg));
                reading.SetText($"{text}  {ratio:F1}:1  {(ratio < 4.5 ? "⚠" : "✓")}");
                reading.TooltipText = $"{ThemeFields.Words(fg)} on {ThemeFields.Words(bg)} · " +
                    (ratio < 4.5 ? "Check this pair" : "At least 4.5 to 1");
            }
            Pair(body, "Body text", "primaryText", "appBackground");
            var roles = EditorLayout.ButtonRoles(state);
            Pair(SaveContrast, "Save label", roles.Foreground, roles.Background);
            Pair(selection, "Selection", "selectedForeground", "selectedBackground");
        }
    }

    private void BuildPreview(Box heading)
    {
        previewTools.Append(Command("Show preview", PopOut));
        previewTools.Append(Command("Dock preview", Dock));
        heading.Append(popOut = Command("Pop out", PopOut, "Show all controls and open a separate live preview"));
        canvas.Append(previewPanel);
        previewPanel.Vexpand = true;
        var comparison = Row();
        comparison.Append(Compare);
        Compare.Valign = Align.Center;
        const string caption = "Compare Light & Dark";
        AccessibleName(Compare, caption);
        var text = Text(caption, "heading");
        text.MnemonicWidget = Compare;
        comparison.Append(text);
        Compare.OnNotify += (_, e) => { if (e.Pspec.GetName() == "active") SyncComparison(); };
        EditReference.OnClicked += (_, _) => SwitchVariant();
        var select = GestureClick.New();
        select.OnReleased += (_, args) =>
        {
            // The explicit edit button handles keyboard and pointer activation itself.
            var hit = reference.Panel.Pick(args.X, args.Y, PickFlags.Default);
            if (hit == EditReference || hit?.IsAncestor(EditReference) == true) return;
            SwitchVariant();
        };
        reference.Panel.AddController(select);
        reference.Panel.SetCursorFromName("pointer");
        reference.Sample.Widget.TooltipText = "Select this version to edit it. The other version becomes the reference.";
        stateButtons.AddCssClass("linked");
        stateButtons.AddCssClass("compact");
        stateButtons.AddCssClass("preview-states");
        ToggleButton? first = null;
        foreach (var state in EditorLayout.States)
        {
            var toggle = States[state] = ToggleButton.NewWithLabel(state);
            if (first == null) first = toggle;
            else toggle.Group = first;
            toggle.OnToggled += (_, _) =>
            {
                if (!toggle.Active) return;
                Preview.SetState(state);
                reference.Sample.SetState(state);
            };
            toggle.TooltipText = $"{state} state of the preview Save button";
            AccessibleName(toggle, $"Preview Save button, {state}");
            stateButtons.Append(toggle);
        }
        States["Normal"].Active = true;
        // Keep the action next to the states as one unit. GTK 4.14 can place
        // the last child of a nested FlowBox outside its allocated width.
        var commands = Row(10);
        commands.Append(stateButtons);
        commands.Append(dock = Command("Dock preview", Dock));
        dock.Visible = false;
        previewPanel.Append(WrapHeader(comparison, commands));
        gallery.Homogeneous = true;
        var headings = SizeGroup.New(SizeGroupMode.Vertical);
        headings.AddWidget(activeCard.Heading);
        headings.AddWidget(reference.Heading);
        gallery.Append(activeCard.Panel);
        gallery.Append(reference.Panel);
        galleryScroll.Child = gallery;
        galleryScroll.Vexpand = true;
        galleryScroll.VscrollbarPolicy = PolicyType.Never;
        previewPanel.Append(galleryScroll);
        previewPanel.Append(previewEmpty);
        previewEmpty.Xalign = .5f;
        previewEmpty.Vexpand = true;
    }

    private void SyncComparison()
    {
        bool available = workspace.Visible && draft != null && variants.CanCompare(draft);
        Compare.Sensitive = available;
        Compare.TooltipText = available ? "Show the linked versions side by side. Switching keeps both drafts." :
            "Link a light and dark theme in Details and apply the change to compare them.";
        if (!available && Compare.Active) { Compare.Active = false; return; }
        bool paired = available && Compare.Active;
        resumeDraft.Visible = !paired && available && variants.OtherPending(Session);
        if (resumeDraft.Visible)
        {
            resumeDraft.Label = variants.Other!["appearance"] == "light" ? "Resume light draft" : "Resume dark draft";
            resumeDraft.TooltipText = $"Edit {variants.Other["name"]} ({variants.Other.Appearance})";
        }
        reference.Panel.Visible = paired;
        if (!workspace.Visible || draft == null) return;
        activeCard.Layout(paired, compact && PreviewWindow == null);
        activeCard.Render(draft, creating || draft.HasChanges(Session, index));
        if (paired)
        {
            gallery.ReorderChildAfter(reference.Panel, draft["appearance"] == "light" ? activeCard.Panel : null);
            reference.Layout(true, false);
            reference.Render(variants.Other!, variants.OtherPending(Session));
        }
    }

    private void SyncPreview()
    {
        bool active = workspace.Visible && draft != null;
        dockEmpty.Visible = !active && PreviewWindow != null;
        galleryScroll.Visible = stateButtons.Visible = active;
        SyncComparison();
        previewEmpty.Visible = !active;
        UpdatePreviewTitle();
    }

    private void UpdatePreviewTitle()
    {
        if (PreviewWindow == null) return;
        bool active = workspace.Visible && draft != null;
        PreviewWindow.Title = (active ? $"{title.GetText()} ({appearanceLabel.GetText()}) — " : "") +
            "Live preview — JAM Theme Builder";
        detachedLayout.TooltipText = active ? summary.GetText() : null;
    }

    internal void PopOut()
    {
        if (PreviewWindow != null) { PreviewWindow.Present(); return; }
        var preview = PreviewWindow = Gtk.Window.New();
        preview.Application = Window.Application;
        previewPlacement = new WindowPlacement(preview, windows.Preview, 880, 520);
        preview.OnCloseRequest += (_, _) => { Dock(); return true; };
        preview.AddCssClass("builder");
        canvas.Remove(previewPanel);
        popOut.Visible = false;
        dock.Visible = true;
        detachedLayout.Append(previewPanel);
        var client = Scroll(detachedLayout);
        preview.Child = client;
        ArrangeEditor();
        preview.Present();
    }

    internal void Dock()
    {
        if (PreviewWindow is not { } preview) return;
        windows = windows with { Detached = false, Preview = previewPlacement!.Capture() };
        previewPlacement = null;
        PreviewWindow = null;
        detachedLayout.Remove(previewPanel);
        ((ScrolledWindow)preview.Child!).Child = null;
        preview.Destroy();
        dock.Visible = false;
        popOut.Visible = true;
        canvas.Append(previewPanel);
        ArrangeEditor();
        Window.Present();
        if (workspace.Visible) popOut.GrabFocus();
    }

    private void SavePlacement()
    {
        var updated = new WindowSettings(PreviewWindow != null, mainPlacement.Capture(),
            previewPlacement?.Capture() ?? windows.Preview);
        if (!recent.SaveWindows(updated)) Console.Error.WriteLine("Could not save window settings.");
    }
}
