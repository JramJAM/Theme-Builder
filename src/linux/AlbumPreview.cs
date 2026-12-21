// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Text.Json.Nodes;
using Gtk;

namespace JAMThemeBuilder;

/// <summary>Sample photo album. Only the Save button is interactive.</summary>
internal sealed class AlbumPreview
{
    private readonly DrawingArea cover = DrawingArea.New();
    private readonly CssProvider css = CssProvider.New();
    private readonly string scope = $"album-{Guid.NewGuid():N}";
    private readonly Dictionary<string, string> colors = new();
    internal Widget Widget { get; }

    internal AlbumPreview()
    {
        var album = Box.New(Orientation.Horizontal, 0);
        Widget = album;
        album.SetName(scope);
        album.SetSizeRequest(560, 235);
        album.SetOverflow(Overflow.Hidden);
        // GTK installs CSS per display. Scope it to this instance and its lifetime.
        album.OnRealize += (_, _) => StyleContext.AddProviderForDisplay(album.GetDisplay(), css, 600);
        album.OnUnrealize += (_, _) => StyleContext.RemoveProviderForDisplay(album.GetDisplay(), css);

        var navigation = Box.New(Orientation.Vertical, 0);
        navigation.AddCssClass("navigation");
        album.Append(navigation);
        var links = Box.New(Orientation.Vertical, 4);
        links.SetVexpand(true);
        links.SetValign(Align.Center);
        navigation.Append(links);
        links.Append(Text("Gallery", "gallery"));
        links.Append(Text("▦   Library", "link-row"));
        links.Append(Text("▣   Albums", "current-row"));
        links.Append(Text("☆   Favorites", "link-row"));

        var content = Box.New(Orientation.Vertical, 12);
        content.AddCssClass("content-area");
        content.SetHexpand(true);
        album.Append(content);
        var heading = Box.New(Orientation.Horizontal, 8);
        content.Append(heading);
        var title = Text("Edit album", "album-title");
        title.SetHexpand(true);
        heading.Append(title);
        var synced = Text("✓  Synced", "synced");
        synced.SetValign(Align.Center);
        heading.Append(synced);

        var panel = Box.New(Orientation.Horizontal, 16);
        panel.AddCssClass("album-panel");
        panel.SetVexpand(true);
        content.Append(panel);
        cover.SetHexpand(true);
        cover.SetSizeRequest(80, 100);
        cover.SetDrawFunc(DrawCover);
        panel.Append(cover);
        var fields = Box.New(Orientation.Vertical, 5);
        fields.SetValign(Align.Center);
        fields.SetHexpand(true);
        panel.Append(fields);
        fields.Append(Text("Album name", "field-caption"));
        fields.Append(Text("Weekend away", "album-name"));
        var actions = Box.New(Orientation.Horizontal, 8);
        actions.SetHalign(Align.End);
        actions.SetMarginTop(8);
        fields.Append(actions);
        actions.Append(Text("Cancel", "sample-cancel"));
        var save = Button.NewWithLabel("Save");
        save.SetTooltipText("Sample only. Press and hold to preview the pressed colors.");
        actions.Append(save);
    }

    private static Label Text(string text, string style)
    {
        var label = Label.New(text);
        label.SetXalign(0);
        label.AddCssClass(style);
        return label;
    }

    internal void Update(JsonObject theme)
    {
        // Preserve the previous value while the user edits an incomplete hex code.
        string Color(string role)
        {
            if (ThemeFields.RoleHex(theme, role) is string hex)
                colors[role] = hex;
            return colors.GetValueOrDefault(role, "transparent");
        }

        Color("alternateSurface");
        Color("graphicAccent");
        var hover = theme["treatments"]?["hover"]?.ToString() == "underline" ? "underline" : "none";
        var outline = theme["treatments"]?["pressed"]?.ToString() == "inset-outline";
        var root = "#" + scope;
        var styles = $$"""
            {{root}} { background: {{Color("appBackground")}}; color: {{Color("primaryText")}};
                border: 1px solid {{Color("decorativeBorder")}}; border-radius: 9px; }
            {{root}} label { color: inherit; }
            {{root}} .navigation { background: {{Color("navigationBackground")}}; color: {{Color("navigationText")}}; padding: 9px; }
            {{root}} .gallery { font-size: 1.35em; font-weight: bold; padding: 0 10px 12px; }
            {{root}} .link-row { padding: 8px 11px; }
            {{root}} .current-row { background: {{Color("selectedBackground")}}; color: {{Color("selectedForeground")}};
                border: 1px solid {{Color("selectedBorder")}}; padding: 7px 10px; border-radius: 5px; font-weight: bold; }
            {{root}} .content-area { padding: 14px 18px 16px; }
            {{root}} .album-title { font-size: 1.45em; font-weight: bold; }
            {{root}} .synced { background: {{Color("successBackground")}}; color: {{Color("successForeground")}};
                border-radius: 16px; padding: 4px 10px; font-size: 0.9em; font-weight: bold; }
            {{root}} .album-panel { background: {{Color("surface")}}; border: 1px solid {{Color("decorativeBorder")}};
                border-radius: 8px; padding: 13px; }
            {{root}} .field-caption { color: {{Color("secondaryText")}}; font-weight: bold; }
            {{root}} .album-name { background: {{Color("inputBackground")}}; color: {{Color("inputText")}};
                border: 1px solid {{Color("inputBorder")}}; border-radius: 4px; padding: 6px 10px; }
            {{root}} .sample-cancel { background: {{Color("secondaryAction")}}; color: {{Color("onSecondaryAction")}};
                border: 1px solid {{Color("controlBorder")}}; border-radius: 5px; padding: 6px 16px; }
            {{root}} button { background: {{Color("primaryAction")}}; color: {{Color("onPrimaryAction")}};
                border: 2px solid transparent; border-radius: 5px; padding: 5px 20px; font-weight: bold;
                min-height: 0; min-width: 0; box-shadow: none; text-shadow: none; transition: none; }
            {{root}} button:hover { background: {{Color("primaryHover")}}; color: {{Color("onPrimaryHover")}}; }
            {{root}} button:hover label { text-decoration-line: {{hover}}; }
            {{root}} button:active { background: {{Color("primaryPressed")}}; color: {{Color("onPrimaryPressed")}};
                border-color: {{(outline ? "currentColor" : "transparent")}}; }
            {{root}} button:active label { text-decoration-line: none; }
            """;
#pragma warning disable CS0618 // LoadFromString requires GTK 4.12. Support 4.10 too.
        css.LoadFromData(styles, -1);
#pragma warning restore CS0618
        cover.QueueDraw();
    }

    private void DrawCover(DrawingArea area, Cairo.Context cr, int width, int height)
    {
        void Fill(string role, double opacity = 1)
        {
            if (colors.TryGetValue(role, out var hex))
            {
                var rgb = Convert.ToInt32(hex[1..], 16);
                cr.SetSourceRgba((rgb >> 16) / 255d, (rgb >> 8 & 255) / 255d, (rgb & 255) / 255d, opacity);
            }
            else cr.SetSourceRgba(0, 0, 0, 0);
            cr.Fill();
        }

        cr.Save();
        cr.Arc(width - 5, 5, 5, -Math.PI / 2, 0);
        cr.Arc(width - 5, height - 5, 5, 0, Math.PI / 2);
        cr.Arc(5, height - 5, 5, Math.PI / 2, Math.PI);
        cr.Arc(5, 5, 5, Math.PI, 1.5 * Math.PI);
        cr.Clip();
        cr.Rectangle(0, 0, width, height);
        Fill("alternateSurface");
        cr.Arc(width * .74, height * .28, Math.Min(width, height) * .17, 0, Math.Tau);
        Fill("graphicAccent");

        cr.Scale(width / 200d, height / 120d);
        cr.MoveTo(0, 68);
        cr.LineTo(40, 25);
        cr.LineTo(66, 52);
        cr.LineTo(85, 40);
        cr.LineTo(129, 78);
        cr.LineTo(180, 45);
        cr.LineTo(200, 65);
        Ridge(.25);
        cr.MoveTo(0, 69);
        cr.CurveTo(75, 113, 140, 20, 200, 53);
        Ridge(.47);
        cr.MoveTo(0, 72);
        cr.CurveTo(65, 76, 120, 112, 200, 83);
        Ridge(1);
        cr.Restore();

        void Ridge(double opacity)
        {
            cr.LineTo(200, 120);
            cr.LineTo(0, 120);
            Fill("primaryText", opacity);
        }
    }
}
