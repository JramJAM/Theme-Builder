// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private WindowSettings settings = new();
    private WindowPlacement mainPlacement = null!;
    private bool shuttingDown;
    internal PreviewWindow? Floating { get; private set; }
    private bool Detached => Floating != null;
    private readonly WrapPanel states = new();
    private readonly WrapPanel readout = new();
    internal readonly List<TextBlock> Readings = new();
    internal readonly Dictionary<string, ToggleButton> StateButtons = new();

    private void InitializeWindows()
    {
        settings = recent.LoadWindows();
        mainPlacement = new WindowPlacement(this, settings.Main);
        Closed += (_, _) => mainPlacement.Dispose();
        StateHost.Child = states;
        ContrastHost.Child = readout;
        foreach (var state in EditorLayout.States)
        {
            var button = StateButtons[state] = new ToggleButton
            {
                Content = state, IsChecked = state == "Normal", MinHeight = 26, FontSize = 12,
                ToolTip = $"Show the Save button in its {state.ToLowerInvariant()} state"
            };
            states.Children.Add(button);
            button.Click += (_, _) =>
            {
                foreach (var choice in StateButtons.Values) choice.IsChecked = choice == button;
                Preview.SetState(state);
            };
        }
        readout.Children.Add(new TextBlock { Text = "Contrast", FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center });
        foreach (var name in new[] { "Body text", "Save label", "Selection" })
        {
            var pair = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            pair.Children.Add(new TextBlock { Text = name, FontSize = 12, Margin = new Thickness(0, 0, 4, 0) });
            var value = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold };
            pair.Children.Add(value);
            readout.Children.Add(pair);
            Readings.Add(value);
        }
        Preview.StateChanged += UpdateContrast;
    }

    private void UpdateContrast(string state)
    {
        if (draft == null) return;
        var (bg, fg) = EditorLayout.ButtonRoles(state);
        void Show(int i, string label, string foreground, string background)
        {
            double ratio = EditorLayout.Contrast(draft.RoleHex(foreground), draft.RoleHex(background));
            var value = Readings[i];
            value.Text = $"{ratio:F1}:1 {(ratio >= 4.5 ? "✓" : "⚠")}";
            string detail = $"{ThemeFields.Words(foreground)} on {ThemeFields.Words(background)}" +
                (ratio >= 4.5 ? " · At least 4.5 to 1" : " · Below 4.5 to 1");
            ((StackPanel)value.Parent).ToolTip = detail;
            AutomationProperties.SetName(value, $"{label} {ratio:F1} to 1. {detail}");
        }
        Show(0, "Body text", "primaryText", "appBackground");
        Show(1, "Save label", fg, bg);
        Show(2, "Selection", "selectedForeground", "selectedBackground");
    }

    private void UpdatePreviewWindow()
    {
        bool active = Workspace.Visibility == Visibility.Visible;
        DockEmpty.Visibility = VisibleWhen(Detached && !active);
        Floating?.Display(active ? draft : null);
    }

    internal void PopOut(object sender, RoutedEventArgs e)
    {
        if (Floating != null)
        {
            if (Floating.WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(Floating);
            Floating.Activate();
            return;
        }
        var window = Floating = new PreviewWindow { ShowActivated = ShowActivated, ShowInTaskbar = ShowInTaskbar };
        if (!ShowActivated && !ShowInTaskbar && WindowStartupLocation == WindowStartupLocation.Manual)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = Left;
            window.Top = Top;
        }
        var galleryPlacement = new WindowPlacement(window, settings.Preview);
        GalleryHost.Child = StateHost.Child = ContrastHost.Child = null;
        window.Gallery.Child = Preview;
        window.States.Child = states;
        window.Readout.Child = readout;
        window.Closing += (_, _) => settings = settings with { Preview = galleryPlacement.Capture() };
        window.Closed += (_, _) =>
        {
            galleryPlacement.Dispose();
            Floating = null;
            if (shuttingDown) return;
            window.Gallery.Child = window.States.Child = window.Readout.Child = null;
            GalleryHost.Child = Preview;
            StateHost.Child = states;
            ContrastHost.Child = readout;
            ArrangeEditor();
            UpdatePreviewWindow();
            if (ShowActivated && IsVisible) Activate();
            PopButton.Focus();
        };
        UpdatePreviewWindow();
        ArrangeEditor();
        window.Show();
    }

    private void DockPreview(object sender, RoutedEventArgs e) => Floating?.Close();

    private void SaveAndCloseWindows()
    {
        shuttingDown = true;
        settings = settings with { Detached = Detached, Main = mainPlacement.Capture() };
        Floating?.Close();
        recent.SaveWindows(settings);
    }
}
