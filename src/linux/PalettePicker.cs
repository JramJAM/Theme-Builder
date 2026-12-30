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
    private readonly ScrolledWindow scroll;
    private readonly Label hint = Text("", null, true);
    private readonly Box heading = Row(14), footer = Row();
    internal readonly Label Status = Text("", null, true);
    internal readonly Window Window;
    internal readonly Button Manage;
    internal PaletteManager? Manager { get; private set; }
    internal int Columns { get; private set; } = 1;
    private sealed record Card(Widget Cell, ToggleButton Button, PalettePreview? Preview, Label Check, Button? Variant,
        Action Render);
    private readonly List<Card> cards = [];
    private IReadOnlyList<AppPalette>? catalog;
    private bool compact;

    internal PalettePicker(Window owner, Appearance appearance)
    {
        this.appearance = appearance;
        Library.Reload();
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
        scroll = Scroll(grid);
        scroll.MinContentHeight = 90;
        scroll.HscrollbarPolicy = PolicyType.Never;
        scroll.Vadjustment!.OnChanged += (_, _) => RevealFocusedCard();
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
        Window.SetFocus(cards.FirstOrDefault(c => c.Button.Active)?.Button ?? cards[0].Button);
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
            var previews = Library.CreatePreviews(appearance.Dark, cards.Select(c => c.Preview));
            hint.SetText(catalog.Count == 0 ? "Use Add/remove themes to import a JSON theme or collection." :
                previews.Any(p => p.Alternate != null) ? "Use the sun or moon to preview. Select a card to apply it." :
                "Choose a theme to apply it immediately.");
            hint.TooltipText = hint.GetText();
            foreach (var card in cards) grid.Remove(card.Cell);
            cards.Clear();
            AddCard(null);
            foreach (var preview in previews) AddCard(preview);
        }
        bool renamed = false;
        foreach (var card in cards)
        {
            if (card.Preview?.FollowMode(appearance.Dark) == true)
            {
                renamed |= card.Preview.ChangesName;
                card.Render();
            }
            MarkSelection(card);
        }
        if (renamed) Resort();
        Feedback(Status, Library.Warning ?? (Library.SelectionLabel + " selected." +
            (appearance.HighContrast ? " High contrast takes priority." : "")));
    }

    internal static void Feedback(Label label, string message)
    {
        label.TooltipText = message;
        label.SetText(message.ReplaceLineEndings(" "));
        if (label.GetMapped() && Gtk.Functions.GetMinorVersion() >= 14)
            label.Announce(message, AccessibleAnnouncementPriority.Medium);
    }

    private void MarkSelection(Card card)
    {
        bool selected = Library.Selected == card.Preview?.Current && Library.Mode == AppAppearance.System;
        card.Check.SetText(selected ? "✓" : "");
        card.Button.Active = selected;
        if (card.Preview != null) card.Button.Child!.GetFirstChild()!.Visible = !appearance.HighContrast;
    }

    private void AddCard(PalettePreview? preview)
    {
        var button = ToggleButton.New();
        button.AddCssClass("palette-card");
        button.OnClicked += (_, _) => Choose(preview?.Current);
        Widget cell = button;
        Button? variant = null;
        var content = Column(6);
        button.Child = content;
        var title = Row(8);
        content.Append(title);
        var name = Text("", "palette-name", preview != null);
        name.Ellipsize = Pango.EllipsizeMode.End;
        var caption = Text("", null, true);
        var check = Text("", "palette-check");
        check.Valign = Align.Center;
        check.Xalign = .5f;
        if (preview == null)
        {
            title.Append(Image.NewFromIconName("video-display-symbolic"));
            title.Append(name);
            title.Append(caption);
            title.Append(check);
        }
        else if (preview.Alternate == null)
        {
            title.Append(name);
            var badge = Text(preview.Current.Mode, "palette-badge");
            badge.Valign = Align.Center;
            title.Append(badge);
            title.Append(check);
            content.Append(caption);
        }
        else
        {
            // Sibling buttons keep pointer and keyboard activation independent.
            var overlay = Overlay.New();
            overlay.Child = button;
            variant = Button.New();
            variant.AddCssClass("palette-variant");
            cell = overlay;

            // Align the preview control with the name, leaving the full width
            // for the description. Measure the slot with the current font.
            var slot = Row();
            var size = SizeGroup.New(SizeGroupMode.Both);
            size.AddWidget(slot);
            size.AddWidget(variant);
            title.Append(name);
            title.Append(check);
            title.Append(slot);
            content.Append(caption);
            var controls = Column(content.Spacing);
            controls.Halign = controls.Valign = Align.End;
            controls.MarginBottom = controls.MarginEnd = 11;
            controls.Append(variant);
            var spacer = Row();
            var captionHeight = SizeGroup.New(SizeGroupMode.Vertical);
            captionHeight.AddWidget(spacer);
            captionHeight.AddWidget(caption);
            controls.Append(spacer);
            overlay.AddOverlay(controls);
        }

        Widget? sample = null;
        void Render()
        {
            var theme = preview?.Current;
            string label = theme?.Name ?? "System Default";
            string description = theme?.Description ?? "Follow desktop colors and appearance.";
            name.SetText(label.ReplaceLineEndings(" "));
            caption.SetText(description.ReplaceLineEndings(" "));
            caption.Visible = description.Length > 0 || variant != null;
            button.TooltipText = $"{label} ({theme?.Mode ?? "Automatic"})" +
                (description.Length > 0 ? "\n" + description : "");
            AccessibleName(button, button.TooltipText);
            if (theme == null) return;
            if (sample != null) content.Remove(sample);
            sample = PaletteSample.Create(theme);
            content.Prepend(sample);
            if (variant == null) return;
            var badge = Row(5);
            badge.Append(Image.NewFromIconName(theme.Dark ? "weather-clear-night-symbolic" : "weather-clear-symbolic"));
            badge.Append(Text(theme.Mode));
            variant.Child = badge;
            variant.TooltipText = preview!.ToggleHelp;
            AccessibleName(variant, preview.ToggleHelp);
        }

        var card = new Card(cell, button, preview, check, variant, Render);
        if (variant != null) variant.OnClicked += (_, _) =>
        {
            preview!.Toggle();
            Render();
            MarkSelection(card);
            if (preview.ChangesName) Resort();
        };
        Render();
        int i = cards.Count;
        cards.Add(card);
        if (i == 0) grid.Attach(cell, 0, 0, Columns, 1);
        else grid.Attach(cell, (i - 1) % Columns, 1 + (i - 1) / Columns, 1, 1);
    }

    private void Resort()
    {
        cards.Sort((a, b) => PalettePreview.Compare(a.Preview, b.Preview));
        PositionCards();
        RevealFocusedCard();
    }

    // Wait until GTK allocates the new positions after a resize or a name change.
    private void RevealFocusedCard() => GLib.Functions.IdleAdd(200, () =>
    {
        if (Window.GetMapped() && Window.GetFocus() is Button focus &&
            cards.Find(c => c.Button == focus || c.Variant == focus) is { } card &&
            card.Cell.ComputeBounds(grid, out var rect))
            scroll.Vadjustment!.ClampPage(rect.GetY(), rect.GetY() + rect.GetHeight());
        return false;
    });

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
        PositionCards();
    }

    private void PositionCards()
    {
        foreach (var (i, card) in cards.Index())
        {
            var cell = (GridLayoutChild)grid.GetLayoutManager()!.GetLayoutChild(card.Cell);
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
        Choose(card.Preview?.Current);
        return true;
    }
}
