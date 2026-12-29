// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace JAMThemeBuilder;

// The same readings and state controls move between the two windows. The docked
// header also has a caption, immediately after the readings. Measure the actual
// fonts and buttons so the controls can wrap before any values get clipped.
public sealed class PreviewHeader : Panel
{
    private const double LineGap = 5;
    private readonly Rect[] positions = new Rect[4];

    protected override Size MeasureOverride(Size available)
    {
        double width = double.IsInfinity(available.Width) ? 1024 : available.Width;
        var contrast = (Border)Children[0];
        var caption = Children.Count == 4 ? Children[1] : null;
        var states = Children[Children.Count - 2];
        var action = Children[Children.Count - 1];
        var limit = new Size(width, double.PositiveInfinity);
        caption?.Measure(limit);
        action.Measure(limit);
        double actionLeft = width - action.DesiredSize.Width;
        bool compact = width < (caption == null ? 390 : 730);
        // Leave room for device-pixel rounding at compact display scales.
        double gap = compact ? 8 : 10;
        if (states is Border { Child: WrapPanel buttons })
            foreach (ButtonBase button in buttons.Children)
                button.Padding = compact ? new Thickness(3, 2, 3, 2) : new Thickness(7, 2, 7, 2);
        states.Measure(new Size(Math.Max(0, actionLeft - gap), limit.Height));
        double statesLeft = actionLeft - states.DesiredSize.Width - gap;
        double captionWidth = caption?.DesiredSize.Width ?? 0;
        double space = statesLeft - gap - (caption == null ? 0 : captionWidth + gap);
        if (contrast.Child is WrapPanel readings)
        {
            // Stack each label above its ratio as a unit at compact widths.
            var orientation = space >= 405 ? Orientation.Horizontal : Orientation.Vertical;
            foreach (var item in readings.Children)
            {
                if (item is not StackPanel pair) continue;
                pair.Orientation = orientation;
                pair.Margin = new Thickness(compact ? 6 : 12, 0, 0, 0);
            }
        }
        contrast.Measure(limit);
        double leftHeight = contrast.DesiredSize.Height;
        double captionLeft = contrast.DesiredSize.Width + gap;
        bool wrapCaption = caption != null && captionLeft + captionWidth > width;
        if (wrapCaption) leftHeight += LineGap + caption!.DesiredSize.Height;
        else leftHeight = Math.Max(leftHeight, caption?.DesiredSize.Height ?? 0);
        double rightHeight = Math.Max(states.DesiredSize.Height, action.DesiredSize.Height);
        bool twoLines = contrast.Visibility != Visibility.Collapsed && contrast.DesiredSize.Width > space;
        double height = twoLines ? leftHeight + LineGap + rightHeight : Math.Max(leftHeight, rightHeight);

        void Place(int index, double x, double center)
        {
            var size = Children[index].DesiredSize;
            positions[index] = new Rect(x, (int)Math.Round(center - size.Height / 2), size.Width, size.Height);
        }
        double leftCenter = (twoLines ? leftHeight : height) / 2;
        Place(0, 0, wrapCaption ? contrast.DesiredSize.Height / 2 : leftCenter);
        if (caption != null) Place(1, wrapCaption ? 0 : captionLeft,
            wrapCaption ? leftHeight - caption.DesiredSize.Height / 2 : leftCenter);
        double rightCenter = twoLines ? height - rightHeight / 2 : height / 2;
        Place(Children.Count - 2, statesLeft, rightCenter);
        Place(Children.Count - 1, actionLeft, rightCenter);
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        for (int i = 0; i < Children.Count; i++) Children[i].Arrange(positions[i]);
        return finalSize;
    }
}
