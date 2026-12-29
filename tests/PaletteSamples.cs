// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Text.Json.Nodes;

namespace JAMThemeBuilder;

// Synthetic application colors for import tests, independent of the bundled themes.
internal static class PaletteSamples
{
    internal static JsonObject Create()
    {
        var themes = new JsonArray();
        void Add(string name, bool dark, string ink, string paper, string accent, string alternate, string surface)
        {
            var roles = new JsonObject();
            foreach (var key in ThemeFile.Roles)
                roles[key] = key switch
                {
                    "appBackground" or "inputBackground" or "modalScrim" or "onPrimaryAction" or "onPrimaryHover" or
                    "onPrimaryPressed" or "selectedForeground" or "successForeground" => "s2",
                    "primaryAction" or "primaryHover" or "selectedBackground" or "selectedBorder" or "focusIndicator" or
                    "navigationFocus" or "graphicAccent" or "successBackground" or "linkText" => "s3",
                    "alternateSurface" or "controlBorder" or "decorativeBorder" or "inputBorder" => "s4",
                    "surface" or "elevatedSurface" or "navigationBackground" or "secondaryAction" => "s5",
                    _ => "s1"
                };
            themes.Add(new JsonObject
            {
                ["name"] = name, ["id"] = $"sample-{themes.Count + 1}",
                ["appearance"] = dark ? "dark" : "light",
                ["description"] = "Fictional theme for testing.",
                ["swatches"] = new JsonObject
                {
                    ["s1"] = ink, ["s2"] = paper, ["s3"] = accent, ["s4"] = alternate, ["s5"] = surface
                },
                ["roles"] = roles
            });
        }
        Add("Clear Sky", false, "#112B4C", "#F1F7FF", "#2164B4", "#A3C9EF", "#DBE9FA");
        Add("Midnight", true, "#E3EFFF", "#0A1327", "#70ADFF", "#466293", "#1A2B47");
        Add("Orchard", false, "#103929", "#F4FFF0", "#126740", "#96D2A4", "#DFEFDD");
        Add("Evergreen", true, "#E1FFF8", "#0D2B29", "#6CE19B", "#488574", "#203E3C");
        Add("Petal", false, "#39162A", "#FFF2F6", "#AD265D", "#ECA0BE", "#F7DEEA");
        Add("Plum", true, "#F8EBFF", "#25162F", "#E091FA", "#875593", "#432750");
        return new JsonObject { ["themes"] = themes };
    }
}
