// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;

namespace JAMThemeBuilder;

internal static class Controls
{
    internal static Box Row(int spacing = 8) => Box.New(Orientation.Horizontal, spacing);
    internal static Box Column(int spacing = 8) => Box.New(Orientation.Vertical, spacing);

    internal static T Inset<T>(this T widget, int amount) where T : Widget
    {
        widget.MarginTop = widget.MarginBottom = widget.MarginStart = widget.MarginEnd = amount;
        return widget;
    }

    internal static Label Text(string text, string? style = null, bool expand = false)
    {
        var label = Label.New(text);
        label.Xalign = 0;
        label.Hexpand = expand;
        if (expand) label.Ellipsize = Pango.EllipsizeMode.End;
        if (style != null) label.AddCssClass(style);
        return label;
    }

    internal static Button Command(string label, Action clicked, string? tip = null, bool primary = false)
    {
        var button = Button.NewWithLabel(label);
        button.Valign = Align.Center;
        button.OnClicked += (_, _) => clicked();
        if (tip != null) button.TooltipText = tip;
        if (primary) button.AddCssClass("suggested-action");
        return button;
    }

    internal static ScrolledWindow Scroll(Widget content)
    {
        var scroll = ScrolledWindow.New();
        scroll.Child = content;
        scroll.Hexpand = scroll.Vexpand = true;
        return scroll;
    }

    internal static Entry Search(string hint)
    {
        var entry = Entry.New();
        entry.PlaceholderText = entry.TooltipText = hint;
        entry.SetWidthChars(9);
        entry.SetMaxWidthChars(16);
        entry.SetIconFromIconName(EntryIconPosition.Primary, "system-search-symbolic");
        entry.OnChanged += (_, _) => entry.SetIconFromIconName(EntryIconPosition.Secondary,
            entry.GetText().Length == 0 ? null : "edit-clear-symbolic");
        entry.OnIconRelease += (_, args) =>
        {
            if (args.IconPos == EntryIconPosition.Secondary) entry.SetText("");
        };
        return entry;
    }

    internal static void Compact(Widget root)
    {
        root.AddCssClass("builder");
        var css = CssProvider.New();
#pragma warning disable CS0618 // GTK 4.10
        css.LoadFromData("""
            .builder entry, .builder button { min-height: 22px; min-width: 0; padding: 2px 8px; }
            .builder .swatch { padding: 2px; }
            .builder .swatch:checked { outline: 2px solid mix(@theme_selected_bg_color, @theme_fg_color, 0.35); outline-offset: -1px; }
            .builder .swatch:focus-visible { outline-offset: 1px; }
            .builder .role-cell { min-height: 18px; min-width: 24px; padding: 0; border-radius: 4px; }
            .builder .compact { font-size: .92em; }
            .builder.narrow .compact { font-size: .86em; }
            .builder.narrow .role-cell { min-width: 17px; }
            .builder.narrow entry { padding-left: 4px; padding-right: 4px; }
            .builder .usage { font-size: .88em; padding: 0 1px; min-height: 17px; }
            .builder .role-heading { color: mix(@theme_selected_bg_color, @theme_fg_color, 0.53); font-weight: bold; }
            .builder .footer button { min-height: 20px; padding: 0 4px; }
            .builder .theme-list { background-color: transparent; }
            .builder .theme-list row { padding: 8px 6px; border-radius: 4px; }
            .builder scale { padding: 5px 8px; }
            .builder scale trough { min-height: 6px; }
            .builder scale highlight { background: transparent; border-color: transparent; min-height: 2px; min-width: 2px; }
            .builder scale.hue trough { background: linear-gradient(to right, red, yellow, lime, cyan, blue, magenta, red); }
            """, -1);
#pragma warning restore CS0618
        root.OnRealize += (_, _) => StyleContext.AddProviderForDisplay(root.GetDisplay(), css, 600);
        root.OnUnrealize += (_, _) => StyleContext.RemoveProviderForDisplay(root.GetDisplay(), css);
    }

    internal static DrawingArea Chip(Func<string> hex, int height)
    {
        var chip = DrawingArea.New();
        chip.Hexpand = true;
        chip.ContentHeight = height;
        chip.SetDrawFunc((_, cr, width, h) =>
        {
            var rgb = Convert.ToInt32(hex()[1..], 16);
            cr.SetSourceRgb((rgb >> 16) / 255d, ((rgb >> 8) & 255) / 255d, (rgb & 255) / 255d);
            cr.Rectangle(0, 0, width, h);
            cr.Fill();
        });
        return chip;
    }
}
