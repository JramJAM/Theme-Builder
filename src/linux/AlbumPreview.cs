// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;

namespace JAMThemeBuilder;

/// <summary>Sample photo album. Only the Save button is interactive.</summary>
internal sealed class AlbumPreview
{
    private readonly DrawingArea cover = DrawingArea.New();
    private readonly CssProvider css = CssProvider.New();
    private readonly string scope = $"album-{Guid.NewGuid():N}";
    private ThemeDraft? draft;
    private readonly Button save = Button.NewWithLabel("Save");
    private readonly Box panel = Box.New(Orientation.Horizontal, 14);
    private readonly Box fields = Box.New(Orientation.Vertical, 5);
    private readonly Box actions = Box.New(Orientation.Horizontal, 8);
    private readonly Box links = Box.New(Orientation.Vertical, 4);
    private readonly Box navigation = Box.New(Orientation.Vertical, 0);
    private string state = "Normal";
    internal event Action<string>? StateChanged;
    private string ActualState => state == "Disabled" ? state :
        state == "Pressed" || save.GetStateFlags().HasFlag(StateFlags.Active) ? "Pressed" :
        save.GetStateFlags().HasFlag(StateFlags.Prelight) ? "Hover" : state;
    internal Widget Widget { get; }

    internal AlbumPreview()
    {
        var album = Box.New(Orientation.Horizontal, 0);
        Widget = album;
        album.SetName(scope);
        album.HeightRequest = 255;
        album.SetOverflow(Overflow.Hidden);
        // GTK installs CSS per display. Scope it to this instance and its lifetime.
        album.OnRealize += (_, _) => StyleContext.AddProviderForDisplay(album.GetDisplay(), css, 600);
        album.OnUnrealize += (_, _) => StyleContext.RemoveProviderForDisplay(album.GetDisplay(), css);

        navigation.AddCssClass("navigation");
        album.Append(navigation);
        navigation.WidthRequest = 152;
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

        panel.AddCssClass("album-panel");
        panel.SetVexpand(true);
        content.Append(panel);
        cover.SetHexpand(true);
        cover.SetSizeRequest(80, 100);
        cover.SetDrawFunc(DrawCover);
        panel.Append(cover);
        fields.SetValign(Align.Center);
        fields.SetHexpand(true);
        panel.Append(fields);
        fields.Append(Text("Album name", "field-caption"));
        var input = Text("Weekend away", "album-name");
        input.Hexpand = true;
        fields.Append(input);
        actions.SetHalign(Align.End);
        actions.SetMarginTop(8);
        fields.Append(actions);
        actions.Append(Text("Cancel", "sample-cancel"));
        save.OnStateFlagsChanged += (_, _) => StateChanged?.Invoke(ActualState);
        save.SetTooltipText("Sample only. Press and hold to preview the pressed colors.");
        actions.Append(save);
    }

    internal void Detach(bool full)
    {
        Widget.Vexpand = full;
        Widget.HeightRequest = full ? 185 : 255;
        panel.SetOrientation(full ? Orientation.Vertical : Orientation.Horizontal);
        fields.SetOrientation(full ? Orientation.Horizontal : Orientation.Vertical);
        fields.Spacing = full ? 10 : 5;
        actions.MarginTop = full ? 0 : 8;
        links.Valign = full ? Align.Start : Align.Center;
        links.MarginTop = full ? 10 : 0;
        cover.Vexpand = full;
        if (full) Widget.AddCssClass("detached");
        else Widget.RemoveCssClass("detached");
    }

    // Stack the album controls before the Save button would scroll out of view.
    internal void FitDetached(int width)
    {
        static int Minimum(Widget widget)
        {
            widget.Measure(Orientation.Horizontal, -1, out int min, out _, out _, out _);
            return min;
        }
        int row = Minimum(navigation) + 2 * fields.Spacing + 62; // outer inset, content padding and border
        for (var child = fields.GetFirstChild(); child != null; child = child.GetNextSibling())
            row += Minimum(child);
        fields.SetOrientation(width < row ? Orientation.Vertical : Orientation.Horizontal);
    }

    internal void SetState(string value)
    {
        state = value;
        save.Sensitive = value != "Disabled";
        if (draft != null) Update(draft);
    }

    private static Label Text(string text, string style)
    {
        var label = Label.New(text);
        label.SetXalign(0);
        label.AddCssClass(style);
        return label;
    }

    internal void Update(ThemeDraft theme)
    {
        draft = theme;
        string Color(string role) => theme.RoleHex(role);
        var root = "#" + scope;
        var (bg, fg) = EditorLayout.ButtonRoles(state);
        var focus = Color("focusIndicator");
        // Keep a contrasting edge even if the focus role matches the surrounding panel.
        var edge = EditorLayout.Contrast(focus, "#000000") >= 4.5 ? "#000000" : "#FFFFFF";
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
            {{root}}.detached .album-panel { border: none; padding: 0; background: transparent; }
            {{root}} button { background: {{Color(bg)}}; color: {{Color(fg)}}; opacity: 1;
                border: 2px solid {{(state == "Pressed" ? "currentColor" : "transparent")}};
                border-radius: 5px; padding: 5px 20px; font-weight: bold;
                min-height: 0; min-width: 0; box-shadow: none; text-shadow: none; transition: none; }
            {{root}} button:focus-visible {{(state == "Focus" ? ", " + root + " button" : "")}}
                { outline: 2px solid {{focus}}; outline-offset: 2px; box-shadow: 0 0 0 2px {{edge}}; }
            {{root}} button:hover:not(:disabled) { background: {{Color("primaryHover")}}; color: {{Color("onPrimaryHover")}}; }
            {{root}} button:active:not(:disabled) {{(state == "Pressed" ? ", " + root + " button:hover:not(:disabled)" : "")}} { background: {{Color("primaryPressed")}}; color: {{Color("onPrimaryPressed")}};
                border-color: currentColor; }
            """;
#pragma warning disable CS0618 // LoadFromString requires GTK 4.12. Support 4.10 too.
        css.LoadFromData(styles, -1);
#pragma warning restore CS0618
        cover.QueueDraw();
        StateChanged?.Invoke(ActualState);
    }

    private void DrawCover(DrawingArea area, Cairo.Context cr, int width, int height)
    {
        if (draft == null) return;
        Landscape(cr, width, height, key => ThemeFile.Swatches.Contains(key) ? draft.Color(key) : draft.RoleHex(key));
    }

    internal static void Landscape(Cairo.Context cr, int width, int height, Func<string, string> getColor)
    {
        RgbColor Color(string key)
        {
            RgbColor.TryParse(getColor(key), out var color);
            return color;
        }
        void Fill(string key, double opacity = 1)
        {
            var c = Color(key);
            cr.SetSourceRgba(c.R / 255d, c.G / 255d, c.B / 255d, opacity);
            cr.Fill();
        }
        void Gradient(int top, int bottom, params (double Offset, string Key)[] stops)
        {
            using var gradient = new Cairo.LinearGradient(0, top, 0, bottom);
            foreach (var (offset, key) in stops)
            {
                var c = Color(key);
                gradient.AddColorStopRgb(offset, c.R / 255d, c.G / 255d, c.B / 255d);
            }
            cr.SetSource(gradient);
            cr.Rectangle(0, top, 600, bottom - top);
            cr.Fill();
        }
        void Ridge(string key, double opacity, params double[] points)
        {
            cr.MoveTo(points[0], points[1]);
            for (var i = 2; i < points.Length; i += 2) cr.LineTo(points[i], points[i + 1]);
            Fill(key, opacity);
        }

        // The same seeded landscape is redrawn in the current palette at any scale.
        var random = new Random(1945);
        double Next() => random.NextDouble();
        void Pines(int x, int count, int step, int y, double scale)
        {
            for (int i = 0; i < count; i++)
            {
                cr.Save();
                cr.Translate(x + step * i, y + i * .48);
                double size = scale * (.25 + Next() * .8) * (1 - .63 * i / count);
                cr.Scale(size, size);
                Ridge("s2", 1, 0,-75, 6,-55, 3,-56, 9,-41, 5,-42, 12,-26, 7,-27, 15,-11,
                    9,-12, 17,0, -17,0, -10,-11, -16,-10, -7,-29, -11,-29, -5,-45, -8,-45, -3,-57, -5,-57);
                cr.Restore();
            }
        }

        cr.Save();
        cr.Rectangle(0, 0, width, height);
        cr.Clip();
        cr.Scale(width / 600d, height / 300d);
        Gradient(0, 211, (0, "alternateSurface"), (.63, "s4"), (1, "graphicAccent"));
        for (int i = 0; i < 43; i++)
        {
            cr.Arc(Next() * 600, Next() * 108, Next() * .95 + .4, 0, Math.Tau);
            Fill("s1", .4 + Next() * .45);
        }
        cr.Save();
        cr.Translate(410, 94);
        cr.Scale(600d / width, 300d / height);
        cr.Arc(0, 0, Math.Min(width * .069, height * .17), 0, Math.Tau);
        Fill("graphicAccent");
        cr.Restore();
        Ridge("s1", .37, 308,107, 345,104, 366,100, 387,102, 463,107);
        Ridge("s1", .37, 38,83, 95,76, 123,79, 172,83);
        Ridge("s4", 1, 0,156, 61,116, 128,158, 188,118, 231,144, 319,89, 356,126, 374,116, 408,141,
            487,90, 509,101, 557,66, 600,83, 600,207, 0,207);
        Ridge("s5", .54, 0,164, 80,136, 148,171, 211,118, 234,139, 312,100, 292,134, 315,127,
            345,161, 407,145, 468,111, 487,90, 501,121, 543,101, 600,53, 600,207, 0,207);
        Ridge("s5", 1, 0,178, 45,133, 73,141, 115,102, 137,119, 213,56, 238,81, 259,87,
            292,120, 307,113, 387,170, 413,161, 458,191, 458,208, 0,208);
        Ridge("primaryText", 1, 82,132, 115,102, 137,119, 213,56, 238,81, 259,87, 292,120, 253,96,
            249,106, 234,97, 221,81, 214,100, 205,94, 190,116, 191,105, 159,127, 157,116, 134,131,
            118,113, 111,125, 106,121);
        Ridge("s4", .56, 213,56, 185,100, 157,116, 134,131, 163,98);
        Ridge("s2", .58, 0,130, 92,160, 128,151, 198,176, 220,168, 307,200, 325,205, 0,205);
        Ridge("s2", .58, 600,106, 562,99, 487,147, 464,142, 369,178, 332,196, 302,206, 600,206);
        Gradient(203, 300, (0, "s4"), (1, "s5"));
        Ridge("s5", .55, 0,203, 600,203, 547,218, 481,214, 388,241, 404,224, 358,219, 307,207,
            272,226, 223,248, 180,229, 115,228, 0,274);
        for (int i = 0; i < 65; i++)
        {
            cr.Rectangle(Next() * 600, 204 + Next() * 94, Next() * 52, Next() * 1.5);
            Fill("s1", .3);
        }
        for (int i = 0; i < 24; i++)
        {
            cr.Rectangle(386 + Next() * 34, 205 + i * 3, Next() * 50, 2.3 - i * .07);
            Fill("graphicAccent", .9);
        }
        Ridge("s2", 1, 0,171, 54,177, 99,193, 132,192, 186,203, 257,209, 0,215);
        Ridge("s2", 1, 600,139, 558,151, 533,166, 507,170, 466,186, 409,191, 361,200, 310,204, 600,205);
        Pines(0, 52, 4, 182, .9);
        Pines(600, 58, -4, 172, 1.05);
        Pines(0, 40, 4, 250, 1.13);
        Pines(600, 36, -4, 254, 1.22);
        Ridge("s2", 1, 0,214, 71,222, 153,254, 203,259, 277,288, 321,300, 0,300);
        Ridge("s2", 1, 600,226, 534,240, 501,264, 454,271, 388,300, 600,300);
        cr.Restore();
    }
}
