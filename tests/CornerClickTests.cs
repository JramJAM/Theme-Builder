// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;

namespace JAMThemeBuilder;

internal static class CornerClickTests
{
    internal static void Run()
    {
        static void Check(bool ok)
        {
            if (!ok) throw new Exception("Unexpected corner click or license content.");
        }

        Check(LicenseDocument.Text == File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LICENSE")));
        var click = new CornerClick(4, 5);
        Check(click.Press(6, 6, true) && click.Release(6.5, 6, true));
        Check(!click.Release(6, 6, true));
        Check(CornerClick.Contains(2, 2) && CornerClick.Contains(9.99, 9.99));
        foreach (var (x, y) in new[] { (1.99, 6d), (6, 1.99), (10, 6), (6, 10) })
        {
            Check(!click.Press(x, y, true) && !click.Release(6, 6, true));
            Check(click.Press(6, 6, true) && !click.Release(x, y, true));
            Check(click.Press(6, 6, true));
            click.Move(x, y, true);
            click.Move(6, 6, true);
            Check(!click.Release(6, 6, true));
        }
        Check(!click.Press(6, 6, false) && !click.Release(6, 6, true));
        Check(click.Press(6, 6, true) && !click.Release(6, 6, false));
        Check(click.Press(6, 6, true));
        click.Move(6, 6, false);
        Check(!click.Release(6, 6, true));
        Check(click.Press(2, 2, true) && !click.Release(6, 2, true));
        Check(click.Press(2, 2, true));
        click.Move(2, 7, true);
        Check(!click.Release(2, 2, true));
        Check(click.Press(6, 6, true) && !click.Press(6, 6, true));
        Check(click.Press(6, 6, true));
        click.Cancel();
        Check(!click.Release(6, 6, true));
    }
}
