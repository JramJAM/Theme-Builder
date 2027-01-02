// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Windows;
using System.Windows.Controls;

namespace JAMThemeBuilder;

// Measure the actual button sizes so the state group moves below the switch
// before the labels overlap, including when the floating preview is scaled.
public partial class PreviewHeader : Panel
{
    private const double Gap = 6;
    public PreviewHeader() => InitializeComponent();

    protected override Size MeasureOverride(Size available)
    {
        var limit = new Size(available.Width, double.PositiveInfinity);
        foreach (UIElement item in Children) item.Measure(limit);
        var left = Children[0].DesiredSize;
        var right = Children[1].DesiredSize;
        return left.Width + Gap + right.Width <= limit.Width
            ? new Size(left.Width + Gap + right.Width, Math.Max(left.Height, right.Height))
            : new Size(Math.Max(left.Width, right.Width), left.Height + Gap + right.Height);
    }

    protected override Size ArrangeOverride(Size size)
    {
        var left = Children[0].DesiredSize;
        var right = Children[1].DesiredSize;
        bool wrap = left.Width + Gap + right.Width > size.Width;
        Children[0].Arrange(new Rect(new Point(0, wrap ? 0 : (size.Height - left.Height) / 2), left));
        Children[1].Arrange(new Rect(new Point(wrap ? 0 : size.Width - right.Width,
            wrap ? left.Height + Gap : (size.Height - right.Height) / 2), right));
        return size;
    }
}
