// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Microsoft.Win32;
using System;
using System.IO;
using System.Linq;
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
        foreach (var palette in library.Themes.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var row = (FrameworkElement)((DataTemplate)Rows.FindResource("ThemeRow")).LoadContent();
            string owner = library.OwnerName(palette.Id);
            string label = $"{palette.Name}, {palette.Mode} ({palette.Id})";
            row.DataContext = new { palette.Name, Id = $"{palette.Mode} · {palette.Id}", Owner = owner,
                Action = $"Remove {label} from {owner}", ExportAction = $"Export {label}" };
            var export = (Button)row.FindName("ExportMenu");
            export.ContextMenu = ExportChoices(export, palette);
            export.Click += (_, _) => export.ContextMenu.IsOpen = true;
            var request = (Button)row.FindName("Request");
            request.Click += (_, _) =>
            {
                pending = palette;
                Prompt.Text = $"Delete from {owner}? “{palette.Name}” ({palette.Mode}, {palette.Id})" +
                    (palette == library.Selected ? " This will restore System Default." : "");
                Prompt.ToolTip = Prompt.Text;
                Confirm.Visibility = Visibility.Visible;
                Status.Text = "";
                Rows.IsEnabled = Add.IsEnabled = ExportAll.IsEnabled = false;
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
        ExportAll.IsEnabled = Rows.Children.Count > 0;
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
        Add.IsEnabled = Rows.IsEnabled = Dismiss.IsEnabled = ExportAll.IsEnabled = false;
        Status.Text = "Reading themes…";
        try { Populate(await library.ImportAsync(path)); }
        finally { reading = false; }
    }

    private ContextMenu ExportChoices(Button button, AppPalette theme)
    {
        var menu = new ContextMenu { PlacementTarget = button,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        void Choice(string title, PaletteExport kind)
        {
            var item = new MenuItem { Header = title };
            item.Click += (_, _) => Export(kind, theme);
            menu.Items.Add(item);
        }
        Choice("This theme only…", PaletteExport.Single);
        if (library.HasPair(theme.Id))
        {
            Choice("Light and dark together…", PaletteExport.Pair);
            Choice("Light and dark separately…", PaletteExport.Split);
        }
        return menu;
    }

    private void ExportCollection(object sender, RoutedEventArgs e) => Export(PaletteExport.Collection);

    private void Export(PaletteExport kind, AppPalette? theme = null)
    {
        try
        {
            string path;
            if (kind == PaletteExport.Split)
            {
                var dialog = new OpenFolderDialog { Title = "Export light and dark as two new JSON files" };
                if (dialog.ShowDialog(this) != true) return;
                path = dialog.FolderName;
            }
            else
            {
                var dialog = new SaveFileDialog { Title = "Export to a new JSON file",
                    Filter = "JSON files (*.json)|*.json", DefaultExt = ".json", OverwritePrompt = false,
                    FileName = ThemeExports.DefaultFileName(theme?.Name ?? "collection") };
                if (dialog.ShowDialog(this) != true) return;
                path = dialog.FileName;
                if (!string.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Choose a filename ending in .json.");
            }
            library.Export(path, kind, theme?.Id);
            Status.Text = "Export complete.";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or
            ArgumentException or NotSupportedException or System.Text.Json.JsonException)
        {
            Status.Text = ex.Message;
        }
        Status.ToolTip = Status.Text;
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
