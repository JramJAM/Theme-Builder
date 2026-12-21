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
        return (Hex(SystemColors.WindowTextColor), Hex(SystemColors.WindowColor),
            Hex(SystemColors.HighlightColor), Hex(SystemColors.HighlightTextColor),
            Hex(SystemColors.ControlColor), SystemColors.WindowColor.R < 128);
    }
}
