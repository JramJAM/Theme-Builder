// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private readonly ToolbarStatus feedback = new();

    private void InitializeFeedback()
    {
        feedback.Changed += DisplayStatus;
        // Keep the complete live-region text even when only the icon fits.
        Status.SizeChanged += (_, e) => Status.Opacity = e.NewSize.Width < 31 ? 0 : 1;
        Closed += (_, _) => feedback.Dispose();
        Loaded += (_, _) => DisplayStatus(loaded: true);
    }

    private void ArrangeToolbar(object sender, SizeChangedEventArgs e)
    {
        // Only the viewport chooses button density. Status text cannot resize the actions.
        double width = e.NewSize.Width;
        var template = FindResource(width < 840 ? "IconOnly" : width < 1000 ? "LabelOnly" : "IconLabel");
        if (Toolbar.Resources["ActionLabel"] != template) Toolbar.Resources["ActionLabel"] = template;
        CancelTransfer.ContentTemplate = width < 610 ? (DataTemplate)FindResource("IconOnly") : null;
        DockEmpty.ContentTemplate = (DataTemplate)FindResource(width < 1100 ? "IconOnly" : "LabelOnly");
    }

    private void DismissMessage(object sender, RoutedEventArgs e) => feedback.Dismiss();

    private void DisplayStatus() => DisplayStatus(loaded: false);

    private void DisplayStatus(bool loaded)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.InvokeAsync(DisplayStatus);
            return;
        }
        var (kind, text) = feedback.Current;
        bool announce = text.Length > 0 && IsLoaded && (Status.ToolTip as string != text || loaded);
        Status.Text = text.ReplaceLineEndings(" ");
        Status.ToolTip = Feedback.ToolTip = text.Length == 0 ? null : text;
        AutomationProperties.SetName(Status, text);
        DismissStatus.Visibility = VisibleWhen(feedback.CanDismiss);
        StatusIcon.Text = kind switch
        {
            StatusKind.Success => "\uE73E",
            StatusKind.Warning => "\uE7BA",
            StatusKind.Error => "\uEA39",
            StatusKind.Neutral => "\uE946",
            _ => ""
        };
        StatusIcon.Visibility = VisibleWhen(StatusIcon.Text.Length > 0);
        UnsavedDot.Visibility = VisibleWhen(kind == StatusKind.Unsaved);
        var color = kind switch
        {
            StatusKind.Error => IsDark ? "#FF99A4" : "#B10E29",
            StatusKind.Success => IsDark ? "#75D99E" : "#0C713C",
            StatusKind.Warning or StatusKind.Unsaved => IsDark ? "#FFCB69" : "#895000",
            _ => null
        };
        var brush = SystemParameters.HighContrast ? SystemColors.WindowTextBrush
            : color != null ? BrushFor(color) : (Brush)FindResource("TextFillColorPrimaryBrush");
        string? severity = kind switch
        {
            StatusKind.Error => "error",
            StatusKind.Warning => "warning",
            StatusKind.Success => "success",
            StatusKind.Neutral => "information",
            _ => null
        };
        Feedback.Background = Brushes.Transparent;
        if (severity != null && colorsInUse != null && !SystemParameters.HighContrast)
        {
            Feedback.Background = (Brush)colorsInUse[severity + "Background"];
            brush = (Brush)colorsInUse[severity + "Foreground"];
        }
        UnsavedDot.Fill = StatusIcon.Foreground = brush;
        Status.Foreground = kind == StatusKind.Unsaved && !SystemParameters.HighContrast
            ? (Brush)FindResource("TextFillColorPrimaryBrush") : brush;

        bool busy = kind == StatusKind.Busy;
        Spinner.Visibility = VisibleWhen(busy);
        var rotation = (RotateTransform)Spinner.RenderTransform;
        if (rotation.HasAnimatedProperties != busy)
            rotation.BeginAnimation(RotateTransform.AngleProperty, busy
                ? new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(900)) { RepeatBehavior = RepeatBehavior.Forever }
                : null);

        if (announce && AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
            UIElementAutomationPeer.CreatePeerForElement(Status)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
