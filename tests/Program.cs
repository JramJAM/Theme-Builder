using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ThemesBuilder;

internal static class Program
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    [STAThread]
    private static void Main(string[] args)
    {
        StorageTests.Run();
        Console.WriteLine("Storage tests passed");
        var dir = Directory.CreateTempSubdirectory("Themes Builder é ");
        try
        {
            LibraryTests.Run();
            Console.WriteLine("Library tests passed");
            string input = LibraryTests.CopyThemes(dir.FullName);
#pragma warning disable WPF0001
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown, ThemeMode = ThemeMode.System };
#pragma warning restore WPF0001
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

    private static void TestWindow(string input, string? folder)
    {
        var w = new MainWindow { ShowInTaskbar = false, ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = 0 };
        w.Show();
        w.Start(input);
        Check(w.Themes.Items.Count == 22 && w.Palette.Children.Count == 5 && w.Roles.Children.Count == 40, "Fields missing");
        Capture(w, folder, "collection");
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
        var empty = Path.Combine(input, "empty");
        Directory.CreateDirectory(empty);
        w.Start(empty);
        Check(w.Themes.Items.Count == 0 && w.CreateButton.IsEnabled && !w.ExportOne.IsEnabled,
            "Empty library controls incorrect");
        w.Create(w, new RoutedEventArgs());
        Check(w.CanLeave() && Directory.GetFiles(empty, "*.json").Length == 1, "Create from empty failed");
        File.WriteAllText(Path.Combine(empty, "bad.json"), "{");
        w.Start(empty);
        Check(w.Themes.Items.Count == 1 && !w.ExportAll.IsEnabled && !w.SaveButton.IsEnabled &&
            !w.CreateButton.IsEnabled && w.Problems.IsVisible, "Partial library was writable");
        w.Start(input);
        Check(w.Themes.Items.Count == 23 && w.SaveButton.IsEnabled && w.ExportAll.IsEnabled, "Reload failed");
        w.Close();
    }
}
