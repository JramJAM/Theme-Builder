// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Microsoft.Win32;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private CancellationTokenSource? transfer;

    private void StopTransfer(object sender, RoutedEventArgs e) => CancelPendingTransfer();

    private void CancelPendingTransfer()
    {
        if (transfer == null || !CancelTransfer.IsEnabled) return;
        transfer.Cancel();
        CancelTransfer.IsEnabled = false;
        Status.Text = "Cancelling…";
    }

    private async Task RunTransfer(string message, Func<CancellationToken, Task<string>> work)
    {
        if (transfer != null || editing) return;
        using var source = new CancellationTokenSource();
        transfer = source;
        Toolbar.IsEnabled = ContentArea.IsEnabled = false;
        CancelTransfer.Visibility = Visibility.Visible;
        CancelTransfer.IsEnabled = true;
        Status.Text = message;
        string? result = null;
        try { result = await work(source.Token); }
        catch (OperationCanceledException) { result = "Cancelled"; }
        catch (Exception ex) when (IsFileError(ex))
        {
            MessageBox.Show(this, ex.Message, "JAM Theme Builder", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            transfer = null;
            Toolbar.IsEnabled = ContentArea.IsEnabled = true;
            CancelTransfer.Visibility = Visibility.Collapsed;
            Announce(result == null ? null : result + (Session.Dirty ? "   ·   Unsaved changes" : ""));
        }
    }

    private async void Import(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Import themes or collections", Filter = Filter, Multiselect = true };
        if (dialog.ShowDialog(this) == true) await ImportFiles(dialog.FileNames, AskAboutMatches);
    }

    private MessageBoxResult AskAboutMatches(ThemeImport plan)
    {
        var names = string.Join(", ", plan.Conflicts.Take(4));
        return MessageBox.Show(this,
            $"Add {plan.Added} new themes. Replace {plan.Conflicts.Count} matching IDs, including any unsaved edits?\n\n" +
            $"{names}{(plan.Conflicts.Count > 4 ? "…" : "")}\n\n" +
            "Yes uses the last imported copy. No keeps the existing or first copy. Cancel stops the entire import.",
            "Matching themes", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
    }

    internal Task ImportFiles(string[] paths, Func<ThemeImport, MessageBoxResult> confirm) =>
        RunTransfer(paths.Length == 1 ? "Checking the JSON file…" : $"Checking {paths.Length} JSON files…", async token =>
        {
            var plan = await Task.Run(() => Session.PlanImport(paths, token), token);
            token.ThrowIfCancellationRequested();
            var choice = plan.Conflicts.Count == 0 ? MessageBoxResult.No : confirm(plan);
            if (choice is not (MessageBoxResult.Yes or MessageBoxResult.No)) return "Import cancelled";
            bool replace = choice == MessageBoxResult.Yes;
            int next = plan.Added > 0 ? Session.Themes.Count : Index;
            CancelTransfer.IsEnabled = false;
            Status.Text = "Updating the collection…";
            await Task.Run(() => Session.ApplyImport(plan, replace), token);
            RefreshList(next);
            return $"Added {plan.Added}   ·   {(replace ? "Replaced" : "Skipped")} {plan.Conflicts.Count}";
        });

    private async void ExportTheme(object sender, RoutedEventArgs e)
    {
        int count = Themes.SelectedItems.Count;
        if (count == 1) Attempt(() => WriteCopy(Index, true));
        else if (count > 1)
        {
            var dialog = new OpenFolderDialog { Title = $"Export {count} themes as separate JSON files" };
            if (dialog.ShowDialog(this) == true) await ExportSelected(dialog.FolderName);
        }
    }

    internal Task ExportSelected(string folder)
    {
        int[] indices = Themes.Items.Cast<ListBoxItem>().Index().Where(row => row.Item.IsSelected)
            .Select(row => row.Index).ToArray();
        return RunTransfer($"Exporting {indices.Length} themes…", async token =>
        {
            await Task.Run(() => ThemeExports.ExportMany(Session, folder, indices, token), token);
            return $"Exported {indices.Length} themes to {folder}";
        });
    }
}
