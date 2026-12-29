// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;

namespace JAMThemeBuilder;

// A fixed fictional album, drawn only from the candidate palette. It has no
// reference to the editor, its preview or any user-supplied text.
internal static class PaletteSample
{
    internal static DrawingArea Icon()
    {
        var icon = DrawingArea.New();
        icon.SetSizeRequest(19, 19);
        icon.SetDrawFunc((area, cr, w, h) =>
        {
            area.GetStyleContext().GetColor(out var ink);
            cr.SetSourceRgba(ink.Red, ink.Green, ink.Blue, ink.Alpha);
            cr.Translate(w / 2d, h / 2d);
            cr.Scale(19d / 24, 19d / 24);
            cr.Translate(-12, -12);
            cr.LineWidth = 1.8;
            cr.MoveTo(12, 2);
            cr.CurveTo(6, 2, 2, 6, 2, 12);
            cr.CurveTo(2, 18, 7, 22, 12, 22);
            cr.CurveTo(15, 22, 15, 20, 14, 18);
            cr.CurveTo(13, 16, 14, 15, 16, 15);
            cr.LineTo(18, 15);
            cr.CurveTo(21, 15, 22, 13, 22, 11);
            cr.CurveTo(22, 6, 17, 2, 12, 2);
            cr.Stroke();
            foreach (var (x, y) in new[] { (6.5, 12d), (9, 7.5), (14, 6.8), (18, 10) })
            {
                cr.Arc(x, y, 1.6, 0, Math.Tau);
                cr.Fill();
            }
        });
        return icon;
    }

    internal static Widget Create(AppPalette theme)
    {
        var sample = DrawingArea.New();
        sample.AddCssClass("palette-sample");
        sample.ContentHeight = 116 + 24;
        sample.Hexpand = true;
        sample.SetDrawFunc((_, cr, width, height) => Draw(cr, width, height, theme));
        return sample;
    }

    private static void Draw(Cairo.Context cr, int width, int height, AppPalette theme)
    {
        void Source(string hex)
        {
            RgbColor.TryParse(hex, out var c);
            cr.SetSourceRgb(c.R / 255d, c.G / 255d, c.B / 255d);
        }
        void Rounded(double x, double y, double w, double h, double r)
        {
            cr.NewSubPath();
            cr.Arc(x + w - r, y + r, r, -Math.PI / 2, 0);
            cr.Arc(x + w - r, y + h - r, r, 0, Math.PI / 2);
            cr.Arc(x + r, y + h - r, r, Math.PI / 2, Math.PI);
            cr.Arc(x + r, y + r, r, Math.PI, 1.5 * Math.PI);
            cr.ClosePath();
        }
        void Panel(double x, double y, double w, double h, string role, double r = 4)
        {
            Rounded(x, y, w, h, r);
            Source(theme.Color(role));
            cr.Fill();
        }
        void Text(string caption, double x, double baseline, double size, string role = "primaryText")
        {
            cr.SelectFontFace("Sans", Cairo.FontSlant.Normal, Cairo.FontWeight.Bold);
            cr.SetFontSize(size);
            Source(theme.Color(role));
            cr.MoveTo(x, baseline);
            cr.ShowText(caption);
        }

        cr.Save();
        double scale = Math.Min(width / 288d, (height - 24) / 116d);
        if (scale <= 0) { cr.Restore(); return; }
        cr.Scale(scale, scale);
        double w = width / scale;
        Rounded(.5, .5, w - 1, 115, 6);
        cr.Clip();
        Source(theme.Color("appBackground"));
        cr.Paint();
        Text("Live preview", 9, 17, 12);
        Panel(w - 65, 5, 58, 16, "selectedBackground", 8);
        Text("Normal", w - 55, 16, 9, "selectedForeground");
        Panel(6, 26, w - 12, 84, "surface", 5);
        Panel(6, 26, 64, 84, "navigationBackground");
        Text("Gallery", 14, 43, 11, "navigationText");
        Text("Library", 14, 61, 9, "navigationText");
        Panel(10, 66, 55, 17, "selectedBackground");
        Text("Albums", 14, 78, 9, "selectedForeground");
        Text("Favorites", 14, 98, 9, "navigationText");
        Text("Edit album", 75, 43, 11);
        cr.Save();
        cr.Translate(75, 49);
        AlbumPreview.Landscape(cr, (int)(w - 185), 54,
            key => ThemeFile.Swatches.Contains(key) ? theme.Swatch(key) : theme.Color(key));
        cr.Restore();
        Text("Album name", w - 103, 59, 9, "secondaryText");
        Panel(w - 103, 64, 90, 17, "inputBackground");
        Text("Weekend away", w - 98, 76, 9, "inputText");
        Panel(w - 59, 86, 46, 17, "primaryAction");
        Text("Save", w - 49, 98, 10, "onPrimaryAction");
        cr.Restore();

        double step = (width + 3) / 5d;
        foreach (var (i, key) in ThemeFile.Swatches.Index())
        {
            Rounded(i * step + .5, height - 14.5, step - 4, 14, 3);
            Source(theme.Swatch(key));
            cr.FillPreserve();
            cr.SetSourceRgba(.52, .55, .6, .65);
            cr.LineWidth = 1;
            cr.Stroke();
        }
    }
}
