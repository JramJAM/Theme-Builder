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
        if (SystemParameters.HighContrast)
        {
            Check(!w.ModeButton.IsEnabled, "Contrast override allowed");
            return;
        }
        bool startedDark = w.Moon.IsVisible;
        void Toggle() => w.ModeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Toggle();
        Capture(w, null, "");
        Check(app.ThemeMode == (startedDark ? ThemeMode.Light : ThemeMode.Dark) &&
            w.Sun.IsVisible == startedDark && w.Moon.IsVisible != startedDark, "Wrong current mode icon");
        Check(AutomationProperties.GetName(w.ModeButton).StartsWith(startedDark ? "Light" : "Dark"),
            "Toggle accessible name");
        Toggle();
        Capture(w, null, "");
        var choice = app.ThemeMode;
        Check(w.Moon.IsVisible == startedDark && w.Sun.IsVisible != startedDark, "Second toggle failed");
        w.RespectContrast(true);
        Check(!w.ModeButton.IsEnabled && app.ThemeMode == ThemeMode.System, "Windows contrast not prioritized");
        w.RespectContrast(false);
        Check(w.ModeButton.IsEnabled && app.ThemeMode == choice && !w.Session.Dirty, "Appearance changed session");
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
        Check(w.Themes.Items.Count == 22 && w.Palette.Children.Count == 5 && w.Roles.Children.Count == 40, "Fields missing");
        Capture(w, folder, "collection");
        TestAppearance(w);
        RunOnDispatcher(() => TestTransfers(w, input, folder));
        Console.WriteLine("Appearance and sidebar transfer tests passed");
        Check(((Button)((StackPanel)w.Palette.Children[0]).Children[0]).ActualWidth > 80, "Swatch too small");
#pragma warning disable WPF0001
        Application.Current.ThemeMode = ThemeMode.Light;
        for (int i = 0; i < 22; i++) w.Themes.SelectedIndex = i;
        w.Themes.SelectedIndex = 1;
        w.Tabs.SelectedIndex = 2;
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
        var name = (TextBox)((StackPanel)w.Identity.Children[0]).Children[1];
        name.Text = "Sample";
        var version = (TextBox)((StackPanel)w.Metadata.Children[2]).Children[1];
        version.Text = "3.4.5";
        var color = (TextBox)((StackPanel)w.Palette.Children[0]).Children[2];
        color.Text = "#AACC00";
        var role = (ComboBox)((StackPanel)w.Roles.Children[0]).Children[1];
        role.SelectedIndex = 4;
        var opacity = (TextBox)((StackPanel)w.Treatments.Children[5]).Children[1];
        opacity.Text = "0.61";
        w.ApplyEdit(w, new RoutedEventArgs());
        var item = w.Session.Themes[22]!;
        Check(item["name"]!.ToString() == "Sample" && item["swatches"]!["s1"]!.ToString() == "#AACC00"
            && item["roles"]!["appBackground"]!.ToString() == "s5" &&
            item["treatments"]!["scrimOpacity"]!.GetValue<double>() == .61, "Editor failed");
        w.AskToSave = () => MessageBoxResult.Yes;
        Check(w.CanLeave() && !w.Session.Dirty, "Save prompt failed");
        w.Start(input);
        Check(w.Themes.Items.Count == 23, "UI reopen failed");
        Check(w.Session.Document["collectionVersion"]!.ToString() == "3.4.5"
            && w.Status.Text == "Saved   ·   Example.json", "Version editing or status changed");
        string? callback = null;
        var picker = new ColorPicker("#C97C5D", hex => callback = hex)
        {
            ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000
        };
        picker.Show();
        picker.Hue.Value = 200;
        Check(callback == picker.Hex, "No picker preview");
        Capture(picker, folder, "picker");
        picker.HexInput.Text = "bad";
        Check(!picker.Accept.IsEnabled, "Invalid hex accepted");
        picker.HexInput.Text = "3366cc";
        Check(picker.Accept.IsEnabled && picker.Hex == "#3366CC", "Hex entry failed");
        picker.Close();
        w.Width = 880;
        w.Height = 600;
        w.Tabs.SelectedIndex = 1;
        Capture(w, folder, "small");
        w.Width = 700;
        w.Height = 490;
        Capture(w, null, "scaled");
        Check(w.CanvasScroll.ScrollableWidth > 0 && w.CanvasScroll.ScrollableHeight > 0, "Small screen inaccessible");
        Check(InCorner(w, 6, 6), "Corner is unavailable at small window sizes");
        w.Width = w.MinWidth;
        Capture(w, null, "");
        var button = w.ModeButton.TranslatePoint(new Point(w.ModeButton.ActualWidth / 2,
            w.ModeButton.ActualHeight / 2), w.CanvasScroll);
        w.CanvasScroll.ScrollToHorizontalOffset(button.X - 6);
        w.CanvasScroll.ScrollToVerticalOffset(button.Y - 6);
        Capture(w, null, "scrolled");
        Check(InCorner(w, 6, 6), "Corner moved with the toolbar");
        w.Close();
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
