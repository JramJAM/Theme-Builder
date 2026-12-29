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
        feedback.Working("Cancelling…");
    }

    private async Task RunTransfer(StatusAction action, string message, Func<CancellationToken, Task<string?>> work, bool allowDraft = false)
    {
        if (transfer != null || (editing && !allowDraft)) return;
        using var source = new CancellationTokenSource();
        transfer = source;
        var focus = System.Windows.Input.Keyboard.FocusedElement as UIElement;
        FileActions.IsEnabled = ContentArea.IsEnabled = PaletteButton.IsEnabled = AppearanceButton.IsEnabled = false;
        CancelTransfer.Visibility = Visibility.Visible;
        CancelTransfer.IsEnabled = true;
        feedback.Working(message);
        if (IsActive) CancelTransfer.Focus();
        string? error = null;
        try
        {
            // Let WPF paint progress and handle queued cancellation before starting IO.
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            source.Token.ThrowIfCancellationRequested();
            if (await work(source.Token) is string result) feedback.Completed(result, action);
            else feedback.Cancelled();
        }
        catch (OperationCanceledException) { feedback.Cancelled(); }
        catch (Exception ex) when (IsFileError(ex))
        {
            feedback.Error(error = ex.Message, action);
        }
        finally
        {
            transfer = null;
            SyncSidebarMode();
            FileActions.IsEnabled = ContentArea.IsEnabled = PaletteButton.IsEnabled = AppearanceButton.IsEnabled = true;
            CancelTransfer.Visibility = Visibility.Collapsed;
            Announce();
            feedback.EndWork();
            if (IsActive && focus is { IsVisible: true, IsEnabled: true }) focus.Focus();
        }
        if (error != null)
            MessageBox.Show(this, error, "JAM Theme Builder", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private async void Import(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Import themes or collections", Filter = Filter, Multiselect = true };
        if (dialog.ShowDialog(this) == true) await ImportFiles(dialog.FileNames, AskAboutMatches);
        else feedback.Cancelled();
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
        RunTransfer(StatusAction.Import, paths.Length == 1 ? "Importing…" : $"Importing {paths.Length} files…", async token =>
        {
            var plan = await Task.Run(() => Session.PlanImport(paths, token), token);
            token.ThrowIfCancellationRequested();
            var choice = plan.Conflicts.Count == 0 ? MessageBoxResult.No : confirm(plan);
            if (choice is not (MessageBoxResult.Yes or MessageBoxResult.No)) return null;
            bool replace = choice == MessageBoxResult.Yes;
            int next = plan.Added > 0 ? Session.Themes.Count : Index;
            CancelTransfer.Visibility = Visibility.Collapsed;
            CancelTransfer.IsEnabled = false;
            feedback.Working("Updating collection…");
            await Task.Run(() => Session.ApplyImport(plan, replace), token);
            RefreshList(next, followMode: plan.Added > 0);
            return $"Added {plan.Added}   ·   {(replace ? "Replaced" : "Skipped")} {plan.Conflicts.Count}";
        });

    private async void ExportTheme(object sender, RoutedEventArgs e)
    {
        int count = Themes.SelectedItems.Count;
        if (count == 1) await ExportCopy(Index);
        else if (count > 1)
        {
            var dialog = new OpenFolderDialog { Title = $"Export {count} themes as individual JSON files" };
            if (dialog.ShowDialog(this) == true) await ExportSelected(dialog.FolderName);
            else feedback.Cancelled();
        }
    }

    private async void ExportCollection(object sender, RoutedEventArgs e) => await ExportCopy(null);

    private async Task ExportCopy(int? index, CollectionSession? copy = null)
    {
        string? target = copy != null && ChooseThemeExport != null ? ChooseThemeExport(copy) : ChooseOutput(true, index, copy);
        if (target != null) await ExportFile(target, index, copy);
        else feedback.Cancelled();
    }

    private IProgress<bool> Publishing(CancellationToken token) => new Progress<bool>(_ =>
    {
        if (transfer?.Token != token) return;
        CancelTransfer.Visibility = Visibility.Collapsed;
        CancelTransfer.IsEnabled = false;
        feedback.Working("Finishing export…");
    });

    internal Task ExportFile(string target, int? index, CollectionSession? copy = null) =>
        RunTransfer(StatusAction.Export, index == null ? "Exporting collection…" : "Exporting theme…", async token =>
        {
            var existing = await Task.Run(() => CheckOutput(target), token);
            token.ThrowIfCancellationRequested();
            if (existing != null && !ConfirmReplace(target)) return null;
            var publishing = Publishing(token);
            var source = copy ?? Session;
            await Task.Run(() => source.Export(target, index, existing, token, publishing), token);
            if (index is int i && source.CanExportPair(i)) return "Exported light and dark together";
            int count = index == null ? source.Themes.Count : 1;
            return count == 1 ? "Exported 1 theme" : $"Exported {count} themes";
        }, allowDraft: copy != null);

    private Task ExportSeparate(string folder, CollectionSession copy) =>
        RunTransfer(StatusAction.Export, "Exporting light and dark separately…", async token =>
        {
            var publishing = Publishing(token);
            await Task.Run(() => ThemeExports.ExportSeparate(copy, folder, token, publishing), token);
            return "Exported light and dark separately";
        }, allowDraft: true);

    internal Task ExportSelected(string folder)
    {
        int[] indices = Themes.Items.Cast<SidebarItem>().Where(item => item.IsSelected)
            .Select(item => item.Row.Index).ToArray();
        return RunTransfer(StatusAction.Export, $"Exporting {indices.Length} themes…", async token =>
        {
            var publishing = Publishing(token);
            await Task.Run(() => ThemeExports.ExportMany(Session, folder, indices, token, publishing), token);
            return $"Exported {indices.Length} themes";
        });
    }
}
