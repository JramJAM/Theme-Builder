// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Windows;
using System.Windows.Controls;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private ContextMenu rowMenu = null!;
    internal Func<CollectionSession, string?>? ChooseThemeExport { get; set; }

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
        menu.Items.Add(apply);
        menu.Items.Add(export);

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
            apply.IsEnabled = export.IsEnabled = transfer == null && target >= 0 &&
                (!useDraft || draft.ValidationWarning == null);
        };

        CollectionSession Copy(bool includePartner = false) => Session.ThemeCopy(target, useDraft ? draft : null, includePartner);
        apply.Click += (_, _) =>
        {
            if (transfer != null || !apply.IsEnabled) return;
            if (Attempt(() => Palettes.Apply(Copy(includePartner: true)), StatusAction.Appearance))
                feedback.Completed(SystemParameters.HighContrast ?
                    "Theme selected. High contrast takes priority." : $"Applied {Palettes.CurrentName}",
                    StatusAction.Appearance);
        };
        export.Click += async (_, _) =>
        {
            if (transfer != null || !export.IsEnabled) return;
            CollectionSession? copy = null;
            if (Attempt(() => copy = Copy(), StatusAction.Export)) await ExportCopy(0, copy);
        };
        return menu;
    }
}
