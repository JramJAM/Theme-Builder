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
    private readonly Box dockedPreview = Column(6), previewTools = Row(4), options = Row();
    private readonly Box previewBody = Column(10), detachedLayout = Column(10).Inset(12);
    private readonly Label detachedTitle = Text("", "heading", true), detachedAppearance = Text("", "dim-label");
    private readonly Label previewEmpty = Text("Select one theme to preview it", "title-3");
    private readonly Label stateCaption = Text("Live preview", "heading", true);
    private readonly Box contrast = Row(14);
    private readonly Label bodyContrast = Text("", null, true), selectionContrast = Text("");
    internal readonly Label SaveContrast = Text("", null, true);
    internal readonly Dictionary<string, ToggleButton> States = [];
    private readonly Button dockEmpty;
    private Button popOut = null!;

    private void BuildPreview()
    {
        previewTools.Append(Command("Show preview", PopOut));
        previewTools.Append(Command("Dock preview", Dock));
        workspace.Append(dockedPreview);
        dockedPreview.Append(options);
        options.Append(stateCaption);
        var buttons = Row(0);
        buttons.AddCssClass("linked");
        buttons.AddCssClass("compact");
        ToggleButton? first = null;
        foreach (var state in EditorLayout.States)
        {
            var toggle = States[state] = ToggleButton.NewWithLabel(state);
            if (first == null) first = toggle;
            else toggle.Group = first;
            toggle.OnToggled += (_, _) => { if (toggle.Active) Preview.SetState(state); };
            buttons.Append(toggle);
        }
        States["Normal"].Active = true;
        options.Append(buttons);
        options.Append(popOut = Command("Pop out", PopOut, "Show all controls and open a separate live preview"));
        dockedPreview.Append(Preview.Widget);
        Preview.StateChanged += UpdateContrast;
        contrast.AddCssClass("compact");
        contrast.Append(Text("Contrast", "heading", true));
        contrast.Append(bodyContrast);
        contrast.Append(SaveContrast);
        contrast.Append(selectionContrast);

        var header = Row(12);
        header.Append(Text("Live preview", "heading"));
        header.Append(Separator.New(Orientation.Vertical));
        header.Append(detachedTitle);
        header.Append(detachedAppearance);
        header.Append(Command("Dock preview", Dock));
        detachedLayout.Append(header);
        detachedLayout.Append(Separator.New(Orientation.Horizontal));
        detachedLayout.Append(previewBody);
        detachedLayout.Append(previewEmpty);
        previewEmpty.Xalign = .5f;
        previewEmpty.Vexpand = true;
    }

    private void UpdateContrast(string state)
    {
        if (draft == null) return;
        void Pair(Label label, string text, string fg, string bg)
        {
            double ratio = EditorLayout.Contrast(draft.RoleHex(fg), draft.RoleHex(bg));
            label.SetText($"{text}  {ratio:F1}:1  {(ratio < 4.5 ? "⚠" : "✓")}");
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
        if (PreviewWindow == null) return;
        previewBody.Visible = active;
        previewEmpty.Visible = !active;
        string name = active ? title.GetText() : "Live preview";
        detachedTitle.SetText(active ? name : "");
        detachedAppearance.SetText(active ? appearanceLabel.GetText() : "");
        PreviewWindow.Title = $"{name} — JAM Theme Builder";
    }

    internal void PopOut()
    {
        if (PreviewWindow != null) { PreviewWindow.Present(); return; }
        var preview = PreviewWindow = Gtk.Window.New();
        preview.Application = Window.Application;
        previewPlacement = new WindowPlacement(preview, windows.Preview, 880, 520);
        preview.OnCloseRequest += (_, _) => { Dock(); return true; };
        preview.AddCssClass("builder");
        dockedPreview.Remove(Preview.Widget);
        dockedPreview.Remove(options);
        workspace.Remove(contrast);
        popOut.Visible = false;
        stateCaption.SetText("Save button state");
        Preview.Detach(true);
        previewBody.Append(Preview.Widget);
        previewBody.Append(options);
        previewBody.Append(contrast);
        preview.Child = Scroll(detachedLayout);
        ArrangeEditor();
        preview.Present();
    }

    internal void Dock()
    {
        if (PreviewWindow is not { } preview) return;
        windows = windows with { Detached = false, Preview = previewPlacement!.Capture() };
        previewPlacement = null;
        PreviewWindow = null;
        previewBody.Remove(Preview.Widget);
        previewBody.Remove(options);
        previewBody.Remove(contrast);
        ((ScrolledWindow)preview.Child!).Child = null;
        preview.Destroy();
        Preview.Detach(false);
        popOut.Visible = true;
        stateCaption.SetText("Live preview");
        dockedPreview.Append(options);
        dockedPreview.Append(Preview.Widget);
        workspace.Append(contrast);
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
