// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;
using static JAMThemeBuilder.Controls;

namespace JAMThemeBuilder;

internal sealed partial class MainWindow
{
    internal readonly Box ToolbarActions = Row(4);
    internal readonly Button PaletteButton = Button.New();
    internal PalettePicker? ColorThemes { get; private set; }
    private Button saveCollection = null!;
    internal readonly ToolbarStatus Feedback = new();
    internal readonly Label Status = Text("");
    internal readonly Spinner Activity = Spinner.New();
    internal Button CancelButton { get; private set; } = null!;
    internal Button DismissButton { get; private set; } = null!;
    private readonly Box feedbackRow = Row(5);
    private readonly Label symbol = Text("", "heading");

    private Box BuildToolbar()
    {
        var toolbar = Row(6).Inset(8);
        toolbar.AddCssClass("app-toolbar");
        toolbar.Append(Appearance.Toggle);
        toolbar.Append(PaletteButton);
        PaletteButton.Valign = Align.Center;
        PaletteButton.Child = PaletteSample.Icon();
        PaletteButton.TooltipText = "Color themes";
        AccessibleName(PaletteButton, "Color themes");
        PaletteButton.OnClicked += (_, _) =>
        {
            if (busy) return;
            if (ColorThemes == null)
            {
                ColorThemes = new PalettePicker(Window, Appearance);
                ColorThemes.Window.OnUnrealize += (_, _) =>
                {
                    ColorThemes = null;
                    if (Window.GetMapped()) PaletteButton.GrabFocus();
                };
            }
            ColorThemes.Window.Present();
        };

        // This slot never measures its changing contents. Even a multiline file
        // error or a transfer's Cancel button cannot move the toolbar actions.
        var slot = Overlay.New();
        slot.Hexpand = true;
        slot.SetSizeRequest(114, 30);
        slot.AddOverlay(feedbackRow);
        toolbar.Append(slot);
        feedbackRow.AccessibleRole = AccessibleRole.Status;
        feedbackRow.Halign = Align.Start;
        feedbackRow.Valign = Align.Center;
        feedbackRow.Append(symbol);
        Activity.SetSizeRequest(16, 16);
        Activity.Valign = Align.Center;
        feedbackRow.Append(Activity);
        Status.Ellipsize = Pango.EllipsizeMode.End;
        Status.SingleLineMode = true;
        feedbackRow.Append(Status);
        CancelButton = Command("Cancel", CancelTransfer, "Cancel transfer (Escape)");
        feedbackRow.Append(CancelButton);
        DismissButton = Button.NewFromIconName("window-close-symbolic");
        DismissButton.Valign = Align.Center;
        DismissButton.AddCssClass("flat");
        DismissButton.TooltipText = "Dismiss error";
        AccessibleName(DismissButton, "Dismiss error");
        DismissButton.OnClicked += (_, _) => Feedback.Dismiss();
        feedbackRow.Append(DismissButton);
        Feedback.Changed += DisplayFeedback;
        DisplayFeedback();

        toolbar.Append(ToolbarActions);
        var shortcuts = Command("Shortcuts", Shortcuts, "Keyboard shortcuts (F1)");
        var open = Command("Open", Open, "Open a collection (Ctrl+O)");
        var saveAs = Command("Save as", () => Write(true), "Save as (Ctrl+Shift+S)");
        ToolbarActions.Append(shortcuts);
        ToolbarActions.Append(transfers);
        ToolbarActions.Append(open);
        ToolbarActions.Append(saveAs);
        saveCollection = Command("Save collection", () => Write(false), primary: true);
        ToolbarActions.Append(saveCollection);

        // Keep a small minimum width before the first surface layout, including
        // when restoring a compact window on a smaller display.
        bool? compact = null;
        void Fit(bool icons)
        {
            if (compact == icons) return;
            compact = icons;
            void Adapt(Button button, string label, string icon)
            {
                if (icons) button.IconName = icon;
                else
                {
                    button.Label = label;
                    ((Label)button.Child!).Ellipsize = Pango.EllipsizeMode.End;
                }
                AccessibleName(button, label);
            }
            Adapt(shortcuts, "Shortcuts", "input-keyboard-symbolic");
            Adapt(open, "Open", "document-open-symbolic");
            Adapt(saveAs, "Save as", "document-save-as-symbolic");
        }
        Fit(true);
        Window.OnRealize += (_, _) => Window.GetSurface()!.OnLayout += (_, e) => Fit(e.Width < 870);
        return toolbar;
    }

    private void DisplayFeedback()
    {
        var (kind, text) = Feedback.Current;
        feedbackRow.TooltipText = text.Length == 0 ? null : text;
        Status.SetText(text.ReplaceLineEndings(" "));
        symbol.SetText(kind switch
        {
            StatusKind.Unsaved => "●",
            StatusKind.Warning => "⚠",
            StatusKind.Error => "⊗",
            StatusKind.Success => "✓",
            _ => ""
        });
        symbol.Visible = symbol.GetText().Length > 0;
        feedbackRow.CssClasses = kind switch
        {
            StatusKind.Warning or StatusKind.Unsaved => ["notice"],
            StatusKind.Error => ["failure"],
            StatusKind.Success => ["success"],
            StatusKind.Busy => ["information"],
            _ => []
        };
        DismissButton.Visible = Feedback.CanDismiss;
        Activity.Spinning = Activity.Visible = kind == StatusKind.Busy;
        CancelButton.Visible = Activity.Visible && transfer != null;
        CancelButton.Sensitive = transfer is { IsCancellationRequested: false } && !publishing;
        if (text.Length > 0 && feedbackRow.GetMapped() && Gtk.Functions.GetMinorVersion() >= 14)
            feedbackRow.Announce(text, kind == StatusKind.Error ?
                AccessibleAnnouncementPriority.High : AccessibleAnnouncementPriority.Medium);
    }
}
