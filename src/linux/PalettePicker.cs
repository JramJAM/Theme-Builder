// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;
using static JAMThemeBuilder.Controls;

namespace JAMThemeBuilder;

internal sealed class PalettePicker
{
    private readonly Appearance appearance;
    private PaletteLibrary Library => appearance.Library;
    private readonly Grid grid = Grid.New();
    private readonly Label hint = Text("", null, true);
    private readonly Box heading = Row(14), footer = Row();
    internal readonly Label Status = Text("", null, true);
    internal readonly Window Window;
    internal readonly Button Manage;
    internal PaletteManager? Manager { get; private set; }
    internal int Columns { get; private set; } = 1;
    private readonly List<(ToggleButton Button, AppPalette? Theme, Label Check)> cards = [];
    private IReadOnlyList<AppPalette>? catalog;
    private bool compact;

    internal PalettePicker(Window owner, Appearance appearance)
    {
        this.appearance = appearance;
        Window = Dialog(owner, "Color themes");
        compact = Library.Themes.Count == 0;
        Size();
        var layout = Column(14).Inset(20);
        PaletteStyle.SetContent(Window, layout);
        heading.Append(Text("Color themes", "palette-title"));
        heading.Append(hint);
        layout.Append(heading);
        grid.ColumnHomogeneous = true;
        grid.RowSpacing = grid.ColumnSpacing = 14;
        grid.Valign = Align.Start;
        grid.MarginEnd = 6;
        AccessibleName(grid, "Color themes");
        var scroll = Scroll(grid);
        scroll.MinContentHeight = 90;
        scroll.HscrollbarPolicy = PolicyType.Never;
        // Adjustment bounds change before GTK has allocated the new rows.
        // Wait for the allocation before scrolling a focused card into view.
        scroll.Vadjustment!.OnChanged += (adjustment, _) => GLib.Functions.IdleAdd(200, () =>
        {
            if (Window.GetMapped() && Window.GetFocus() is ToggleButton card && card.ComputeBounds(grid, out var rect))
                adjustment.ClampPage(rect.GetY(), rect.GetY() + rect.GetHeight());
            return false;
        });
        layout.Append(scroll);
        Status.AccessibleRole = AccessibleRole.Status;
        footer.Append(Status);
        var commands = Row();
        commands.Halign = Align.End;
        footer.Append(commands);
        Manage = Command("Add/remove themes", ShowManager);
        commands.Append(Manage);
        var done = Command("Done", Window.Close, primary: true);
        done.WidthRequest = 84;
        commands.Append(done);
        layout.Append(footer);
        appearance.Changed += Update;
        Window.OnUnrealize += (_, _) => appearance.Changed -= Update;
        Window.OnRealize += (_, _) => Window.GetSurface()!.OnLayout += (_, e) => Arrange(e.Width);
        var keys = EventControllerKey.New();
        keys.PropagationPhase = PropagationPhase.Capture;
        keys.OnKeyPressed += (_, e) => Key(e.Keyval);
        Window.AddController(keys);
        Update();
        Window.SetFocus(cards.FirstOrDefault(c => c.Button.Active).Button ?? cards[0].Button);
    }

    internal static Window Dialog(Window owner, string title)
    {
        var dialog = Window.New();
        dialog.Title = title;
        dialog.TransientFor = owner;
        dialog.DestroyWithParent = dialog.Modal = true;
        dialog.AddCssClass("palette-dialog");
        PaletteStyle.DimParent(dialog, owner);
        return dialog;
    }

    private void Size()
    {
        var owner = Window.TransientFor!;
        var monitor = owner.GetDisplay().GetMonitorAtSurface(owner.GetSurface()!);
        int width = monitor?.Geometry.Width ?? 1200;
        int height = monitor?.Geometry.Height ?? 800;
        Window.SetDefaultSize(Math.Min(compact ? 660 : 1040, (int)(width * .95)),
            Math.Min(compact ? 238 : 680, (int)(height * .9)));
    }

    private void ShowManager()
    {
        if (Manager == null)
        {
            Manager = new PaletteManager(Window, Library);
            Manager.Window.OnUnrealize += (_, _) =>
            {
                Manager = null;
                if (Window.GetMapped()) Manage.GrabFocus();
            };
        }
        Manager.Window.Present();
    }

    private void Update()
    {
        if (catalog != Library.Themes)
        {
            catalog = Library.Themes;
            if (compact && catalog.Count > 0)
            {
                compact = false;
                Size();
            }
            hint.SetText(catalog.Count == 0 ? "Use Add/remove themes to import a JSON theme or collection." :
                "Choose a theme to apply it immediately.");
            hint.TooltipText = hint.GetText();
            foreach (var (button, _, _) in cards) grid.Remove(button);
            cards.Clear();
            AddCard(null);
            foreach (var theme in catalog) AddCard(theme);
        }
        foreach (var (button, theme, check) in cards)
        {
            bool selected = Library.Selected == theme && Library.Mode == AppAppearance.System;
            check.SetText(selected ? "✓" : "");
            button.Active = selected;
            if (theme != null) button.Child!.GetFirstChild()!.Visible = !appearance.HighContrast;
        }
        Feedback(Status, Library.Warning ?? (Library.CurrentName + " selected." +
            (appearance.HighContrast ? " High contrast takes priority." : "")));
    }

    internal static void Feedback(Label label, string message)
    {
        label.TooltipText = message;
        label.SetText(message.ReplaceLineEndings(" "));
        if (label.GetMapped() && Gtk.Functions.GetMinorVersion() >= 14)
            label.Announce(message, AccessibleAnnouncementPriority.Medium);
    }

    private void AddCard(AppPalette? theme)
    {
        var button = ToggleButton.New();
        button.AddCssClass("palette-card");
        var content = Column(6);
        content.Valign = Align.Start;
        button.Child = content;
        string name = theme?.Name ?? "System Default";
        string mode = theme == null ? "Automatic" : theme.Dark ? "Dark" : "Light";
        string description = theme?.Description ?? "Follow desktop colors and appearance.";
        var title = Row(8);
        if (theme != null) content.Append(PaletteSample.Create(theme));
        else title.Append(Image.NewFromIconName("video-display-symbolic"));
        content.Append(title);
        var heading = Text(name.ReplaceLineEndings(" "), "palette-name");
        heading.Ellipsize = Pango.EllipsizeMode.End;
        title.Append(heading);
        var caption = Text(description.ReplaceLineEndings(" "), null, true);
        if (theme == null) title.Append(caption);
        else
        {
            var badge = Text(mode, "palette-badge");
            badge.Valign = Align.Center;
            title.Append(badge);
            title.Append(Text("", null, true));
            if (description.Length > 0) content.Append(caption);
        }
        var check = Text("", "palette-check");
        check.Valign = Align.Center;
        check.Xalign = .5f;
        title.Append(check);
        button.TooltipText = $"{name} ({mode})" + (description.Length > 0 ? "\n" + description : "");
        AccessibleName(button, button.TooltipText);
        button.OnClicked += (_, _) => Choose(theme);
        int i = cards.Count;
        cards.Add((button, theme, check));
        if (i == 0) grid.Attach(button, 0, 0, Columns, 1);
        else grid.Attach(button, (i - 1) % Columns, 1 + (i - 1) / Columns, 1, 1);
    }

    private void Arrange(int width)
    {
        // Move existing children in place so a resize preserves focus.
        using var font = grid.CreatePangoLayout("M");
        font.GetPixelSize(out int em, out _);
        bool narrow = width < Math.Max(540, em * 46);
        heading.SetOrientation(narrow ? Orientation.Vertical : Orientation.Horizontal);
        heading.Spacing = narrow ? 4 : 14;
        footer.SetOrientation(narrow ? Orientation.Vertical : Orientation.Horizontal);
        int count = Math.Clamp((width - 40) / Math.Max(300, 20 * em), 1, 3);
        if (Columns == count) return;
        Columns = count;
        foreach (var (i, card) in cards.Index())
        {
            var cell = (GridLayoutChild)grid.GetLayoutManager()!.GetLayoutChild(card.Button);
            if (i == 0) cell.ColumnSpan = Columns;
            else
            {
                cell.Column = (i - 1) % Columns;
                cell.Row = 1 + (i - 1) / Columns;
            }
        }
    }

    private void Choose(AppPalette? theme)
    {
        if (theme == null) Library.Switch(AppAppearance.System);
        else Library.Select(theme.Id);
    }

    internal bool Key(uint key)
    {
        if (key == Gdk.Constants.KEY_Escape) { Window.Close(); return true; }
        int i = cards.FindIndex(c => c.Button == Window.GetFocus());
        if (i < 0) return false;
        int last = cards.Count - 1;
        int next = key switch
        {
            Gdk.Constants.KEY_Home => 0,
            Gdk.Constants.KEY_End => last,
            Gdk.Constants.KEY_Left => i - 1,
            Gdk.Constants.KEY_Right => i + 1,
            Gdk.Constants.KEY_Up => i - Columns,
            Gdk.Constants.KEY_Down when i == 0 => 1,
            Gdk.Constants.KEY_Down => (i - 1) / Columns == (last - 1) / Columns ? i : i + Columns,
            Gdk.Constants.KEY_space or Gdk.Constants.KEY_Return or Gdk.Constants.KEY_KP_Enter => i,
            _ => int.MinValue
        };
        if (next == int.MinValue) return false;
        var card = cards[Math.Clamp(next, 0, last)];
        card.Button.GrabFocus();
        Choose(card.Theme);
        return true;
    }
}
