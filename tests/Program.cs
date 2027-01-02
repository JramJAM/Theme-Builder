// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace JAMThemeBuilder;

internal static partial class Program
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    [STAThread]
    private static void Main(string[] args)
    {
        CornerClickTests.Run();
        WindowSettingsTests.Run();
        PlacementTests.Run();
        StorageTests.Run();
        Console.WriteLine("Storage tests passed");
        var dir = Directory.CreateTempSubdirectory("JAM Theme Builder é ");
        try
        {
            string input = Path.Combine(dir.FullName, "Example.json");
            ThemeFile.Save(input, TestCollection.Create(), null);
            ImportTests.Run(Directory.CreateDirectory(Path.Combine(dir.FullName, "Import")).FullName);
            ExportTests.Run(Directory.CreateDirectory(Path.Combine(dir.FullName, "Export")).FullName);
            Console.WriteLine("Batch import and export tests passed");
            SessionTests.Run(dir.FullName, input);
            Console.WriteLine("Session tests passed");
#pragma warning disable WPF0001
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown, ThemeMode = ThemeMode.System };
#pragma warning restore WPF0001
            ReopenTests.Run();
            Console.WriteLine("Reopen tests passed");
            TestPalettes(input, args.FirstOrDefault());
            TestThemeMenus(dir.FullName, args.FirstOrDefault());
            Console.WriteLine("Palette picker and manager tests passed");
            TestWindow(input, args.FirstOrDefault());
            TestWindows(input, args.FirstOrDefault(), args.ElementAtOrDefault(1));
            app.Shutdown();
            Console.WriteLine("Window tests passed");
        }
        finally { dir.Delete(true); }
        Check(!Directory.Exists(dir.FullName), "Temporary directory remains");
    }

    private static bool Fading(Window window) =>
        window.Content is Grid root && root.Children.OfType<AppearanceFade>().Any();

    private static void WaitForFade(Window window)
    {
        if (!Fading(window)) return;
        RunOnDispatcher(async () =>
        {
            for (int i = 0; i < 100 && Fading(window); i++) await Task.Delay(20);
        });
        Check(!Fading(window), "The previous theme stayed over the live window.");
    }

    private static void Capture(Window window, string? folder, string name, bool pump = true)
    {
        window.UpdateLayout();
        if (pump) window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        if (folder == null) return;
        WaitForFade(window);
        var root = (FrameworkElement)window.Content;
        var image = new RenderTargetBitmap((int)(root.ActualWidth + root.Margin.Left + root.Margin.Right),
            (int)(root.ActualHeight + root.Margin.Top + root.Margin.Bottom), 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawRectangle(window.Background, null, new Rect(0, 0, image.Width, image.Height));
        image.Render(visual);
        image.Render(root);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(Path.Combine(folder, name + ".png"));
        png.Save(stream);
    }

    private static void TestAppearance(MainWindow w)
    {
#pragma warning disable WPF0001
        var app = Application.Current;
        Check(app.ThemeMode == ThemeMode.System, "Did not start in Windows mode");
        Check(w.AppearanceButton.Focusable && AutomationProperties.GetName(w.AppearanceButton).Contains("System Default") &&
            AutomationProperties.GetHelpText(w.AppearanceButton).Contains("Shift-click") && !w.Session.Dirty,
            "System appearance or accessible toggle missing");
        if (!SystemParameters.HighContrast)
        {
            var preview = ((SolidColorBrush)w.Preview.Background).Color;
            var indices = w.Themes.Items.Cast<MainWindow.SidebarItem>().Select(item => item.Row.Index).ToArray();
            var icon = (string)w.AppearanceButton.Content;
            w.AppearanceButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Fading(w) == SystemParameters.ClientAreaAnimation, "Toolbar ignored the animation preference.");
            Capture(w, null, "");
            Check((string)w.AppearanceButton.Content != icon && app.ThemeMode != ThemeMode.System &&
                w.Themes.Items.Cast<MainWindow.SidebarItem>().Select(item => item.Row.Index).SequenceEqual(indices) &&
                preview == ((SolidColorBrush)w.Preview.Background).Color && !w.Session.Dirty,
                "Appearance did not switch independently of unlinked rows and their preview");
            w.ChangeAppearance(reset: true);
            Capture(w, null, "");
            WaitForFade(w);
            Check((string)w.AppearanceButton.Content == icon && app.ThemeMode == ThemeMode.System, "System reset failed");
        }
#pragma warning restore WPF0001
    }

    private static void TestToolbar(MainWindow w, string? folder)
    {
        double X(FrameworkElement element) => element.TranslatePoint(new Point(), w.Toolbar).X;
        foreach (bool keyboard in new[] { true, false })
        {
            var inspect = w.Dispatcher.InvokeAsync(() =>
            {
                var dialog = w.OwnedWindows.OfType<ShortcutsWindow>().Single();
                try
                {
                    Capture(dialog, folder, "shortcuts");
                    Check(dialog.IsVisible && !dialog.ShowInTaskbar && dialog.Owner == w &&
                        ((SolidColorBrush)dialog.Background).Color == ((SolidColorBrush)w.Background).Color &&
                        ((DockPanel)dialog.Content).Children.OfType<Button>().Single().IsCancel, "Shortcut dialog");
                }
                finally { dialog.Close(); }
            }, DispatcherPriority.ApplicationIdle);
            if (keyboard)
            {
                var f1 = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w), 0, Key.F1)
                    { RoutedEvent = Keyboard.PreviewKeyDownEvent };
                w.RaiseEvent(f1);
                Check(f1.Handled, "F1 did not reach the shortcut handler");
            }
            else w.Shortcuts.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            inspect.Task.GetAwaiter().GetResult();
        }
        var edit = (Button)w.Actions.Children[0];
        string name = w.Inputs["name"].Text;
        edit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(!w.Title.StartsWith('*') && w.Status.Text == "" && w.CanLeave(), "Just entering Edit marked changes");
        foreach (var width in new[] { 560, 880, 1024, 1296 })
        {
            w.Width = width;
            Capture(w, null, "");
            double save = X(w.SaveButton), shortcuts = X(w.Shortcuts);
            Check(X(w.AppearanceButton) < X(w.Feedback) && shortcuts < X(w.ImportButton)
                && save + w.SaveButton.ActualWidth <= w.Toolbar.ActualWidth + 1 && w.Shortcuts.Focusable,
                $"Off-screen or misordered toolbar at {width}");
            w.Inputs["name"].Text = name + " edited";
            Capture(w, folder, "unsaved-" + width);
            Check(w.Title.StartsWith('*') && w.Status.Text == "Unsaved changes" && w.UnsavedDot.IsVisible &&
                X(w.SaveButton) == save && X(w.Shortcuts) == shortcuts, "Unsaved status moved actions");
            w.Inputs["scrimOpacity"].Text = "2";
            Capture(w, folder, "warning-" + width);
            Check(w.Status.Text.Contains("dimming") && AutomationProperties.GetName(w.Status) == w.Status.Text
                && Equals(w.Status.ToolTip, w.Status.Text) && X(w.Feedback) + w.Feedback.ActualWidth <= shortcuts
                && X(w.SaveButton) == save && X(w.Shortcuts) == shortcuts, $"Bad warning layout at {width}");
            w.Inputs["scrimOpacity"].Text = "0.48";
            Check(w.Status.Text == "Unsaved changes", "Warning stuck after correction");
            w.Inputs["name"].Text = name;
            Check(!w.Title.StartsWith('*') && w.Status.Text == "", "Restoring values did not clear unsaved state");
        }
        w.CancelEdit(w, new RoutedEventArgs());
        w.Start(Path.Combine(Path.GetDirectoryName(w.Session.Path!)!, "Missing collection.json"));
        foreach (var width in new[] { 560, 1296 })
        {
            w.Width = width;
            Capture(w, folder, "error-" + width);
            Check(w.DismissStatus.IsVisible && w.Status.Text.Contains("Could not open") && w.StatusIcon.IsVisible &&
                X(w.DismissStatus) + w.DismissStatus.ActualWidth <= X(w.Shortcuts) && w.Status.Text.Length > 80 &&
                X(w.Feedback) + w.Feedback.ActualWidth <= X(w.Shortcuts), "Error obscured actions");
        }
        w.DismissStatus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static void RunOnDispatcher(Func<Task> action)
    {
        var frame = new DispatcherFrame();
        var task = Dispatcher.CurrentDispatcher.InvokeAsync(async () =>
        {
            try { await action(); }
            finally { frame.Continue = false; }
        }).Task.Unwrap();
        Dispatcher.PushFrame(frame);
        task.GetAwaiter().GetResult();
    }

    private static MainWindow.SidebarItem SidebarRow(MainWindow w, int collectionIndex) =>
        w.Themes.Items.Cast<MainWindow.SidebarItem>().Single(item => item.Row.Index == collectionIndex);

    private static int SelectedThemeIndex(MainWindow w) => ((MainWindow.SidebarItem)w.Themes.SelectedItem).Row.Index;

    private static async Task TestTransfers(MainWindow w, string input, string? folder)
    {
        string dest = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(input)!, "Copies")).FullName;
        var original = w.Session.Document.DeepClone();
        var output = Path.Combine(dest, "Single.json");
        var whole = Path.Combine(dest, "All.json");
        await w.ExportFile(output, 0);
        Check(w.Status.Text == "Exported 1 theme" && ThemeFile.Read(output, out _)["themes"]!.AsArray().Count == 1,
            "Single export summary or content");
        w.PopOut(w, new RoutedEventArgs());
        w.Themes.UnselectAll();
        foreach (var width in new[] { 560, 841, 881, 1041, 1296 })
        {
            w.Width = width;
            Capture(w, null, "");
            double X(FrameworkElement element) => element.TranslatePoint(new Point(), w.Toolbar).X;
            double savedX = X(w.SaveButton);
            var cancelled = w.ExportFile(whole, null);
            Capture(w, folder, "transfer-" + width, pump: false);
            Check(w.DockEmpty.IsVisible && w.CancelTransfer.IsVisible && w.CancelTransfer.IsEnabled &&
                w.CancelTransfer.Focusable && w.Spinner.IsVisible && !w.FileActions.IsEnabled &&
                w.CancelTransfer.ActualWidth >= 20 && X(w.CancelTransfer) + w.CancelTransfer.ActualWidth <= X(w.DockEmpty)
                && X(w.SaveButton) == savedX && w.FileActions.Children.OfType<Button>().Concat(w.Transfers.Children.OfType<Button>())
                    .All(b => AutomationProperties.GetName(b).Length > 0), $"Inaccessible export toolbar at {width}");
            var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w), 0, Key.Escape)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            w.RaiseEvent(escape);
            await cancelled;
            Check(escape.Handled && w.Status.Text == "Cancelled" && !File.Exists(whole), "Esc did not stop collection export");
        }
        w.Floating!.Close();
        w.Themes.SelectedIndex = 0;
        w.Width = 1296;
        await w.ExportFile(whole, null);
        Check(w.Status.Text == "Exported 22 themes" && JsonNode.DeepEquals(ThemeFile.Read(whole, out _), original),
            "Whole-collection export summary or content");
        Check(w.Themes.SelectionMode == SelectionMode.Extended, "Single selection only");
        w.Themes.SelectedItems.Add(SidebarRow(w, 2));
        Capture(w, folder, "multiple");
        Check(w.MultiSelection.IsVisible && !w.Workspace.IsVisible && !w.CreateButton.IsEnabled &&
            w.ExportOne.IsEnabled && w.SelectionTitle.Text == "2 themes selected", "Multiple selection UI");
        await w.ExportSelected(dest);
        string[] files = [Path.Combine(dest, "Test Theme 1.json"), Path.Combine(dest, "Test Theme 3.json")];
        Check(files.All(File.Exists) && !w.Session.Dirty && w.Session.Path == input, "Sidebar export failed");
        var pending = w.ImportFiles(files, _ => throw new Exception("Cancelled read prompted"));
        Check(w.CancelTransfer.IsVisible && w.CancelTransfer.IsEnabled && !w.FileActions.IsEnabled && w.Spinner.IsVisible,
            "Busy controls disabled Cancel or hid progress");
        w.CancelTransfer.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await pending;
        Check(w.Status.Text == "Cancelled" && w.FileActions.IsEnabled && !w.Spinner.IsVisible, "Cancel did not restore the toolbar");
        await w.ImportFiles(files, _ => MessageBoxResult.Cancel);
        Check(!w.Session.Dirty && w.Themes.SelectedItems.Count == 2 && w.ContentArea.IsEnabled,
            "Cancelled import changed selection");
        w.Themes.UnselectAll();
        Check(!w.ExportOne.IsEnabled && !w.Workspace.IsVisible, "No selection left export or editor enabled");
        w.Session.Remove(2);
        w.Session.Remove(0);
        w.RefreshList(0);
        await w.ImportFiles(files, _ => throw new Exception("Unexpected matches"));
        Check(w.Themes.Items.Count == 22 && w.Themes.SelectedIndex == 0 && SelectedThemeIndex(w) == 20 && w.Workspace.IsVisible &&
            w.Session.Dirty && w.Session.Path == input && w.ThemeName.Text == "Test Theme 1", "Import did not append");
        Check(JsonNode.DeepEquals(original["themes"]![2], w.Session.Themes[21]), "Round trip mismatch");
        Check(w.Status.Text.Contains("Added 2"), "Import summary missing");
        await Task.Delay(3300);
        Check(w.Status.Text.Contains("Added 2"), "A stale cancellation timer cleared the import result");
        // The five-second expiry and the test both resume on the UI dispatcher.
        // Wait for the actual transition even if a busy runner queues both together.
        for (int i = 0; i < 80 && w.Status.Text.Contains("Added 2"); i++) await Task.Delay(50);
        Check(w.Status.Text == "Unsaved changes" && w.UnsavedDot.IsVisible && w.Session.Dirty,
            $"Import summary did not restore unsaved state. Status was '{w.Status.Text}'.");
        w.Start(input);
        Check(JsonNode.DeepEquals(w.Session.Document, original), "Transfers wrote the working file");
    }

    private static void CheckColorHeadings(MainWindow w, string key, string hex)
    {
        int index = int.Parse(key[1..]);
        string label = (string)((ComboBoxItem)w.RoleFilter.Items[index]).Content;
        var headers = w.Roles.Children.Cast<UniformGrid>().SelectMany(column => column.Children.Cast<Grid>())
            .SelectMany(row => row.Children.OfType<StackPanel>()).Where(panel => Grid.GetColumn(panel) == index).ToList();
        Check(headers.Count == EditorLayout.Columns.Sum(c => c.Length), "Missing color headings");
        foreach (var heading in headers)
        {
            var square = (Border)heading.Children[0];
            var number = (TextBlock)heading.Children[1];
            Check(number.Text == key[1..] && AutomationProperties.GetName(number) == label &&
                square.Width == square.Height && square.Width > 0 && square.BorderThickness.Left > 0 &&
                ((SolidColorBrush)square.Background).Color == (Color)ColorConverter.ConvertFromString(hex),
                $"Stale role heading for {label}");
            if (heading.IsVisible)
            {
                var row = (Grid)heading.Parent;
                Check(heading.ActualWidth <= row.ColumnDefinitions[index].ActualWidth + 1 &&
                    square.ActualHeight > 0 && number.ActualWidth > 0, $"Clipped heading for {label}");
            }
        }
    }

    private static void TestColorLabels(MainWindow w)
    {
        string[] roles = ["primaryText", "appBackground", "primaryAction", "onPrimaryAction", "alternateSurface"];
        foreach (var (i, key) in ThemeFile.Swatches.Index())
        {
            string label = ThemeFields.Words(roles[i]);
            var group = (DockPanel)w.Palette.Children[i];
            var title = group.Children.OfType<DockPanel>().Single();
            var usage = (Button)title.Children[0];
            Check(((TextBlock)title.Children[1]).Text == label && AutomationProperties.GetName(usage).Contains(label) &&
                ((string)((TextBlock)title.Children[1]).ToolTip).Contains(ThemeFields.Purpose(roles[i])) &&
                AutomationProperties.GetName(w.Inputs[key]) == $"{label} hex color" &&
                AutomationProperties.GetName(w.Cells[("surface", key)]).Contains(label),
                $"Missing {label} label or accessible name");
            usage.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(w.RoleFilter.SelectedValue as string == key &&
                (string)((ComboBoxItem)w.RoleFilter.SelectedItem).Content == label &&
                ThemeFile.Roles.All(role => ((Grid)w.Cells[(role, key)].Parent).Visibility ==
                    (w.Session.Themes[SelectedThemeIndex(w)]!["roles"]![role]!.ToString() == key
                        ? Visibility.Visible : Visibility.Collapsed)), "Role filter lost its swatch mapping");
            usage.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(w.RoleFilter.SelectedIndex == 0 && w.RoleCount.Text.EndsWith("40"), "Role filter did not clear");
        }
        w.RoleFilter.SelectedIndex = 3;
        w.Cells[("primaryAction", "s5")].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(w.RoleFilter.SelectedValue as string == "s3" && w.SwatchTitle.Text != "Primary action" &&
            (string)((ComboBoxItem)w.RoleFilter.SelectedItem).Content == w.SwatchTitle.Text &&
            AutomationProperties.GetName(w.Inputs["s5"]) == "Primary action hex color",
            "Role reassignment left stale swatch names or changed the filter");
        w.CancelEdit(w, new RoutedEventArgs());
        w.SelectTab(2);
        Check(w.SwatchTitle.Text == "Primary action", "Discard must restore the role name");
    }

    private static void TestSidebarAppearance(MainWindow w)
    {
        var rows = w.Themes.Items.Cast<MainWindow.SidebarItem>();
        void Toggle()
        {
            w.AppearanceButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Capture(w, null, "");
        }

        w.Palettes.Switch(AppAppearance.Dark);
        w.Start(PaletteLibrary.DefaultPath);
        Check(w.IsDark && rows.All(item => item.Row.Dark), "Open did not load every dark variant.");
        w.FindTheme.Text = "Sky";
        w.SelectTab(1);
        Toggle();
        Check(!w.IsDark && rows.All(item => !item.Row.Dark) && w.FindTheme.Text == "Sky" &&
            w.ThemeName.Text == "Sky" && w.Appearance.Text == "Light theme" && w.LinkField.IsVisible,
            "Toolbar switch lost search, tab, selection or the matching preview.");
        w.FindTheme.Clear();
        MainWindow.SidebarItem Sky() => rows.Single(item => item.Row.Name == "Sky");
        Sky().Toggle!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.Palettes.Select(w.Palettes.Themes.First(theme => !theme.Dark).Id);
        Capture(w, null, "");
        Check(Sky().IsSelected && Sky().Row.Dark && !w.IsDark, "A same-mode palette reset a manual switch.");
        w.Themes.SelectedItems.Add(rows.First());
        w.Palettes.Select(w.Palettes.Themes.First(theme => theme.Dark).Id);
        Capture(w, null, "");
        Check(w.IsDark && rows.All(item => item.Row.Dark) && w.MultiSelection.IsVisible &&
            w.Themes.SelectedItems.Count == 2 && rows.First().IsSelected && Sky().IsSelected && !w.Session.Dirty,
            "Applying a dark palette lost the multiple selection or failed to update pairs.");

        w.Themes.UnselectAll();
        w.Themes.SelectedIndex = 0;
        int dark = SelectedThemeIndex(w);
        int light = rows.First().Row.PartnerIndex;
        w.Inputs["description"].Text = "Pending dark edit";
        Toggle();
        Check(SelectedThemeIndex(w) == dark && w.Inputs["description"].Text == "Pending dark edit" &&
            w.DraftActions.IsVisible && rows.Skip(1).All(item => !item.Row.Dark),
            "A pending edit should protect only its own variant.");
        w.CancelEdit(w, new RoutedEventArgs());
        Check(SelectedThemeIndex(w) == light && !w.Session.Dirty && w.Appearance.Text == "Light theme",
            "Cancel did not return the pair to light mode.");
        w.Inputs["description"].Text = "Pending light edit";
        Toggle();
        w.ApplyEdit(w, new RoutedEventArgs());
        Check(SelectedThemeIndex(w) == dark && w.Appearance.Text == "Dark theme" &&
            w.Session.Themes[light]!["description"]!.ToString() == "Pending light edit" &&
            w.Inputs["description"].Text != "Pending light edit", "Apply redirected the edit or left the wrong variant visible.");
    }

    private static void TestLinks(MainWindow w, string? folder)
    {
        var original = w.Session.Document.DeepClone();
        MainWindow.SidebarItem Row(int i) => (MainWindow.SidebarItem)w.Themes.Items[i];
        void Switch(int i) => Row(i).Toggle!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var defaults = PaletteLibraryTests.DefaultNames;
        var names = defaults.Order(StringComparer.CurrentCultureIgnoreCase).ToArray();
        int sky = Array.IndexOf(names, "Sky");
        int strawberry = Array.IndexOf(names, "Strawberry");
        int darkSky = names.Length * 2 - 1;
        Check(w.Themes.Items.Cast<MainWindow.SidebarItem>().Select(item => item.Row.Name).SequenceEqual(names) &&
            w.Count.Text == $"Themes  {names.Length}" && Row(0).Row.Index == 2 && Row(0).IsSelected &&
            Row(0).Toggle is { Focusable: true } && AutomationProperties.GetName(Row(0).Toggle!).Contains("Dark"),
            "Missing paired theme rows or inaccessible variant button.");
        var appMode = w.Palettes.Mode;
        w.SelectTab(1);
        Switch(sky);
        Capture(w, folder, "sidebar-dark");
        Check(w.Themes.SelectedIndex == sky && w.LinkField.IsVisible && Row(sky).Row.Index == darkSky &&
            w.ThemeName.Text == "Sky" && w.Appearance.Text == "Dark theme" &&
            w.Inputs["s1"].Text == w.Session.Themes[darkSky]!["swatches"]!["s1"]!.ToString() &&
            !w.Session.Dirty && w.Palettes.Mode == appMode && w.Palettes.Selected == null,
            "Switch did not load the dark editor independently of the toolbar.");
        w.SelectTab(0);
        Check(!w.Comparing && w.CompareToggle.IsEnabled && !w.ReferencePreview.IsVisible, "Expected one gallery");
        w.Inputs["s3"].Text = "#6ED9C2";
        Capture(w, folder, "sky-single");
        PressSpace(w, w.CompareToggle);
        Capture(w, folder, "sky-compare");
        if (!SystemParameters.HighContrast)
        {
            w.Palettes.Switch(AppAppearance.Dark);
            WaitForFade(w);
            Capture(w, folder, "sky-dark-compare");
            w.Palettes.Switch(AppAppearance.Light);
            WaitForFade(w);
        }
        // Fluent replaces the scroll viewer template on a mode change. Even
        // when animations are disabled, let WPF reattach both panes first.
        Capture(w, null, "");
        Check(w.Comparing && w.ReferencePreview.IsVisible && !w.ReferencePreview.IsHitTestVisible &&
            w.Preview.ActualWidth > 230 && w.ReferencePreview.ActualWidth > 230,
            $"Protected pair: comparing={w.Comparing}, visible={w.ReferencePreview.IsVisible}, " +
            $"interactive={w.ReferencePreview.IsHitTestVisible}, widths={w.Preview.ActualWidth}/{w.ReferencePreview.ActualWidth}");
        PressSpace(w, w.EditReference);
        Check(Row(sky).Row.Index != darkSky && w.Inputs["s3"].Text != "#6ED9C2" && !w.LinkField.IsEnabled,
            "Wrong draft loaded or link unlocked");
        w.Inputs["s3"].Text = "#00";
        PressSpace(w, w.CompareToggle);
        Capture(w, null, "");
        Check(!w.Comparing && !w.ReferencePreview.IsVisible && w.Inputs["s3"].Text == "#00" &&
            w.Preview.ActualWidth > 460 && w.OtherDraft.IsVisible, "Turning comparison off lost the active draft");
        PressSpace(w, w.OtherDraft);
        Check(w.Inputs["s3"].Text == "#6ED9C2" && !w.Comparing, "Resume did not reopen the hidden draft");
        Switch(sky);
        Check(w.Inputs["s3"].Text == "#00" && !w.Comparing, "Sidebar toggle lost unfinished input");
        PressSpace(w, w.CompareToggle);
        Capture(w, null, "");
        PressSpace(w, w.EditReference);
        Check(w.Inputs["s3"].Text == "#6ED9C2" && !w.Session.Dirty, "Draft lost on switch");
        w.CancelEdit(w, new RoutedEventArgs());
        PressSpace(w, w.EditReference);
        Check(w.Inputs["s3"].Text == "#00" && w.LinkField.IsEnabled, "Cancel altered the reference draft");
        w.CancelEdit(w, new RoutedEventArgs());
        if (w.Comparing) PressSpace(w, w.CompareToggle);
        Switch(sky);
        w.Inputs["name"].Text = "Pending dark edit";
        Switch(0);
        w.Themes.SelectedIndex = 1;
        Check(Row(sky).Toggle!.IsEnabled && !Row(0).Toggle!.IsEnabled && w.Themes.SelectedIndex == sky && w.Inputs["name"].Text == "Pending dark edit",
            "Switching or selecting a row redirected an open draft.");
        w.CancelEdit(w, new RoutedEventArgs());
        Check(Row(sky).Row.Index == darkSky && Row(sky).Toggle!.IsEnabled, "Cancel forgot which variant was edited.");
        w.FindTheme.Text = "deep pine";
        Check(w.Themes.SelectedIndex == 0 && Row(0).Row.Index == 3 && w.Appearance.Text == "Dark theme",
            "Search did not find the hidden variant.");
        w.FindTheme.Clear();
        w.Themes.SelectedItems.Add(Row(sky));
        var exports = Directory.CreateTempSubdirectory();
        try
        {
            RunOnDispatcher(() => w.ExportSelected(exports.FullName));
            var files = exports.GetFiles();
            Check(files.Select(f => f.Name).Order().SequenceEqual(["Apple.json", "Sky.json"]) &&
                files.All(file => ThemeFile.Read(file.FullName, out _)["themes"]!.AsArray().Count == 2),
                "Multi-export did not write one complete pair per selected row.");
        }
        finally { exports.Delete(true); }
        Switch(strawberry);
        Switch(strawberry);
        Check(w.Themes.SelectedItems.Count == 1 && Row(strawberry).Row.Index == 0 && JsonNode.DeepEquals(original, w.Session.Document),
            "Switching variants changed the file or kept an unrelated selection.");
        w.SelectTab(1);
        Capture(w, folder, "linked");
        Check(w.LinkField.IsVisible && w.LinkField.Items.Count == 2 && w.LinkField.SelectedIndex == 1 &&
            w.LinkField.Text == "Strawberry" && AutomationProperties.GetName(w.LinkField) == "Linked dark theme",
            "Missing link selector or wrong opposite theme.");
        w.LinkField.SelectedIndex = 0;
        Check(w.Title.StartsWith('*') && JsonNode.DeepEquals(original, w.Session.Document), "Unlink escaped the draft.");
        w.LinkField.SelectedIndex = 1;
        Check(!w.Title.StartsWith('*'), "Restoring the original partner left unsaved changes.");
        var appearance = w.Identity.Children.Cast<Grid>().SelectMany(row => row.Children.OfType<ComboBox>())
            .Single(box => AutomationProperties.GetName(box) == "Theme appearance");
        appearance.SelectedIndex = 1;
        Check(w.LinkField.SelectedIndex == 0 && AutomationProperties.GetName(w.LinkField) == "Linked light theme",
            "Appearance left a same-mode link.");
        w.CancelEdit(w, new RoutedEventArgs());
        Check(!w.Session.Dirty && w.LinkField.SelectedIndex == 1, "Cancel lost the existing partner.");
        w.LinkField.SelectedIndex = 0;
        w.ApplyEdit(w, new RoutedEventArgs());
        Check(w.Session.Dirty && w.Themes.Items.Count == names.Length + 1 &&
            Row(strawberry).Toggle == null && Row(strawberry + 1).Toggle == null &&
            Row(strawberry).Row.Index == 0 && Row(strawberry + 1).Row.Index == 1 &&
            w.Session.Themes.Take(2).All(t => t!["pairedThemeId"] == null),
            "Unlink left a reference.");
        w.Themes.SelectedIndex = strawberry + 1;
        w.LinkField.SelectedIndex = 1;
        w.ApplyEdit(w, new RoutedEventArgs());
        Check(JsonNode.DeepEquals(original, w.Session.Document) && w.Themes.Items.Count == names.Length &&
            Row(strawberry).Row.Index == 1 && w.Themes.SelectedIndex == strawberry, "Re-link lost the selected variant.");
        int grape = Array.IndexOf(names, "Grape");
        int lightGrape = Array.IndexOf(defaults, "Grape") * 2;
        Switch(grape);
        w.Inputs["name"].Text = "apricot at night";
        w.ApplyEdit(w, new RoutedEventArgs());
        Check(w.Session.Themes[lightGrape + 1]!["name"]!.ToString() == "apricot at night" &&
            w.Session.Themes[lightGrape]!["name"]!.ToString() == "Grape" && Row(1).Row.Index == lightGrape + 1 &&
            Row(1).IsSelected && Row(strawberry).Row.Index == 1, "Apply targeted the wrong variant or reset another pair.");
        Switch(1);
        Check(w.ThemeName.Text == "Grape" && Row(grape).Row.Index == lightGrape && Row(grape).IsSelected,
            "Switching variants failed to move the renamed pair back to Grape.");
        w.FindTheme.Text = "apricot at night";
        Check(Row(1).IsSelected && Row(1).Row.Index == lightGrape + 1, "Search did not re-sort the matched variant.");
        w.FindTheme.Clear();
        Check(Row(1).IsSelected && w.ThemeName.Text == "apricot at night", "Clearing search lost selection.");
    }

    private static void TestWindow(string input, string? folder)
    {
        var recent = new RecentCollection(Path.Combine(Path.GetDirectoryName(input)!, "settings"));
        var w = new MainWindow(recent) { ShowInTaskbar = false, ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = 0 };
        w.ShowCollection(null);
        Capture(w, folder, "defaults");
        TestCorner(w);
        if (!SystemParameters.HighContrast) TestSidebarAppearance(w);
        w.Palettes.Switch(AppAppearance.Light);
        w.Start(PaletteLibrary.DefaultPath);
        if (SystemParameters.HighContrast && w.IsDark)
        {
            foreach (var linkedRow in w.Themes.Items.Cast<MainWindow.SidebarItem>().ToArray())
                linkedRow.Toggle!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            w.Themes.SelectedIndex = 0;
        }
        TestLinks(w, folder);
        w.Start(null);
        RunOnDispatcher(async () => await w.ImportFiles([input], _ => throw new Exception("Unexpected matches")));
        int pairs = PaletteLibraryTests.DefaultNames.Length;
        Check(w.Session.Path == null && w.Session.Dirty && w.Session.Themes.Count == 2 * pairs + 22 &&
            w.Themes.Items.Count == pairs + 22 && SelectedThemeIndex(w) == 2 * pairs && w.Workspace.IsVisible,
            "Import into an unsaved collection failed");
        w.Start(input);
        w.ChangeAppearance(reset: true);
        WaitForFade(w);
        Check(w.Status.Text == "", "Unexpected status on first load");
        Check(w.Themes.Items.Count == 22 && w.Palette.Children.Count == 5 && w.Cells.Count == 200, "Fields missing");
        Check(!w.CompareToggle.IsEnabled && !w.Comparing, "Unpaired theme offered comparison");
        Capture(w, folder, "collection");
        TestAppearance(w);
        TestToolbar(w, folder);
        RunOnDispatcher(() => TestTransfers(w, input, folder));
        Console.WriteLine("Appearance and sidebar transfer tests passed");
        Capture(w, null, "");
        Check(w.Inputs["s1"].ActualWidth > 80, "Swatch too small");
#pragma warning disable WPF0001
        Application.Current.ThemeMode = ThemeMode.Light;
        for (int i = 0; i < 22; i++) w.Themes.SelectedIndex = i;
        w.Themes.SelectedIndex = 1;
        w.SelectTab(2);
        TestColorLabels(w);
        Capture(w, folder, "roles");
        foreach (var key in ThemeFile.Swatches) CheckColorHeadings(w, key, w.Inputs[key].Text);
        Application.Current.ThemeMode = ThemeMode.Dark;
#pragma warning restore WPF0001
        w.Create(w, new RoutedEventArgs());
        Check(!w.FindTheme.IsEnabled && !w.CreateButton.IsEnabled, "Edit navigation enabled");
        w.AskToSave = () => MessageBoxResult.Cancel;
        Check(!w.CanLeave() && !w.FindTheme.IsEnabled && !w.CreateButton.IsEnabled, "Cancel did not protect draft");
        w.AskToSave = () => MessageBoxResult.No;
        Check(w.CanLeave() && !w.Session.Dirty, "Discard saved unexpectedly");
        w.CancelEdit(w, new RoutedEventArgs());
        Check(!w.Session.Dirty && w.Themes.Items.Count == 22, "Cancel leaked");
        w.Create(w, new RoutedEventArgs());
        w.Inputs["name"].Text = "Sample variation";
        Check(w.Tabs.Children.Count == 3 && w.Identity.Children.Count == 5 &&
            !new[] { "id", "sourceOrder", "hover", "pressed", "selected", "focus", "disabled" }.Any(w.Inputs.ContainsKey),
            "Unexpected editor fields or tabs");
        Check(w.Inputs["description"].Text == "" && w.Inputs["scrimOpacity"].Text == "0.48" &&
            AutomationProperties.GetName(w.Inputs["scrimOpacity"]).Contains("Dialog background dimming"),
            "Missing optional field defaults or dimming label");
        Check(!w.Inputs.ContainsKey("collectionVersion"), "Unexpected collection version field");
        Check(w.Surface.RowDefinitions.Count == 2 && w.Toolbar.IsAncestorOf(w.Status)
            && !w.CanvasScroll.IsAncestorOf(w.Toolbar), "Expected a fixed toolbar and no footer");
        w.Inputs["s1"].Text = "#AACC00";
        w.Cells[("appBackground","s5")].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.Inputs["scrimOpacity"].Text = "0";
        w.ApplyEdit(w, new RoutedEventArgs());
        var variation = w.Session.Themes[22]!.AsObject();
        string id = variation["id"]!.GetValue<string>();
        Check(id.Length > 0 && w.Session.Themes.Take(22).All(t => t!["id"]!.ToString() != id) &&
            !variation.ContainsKey("description") && variation["scrimOpacity"]!.GetValue<double>() == 0 &&
            w.Inputs["description"].Text == "", "Variation lost its identity, empty description handling or zero dimming");
        w.Inputs["name"].Text = "Sample";
        const string description = "  Soft evening colors  ";
        w.Inputs["description"].Text = description;
        w.Inputs["scrimOpacity"].Text = "0.61";
        w.ApplyEdit(w, new RoutedEventArgs());
        var item = w.Session.Themes[22]!;
        Check(item["name"]!.ToString() == "Sample" && item["swatches"]!["s1"]!.ToString() == "#AACC00"
            && item["roles"]!["appBackground"]!.ToString() == "s5" &&
            item["scrimOpacity"]!.GetValue<double>() == .61 && item["id"]!.ToString() == id &&
            item["description"]!.ToString() == description && item["treatments"] == null &&
            item["sourceOrder"] == null, "Editor failed");
        w.AskToSave = () => MessageBoxResult.Yes;
        Check(w.CanLeave() && !w.Session.Dirty, "Save prompt failed");
        Capture(w, folder, "saved");
        Check(w.Status.Text == "Saved" && w.StatusIcon.IsVisible, "Missing save confirmation");
        RunOnDispatcher(async () => await Task.Delay(3300));
        Check(w.Status.Text == "" && !w.StatusIcon.IsVisible, "Saved did not expire");
        w.Start(input);
        Check(w.Themes.Items.Count == 23, "UI reopen failed");
        Check(w.Status.Text == "", "Unexpected status after reopen");
        StorageTests.CheckCurrentFile(input, w.Session.Document);
        w.FindTheme.Text = "EVENING";
        Check(w.Themes.SelectedIndex == 0 && SelectedThemeIndex(w) == 22 && w.Inputs["description"].Text == description &&
            w.Session.Themes[22]!["id"]!.ToString() == id &&
            !((ListBoxItem)w.Themes.SelectedItem).ToolTip.ToString()!.Contains(id),
            "Description search, tooltip or stable identity failed after reopening");
        w.FindTheme.Clear();
        w.Themes.SelectedItem = SidebarRow(w, 0);
        w.Picker.Hue.Value = 200;
        w.Picker.Saturation.Value = 77;
        w.Picker.Brightness.Value = 64;
        Check(w.Inputs["s3"].Text == w.Picker.Hex && w.SwatchTitle.Text == "Primary action", "Incorrect picker label or preview");
        CheckColorHeadings(w, "s3", w.Picker.Hex);
        Capture(w, folder, "picker");
        string valid = w.Picker.Hex;
        w.Inputs["s3"].Text = "#33";
        CheckColorHeadings(w, "s3", valid);
        Check(w.Picker.Hex == valid && w.Status.Text.Contains("six-digit") && w.Status.Text.Contains("Primary action"), "Invalid hex must preserve last color");
        w.Inputs["s3"].Text = "#3366cc";
        Check(w.Picker.Hex == "#3366cc", "Hex entry failed");
        w.CancelEdit(w, new RoutedEventArgs());
        w.Width = 880;
        w.Height = 600;
        w.SelectTab(1);
        Capture(w, folder, "small");
        Check(w.Appearance.ActualWidth >= 55 && w.ThemeName.ActualWidth > 40, "Compact header clipped the active variant");
        Check(w.Inputs["scrimOpacity"].IsVisible && w.Inputs["scrimOpacity"].ActualWidth > 90 &&
            w.LinkField.IsVisible && w.LinkField.ActualWidth > 90,
            "Dimming control is inaccessible in compact Details");
        w.Width = 700;
        w.Height = 490;
        Capture(w, null, "scaled");
        Check(w.CanvasScroll.ScrollableWidth > 0 && w.CanvasScroll.ScrollableHeight > 0, "Small screen inaccessible");
        Check(InCorner(w, 6, 6), "Corner is unavailable at small window sizes");
        w.Width = w.MinWidth;
        Capture(w, null, "");
        var button = w.SaveButton.TranslatePoint(new Point(w.SaveButton.ActualWidth / 2,
            w.SaveButton.ActualHeight / 2), w.CanvasScroll);
        w.CanvasScroll.ScrollToHorizontalOffset(button.X - 6);
        w.CanvasScroll.ScrollToVerticalOffset(button.Y - 6);
        Capture(w, null, "scrolled");
        Check(InCorner(w, 6, 6), "Corner moved with the toolbar");
        w.Close();
    }

    private static void TestPreviewHeader(MainWindow w, string? folder)
    {
        var detached = w.Floating;
        Window window = (Window?)detached ?? w;
        var header = detached?.Header ?? w.PreviewBar;
        var action = detached?.Dock ?? w.PopButton;
        double original = window.Width;
        bool floating = detached != null;
        int[] widths = floating ? [480, 700, 880, 896, 1400] : [560, 700, 880, 1024, 1296, 1600];
        foreach (int width in widths)
        {
            window.Width = width;
            string name = (floating ? "detached-" : "docked-") + width;
            Capture(window, folder, name);
            CheckHeader(name, header.ActualWidth >= 540);
        }
        header.LayoutTransform = new ScaleTransform(1.5, 1.5);
        window.Width = floating ? 480 : 700;
        Capture(window, folder, floating ? "detached-scaled" : "docked-scaled");
        CheckHeader("scaled", false);
        header.ClearValue(FrameworkElement.LayoutTransformProperty);
        window.Width = original;
        Capture(window, null, "");

        void CheckHeader(string name, bool expectSingleRow)
        {
            Rect Bounds(FrameworkElement item) => item.TransformToAncestor(window)
                .TransformBounds(new Rect(item.RenderSize));
            var bounds = Bounds(header);
            Check(bounds.X >= 0 && bounds.Right <= Bounds((FrameworkElement)header.Parent).Right + 1 &&
                bounds.Bottom <= Bounds(w.Preview).Top + 1, $"Offscreen header at {name}");
            var items = w.StateButtons.Values.Cast<FrameworkElement>().Append(w.CompareToggle).ToArray();
            Check(action.Focusable && action.IsVisible && w.CompareToggle.Focusable &&
                w.Readings.All(t => t.IsVisible && t.Text.Contains(":1") &&
                    (t.Text.EndsWith("✓") || t.Text.EndsWith("⚠")) &&
                    AutomationProperties.GetName(t).Contains("to 1") && ((StackPanel)t.Parent).ToolTip != null &&
                    Bounds(t).Top >= Bounds(w.Preview).Bottom - 1), $"Incomplete preview controls at {name}");
            bounds.Inflate(2, 2);
            foreach (var item in items)
            {
                Check(item.IsVisible && header.IsAncestorOf(item) && bounds.Contains(Bounds(item)) &&
                    item.ActualWidth > 10 && item.ActualHeight > 10, $"Clipped {item} at {name}");
                foreach (var other in items.TakeWhile(x => x != item))
                {
                    var overlap = Rect.Intersect(Bounds(item), Bounds(other));
                    Check(overlap.Width <= 1 || overlap.Height <= 1, $"Overlapping header at {name}");
                }
            }
            if (expectSingleRow)
            {
                var left = Bounds(w.CompareToggle);
                var first = Bounds(w.StateButtons["Normal"]);
                Check(left.Right <= first.Left && left.Bottom > first.Top && first.Bottom > left.Top,
                    $"Wrapped preview at {name}");
            }
        }
    }

    private static void PressSpace(Window window, ButtonBase button)
    {
        foreach (var evt in new[] { Keyboard.KeyDownEvent, Keyboard.KeyUpEvent })
            button.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, Key.Space)
                { RoutedEvent = evt });
    }

    private static void TestWindows(string input, string? folder, string? sample)
    {
        var recent = new RecentCollection(Path.Combine(Path.GetDirectoryName(input)!, "layout-tests"));
        MainWindow Launch(string? argument)
        {
            var win = new MainWindow(recent) { ShowInTaskbar = false, ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = 0 };
            win.ShowCollection(argument);
            return win;
        }
        var w = Launch(input);
        w.FindTheme.Text = "test-theme-12";
        Check(SelectedThemeIndex(w) == 11 && w.ThemeName.Text == "Test Theme 12", "Filter lost original index");
        w.FindTheme.Text = "no matches";
        Check(w.Themes.SelectedIndex == -1 && !w.ExportOne.IsEnabled, "Hidden selection");
        w.FindTheme.Clear();
        w.Themes.SelectedIndex = 0;
        if (folder != null && sample != null)
        {
            w.Start(sample);
            w.Themes.SelectedIndex = Math.Min(2, w.Themes.Items.Count - 1);
        }
        Capture(w, folder, "docked");
        Check(w.AppearanceButton.TranslatePoint(new Point(), w.Toolbar).X < 2 &&
            w.Themes.ToolTip.ToString()!.Contains("Ctrl or Shift") &&
            w.Themes.TranslatePoint(new Point(0, w.Themes.ActualHeight), w.Sidebar).Y >= w.Sidebar.ActualHeight - 9 &&
            w.Workspace.ColumnDefinitions.Count == 2 && w.Inspector.IsVisible && w.Palette.Rows == 5, "Toolbar, sidebar or editor space not recovered");
        TestPreviewHeader(w, folder);
        PressSpace(w, w.PopButton);
        Check(w.Floating != null, "Keyboard pop out failed");
        var gallery = w.Floating!;
        w.PopOut(w, new RoutedEventArgs());
        Check(gallery == w.Floating && Window.GetWindow(w.Preview) == gallery, "Duplicate or misplaced preview");
        TestPreviewHeader(w, folder);
        Check(gallery.Title == $"{w.ThemeName.Text} ({w.Appearance.Text}) — Live preview — JAM Theme Builder", "Detached title");
        PressSpace(gallery, w.StateButtons["Hover"]);
        Check(w.StateButtons["Hover"].IsChecked == true && AutomationProperties.GetName(w.Readings[1]).Contains("primary hover"),
            "Keyboard state did not update contrast");
        PressSpace(gallery, gallery.Dock);
        Check(w.Floating == null && w.StateButtons["Hover"].IsChecked == true, "Keyboard dock lost state");
        w.PopOut(w, new RoutedEventArgs());
        gallery = w.Floating!;
        Check(w.StateButtons["Hover"].IsChecked == true, "Second pop out lost state");
        PressSpace(gallery, w.StateButtons["Normal"]);
        foreach (var (width, height) in new[] { (1024, 700), (1920, 1080), (1280, 800) })
        {
            w.Width = width;
            w.Height = height;
            Capture(w, folder, "editor-" + width);
            foreach (DockPanel swatch in w.Palette.Children)
            {
                var title = (DockPanel)swatch.Children[0];
                var count = (Button)title.Children[0];
                var label = (TextBlock)title.Children[1];
                Check(count.TranslatePoint(new Point(), title).X - label.ActualWidth >= 2 &&
                    ((string)count.ToolTip).Contains(label.Text), $"Crowded color heading at {width}");
            }
            foreach (var key in ThemeFile.Swatches) CheckColorHeadings(w, key, w.Inputs[key].Text);
            Check(w.Cells.Values.All(c => c.IsVisible && c.ActualWidth > 12 && c.ActualHeight > 12)
                && w.Inputs.Values.All(t => t.IsVisible) && w.Picker.IsVisible, "Detached controls missing");
            Check(w.CanvasScroll.ScrollableHeight == 0 && w.CanvasScroll.ScrollableWidth == 0 &&
                w.RoleScroll.ScrollableHeight == 0, $"Scroll at {width}: {w.RoleScroll.ScrollableHeight}");
        }
        Capture(gallery, folder, "gallery");
#pragma warning disable WPF0001
        Application.Current.ThemeMode = ThemeMode.Light;
        Capture(w, folder, "editor-light");
        Capture(gallery, folder, "gallery-light");
        if (!SystemParameters.HighContrast)
        {
            Check((string)w.AppearanceButton.Content == "\uE706" && ((SolidColorBrush)gallery.Background).Color.R > 128,
                "Window surfaces did not follow appearance");
            Check(new CollectionSession().Create(-1)["appearance"]!.ToString() == "light", "Starter palette ignored light appearance");
        }
        Application.Current.ThemeMode = ThemeMode.Dark;
        Capture(w, null, "");
        if (!SystemParameters.HighContrast)
        {
            Check((string)w.AppearanceButton.Content == "\uE708" && ((SolidColorBrush)gallery.Background).Color.R < 128,
                "Window surfaces did not follow dark appearance");
            Check(new CollectionSession().Create(-1)["appearance"]!.ToString() == "dark", "Starter palette ignored dark appearance");
        }
        Application.Current.ThemeMode = ThemeMode.System;
#pragma warning restore WPF0001
        Check(!w.Session.Dirty && w.DraftActions.Visibility == Visibility.Collapsed, "System change edited collection");
        w.Themes.SelectedItems.Add(w.Themes.Items[w.Themes.SelectedIndex == 0 ? 1 : 0]);
        Capture(gallery, folder, "multi-preview");
        Check(!gallery.Gallery.IsVisible && gallery.Empty.IsVisible && !w.CompareToggle.IsVisible &&
            w.StateButtons.Values.All(b => !b.IsVisible) && gallery.Dock.IsVisible && gallery.Title == "Live preview — JAM Theme Builder",
            $"Stale preview with {w.Themes.SelectedItems.Count} themes, gallery {gallery.Gallery.Visibility}, empty {gallery.Empty.Visibility}");
        w.Themes.UnselectAll();
        w.Themes.SelectedIndex = 0;
        Capture(gallery, null, "");
        Check(gallery.Gallery.IsVisible, "Preview missing after selection");
        w.TogglePicker.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(w.Picker.IsVisible, "Full editor did not keep picker visible");
        foreach (string state in new[] { "Normal", "Hover", "Focus", "Disabled", "Pressed" })
        {
            w.StateButtons[state].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(w.StateButtons[state].IsChecked == true && w.StateButtons[state].Focusable &&
                w.StateButtons.Values.Count(b => b.IsChecked == true) == 1, $"Preview state unavailable: {state}");
        }
        w.FindRole.Text = "primary action";
        Check(w.RoleCount.Text.Contains("2 of 40"), "Role search");
        w.FindRole.Clear();
        w.Inputs["name"].Text = "Updated";
        w.Inputs["s3"].Text = "#51C4BC";
        w.Cells[("primaryAction", "s3")].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(gallery.Title == $"Updated ({w.Appearance.Text}) — Live preview — JAM Theme Builder" && w.StateButtons["Pressed"].IsChecked == true, "Preview not synchronized");
        w.ResetButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(w.Inputs["s3"].Text != "#51C4BC", "Reset failed");
        CheckColorHeadings(w, "s3", w.Inputs["s3"].Text);
        w.Inputs["s3"].Text = "#0";
        gallery.Close();
        Capture(w, null, "");
        Check(w.Floating == null && w.Preview.IsVisible && w.Inputs["s3"].Text == "#0" && w.DraftActions.IsVisible,
            "Window close lost draft");
        w.PopOut(w, new RoutedEventArgs());
        w.AskToSave = () => MessageBoxResult.Cancel;
        w.Close();
        Check(w.IsVisible && w.Floating!.IsVisible, "Cancelled close lost preview");
        w.AskToSave = () => MessageBoxResult.No;
        w.ChangeAppearance(reset: false);
        var remembered = recent.LoadAppearance();
        Check(remembered != AppAppearance.System, "Appearance choice not persisted");
        w.Close();
        var saved = recent.LoadWindows();
        Check(saved.Detached && saved.Main != null && saved.Preview != null, "Detached layout not saved");
        var restored = Launch(null);
#pragma warning disable WPF0001
        if (!SystemParameters.HighContrast)
            Check(Application.Current.ThemeMode == (remembered == AppAppearance.Dark ? ThemeMode.Dark : ThemeMode.Light),
                "Appearance not restored on restart");
        restored.ChangeAppearance(reset: true);
        Check(recent.LoadAppearance() == AppAppearance.System && Application.Current.ThemeMode == ThemeMode.System,
            "Appearance reset was not remembered");
#pragma warning restore WPF0001
        Check(restored.Floating is { IsVisible: true } && restored.Inputs["s3"].Text != "#0", "Restart did not restore layout");
        restored.Floating!.Dock.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        restored.Close();
        Check(!recent.LoadWindows().Detached && recent.LoadWindows().Preview != null, "Docking lost preview placement");
        var docked = Launch(null);
        Check(docked.Floating == null, "Docked preference ignored");
        docked.FindTheme.Text = "no matches";
        while (docked.Session.Themes.Count > 0) docked.Session.Remove(0);
        docked.RefreshList(0);
        Check(!docked.Workspace.IsVisible && docked.Empty.IsVisible, "Clearing the last filtered theme");
        docked.AskToSave = () => MessageBoxResult.No;
        docked.Close();
    }

    private static bool InCorner(MainWindow w, double x, double y)
    {
        var p = w.TranslatePoint(new Point(x, y), w.Surface);
        return CornerClick.Contains(p.X, p.Y);
    }

    private static void TestCorner(MainWindow w)
    {
        foreach (double scale in new[] { 1, 1.25, 1.5, 2 })
        {
            w.Surface.LayoutTransform = new ScaleTransform(scale, scale);
            Capture(w, null, "");
            Check(InCorner(w, 0, 0) && InCorner(w, 7.99 * scale, 7.99 * scale)
                && !InCorner(w, -1, 6) && !InCorner(w, 6, 8 * scale),
                "Corner bounds changed with layout scale");
        }
        w.Surface.ClearValue(FrameworkElement.LayoutTransformProperty);
        Capture(w, null, "");
        foreach (bool closeButton in new[] { true, false })
        {
            var inspect = w.Dispatcher.InvokeAsync(() =>
            {
                var dialog = w.OwnedWindows.OfType<LicenseWindow>().Single();
                try
                {
                    w.ShowLicense();
                    Check(w.OwnedWindows.Count == 1 && dialog.IsVisible && dialog.Owner == w
                        && dialog.WindowStartupLocation == WindowStartupLocation.CenterOwner
                        && dialog.ResizeMode == ResizeMode.CanResize && dialog.Dismiss.IsCancel,
                        "Expected one owned, resizable dialog with Escape dismissal");
                    var text = dialog.Document;
                    Check(text.IsReadOnly && text.TextWrapping == TextWrapping.Wrap && text.VerticalOffset == 0
                        && text.Text.ReplaceLineEndings("\n") == LicenseDocument.Text.ReplaceLineEndings("\n"),
                        "Incorrect document or starting position");
                    dialog.Width = dialog.MinWidth;
                    dialog.Height = dialog.MinHeight;
                    dialog.UpdateLayout();
                    text.SelectAll();
                    Check(text.SelectionLength == text.Text.Length && text.ExtentHeight > text.ViewportHeight,
                        "License cannot be selected or scrolled");
                    if (closeButton)
                    {
                        var peer = new System.Windows.Automation.Peers.ButtonAutomationPeer(dialog.Dismiss);
                        ((System.Windows.Automation.Provider.IInvokeProvider)peer).Invoke();
                    }
                    else dialog.Close();
                }
                catch { dialog.Close(); throw; }
            }, DispatcherPriority.ApplicationIdle);
            w.ShowLicense();
            inspect.Task.GetAwaiter().GetResult();
            Check(w.OwnedWindows.Count == 0 && !w.Session.Dirty, "Dialog did not close cleanly");
        }
    }
}
