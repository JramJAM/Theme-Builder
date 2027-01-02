// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;

namespace JAMThemeBuilder;

internal sealed partial class MainWindow
{
    private bool busy, publishing;
    private StatusAction fileAction;
    private CancellationTokenSource? transfer;

    private static bool FileError(Exception ex) => ex is IOException or InvalidDataException or
        UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Text.Json.JsonException;

    internal static FileDialog FilePicker(string title)
    {
        var picker = FileDialog.New();
        picker.Title = title;
        var filter = FileFilter.New();
        filter.Name = "Theme collections (*.json)";
        filter.AddSuffix("json");
        var filters = Gio.ListStore.New<FileFilter>();
        filters.Append(filter);
        picker.Filters = filters;
        return picker;
    }

    internal static string PathOf(Gio.File? file)
    {
        if (file == null) throw new OperationCanceledException();
        return file.GetPath() ?? throw new IOException("Choose a file or folder on the local filesystem.");
    }

    internal static string[] ImportPaths(Gio.ListModel files)
    {
        var paths = new string[files.GetNItems()];
        for (uint i = 0; i < paths.Length; i++)
        {
            // GListModel returns an owned reference. Its runtime type can be a private
            // filesystem backend, so wrap it through the GFile interface.
            using var file = Gio.FileHelper.NewFromPointer(files.GetItem(i), true);
            paths[i] = PathOf(file);
        }
        return paths;
    }

    private async Task<int> Ask(string title, string detail, params string[] choices)
    {
        var dialog = AlertDialog.NewWithProperties([]);
        dialog.Message = title;
        dialog.Detail = detail;
        dialog.Buttons = choices;
        dialog.DefaultButton = dialog.CancelButton = 0;
        return await PaletteStyle.WithScrim(Window, () => dialog.ChooseAsync(Window));
    }

    // All file actions enter here. Only the UI thread touches widgets or shows prompts.
    private async void Run(Func<Task> work) => await RunAsync(work);

    internal async Task RunAsync(Func<Task> work)
    {
        if (busy) return;
        busy = true;
        fileAction = StatusAction.Other;
        try { await work(); }
        catch (OperationCanceledException) { Feedback.Cancelled(); }
        // GirCore's GException exposes only the message for GTK dialog errors.
        catch (GLib.GException ex) when (ex.Message is "Dismissed by user" or "Cancelled by user" or
            "Cancelled by application" or "The portal dialog was dismissed by the user")
        {
            Feedback.Cancelled();
        }
        catch (GLib.GException ex)
        {
            Feedback.Error(ex.Message, fileAction);
        }
        catch (Exception ex) when (FileError(ex))
        {
            Feedback.EndWork();
            Announce();
            if (fileAction is StatusAction.Other or StatusAction.Save &&
                ex is InvalidDataException && editing && (draft.ValidationWarning != null ||
                    variants.OtherPending(Session) && variants.Other!.ValidationWarning != null)) return;
            Feedback.Error(ex.Message, fileAction);
            await Ask("JAM Theme Builder", ex.Message, "OK");
        }
        finally
        {
            busy = publishing = false;
            ToolbarActions.Sensitive = Appearance.Toggle.Sensitive = PaletteButton.Sensitive = body.Sensitive = true;
            transfer?.Dispose();
            transfer = null;
            Feedback.EndWork();
            if (appearanceDeferred) SyncSidebarAppearance();
        }
    }

    private void ApplyDraft() => Run(() => { Apply(); return Task.CompletedTask; });

    private void Remove() => Run(async () =>
    {
        if (await Ask($"Remove “{title.GetText()}” ({draft.Appearance}) from this collection?",
            "The file will change when you save.", "Cancel", "Remove") != 1) return;
        int next = themeSidebar.IndexAfterRemoval(index);
        Session.Remove(index);
        Refresh(next);
    });

    internal async Task<bool> CanLeave(Func<Task<int>> confirm)
    {
        if (!HasChanges) return true;
        return await confirm() switch
        {
            1 => true,
            2 => await Save(false),
            _ => false
        };
    }

    private Task<int> AskToSave() => Ask("Save changes to your working collection?",
        "Discard loses all unsaved edits.", "Cancel", "Discard", "Save");

    private bool CloseRequested()
    {
        if (busy) { CancelTransfer(); return true; }
        if (!HasChanges) { SavePlacement(); return false; }
        Run(async () =>
        {
            if (await CanLeave(AskToSave)) { SavePlacement(); Window.Destroy(); }
        });
        return true;
    }

    private void Open() => Run(async () =>
    {
        fileAction = StatusAction.Open;
        var path = PathOf(await PaletteStyle.WithScrim(Window, () => FilePicker("Open a collection").OpenAsync(Window)));
        if (!await CanLeave(AskToSave)) return;
        fileAction = StatusAction.Open;
        Working("Opening collection…");
        await Task.Run(() => Session.Open(path));
        Refresh();
        Feedback.Reset();
    });

    private void Write(bool choose) => Run(async () => await Save(choose));

    private async Task<bool> Save(bool choose)
    {
        fileAction = StatusAction.Save;
        if (variants.OtherPending(Session))
        {
            variants.ApplyBoth(Session, index, draft);
            Refresh(index);
        }
        else Apply();
        if (choose || Session.Path == null) return await WriteCopy(false, null);
        Working("Saving collection…");
        await Task.Run(() => Session.Save(Session.Path));
        Announce();
        Feedback.Saved();
        return true;
    }

    private async Task<bool> WriteCopy(bool export, int? selectedIndex, CollectionSession? snapshot = null)
    {
        var source = snapshot ?? Session;
        var dialog = FilePicker(export ? "Export a copy" : "Save collection as");
        dialog.InitialName = selectedIndex is int i
            ? ThemeExports.DefaultFileName(source, i, Session.Themes) : "collection.json";
        var target = PathOf(await PaletteStyle.WithScrim(Window, () => dialog.SaveAsync(Window)));
        return await WriteTarget(source, export, selectedIndex, target);
    }

    internal async Task<bool> WriteTarget(CollectionSession source, bool export, int? selectedIndex, string target)
    {
        if (!Path.HasExtension(target)) target += ".json";
        if (!string.Equals(Path.GetExtension(target), ".json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a filename ending in .json.");
        var token = export ? BeginTransfer("Exporting…") : CancellationToken.None;
        byte[]? existing = null;
        if (!source.IsCurrent(target) && File.Exists(target))
        {
            await Task.Run(() => ThemeFile.Read(target, out existing, allowSingle: true), token);
            token.ThrowIfCancellationRequested();
            if (await Ask("Replace the entire file?", target, "Cancel", "Replace") != 1)
                throw new OperationCanceledException();
        }
        if (export)
        {
            var progress = Publishing(token);
            await Task.Run(() => source.Export(target, selectedIndex, existing, token, progress), token);
            Feedback.Completed(selectedIndex is int index && source.CanExportPair(index)
                ? "Exported light and dark together"
                : selectedIndex != null || source.Themes.Count == 1 ? "Exported 1 theme"
                : $"Exported {source.Themes.Count} themes");
        }
        else
        {
            Working("Saving collection…");
            await Task.Run(() => Session.Save(target, existing));
            Announce();
            Feedback.Saved();
        }
        return true;
    }

    private void Working(string message)
    {
        ToolbarActions.Sensitive = Appearance.Toggle.Sensitive = PaletteButton.Sensitive = body.Sensitive = false;
        Feedback.Working(message);
    }

    private CancellationToken BeginTransfer(string message)
    {
        transfer = new CancellationTokenSource();
        Working(message);
        return transfer.Token;
    }

    private Progress<bool> Publishing(CancellationToken token) => new(_ =>
    {
        if (transfer?.Token != token) return;
        publishing = true;
        Feedback.Working("Finishing export…");
    });

    internal void CancelTransfer()
    {
        if (transfer == null || publishing || transfer.IsCancellationRequested) return;
        transfer.Cancel();
        Feedback.Working("Cancelling…");
    }

    private void Import() => Run(async () =>
    {
        fileAction = StatusAction.Import;
        var files = await PaletteStyle.WithScrim(Window, () =>
            FilePicker("Import themes or collections").OpenMultipleAsync(Window))
            ?? throw new OperationCanceledException();
        await ImportFiles(ImportPaths(files), plan => Ask("Matching themes",
            $"Add {plan.Added} new themes. Replace {plan.Conflicts.Count} matching IDs, including any unsaved edits?\n\n" +
            string.Join(", ", plan.Conflicts.Take(4)) + (plan.Conflicts.Count > 4 ? "…" : "") +
            "\n\nKeep uses the existing or first copy. Replace uses the last imported copy.",
            "Cancel", "Keep", "Replace"));
    });

    internal async Task ImportFiles(string[] paths, Func<ThemeImport, Task<int>> confirm)
    {
        var token = BeginTransfer(paths.Length == 1 ? "Importing…" : $"Importing {paths.Length} files…");
        var plan = await Task.Run(() => Session.PlanImport(paths, token), token);
        token.ThrowIfCancellationRequested();
        int choice = plan.Conflicts.Count == 0 ? 1 : await confirm(plan);
        if (choice is not (1 or 2)) throw new OperationCanceledException();
        token.ThrowIfCancellationRequested();
        int next = plan.Added > 0 ? Session.Themes.Count : index;
        publishing = true;
        Feedback.Working("Updating collection…");
        await Task.Run(() => Session.ApplyImport(plan, choice == 2), token);
        Refresh(next, followMode: plan.Added > 0);
        Feedback.Completed($"Added {plan.Added}  ·  {(choice == 2 ? "Replaced" : "Skipped")} {plan.Conflicts.Count}", StatusAction.Import);
    }

    private void Export(bool useSelection) => Run(async () =>
    {
        fileAction = StatusAction.Export;
        int[] rows = Selection();
        if (useSelection && rows.Length > 1)
        {
            string folder = await ExportFolder($"Export {rows.Length} themes as individual JSON files");
            await ExportFiles(folder, rows);
        }
        else await WriteCopy(true, useSelection ? rows.Single() : null);
    });

    private async Task<string> ExportFolder(string title)
    {
        var dialog = FileDialog.New();
        dialog.Title = title;
        return PathOf(await PaletteStyle.WithScrim(Window, () => dialog.SelectFolderAsync(Window)));
    }

    internal async Task ExportSeparate(CollectionSession copy, string folder)
    {
        var token = BeginTransfer("Exporting…");
        var progress = Publishing(token);
        await Task.Run(() => ThemeExports.ExportSeparate(copy, folder, token, progress), token);
        Feedback.Completed("Exported light and dark separately");
    }

    internal async Task ExportFiles(string folder, int[] rows)
    {
        var token = BeginTransfer($"Exporting {rows.Length} themes…");
        var progress = Publishing(token);
        await Task.Run(() => ThemeExports.ExportMany(Session, folder, rows, token, progress), token);
        Feedback.Completed($"Exported {rows.Length} themes");
    }
}
