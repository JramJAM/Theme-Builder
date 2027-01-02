// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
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
    private readonly PreviewHeader toolbar = new();
    private readonly WorkstationPreview activePane = new(false);
    private readonly WorkstationPreview referencePane = new(true) { Visibility = Visibility.Collapsed };
    private readonly Grid panes = new() { MinWidth = 320 };
    private readonly ScrollViewer gallery = new()
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
        Focusable = false, Padding = new Thickness(0)
    };

    internal ThemePreview Preview => activePane.Sample;
    internal ThemePreview ReferencePreview => referencePane.Sample;
    internal Button EditReference => referencePane.Edit;
    internal ToggleButton CompareToggle => toolbar.CompareToggle;
    internal List<TextBlock> Readings => activePane.Readings;
    internal readonly Dictionary<string, ToggleButton> StateButtons = new();
    internal bool Comparing { get; private set; }

    private void InitializeWindows()
    {
        settings = recent.LoadWindows();
        mainPlacement = new WindowPlacement(this, settings.Main);
        Closed += (_, _) => mainPlacement.Dispose();
        PreviewBar.Child = toolbar;
        GalleryHost.Child = gallery;
        gallery.Content = panes;
        panes.ColumnDefinitions.Add(new ColumnDefinition());
        panes.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
        panes.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
        panes.Children.Add(activePane);
        panes.Children.Add(referencePane);
        CompareToggle.Click += (_, _) => ToggleComparison();
        EditReference.Click += (_, _) => SelectReference();
        // Leave the native button to handle its own click and keyboard input.
        referencePane.MouseLeftButtonUp += (_, e) =>
        {
            if (EditReference.IsMouseOver) return;
            e.Handled = true;
            SelectReference();
        };

        foreach (var state in EditorLayout.States)
        {
            var button = StateButtons[state] = new ToggleButton
            {
                Content = state, IsChecked = state == "Normal", MinHeight = 26, MinWidth = 0, FontSize = 12,
                Padding = new Thickness(8, 2, 8, 2), FontWeight = FontWeights.SemiBold,
                ToolTip = $"Show the Save button in its {state.ToLowerInvariant()} state"
            };
            AutomationProperties.SetName(button, $"Preview Save button, {state}");
            toolbar.States.Children.Add(button);
            button.Click += (_, _) =>
            {
                foreach (var choice in StateButtons.Values) choice.IsChecked = choice == button;
                Preview.SetState(state);
                ReferencePreview.SetState(state);
            };
        }
    }

    private void SelectReference()
    {
        if (!Comparing || !CanCompare) return;
        SwitchVariant();
        if (Comparing) activePane.BringIntoView();
    }

    internal void ToggleComparison()
    {
        CompareToggle.IsChecked = !Comparing && CanCompare;
        RefreshComparison();
        if (Comparing) activePane.BringIntoView();
    }

    private void RefreshSwatchLabels()
    {
        if (!Comparing) return;
        activePane.ShowSelected(selectedColor);
        referencePane.ShowSelected(selectedColor);
    }

    private void RefreshComparison()
    {
        bool available = draft != null && CanCompare;
        CompareToggle.IsEnabled = available;
        string help = available ? "Show both themes. Select the reference to edit it without losing your draft."
            : "Link a light and dark theme in Details and apply the change to compare them.";
        CompareToggle.ToolTip = help;
        AutomationProperties.SetHelpText(CompareToggle, help);
        if (!available) CompareToggle.IsChecked = false;
        bool compare = CompareToggle.IsChecked == true;
        OtherDraft.Visibility = VisibleWhen(!compare && available && PartnerPending);
        if (OtherDraft.Visibility == Visibility.Visible) OtherDraft.Content = $"Resume {PartnerDraft!["appearance"]} draft";
        if (Comparing != compare)
        {
            Comparing = compare;
            panes.MinWidth = compare ? 560 : 320;
            panes.ColumnDefinitions[1].Width = new GridLength(compare ? 14 : 0);
            panes.ColumnDefinitions[2].Width = new GridLength(compare ? 1 : 0, GridUnitType.Star);
            referencePane.Visibility = VisibleWhen(compare);
            activePane.SetComparison(compare);
            referencePane.SetComparison(compare);
        }
        if (draft == null) return;
        // Light stays on the left. Only the editor's active draft can receive edits.
        bool dark = compare && draft["appearance"] == "dark";
        Grid.SetColumn(activePane, dark ? 2 : 0);
        Grid.SetColumn(referencePane, dark ? 0 : 2);
        activePane.Display(draft, compare && ActivePending, selectedColor);
        if (compare && PartnerDraft is { } other)
            referencePane.Display(other, PartnerPending, selectedColor);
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
        GalleryHost.Child = PreviewBar.Child = null;
        window.Gallery.Child = gallery;
        window.Header.Child = toolbar;
        window.Closing += (_, _) => settings = settings with { Preview = galleryPlacement.Capture() };
        window.Closed += (_, _) =>
        {
            galleryPlacement.Dispose();
            Floating = null;
            if (shuttingDown) return;
            window.Gallery.Child = window.Header.Child = null;
            GalleryHost.Child = gallery;
            PreviewBar.Child = toolbar;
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
