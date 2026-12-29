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
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace JAMThemeBuilder;

internal static class Program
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
            TestWindow(input, args.FirstOrDefault());
            TestWindows(input, args.FirstOrDefault(), args.ElementAtOrDefault(1));
            app.Shutdown();
            Console.WriteLine("Window tests passed");
        }
        finally { dir.Delete(true); }
        Check(!Directory.Exists(dir.FullName), "Temporary directory remains");
    }

    private static void Capture(Window window, string? folder, string name)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        if (folder == null) return;
        var root = (FrameworkElement)window.Content;
        var image = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawRectangle(window.Background, null, new Rect(root.RenderSize));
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
        Check(w.SystemMode.Text.StartsWith("System ") && !w.Session.Dirty, "System appearance changed session");
#pragma warning restore WPF0001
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

    private static async Task TestTransfers(MainWindow w, string input, string? folder)
    {
        string dest = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(input)!, "Copies")).FullName;
        var original = w.Session.Document.DeepClone();
        Check(w.Themes.SelectionMode == SelectionMode.Extended, "Single selection only");
        w.Themes.SelectedItems.Add(w.Themes.Items[2]);
        Capture(w, folder, "multiple");
        Check(w.MultiSelection.IsVisible && !w.Workspace.IsVisible && !w.CreateButton.IsEnabled &&
            w.ExportOne.IsEnabled && w.SelectionTitle.Text == "2 themes selected", "Multiple selection UI");
        await w.ExportSelected(dest);
        string[] files = [Path.Combine(dest, "Test Theme 1.json"), Path.Combine(dest, "Test Theme 3.json")];
        Check(files.All(File.Exists) && !w.Session.Dirty && w.Session.Path == input, "Sidebar export failed");
        var pending = w.ImportFiles(files, _ => throw new Exception("Cancelled read prompted"));
        w.CancelTransfer.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await pending;
        Check(w.Status.Text == "Cancelled" && w.Toolbar.IsEnabled, "Cancel did not restore the toolbar");
        await w.ImportFiles(files, _ => MessageBoxResult.Cancel);
        Check(!w.Session.Dirty && w.Themes.SelectedItems.Count == 2 && w.ContentArea.IsEnabled,
            "Cancelled import changed selection");
        w.Themes.UnselectAll();
        Check(!w.ExportOne.IsEnabled && !w.Workspace.IsVisible, "No selection left export or editor enabled");
        w.Session.Remove(2);
        w.Session.Remove(0);
        w.RefreshList(0);
        await w.ImportFiles(files, _ => throw new Exception("Unexpected matches"));
        Check(w.Themes.Items.Count == 22 && w.Themes.SelectedIndex == 20 && w.Workspace.IsVisible &&
            w.Session.Dirty && w.Session.Path == input && w.ThemeName.Text == "Test Theme 1", "Import did not append");
        Check(JsonNode.DeepEquals(original["themes"]![2], w.Session.Themes[21]), "Round trip mismatch");
        w.Start(input);
        Check(JsonNode.DeepEquals(w.Session.Document, original), "Transfers wrote the working file");
    }

    private static void TestWindow(string input, string? folder)
    {
        var recent = new RecentCollection(Path.Combine(Path.GetDirectoryName(input)!, "settings"));
        var w = new MainWindow(recent) { ShowInTaskbar = false, ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = 0 };
        w.ShowCollection(null);
        Capture(w, folder, "empty");
        TestCorner(w);
        RunOnDispatcher(async () => await w.ImportFiles([input], _ => throw new Exception("Unexpected matches")));
        Check(w.Session.Path == null && w.Session.Dirty && w.Themes.Items.Count == 22 && w.Workspace.IsVisible,
            "Import into an unsaved collection failed");
        w.Start(input);
        Check(w.Status.Text == "Saved   ·   Example.json", "Unexpected status on first load");
        Check(w.Themes.Items.Count == 22 && w.Palette.Children.Count == 5 && w.Cells.Count == 200, "Fields missing");
        Capture(w, folder, "collection");
        TestAppearance(w);
        RunOnDispatcher(() => TestTransfers(w, input, folder));
        Console.WriteLine("Appearance and sidebar transfer tests passed");
        Capture(w, null, "");
        Check(w.Inputs["s1"].ActualWidth > 80, "Swatch too small");
#pragma warning disable WPF0001
        Application.Current.ThemeMode = ThemeMode.Light;
        for (int i = 0; i < 22; i++) w.Themes.SelectedIndex = i;
        w.Themes.SelectedIndex = 1;
        w.SelectTab(2);
        Capture(w, folder, "roles");
        Application.Current.ThemeMode = ThemeMode.Dark;
#pragma warning restore WPF0001
        w.Create(w, new RoutedEventArgs());
        Check(!w.Sidebar.IsEnabled, "Edit navigation enabled");
        w.AskToSave = () => MessageBoxResult.Cancel;
        Check(!w.CanLeave() && !w.Sidebar.IsEnabled, "Cancel did not protect draft");
        w.AskToSave = () => MessageBoxResult.No;
        Check(w.CanLeave() && !w.Session.Dirty, "Discard saved unexpectedly");
        w.CancelEdit(w, new RoutedEventArgs());
        Check(!w.Session.Dirty && w.Themes.Items.Count == 22, "Cancel leaked");
        w.Create(w, new RoutedEventArgs());
        w.Inputs["name"].Text = "Sample variation";
        Check(w.Tabs.Children.Count == 3 && w.Identity.Children.Count == 4 &&
            !new[] { "id", "sourceOrder", "hover", "pressed", "selected", "focus", "disabled" }.Any(w.Inputs.ContainsKey),
            "Unexpected editor fields or tabs");
        Check(w.Inputs["description"].Text == "" && w.Inputs["scrimOpacity"].Text == "0.48" &&
            AutomationProperties.GetName(w.Inputs["scrimOpacity"]).Contains("Dialog background dimming"),
            "Missing optional field defaults or dimming label");
        Check(!w.Inputs.ContainsKey("collectionVersion"), "Unexpected collection version field");
        var footer = (DockPanel)w.Status.Parent;
        Check(footer.Children.OfType<TextBlock>().All(t => t == w.Status || t == w.SystemMode),
            "Unexpected version indicators in the status bar");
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
        w.Start(input);
        Check(w.Themes.Items.Count == 23, "UI reopen failed");
        Check(w.Status.Text == "Saved   ·   Example.json", "Unexpected status after save");
        StorageTests.CheckCurrentFile(input, w.Session.Document);
        w.FindTheme.Text = "EVENING";
        Check(w.Themes.SelectedIndex == 22 && w.Inputs["description"].Text == description &&
            w.Session.Themes[22]!["id"]!.ToString() == id &&
            !((ListBoxItem)w.Themes.SelectedItem).ToolTip.ToString()!.Contains(id),
            "Description search, tooltip or stable identity failed after reopening");
        w.FindTheme.Clear();
        w.Themes.SelectedIndex = 0;
        w.Picker.Hue.Value = 200;
        w.Picker.Saturation.Value = 77;
        w.Picker.Brightness.Value = 64;
        Check(w.Inputs["s3"].Text == w.Picker.Hex, "No picker preview");
        Capture(w, folder, "picker");
        string valid = w.Picker.Hex;
        w.Inputs["s3"].Text = "#33";
        Check(w.Picker.Hex == valid && w.Status.Text.Contains("six-digit"), "Invalid hex must preserve last color");
        w.Inputs["s3"].Text = "#3366cc";
        Check(w.Picker.Hex == "#3366cc", "Hex entry failed");
        w.CancelEdit(w, new RoutedEventArgs());
        w.Width = 880;
        w.Height = 600;
        w.SelectTab(1);
        Capture(w, folder, "small");
        Check(w.Inputs["scrimOpacity"].IsVisible && w.Inputs["scrimOpacity"].ActualWidth > 90,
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
        Check(w.Themes.SelectedIndex == 11 && w.ThemeName.Text == "Test Theme 12", "Filter lost original index");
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
        w.PopOut(w, new RoutedEventArgs());
        var gallery = w.Floating!;
        w.PopOut(w, new RoutedEventArgs());
        Check(gallery == w.Floating && Window.GetWindow(w.Preview) == gallery, "Duplicate or misplaced preview");
        foreach (var (width, height) in new[] { (1024, 700), (1920, 1080), (1280, 800) })
        {
            w.Width = width;
            w.Height = height;
            Capture(w, folder, "editor-" + width);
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
            Check(w.SystemMode.Text == "System light" && ((SolidColorBrush)gallery.Background).Color.R > 128,
                "Window surfaces did not follow appearance");
            Check(new CollectionSession().Create(-1)["appearance"]!.ToString() == "light", "Starter palette ignored light appearance");
        }
        Application.Current.ThemeMode = ThemeMode.Dark;
        Capture(w, null, "");
        if (!SystemParameters.HighContrast)
        {
            Check(w.SystemMode.Text == "System dark" && ((SolidColorBrush)gallery.Background).Color.R < 128,
                "Window surfaces did not follow dark appearance");
            Check(new CollectionSession().Create(-1)["appearance"]!.ToString() == "dark", "Starter palette ignored dark appearance");
        }
        Application.Current.ThemeMode = ThemeMode.System;
#pragma warning restore WPF0001
        Check(!w.Session.Dirty && w.DraftActions.Visibility == Visibility.Collapsed, "System change edited collection");
        w.Themes.SelectedItems.Add(w.Themes.Items[w.Themes.SelectedIndex == 0 ? 1 : 0]);
        Capture(gallery, folder, "multi-preview");
        Check(!gallery.Gallery.IsVisible && gallery.Empty.IsVisible,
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
        Check(gallery.Heading.Text.StartsWith("Updated") && w.StateButtons["Pressed"].IsChecked == true, "Preview not synchronized");
        w.ResetButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(w.Inputs["s3"].Text != "#51C4BC", "Reset failed");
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
        w.Close();
        var saved = recent.LoadWindows();
        Check(saved.Detached && saved.Main != null && saved.Preview != null, "Detached layout not saved");
        var restored = Launch(null);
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
        var p = w.TranslatePoint(new Point(x, y), w.CanvasScroll);
        return CornerClick.Contains(p.X, p.Y);
    }

    private static void TestCorner(MainWindow w)
    {
        foreach (double scale in new[] { 1, 1.25, 1.5, 2 })
        {
            w.CanvasScroll.LayoutTransform = new ScaleTransform(scale, scale);
            Capture(w, null, "");
            Check(InCorner(w, 0, 0) && InCorner(w, 7.99 * scale, 7.99 * scale)
                && !InCorner(w, -1, 6) && !InCorner(w, 6, 8 * scale),
                "Corner bounds changed with layout scale");
        }
        w.CanvasScroll.ClearValue(FrameworkElement.LayoutTransformProperty);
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
