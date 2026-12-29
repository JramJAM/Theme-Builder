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
        var second = SidebarRow(w, 1);
        var third = SidebarRow(w, 2);
        MenuItem Open(FrameworkElement target, int command = 0)
        {
            var menu = target.ContextMenu;
            menu.PlacementTarget = target;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
            menu.UpdateLayout();
            Check(menu.IsOpen && menu.Items.Count == 3, "Theme context menu failed");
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
        Check(((MenuItem)second.ContextMenu.Items[2]).Visibility == Visibility.Collapsed &&
            (string)((MenuItem)second.ContextMenu.Items[1]).Header == "Export theme…",
            "Unlinked theme offered a pair export.");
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
        ApplyToApp(SidebarRow(w, 1));
        Check(w.Palettes.Selected?.Name == "Midnight", "Variation stole its parent row");
        ApplyToApp(w.DraftMenu);
        Check(w.Palettes.Themes.Count == initialCount + 2 && w.Palettes.Selected?.Name == "Unsaved variation" &&
            w.Session.Themes.Count == 6 && !w.Session.Dirty && File.ReadAllBytes(source).SequenceEqual(bytes),
            "New theme was not independent");
        w.CancelEdit(w, new RoutedEventArgs());
        w.Start(PaletteLibrary.DefaultPath);
        var sky = w.Themes.Items.Cast<MainWindow.SidebarItem>().Single(item => item.Row.Name == "Sky");
        Check(sky.Row.Dark == w.IsDark, "Opening a collection ignored the applied palette.");
        if (sky.Row.Dark) w.Themes.SelectedItem = sky;
        else sky.Toggle!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.Inputs["s3"].Text = "#345678";
        var folder = Directory.CreateDirectory(Path.Combine(directory, "paired-menu")).FullName;
        w.ChooseThemeExport = copy => Path.Combine(folder, ThemeExports.DefaultFileName(copy, 0, w.Session.Themes));
        w.ChooseVariantFolder = () => folder;
        void Export(FrameworkElement target, int command, string label)
        {
            var item = Open(target, command);
            Check(item.IsEnabled && item.Visibility == Visibility.Visible && (string)item.Header == label, label);
            RunOnDispatcher(async () =>
            {
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                for (int i = 0; i < 300 && !w.ContentArea.IsEnabled; i++) await Task.Delay(20);
            });
        }
        Export(sky, 1, "Export light and dark together…");
        var pair = ThemeFile.Read(Path.Combine(folder, "Sky.json"), out _)["themes"]!.AsArray();
        Check(pair.Count == 2 && pair[1]!["swatches"]!["s3"]!.ToString() == "#345678" &&
            w.Status.Text == "Exported light and dark together", "Combined export missed the pending dark edit.");
        Export(w.DraftMenu, 2, "Export light and dark separately…");
        foreach (var theme in pair)
        {
            string file = Path.Combine(folder, $"Sky {ThemeFields.Mode(theme!)}.json");
            Check(JsonNode.DeepEquals(ThemeFile.Read(file, out _)["themes"]!.AsArray().Single(), theme),
                "Split export disagrees with the combined file.");
        }
        Check(w.Status.Text == "Exported light and dark separately" && w.DraftActions.IsVisible &&
            !w.Session.Dirty && sky.IsSelected && sky.Row.Dark, "Split export changed the editor.");
        w.CancelEdit(w, new RoutedEventArgs());
        w.Close();
    }
}
