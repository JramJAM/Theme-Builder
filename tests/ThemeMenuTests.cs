// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace JAMThemeBuilder;

internal static partial class Program
{
    private static void TestThemeMenus(string directory, string? captures)
    {
        var recent = new RecentCollection(Path.Combine(directory, "menu-settings"));
        var source = Path.Combine(directory, "menu.json");
        var bytes = ThemeFile.Save(source, PaletteSamples.Create(), null);
        var w = new MainWindow(recent) { ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = 0 };
        w.ShowCollection(source);
        int initialCount = w.Palettes.Themes.Count;
        Capture(w, null, "");
        var first = (ListBoxItem)w.Themes.Items[0];
        var second = (ListBoxItem)w.Themes.Items[1];
        var third = (ListBoxItem)w.Themes.Items[2];
        MenuItem Open(FrameworkElement target, int command = 0)
        {
            var menu = target.ContextMenu;
            menu.PlacementTarget = target;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
            menu.UpdateLayout();
            Check(menu.IsOpen && menu.Items.Count == 2, "Theme context menu failed");
            var item = (MenuItem)menu.Items[command];
            menu.IsOpen = false;
            return item;
        }
        void ApplyToApp(FrameworkElement target)
        {
            var item = Open(target);
            Check(item.IsEnabled && (string)item.Header == "Apply to Theme Builder", "Missing apply option");
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Capture(w, null, "");
        }
        w.Themes.SelectedItems.Add(third);
        ApplyToApp(second);
        Check(w.Palettes.Selected?.Id == "sample-2" && first.IsSelected && third.IsSelected && !second.IsSelected &&
            w.MultiSelection.IsVisible, "Menu ignored the target or changed multiple selection");
        w.Themes.UnselectAll();
        w.FindTheme.Text = "midnight";
        w.Inputs["name"].Text = "Midnight blue";
        w.Inputs["s2"].Text = "#132036";
        w.Themes.SelectedIndex = 3;
        Check(second.IsSelected && w.Themes.SelectedItems.Count == 1, "Draft unlocked during editing");
        ApplyToApp(second);
        Check(w.Palettes.Themes.Count == initialCount + 1 && w.Palettes.Selected?.Name == "Midnight blue" &&
            (SystemParameters.HighContrast || ((SolidColorBrush)w.Background).Color.ToString() == "#FF132036") &&
            w.Title.StartsWith('*') && w.DraftActions.IsVisible && !w.Session.Dirty && w.FindTheme.Text == "midnight",
            "Same-ID apply lost draft, filter or colors");
        Capture(w, captures, "applied-draft");
        string output = Path.Combine(directory, "menu-export.json");
        w.ChooseThemeExport = _ => output;
        RunOnDispatcher(async () =>
        {
            Open(second, 1).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            for (int i = 0; i < 300 && !w.ContentArea.IsEnabled; i++) await Task.Delay(20);
        });
        var saved = ThemeFile.Read(output, out _)["themes"]!.AsArray().Single()!;
        Check(saved["name"]!.ToString() == "Midnight blue" && saved["swatches"]!["s2"]!.ToString() == "#132036" &&
            w.Status.Text == "Exported 1 theme" && !w.Session.Dirty && w.DraftActions.IsVisible,
            "Menu export missed pending edits");
        w.Inputs["s2"].Text = "#0";
        Check(!Open(second).IsEnabled && !Open(w.DraftMenu, 1).IsEnabled, "Invalid draft actions available");
        w.CancelEdit(w, new RoutedEventArgs());
        w.Create(w, new RoutedEventArgs());
        w.Inputs["name"].Text = "Unsaved variation";
        ApplyToApp((ListBoxItem)w.Themes.Items[1]);
        Check(w.Palettes.Selected?.Name == "Midnight", "Variation stole its parent row");
        ApplyToApp(w.DraftMenu);
        Check(w.Palettes.Themes.Count == initialCount + 2 && w.Palettes.Selected?.Name == "Unsaved variation" &&
            w.Session.Themes.Count == 6 && !w.Session.Dirty && File.ReadAllBytes(source).SequenceEqual(bytes),
            "New theme was not independent");
        w.CancelEdit(w, new RoutedEventArgs());
        w.Close();
    }
}
