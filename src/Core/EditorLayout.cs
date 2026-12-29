// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;

namespace JAMThemeBuilder;

internal static class EditorLayout
{
    // Each column keeps related roles together in the single-screen editor.
    internal static readonly (string Title, string[] Roles)[][] Columns =
    [
        [
            ("Surfaces", ["appBackground", "navigationBackground", "surface", "alternateSurface", "elevatedSurface"]),
            ("Actions", ["primaryAction", "onPrimaryAction", "primaryHover", "onPrimaryHover",
                "primaryPressed", "onPrimaryPressed", "secondaryAction", "onSecondaryAction"])
        ],
        [
            ("Text", ["primaryText", "secondaryText", "navigationText", "disabledText", "linkText", "linkHover"]),
            ("Feedback", ["successBackground", "successForeground", "warningBackground", "warningForeground",
                "errorBackground", "errorForeground", "informationBackground", "informationForeground"])
        ],
        [
            ("Borders & focus", ["decorativeBorder", "controlBorder", "selectedBorder", "focusIndicator", "navigationFocus"]),
            ("Inputs", ["inputBackground", "inputText", "placeholder", "inputBorder"]),
            ("Selection & graphics", ["selectedBackground", "selectedForeground", "modalScrim", "graphicAccent"])
        ]
    ];

    internal static readonly string[] States = ["Normal", "Hover", "Pressed", "Focus", "Disabled"];

    internal static (string Background, string Foreground) ButtonRoles(string state) => state switch
    {
        "Hover" => ("primaryHover", "onPrimaryHover"),
        "Pressed" => ("primaryPressed", "onPrimaryPressed"),
        "Disabled" => ("surface", "disabledText"),
        _ => ("primaryAction", "onPrimaryAction")
    };

    internal static double Contrast(string hexA, string hexB)
    {
        static double Linear(double channel)
        {
            double value = channel / 255;
            return value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);
        }
        static double Luminance(string hex)
        {
            if (!RgbColor.TryParse(hex, out var rgb)) throw new ArgumentException("Expected a color.", nameof(hex));
            return .2126 * Linear(rgb.R) + .7152 * Linear(rgb.G) + .0722 * Linear(rgb.B);
        }
        var a = Luminance(hexA);
        var b = Luminance(hexB);
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
    }
}
