// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private void OpenPalettes(object sender, RoutedEventArgs e)
    {
        ShowOwned(new PalettePicker(this));
        PaletteButton.Focus();
    }

    private void ShowOwned(Window dialog) => ShowOwned(this, dialog, DialogScrim);

    internal void ShowOwned(Window owner, Window dialog, Border overlay)
    {
        dialog.Owner = owner;
        if (dialog is PalettePicker or PaletteManager && !owner.ShowActivated && !owner.ShowInTaskbar &&
            owner.WindowStartupLocation == WindowStartupLocation.Manual)
        {
            dialog.ShowActivated = false;
            dialog.WindowStartupLocation = WindowStartupLocation.Manual;
            dialog.Left = owner.Left;
            dialog.Top = owner.Top;
        }
        void Dim()
        {
            if (AppliedPalette is not { } palette) { overlay.Background = null; return; }
            overlay.Background = BrushFor(palette.Color("modalScrim"));
            overlay.Opacity = palette.ScrimOpacity;
        }
        Dim();
        Palettes.Changed += Dim;
        void Contrast(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SystemParameters.HighContrast)) Dispatcher.InvokeAsync(Dim);
        }
        SystemParameters.StaticPropertyChanged += Contrast;
        try { dialog.ShowDialog(); }
        finally
        {
            SystemParameters.StaticPropertyChanged -= Contrast;
            Palettes.Changed -= Dim;
            overlay.Background = null;
        }
    }
}

public partial class PalettePicker : Window
{
    private readonly MainWindow editor;
    private PaletteLibrary Library => editor.Palettes;
    private bool compact;

    internal PalettePicker(MainWindow editor)
    {
        this.editor = editor;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        compact = Library.Themes.Count == 0;
        if (compact) { Width = 640; Height = 310; }
        Viewport.ScrollChanged += (_, e) => { if (e.ViewportWidthChange != 0) Reflow(); };
        Populate();
        Loaded += (_, _) =>
        {
            Library.Changed += Refresh;
            SystemParameters.StaticPropertyChanged += OnSystemChange;
            Refresh();
            Reflow();
            var item = Choices.Children.Cast<RadioButton>().FirstOrDefault(b => b.IsChecked == true)
                ?? (RadioButton)Choices.Children[0];
            item.Focus();
            item.BringIntoView();
        };
        Closed += (_, _) =>
        {
            Library.Changed -= Refresh;
            SystemParameters.StaticPropertyChanged -= OnSystemChange;
        };
    }

    private void OnSystemChange(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SystemParameters.HighContrast)) Dispatcher.InvokeAsync(Refresh);
    }

    private void Populate()
    {
        Choices.Children.Clear();
        Choices.ColumnDefinitions.Clear();
        Add(null);
        foreach (var palette in Library.Themes) Add(palette);
        Reflow();
        Refresh();
    }

    private void Add(AppPalette? palette)
    {
        string name = palette?.Name ?? "System Default";
        string description = palette?.Description ?? "";
        string mode = palette?.Dark == true ? "Dark" : "Light";
        var option = new RadioButton
        {
            Style = (Style)FindResource("Choice"), GroupName = "Palettes", Tag = palette, TabIndex = 0,
            DataContext = new { Name = name, Description = description, Mode = mode,
                DetailVisibility = description.Length == 0 ? Visibility.Collapsed : Visibility.Visible }
        };
        AutomationProperties.SetName(option, palette == null ? name : $"{name}, {mode}");
        AutomationProperties.SetHelpText(option, palette == null ? "Follow Windows colors and appearance." : description);
        if (palette != null)
        {
            var content = new StackPanel { IsHitTestVisible = false };
            var sample = (FrameworkElement)((DataTemplate)FindResource("Sample")).LoadContent();
            foreach (string role in ThemeFile.Roles)
                sample.Resources[role] = ColorBrush(palette.Color(role));
            var cover = new AlbumCover();
            cover.Update(palette.Swatch, palette.Color);
            ((Border)sample.FindName("Landscape")).Child = cover;
            content.Children.Add(sample);
            var swatches = new UniformGrid { Rows = 1, Height = 15, Margin = new Thickness(-1, 9, -1, 6) };
            foreach (string key in ThemeFile.Swatches)
            {
                var chip = new Border { Margin = new Thickness(1, 0, 1, 0), CornerRadius = new CornerRadius(3),
                    BorderThickness = new Thickness(1), Background = ColorBrush(palette.Swatch(key)) };
                chip.SetResourceReference(Border.BorderBrushProperty, "ControlStrokeColorDefaultBrush");
                swatches.Children.Add(chip);
            }
            content.Children.Add(swatches);
            option.Content = content;
        }
        option.Click += (_, _) => Select(option);
        Choices.Children.Add(option);
    }

    private static SolidColorBrush ColorBrush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    private void Select(RadioButton button)
    {
        if (button.Tag is AppPalette palette) Library.Select(palette.Id);
        else Library.Switch(AppAppearance.System);
        // A light/dark change rebuilds the Fluent scroll viewer template.
        // Restore keyboard focus to the same card after it is attached again.
        UpdateLayout();
        button.Focus();
        button.BringIntoView();
    }

    private void Refresh()
    {
        foreach (RadioButton item in Choices.Children)
            item.IsChecked = Library.Mode == AppAppearance.System && (item.Tag as AppPalette)?.Id == Library.Selected?.Id;
        Hint.Text = SystemParameters.HighContrast ? "Windows contrast is active. Your choice will apply when it ends."
            : Library.Themes.Count == 0 ? "Use Add/remove themes to import a JSON theme or collection."
            : Library.Mode != AppAppearance.System ? "Choose System Default to follow Windows."
            : "Choose a theme to apply it immediately.";
        Selection.Text = Library.CurrentName + " selected.";
        Selection.ToolTip = Selection.Text;
        Warning.Text = Library.Warning ?? "";
        Warning.Visibility = Library.Warning == null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Reflow()
    {
        bool narrow = Viewport.ViewportWidth < 470;
        DockPanel.SetDock(Actions, narrow ? Dock.Bottom : Dock.Right);
        int columns = Math.Clamp((int)(Viewport.ViewportWidth / 300), 1, 3);
        if (columns == Choices.ColumnDefinitions.Count) return;
        Choices.ColumnDefinitions.Clear();
        Choices.RowDefinitions.Clear();
        for (int i = 0; i < columns; i++) Choices.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumnSpan(Choices.Children[0], columns);
        Choices.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int i = 1; i < Choices.Children.Count; i++)
        {
            int col = (i - 1) % columns;
            if (col == 0) Choices.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(Choices.Children[i], col);
            Grid.SetRow(Choices.Children[i], 1 + (i - 1) / columns);
        }
        if (Keyboard.FocusedElement is RadioButton item && Choices.Children.Contains(item))
            Dispatcher.InvokeAsync(() =>
            {
                if (item.IsKeyboardFocused) item.BringIntoView();
            }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ManageThemes(object sender, RoutedEventArgs e)
    {
        var before = Library.Themes;
        editor.ShowOwned(this, new PaletteManager(Library), Scrim);
        if (before != Library.Themes) Populate();
        if (compact && Library.Themes.Count > 0)
        {
            compact = false;
            var area = SystemParameters.WorkArea;
            double width = Math.Min(area.Width, 1056), height = Math.Min(area.Height, 730);
            Left = Math.Clamp(Left + (ActualWidth - width) / 2, area.Left, area.Right - width);
            Top = Math.Clamp(Top + (ActualHeight - height) / 2, area.Top, area.Bottom - height);
            Width = width;
            Height = height;
        }
        Manage.Focus();
    }

    private void Navigate(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(); return; }
        if (e.OriginalSource is not RadioButton current) return;
        int index = Choices.Children.IndexOf(current);
        int columns = Choices.ColumnDefinitions.Count;
        int last = Choices.Children.Count - 1;
        switch (e.Key)
        {
            case Key.Home: index = 0; break;
            case Key.End: index = last; break;
            case Key.Left: index--; break;
            case Key.Right: index++; break;
            case Key.Up: index = Math.Max(0, index - columns); break;
            case Key.Down:
                if (index == 0) index = 1;
                else if (Grid.GetRow(current) < Choices.RowDefinitions.Count - 1) index = Math.Min(last, index + columns);
                break;
            case Key.Enter: break;
            default: return;
        }
        e.Handled = true;
        if (index < 0 || index > last) return;
        var next = (RadioButton)Choices.Children[index];
        next.Focus();
        next.BringIntoView();
        Select(next);
    }

    private void Dismiss(object sender, RoutedEventArgs e) => Close();
}
