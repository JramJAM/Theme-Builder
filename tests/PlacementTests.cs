// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Windows;
using static JAMThemeBuilder.WindowPlacement;

namespace JAMThemeBuilder;

internal static class PlacementTests
{
    internal static void Run()
    {
        static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        var main = new Display(1, "main", new(0, 48, 1920, 1032), true);
        var left = new Display(2, "left", new(-2520, -320, 2520, 1440), false);
        var moved = left with { Handle = 3, Work = new(1920, 0, 3840, 2080) };
        Check(SelectDisplay([main, moved], left.Id) == moved, "Monitor selection depended on position or handle");
        Check(SelectDisplay([left, main], "unplugged") == main, "Disconnected monitor did not fall back to primary");
        Check(SelectDisplay([left], main.Id) == left && SelectDisplay([], main.Id) == null,
            "Transient display configuration");

        var minimum = new Size(480, 320);
        var rect = new Int32Rect(-2400, -260, 1500, 900);
        var saved = Relative(left, rect, 1.5);
        Check(saved == new WindowBounds(80, 40, 1000, 600, "left", false), "Work area or DPI offset");
        Check(Fit(saved, left.Work, 1.5, minimum) == rect, "Negative screen coordinates failed to round-trip");
        Check(Fit(saved, moved.Work, 2, minimum) == new Int32Rect(2080, 80, 2000, 1200),
            "Restoring on a rearranged monitor with new DPI");
        Check(Fit(saved with { Maximized = true }, main.Work, 1, minimum) == new Int32Rect(80, 88, 1000, 600),
            "Maximized window lost its normal bounds or taskbar offset");
        Check(Fit(saved with { X = 10000, Y = -50, Width = 1, Height = 1 }, main.Work, 1.25, minimum)
            == new Int32Rect(1320, 48, 600, 400), "Minimum dimensions or work area clamping");
        var small = new Int32Rect(1800, 10, 720, 450);
        Check(Fit(saved, small, 2, minimum) == small, "Minimum dimensions exceeded the available work area");
        var fractional = new Int32Rect(-2301, -127, 1283, 777);
        Check(Fit(Relative(left, fractional, 1.75), left.Work, 1.75, minimum) == fractional,
            "Fractional DPI introduces drift between launches");
    }
}
