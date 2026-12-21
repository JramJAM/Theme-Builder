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
