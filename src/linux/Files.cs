// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;

namespace JAMThemeBuilder;

internal sealed partial class MainWindow
{
    private bool busy;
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
        return await dialog.ChooseAsync(Window);
    }

    // All file actions enter here. Only the UI thread touches widgets or shows prompts.
    private async void Run(Func<Task> work) => await RunAsync(work);

    internal async Task RunAsync(Func<Task> work)
    {
        if (busy) return;
        busy = true;
        try { await work(); }
        catch (OperationCanceledException) { Announce("Cancelled"); }
        catch (GLib.GException ex)
        {
            // GTK also reports dismissing a native chooser as a GLib error.
            Announce(ex.Message);
        }
        catch (Exception ex) when (FileError(ex))
        {
            Announce();
            await Ask("JAM Theme Builder", ex.Message, "OK");
        }
        finally
        {
            busy = false;
            toolbar.Sensitive = body.Sensitive = true;
            cancel.Visible = false;
            transfer?.Dispose();
            transfer = null;
        }
    }

    private void ApplyDraft() => Run(() => { Apply(); return Task.CompletedTask; });

    private void Remove() => Run(async () =>
    {
        if (await Ask($"Remove “{title.GetText()}” from this collection?",
            "The file will change when you save.", "Cancel", "Remove") != 1) return;
        Session.Remove(index);
        Refresh(index);
    });

    internal async Task<bool> CanLeave(Func<Task<int>> confirm)
    {
        if (!editing && !Session.Dirty) return true;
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
        if (!editing && !Session.Dirty) { SavePlacement(); return false; }
        Run(async () =>
        {
            if (await CanLeave(AskToSave)) { SavePlacement(); Window.Destroy(); }
        });
        return true;
    }

    private void Open() => Run(async () =>
    {
        var path = PathOf(await FilePicker("Open a collection").OpenAsync(Window));
        if (!await CanLeave(AskToSave)) return;
        Working("Opening collection…");
        await Task.Run(() => Session.Open(path));
        Refresh(0);
    });

    private void Write(bool choose) => Run(async () => await Save(choose));

    private async Task<bool> Save(bool choose)
    {
        Apply();
        if (choose || Session.Path == null) return await WriteCopy(false, null);
        Working("Saving collection…");
        await Task.Run(() => Session.Save(Session.Path));
        Announce();
        return true;
    }

    private async Task<bool> WriteCopy(bool export, int? selectedIndex)
    {
        var dialog = FilePicker(export ? "Export a copy" : "Save collection as");
        dialog.InitialName = selectedIndex is int i
            ? ThemeExports.DefaultFileName(Session.Themes[i]!["name"]!.GetValue<string>()) : "collection.json";
        var target = PathOf(await dialog.SaveAsync(Window));
        if (!Path.HasExtension(target)) target += ".json";
        if (!string.Equals(Path.GetExtension(target), ".json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a filename ending in .json.");
        byte[]? existing = null;
        if (!Session.IsCurrent(target) && File.Exists(target))
        {
            await Task.Run(() => ThemeFile.Read(target, out existing, allowSingle: true));
            if (await Ask("Replace the entire file?", target, "Cancel", "Replace") != 1) return false;
        }
        Working(export ? "Exporting a copy…" : "Saving collection…");
        if (export) await Task.Run(() => Session.Export(target, selectedIndex, existing));
        else await Task.Run(() => Session.Save(target, existing));
        Announce(export ? $"Exported a copy to {target}" : null);
        return true;
    }

    private void Working(string message)
    {
        toolbar.Sensitive = body.Sensitive = false;
        Status.SetText(message);
    }

    private CancellationToken BeginTransfer(string message)
    {
        Working(message);
        cancel.Visible = cancel.Sensitive = true;
        transfer = new CancellationTokenSource();
        return transfer.Token;
    }

    internal void CancelTransfer()
    {
        if (transfer == null || !cancel.Sensitive) return;
        transfer.Cancel();
        cancel.Sensitive = false;
        Status.SetText("Cancelling…");
    }

    private void Import() => Run(async () =>
    {
        var files = await FilePicker("Import themes or collections").OpenMultipleAsync(Window)
            ?? throw new OperationCanceledException();
        await ImportFiles(ImportPaths(files), plan => Ask("Matching themes",
            $"Add {plan.Added} new themes. Replace {plan.Conflicts.Count} matching IDs, including any unsaved edits?\n\n" +
            string.Join(", ", plan.Conflicts.Take(4)) + (plan.Conflicts.Count > 4 ? "…" : "") +
            "\n\nKeep uses the existing or first copy. Replace uses the last imported copy.",
            "Cancel", "Keep", "Replace"));
    });

    internal async Task ImportFiles(string[] paths, Func<ThemeImport, Task<int>> confirm)
    {
        var token = BeginTransfer($"Checking {paths.Length} JSON file(s)…");
        var plan = await Task.Run(() => Session.PlanImport(paths, token), token);
        token.ThrowIfCancellationRequested();
        int choice = plan.Conflicts.Count == 0 ? 1 : await confirm(plan);
        if (choice is not (1 or 2)) { Announce("Import cancelled"); return; }
        int next = plan.Added > 0 ? Session.Themes.Count : index;
        cancel.Sensitive = false;
        Status.SetText("Updating collection…");
        await Task.Run(() => Session.ApplyImport(plan, choice == 2), token);
        Refresh(next);
        Announce($"Added {plan.Added}  ·  {(choice == 2 ? "Replaced" : "Skipped")} {plan.Conflicts.Count}" +
            (Session.Dirty ? "  ·  Unsaved changes" : ""));
    }

    private void Export(bool useSelection) => Run(async () =>
    {
        int[] rows = Selection();
        if (useSelection && rows.Length > 1)
        {
            var dialog = FileDialog.New();
            dialog.Title = $"Export {rows.Length} themes as separate JSON files";
            string folder = PathOf(await dialog.SelectFolderAsync(Window));
            await ExportFiles(folder, rows);
        }
        else await WriteCopy(true, useSelection ? rows.Single() : null);
    });

    internal async Task ExportFiles(string folder, int[] rows)
    {
        var token = BeginTransfer($"Exporting {rows.Length} themes…");
        await Task.Run(() => ThemeExports.ExportMany(Session, folder, rows, token), token);
        Announce($"Exported {rows.Length} themes to {folder}" + (Session.Dirty ? "  ·  Unsaved changes" : ""));
    }
}
