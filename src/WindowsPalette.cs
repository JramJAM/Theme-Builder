// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Windows;
using System.Windows.Media;

namespace JAMThemeBuilder;

internal sealed partial class CollectionSession
{
    private static (string Text, string Background, string Accent, string AccentText, string Control, bool Dark) SystemPalette()
    {
        static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        static Color Resource(string key, Color fallback) =>
            !SystemParameters.HighContrast && Application.Current?.TryFindResource(key) is SolidColorBrush brush
                ? brush.Color : fallback;
        var background = Resource("ApplicationBackgroundBrush", SystemColors.WindowColor);
        var text = Resource("TextFillColorPrimaryBrush", SystemColors.WindowTextColor);
        var accent = Resource("AccentFillColorDefaultBrush", SystemColors.HighlightColor);
        var accentText = Resource("TextOnAccentFillColorPrimaryBrush", SystemColors.HighlightTextColor);
        var control = Resource("SolidBackgroundFillColorSecondaryBrush", SystemColors.ControlColor);
        return (Hex(text), Hex(background), Hex(accent), Hex(accentText), Hex(control),
            299 * background.R + 587 * background.G + 114 * background.B < 128000);
    }
}
