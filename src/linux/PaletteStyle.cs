// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;

namespace JAMThemeBuilder;

internal static class PaletteStyle
{
    // The overlay has no input or measurement of its own. Without a custom
    // palette (including in high contrast) GTK handles modal appearance.
    internal static void SetContent(Window owner, Widget content)
    {
        var overlay = Overlay.New();
        overlay.Child = content;
        var shade = Box.New(Orientation.Vertical, 0);
        shade.AddCssClass("modal-shade");
        shade.CanTarget = shade.Visible = false;
        overlay.AddOverlay(shade);
        owner.Child = overlay;
    }

    internal static void DimParent(Window dialog, Window owner)
    {
        var shade = owner.Child!.GetLastChild()!;
        dialog.OnMap += (_, _) => shade.Visible = true;
        dialog.OnUnmap += (_, _) => shade.Visible = false;
    }

    internal static async Task<T> WithScrim<T>(Window owner, Func<Task<T>> show)
    {
        var shade = owner.Child!.GetLastChild()!;
        shade.Visible = true;
        try { return await show(); }
        finally { shade.Visible = false; }
    }

    internal static CssProvider CreateFade()
    {
        var css = CssProvider.New();
        // Transition the surfaces that own each color. Animating inherited
        // colors on labels too would delay them by another full transition.
#pragma warning disable CS0618 // Support GTK 4.10
        css.LoadFromData($$"""
            window.builder, window.palette-dialog, window headerbar, window .sidebar,
            window .app-toolbar, window .app-toolbar .notice, window .app-toolbar .success,
            window .app-toolbar .failure, window .app-toolbar .information, window .role-heading,
            window button, window entry, window textview text, window row:selected,
            window .palette-check, window .palette-item, window .modal-shade, window separator,
            window scrollbar, window scrollbar trough, window scrollbar slider, window scale slider {
                transition-property: color, background-color, background-image, border-color, box-shadow;
                transition-duration: {{AppearanceTransition.DurationMs}}ms;
                transition-timing-function: ease-out;
            }
            """, -1);
#pragma warning restore CS0618
        return css;
    }

    internal static CssProvider Create(AppPalette palette)
    {
        string C(string role) => palette.Color(role);
        // Keep recovery and focus controls legible even with a monochrome
        // import. Samples themselves always show the exact authored colors.
        string Ink(string fg, string bg, double minimum = 4.5) =>
            EditorLayout.Contrast(C(fg), C(bg)) >= minimum ? C(fg) :
            EditorLayout.Contrast("#000000", C(bg)) >= 4.5 ? "#000000" : "#FFFFFF";
        string Pair(string bg, string fg) => $"background: {C(bg)}; color: {Ink(fg, bg)};";
        string focus = Ink("focusIndicator", "appBackground", 3);
        string outline = Ink("selectedBorder", "surface", 3);
        var css = CssProvider.New();
#pragma warning disable CS0618 // Support GTK 4.10
        css.LoadFromData($$"""
            window, window.background, window headerbar {
                {{Pair("appBackground", "primaryText")}} text-shadow: none;
            }
            .app-toolbar { {{Pair("appBackground", "primaryText")}} }
            window .sidebar { {{Pair("navigationBackground", "navigationText")}} }
            window .theme-list { background: transparent; color: inherit; }
            window .theme-list row { color: inherit; }
            window .theme-list row:hover, window listview row:hover { {{Pair("alternateSurface", "primaryText")}} }
            window separator { background: {{C("decorativeBorder")}}; }
            window popover contents, window listview, window.messagedialog, window.dialog {
                {{Pair("elevatedSurface", "primaryText")}} border-color: {{C("decorativeBorder")}};
            }
            window .modal-shade { background: {{C("modalScrim")}}; opacity: {{palette.ScrimOpacity.ToString("F8", System.Globalization.CultureInfo.InvariantCulture)}}; }
            window button {
                {{Pair("secondaryAction", "onSecondaryAction")}}
                border-color: {{C("controlBorder")}}; text-shadow: none; box-shadow: none; -gtk-icon-shadow: none;
            }
            window button:hover { {{Pair("alternateSurface", "primaryText")}} border-color: {{outline}}; }
            window button.suggested-action { {{Pair("primaryAction", "onPrimaryAction")}} }
            window button.suggested-action:hover { {{Pair("primaryHover", "onPrimaryHover")}} }
            window button:active, window button.suggested-action:active { {{Pair("primaryPressed", "onPrimaryPressed")}} }
            window button:checked, window row:selected, window .theme-list row:selected, window selection,
            window .swatch-row.chosen, window .swatch-row.chosen button.usage, window switch:checked {
                {{Pair("selectedBackground", "selectedForeground")}} border-color: {{C("selectedBorder")}};
            }
            window button:disabled { {{Pair("surface", "disabledText")}} }
            window button:focus-visible, window entry:focus-within, window textview:focus-within,
            window row:focus-visible { outline: 2px solid {{focus}}; outline-offset: 1px; }
            window .sidebar row:focus-visible { outline-color: {{Ink("navigationFocus", "navigationBackground", 3)}}; }
            window .swatch:checked { outline-color: {{outline}}; }
            window .editing-card { border-color: {{focus}}; }
            window entry, window textview, window textview text {
                {{Pair("inputBackground", "inputText")}} border-color: {{C("inputBorder")}};
                caret-color: {{Ink("inputText", "inputBackground")}};
            }
            window entry placeholder { color: {{Ink("placeholder", "inputBackground")}}; }
            window entry.error { border-color: {{C("errorForeground")}}; }
            window .role-heading, window link { color: {{Ink("linkText", "appBackground")}}; }
            window link:hover { color: {{Ink("linkHover", "appBackground")}}; }
            window scrollbar, window scrollbar trough { background: {{C("surface")}}; }
            window scrollbar slider, window scale slider { background: {{Ink("graphicAccent", "surface", 3)}}; }
            window .app-toolbar .notice { {{Pair("warningBackground", "warningForeground")}} }
            window .app-toolbar .success { {{Pair("successBackground", "successForeground")}} }
            window .app-toolbar .failure { {{Pair("errorBackground", "errorForeground")}} }
            window .app-toolbar .information { {{Pair("informationBackground", "informationForeground")}} }
            window button.palette-card, window .palette-item {
                {{Pair("surface", "primaryText")}} border-color: {{C("decorativeBorder")}};
            }
            window button.palette-card:hover { border-color: {{outline}}; }
            window button.palette-card:checked {
                {{Pair("surface", "primaryText")}} border-color: {{outline}}; box-shadow: inset 0 0 0 1.5px {{outline}};
            }
            window button.palette-card:checked .palette-check {
                background: {{Ink("primaryText", "surface")}}; color: {{C("surface")}};
            }
            """, -1);
#pragma warning restore CS0618
        return css;
    }
}
