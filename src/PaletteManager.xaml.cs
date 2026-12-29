// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Microsoft.Win32;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace JAMThemeBuilder;

public partial class PaletteManager : Window
{
    private readonly PaletteLibrary library;
    private AppPalette? pending;
    private bool reading;

    internal PaletteManager(PaletteLibrary library)
    {
        this.library = library;
        InitializeComponent();
        MaxWidth = SystemParameters.WorkArea.Width;
        MaxHeight = SystemParameters.WorkArea.Height;
        Closing += (_, e) => e.Cancel = reading;
        Loaded += (_, _) => Add.Focus();
        Populate(library.Warning);
    }

    private void Populate(string? message)
    {
        Rows.Children.Clear();
        foreach (var palette in library.Themes)
        {
            var row = (FrameworkElement)((DataTemplate)Rows.FindResource("ThemeRow")).LoadContent();
            row.DataContext = new { palette.Name, Id = $"{palette.Mode} · {palette.Id}",
                Action = $"Remove {palette.Name}, {palette.Mode} ({palette.Id})" };
            var request = (Button)row.FindName("Request");
            request.Click += (_, _) =>
            {
                pending = palette;
                Prompt.Text = $"Remove “{palette.Name}” ({palette.Mode}) from your color themes?" +
                    (palette == library.Selected ? " This will restore System Default." : "");
                Prompt.ToolTip = Prompt.Text;
                Confirm.Visibility = Visibility.Visible;
                Status.Text = "";
                Rows.IsEnabled = Add.IsEnabled = false;
                Cancel.Focus();
            };
            Rows.Children.Add(row);
        }
        Reset(message);
    }

    private void Reset(string? message)
    {
        pending = null;
        Confirm.Visibility = Visibility.Collapsed;
        Rows.IsEnabled = Add.IsEnabled = Dismiss.IsEnabled = true;
        Status.Text = message ?? (Rows.Children.Count == 0 ? "No themes added yet." : "");
        Status.ToolTip = Status.Text;
        if (IsLoaded) Add.Focus();
    }

    private async void Choose(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Add themes", Filter = "JSON files (*.json)|*.json" };
        if (dialog.ShowDialog(this) == true) await Import(dialog.FileName);
    }

    internal async Task Import(string path)
    {
        if (reading || pending != null) return;
        reading = true;
        Add.IsEnabled = Rows.IsEnabled = Dismiss.IsEnabled = false;
        Status.Text = "Reading themes…";
        try { Populate(await library.ImportAsync(path)); }
        finally { reading = false; }
    }

    private void RemoveTheme(object sender, RoutedEventArgs e)
    {
        if (pending != null) Populate(library.Remove(pending.Id));
    }

    private void CancelRemoval(object sender, RoutedEventArgs e) => Reset(null);
    private void DismissManager(object sender, RoutedEventArgs e) => Close();

    private void Escape(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        if (pending != null) Reset(null);
        else Close();
    }
}
