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
    private readonly Box contrast = Row(12), stateButtons = Row(0);
    private readonly Box previewHeading = Row(12);
    private readonly ScrolledWindow previewSample = ScrolledWindow.New();
    private readonly Label previewEmpty = Text("Select one theme to preview it", "title-3");
    private readonly Label bodyContrast = Text(""), selectionContrast = Text("");
    internal readonly Label SaveContrast = Text("");
    internal readonly Dictionary<string, ToggleButton> States = [];
    private readonly Button dockEmpty;
    private Button popOut = null!, dock = null!;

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

    private void BuildPreview()
    {
        previewTools.Append(Command("Show preview", PopOut));
        previewTools.Append(Command("Dock preview", Dock));
        workspace.Append(previewPanel);
        contrast.AddCssClass("compact");
        contrast.Append(Text("Contrast", "heading"));
        contrast.Append(bodyContrast);
        contrast.Append(SaveContrast);
        contrast.Append(selectionContrast);
        var info = Row(12);
        info.Append(contrast);
        previewHeading.Append(Separator.New(Orientation.Vertical));
        previewHeading.Append(Text("Live preview", "heading"));
        info.Append(previewHeading);
        stateButtons.AddCssClass("linked");
        stateButtons.AddCssClass("compact");
        stateButtons.AddCssClass("preview-states");
        ToggleButton? first = null;
        foreach (var state in EditorLayout.States)
        {
            var toggle = States[state] = ToggleButton.NewWithLabel(state);
            if (first == null) first = toggle;
            else toggle.Group = first;
            toggle.OnToggled += (_, _) => { if (toggle.Active) Preview.SetState(state); };
            toggle.TooltipText = $"{state} state of the preview Save button";
            AccessibleName(toggle, $"Preview Save button, {state}");
            stateButtons.Append(toggle);
        }
        States["Normal"].Active = true;
        // Keep the action next to the states as one unit. GTK 4.14 can place
        // the last child of a nested FlowBox outside its allocated width.
        var commands = Row(10);
        commands.Append(stateButtons);
        commands.Append(popOut = Command("Pop out", PopOut, "Show all controls and open a separate live preview"));
        commands.Append(dock = Command("Dock preview", Dock));
        dock.Visible = false;
        previewPanel.Append(WrapHeader(info, commands));
        previewSample.Child = Preview.Widget;
        previewSample.VscrollbarPolicy = PolicyType.Never;
        previewSample.Vexpand = true;
        previewPanel.Append(previewSample);
        Preview.StateChanged += UpdateContrast;
        previewPanel.Append(previewEmpty);
        previewEmpty.Xalign = .5f;
        previewEmpty.Vexpand = true;
    }

    private void UpdateContrast(string state)
    {
        if (draft == null) return;
        void Pair(Label label, string text, string fg, string bg)
        {
            double ratio = EditorLayout.Contrast(draft.RoleHex(fg), draft.RoleHex(bg));
            label.SetText($"{text}\n{ratio:F1}:1  {(ratio < 4.5 ? "⚠" : "✓")}");
            label.TooltipText = $"{ThemeFields.Words(fg)} on {ThemeFields.Words(bg)} · " +
                (ratio < 4.5 ? "Check this pair" : "At least 4.5 to 1");
        }
        Pair(bodyContrast, "Body text", "primaryText", "appBackground");
        var roles = EditorLayout.ButtonRoles(state);
        Pair(SaveContrast, "Save label", roles.Foreground, roles.Background);
        Pair(selectionContrast, "Selection", "selectedForeground", "selectedBackground");
    }

    private void SyncPreview()
    {
        bool active = workspace.Visible && draft != null;
        dockEmpty.Visible = !active && PreviewWindow != null;
        previewSample.Visible = contrast.Visible = stateButtons.Visible = active;
        previewEmpty.Visible = !active;
        if (PreviewWindow == null) return;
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
        preview.OnRealize += (_, _) => preview.GetSurface()!.OnLayout += (_, args) =>
        {
            if (PreviewWindow == preview) Preview.FitDetached(args.Width);
        };
        preview.OnCloseRequest += (_, _) => { Dock(); return true; };
        preview.AddCssClass("builder");
        workspace.Remove(previewPanel);
        previewHeading.Visible = popOut.Visible = false;
        dock.Visible = true;
        Preview.Detach(true);
        detachedLayout.Append(previewPanel);
        var client = Scroll(detachedLayout);
        // Respect the minimum width of a single group at the current text size.
        client.HscrollbarPolicy = PolicyType.Never;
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
        Preview.Detach(false);
        dock.Visible = false;
        previewHeading.Visible = popOut.Visible = true;
        workspace.InsertChildAfter(previewPanel, workspace.GetFirstChild());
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
