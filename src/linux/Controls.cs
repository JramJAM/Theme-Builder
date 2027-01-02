// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;
using System.Runtime.InteropServices;

namespace JAMThemeBuilder;

internal static class Controls
{
    // GirCore 0.8 does not expose the array-based accessible property setter.
    [DllImport("libgtk-4.so.1")]
    private static extern void gtk_accessible_update_property_value(nint widget, int count,
        ref AccessibleProperty property, nint value);

    internal static void AccessibleName(Widget widget, string text)
    {
        var label = AccessibleProperty.Label;
        using var value = new GObject.Value(text);
        gtk_accessible_update_property_value(widget.Handle.DangerousGetHandle(), 1, ref label,
            value.Handle.DangerousGetHandle());
    }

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
            .builder .swatch-row { border-radius: 5px; padding: 3px 6px; margin: 0; }
            .builder .swatch-row.chosen, .builder .preview-states button:checked {
                color: @theme_selected_fg_color; background: @theme_selected_bg_color;
            }
            .builder .swatch-row.chosen .usage { color: inherit; }
            .builder .editing-card, .builder .reference-card {
                border-radius: 7px; border: 2px solid alpha(currentColor, .3); padding: 10px;
            }
            .builder .editing-card { border-color: @theme_selected_bg_color; }
            .builder .readings { padding: 7px; border-top: 1px solid alpha(currentColor, .25); }
            .builder .swatch-name { font-weight: bold; }
            .builder.narrow .swatch-name { font-size: .9em; }
            .builder .swatch:checked { outline: 2px solid mix(@theme_selected_bg_color, @theme_fg_color, 0.35); outline-offset: -1px; }
            .builder .swatch:focus-visible { outline-offset: 1px; }
            .builder .role-cell { min-height: 18px; min-width: 24px; padding: 0; border-radius: 4px; }
            .builder .role-square { min-width: 12px; min-height: 12px; outline: 1px solid #808080; outline-offset: -1px; }
            .builder.narrow .role-square { min-width: 10px; min-height: 10px; }
            .builder .compact { font-size: .92em; }
            .builder.narrow .compact { font-size: .86em; }
            .builder.narrow .role-cell { min-width: 17px; }
            .builder.narrow entry { padding-left: 4px; padding-right: 4px; }
            .builder .usage { font-size: .88em; padding: 0 1px; min-height: 17px; }
            .builder .role-heading { color: mix(@theme_selected_bg_color, @theme_fg_color, 0.53); font-weight: bold; }
            .builder .preview-states button { padding-left: 5px; padding-right: 5px; }
            .builder .preview-header, .builder .preview-header > flowboxchild { padding: 0; }
            /* Keep the same inset when GTK switches the toolbar between text and icons. */
            .builder .app-toolbar button { padding-left: 5px; padding-right: 5px; }
            .builder .theme-list { background-color: transparent; }
            .builder .theme-list row { padding: 8px 6px; border-radius: 4px; }
            .builder .theme-list button.variant { min-width: 24px; padding: 1px; }
            .builder scale { padding: 5px 8px; }
            .builder scale trough { min-height: 6px; }
            .builder scale highlight { background: transparent; border-color: transparent; min-height: 2px; min-width: 2px; }
            .builder scale.hue trough { background: linear-gradient(to right, red, yellow, lime, cyan, blue, magenta, red); }
            .palette-dialog .palette-title { font-size: 1.56em; font-weight: bold; }
            .palette-dialog button { padding: 7px 15px; min-height: 20px; border-radius: 6px; }
            .palette-dialog button.palette-variant { padding: 4px 8px; }
            /* Card artwork draws its own colors. Avoid redrawing it for every inherited text color. */
            .palette-dialog .palette-sample { color: transparent; }
            .palette-dialog button.palette-card, .palette-dialog .palette-item {
                padding: 10px; border: 1px solid alpha(currentColor, .24); border-radius: 12px;
                background: transparent; color: inherit; text-shadow: none; box-shadow: none;
            }
            .palette-dialog button.palette-card:hover { background: alpha(currentColor, .06); border-color: currentColor; }
            .palette-dialog button.palette-card:checked { border-color: currentColor; box-shadow: inset 0 0 0 1.5px currentColor; }
            .palette-dialog button.palette-card:focus-visible { outline: 2px dashed currentColor; outline-offset: -6px; }
            .palette-dialog .palette-item { background: alpha(currentColor, .04); padding: 8px 11px; }
            .palette-dialog .palette-name { font-size: 1.08em; font-weight: bold; }
            .palette-dialog .palette-badge { border: 1px solid alpha(currentColor, .3); border-radius: 5px; padding: 1px 5px; font-size: .87em; }
            .palette-dialog .palette-check { border: 1px solid currentColor; border-radius: 50%; font-weight: bold; min-width: 20px; min-height: 20px; }
            .palette-dialog button:checked .palette-check { background: @theme_selected_bg_color; color: @theme_selected_fg_color; }
            """, -1);
#pragma warning restore CS0618
        root.OnRealize += (_, _) => StyleContext.AddProviderForDisplay(root.GetDisplay(), css, 598);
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
