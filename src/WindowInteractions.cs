// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Windows;
using System.Windows.Input;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private readonly CornerClick corner = new(SystemParameters.MinimumHorizontalDragDistance,
        SystemParameters.MinimumVerticalDragDistance);
    private LicenseWindow? license;

    private void WatchCorner()
    {
        PreviewMouseDown += CornerDown;
        PreviewMouseMove += CornerMove;
        PreviewMouseUp += CornerUp;
        PreviewMouseWheel += CancelCorner;
        PreviewKeyDown += CancelCorner;
        PreviewKeyUp += CancelCorner;
        LostKeyboardFocus += CancelCorner;
        LostMouseCapture += CancelCorner;
        MouseLeave += CancelCorner;
        Deactivated += CancelCorner;
        CanvasScroll.ScrollChanged += CancelCorner;
    }

    // Hit-test the original content, even during capture. A small window may have
    // scrolled a control into what would otherwise be blank toolbar padding.
    internal bool IsBlankCorner(Point p) => CornerClick.Contains(p.X, p.Y)
        && CanvasScroll.InputHitTest(p) == CanvasScroll.Content;

    private static bool ShiftOnly(MouseEventArgs e) => e.StylusDevice == null
        && Keyboard.Modifiers == ModifierKeys.Shift
        && !Keyboard.IsKeyDown(Key.LWin) && !Keyboard.IsKeyDown(Key.RWin)
        && e.RightButton == MouseButtonState.Released && e.MiddleButton == MouseButtonState.Released
        && e.XButton1 == MouseButtonState.Released && e.XButton2 == MouseButtonState.Released;

    private void CornerDown(object sender, MouseButtonEventArgs e)
    {
        if (corner.Pending)
        {
            CancelCorner(sender, e);
            return;
        }
        if (license != null || e.ChangedButton != MouseButton.Left || Mouse.Captured != null || !ShiftOnly(e))
            return;
        var p = e.GetPosition(CanvasScroll);
        if (!corner.Press(p.X, p.Y, IsBlankCorner(p))) return;
        if (!CaptureMouse()) corner.Cancel();
        e.Handled = corner.Pending;
    }

    private void CornerMove(object sender, MouseEventArgs e)
    {
        if (!corner.Pending) return;
        var p = e.GetPosition(CanvasScroll);
        corner.Move(p.X, p.Y, IsMouseCaptured && ShiftOnly(e) && e.LeftButton == MouseButtonState.Pressed);
        if (!corner.Pending && IsMouseCaptured) ReleaseMouseCapture();
    }

    private void CornerUp(object sender, MouseButtonEventArgs e)
    {
        if (!corner.Pending) return;
        var p = e.GetPosition(CanvasScroll);
        bool open = corner.Release(p.X, p.Y, IsMouseCaptured && e.ChangedButton == MouseButton.Left
            && ShiftOnly(e) && IsBlankCorner(p));
        if (IsMouseCaptured) ReleaseMouseCapture();
        e.Handled = true;
        if (open) ShowLicense();
    }

    private void CancelCorner(object? sender, EventArgs e)
    {
        if (!corner.Pending) return;
        corner.Cancel();
        if (IsMouseCaptured) ReleaseMouseCapture();
    }

    internal void ShowLicense()
    {
        if (license != null) return;
        license = new LicenseWindow { Owner = this };
        try { license.ShowDialog(); }
        finally { license = null; }
    }
}
