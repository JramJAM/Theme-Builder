// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Microsoft.Win32;
using System;
using System.Windows;
using System.Windows.Controls;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private ContextMenu rowMenu = null!;
    internal Func<CollectionSession, string?>? ChooseThemeExport { get; set; }
    internal Func<string?>? ChooseVariantFolder { get; set; }

    private void InitializeThemeMenus()
    {
        rowMenu = ThemeOptions();
        DraftMenu.ContextMenu = ThemeOptions();
    }

    private ContextMenu ThemeOptions()
    {
        var menu = new ContextMenu();
        var apply = new MenuItem { Header = "Apply to Theme Builder",
            ToolTip = "Add or update this theme and its linked partner in Color themes. Use this theme now." };
        var export = new MenuItem { Header = "Export theme…" };
        var separate = new MenuItem { Header = "Export light and dark separately…",
            ToolTip = "Choose a folder for two JSON files, one for each version." };
        menu.Items.Add(apply);
        menu.Items.Add(export);
        menu.Items.Add(separate);

        // WPF closes a context menu before dispatching the item click. Remember
        // the row it opened on, independently of focus and sidebar selection.
        int target = -1;
        bool useDraft = false;
        menu.Opened += (_, _) =>
        {
            bool fromEditor = menu.PlacementTarget == DraftMenu;
            target = fromEditor ? (creating ? Session.Themes.Count : Index) :
                menu.PlacementTarget is SidebarItem item ? item.Row.Index : -1;
            useDraft = fromEditor || (editing && !creating && target == Index);
            bool paired = target >= 0 && Session.CanExportPair(target, useDraft ? draft : null);
            export.Header = paired ? "Export light and dark together…" : "Export theme…";
            separate.Visibility = paired ? Visibility.Visible : Visibility.Collapsed;
            apply.IsEnabled = export.IsEnabled = separate.IsEnabled = transfer == null && target >= 0 &&
                (!useDraft || draft.ValidationWarning == null && (!PartnerPending || PartnerDraft!.ValidationWarning == null));
        };

        apply.Click += (_, _) =>
        {
            if (transfer != null || !apply.IsEnabled) return;
            if (Attempt(() => Palettes.Apply(useDraft && PartnerPending
                ? variants.ThemeCopy(Session, target, draft)
                : Session.ThemeCopy(target, useDraft ? draft : null, includePartner: true)),
                StatusAction.Appearance))
                feedback.Completed(SystemParameters.HighContrast ?
                    "Theme selected. High contrast takes priority." : $"Applied {Palettes.CurrentName}",
                    StatusAction.Appearance);
        };
        export.Click += Export;
        separate.Click += Export;
        async void Export(object sender, RoutedEventArgs args)
        {
            if (transfer != null || !export.IsEnabled) return;
            CollectionSession? copy = null;
            if (!Attempt(() => copy = useDraft && PartnerPending
                ? variants.ThemeCopy(Session, target, draft)
                : Session.ExportCopy(target, useDraft ? draft : null), StatusAction.Export)) return;
            if (sender == export) { await ExportCopy(0, copy); return; }
            var dialog = new OpenFolderDialog { Title = "Export light and dark as two JSON files" };
            string? folder = ChooseVariantFolder != null ? ChooseVariantFolder() :
                dialog.ShowDialog(this) == true ? dialog.FolderName : null;
            if (folder == null) feedback.Cancelled();
            else await ExportSeparate(folder, copy!);
        }
        return menu;
    }
}
