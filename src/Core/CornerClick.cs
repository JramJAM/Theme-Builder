// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;

namespace JAMThemeBuilder;

internal static class LicenseDocument
{
    internal static string Text { get; } = Read();

    private static string Read()
    {
        using var reader = new StreamReader(typeof(LicenseDocument).Assembly.GetManifestResourceStream("LICENSE")!);
        return reader.ReadToEnd();
    }
}

// Positions and the platform's drag thresholds are in logical client coordinates.
internal sealed class CornerClick(double dragX, double dragY)
{
    private double startX, startY;
    internal bool Pending { get; private set; }

    internal static bool Contains(double x, double y) => x is >= 2 and < 10 && y is >= 2 and < 10;

    internal bool Press(double x, double y, bool eligible)
    {
        Pending = !Pending && eligible && Contains(x, y);
        startX = x;
        startY = y;
        return Pending;
    }

    internal void Move(double x, double y, bool eligible)
    {
        if (!eligible || !Contains(x, y) || Math.Abs(x - startX) >= dragX || Math.Abs(y - startY) >= dragY)
            Cancel();
    }

    internal bool Release(double x, double y, bool eligible)
    {
        Move(x, y, eligible);
        bool activate = Pending;
        Cancel();
        return activate;
    }

    internal void Cancel() => Pending = false;
}
