// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace JAMThemeBuilder;

internal static partial class Program
{
    private static void TestPalettes(string input, string? captures)
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(input)!, "palettes")).FullName;
        var defaults = Path.Combine(dir, "JAM Themes.json");
        File.Copy(PaletteLibrary.DefaultPath, defaults);
        var profile = new RecentCollection(Path.Combine(dir, "profile")) { SelectorDefaults = defaults };
        string source = Path.Combine(dir, "demo.json"), export = Path.Combine(dir, "copy.json");
        ThemeFile.Save(source, PaletteSamples.Create(), null);
        var author = new CollectionSession();
        author.Open(source);
        author.Export(export, null, null);
        var bytes = File.ReadAllBytes(input);
        MainWindow Launch()
        {
            var window = new MainWindow(profile) { ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = 0 };
            window.ShowCollection(input);
            return window;
        }
        var w = Launch();
        Capture(w, null, "");
        Check(w.PaletteButton.Focusable && AutomationProperties.GetName(w.PaletteButton) == "Color themes" &&
            w.PaletteButton.TranslatePoint(new Point(), w.Toolbar).X < 45, "Palette command is missing or misplaced");
        w.PopOut(w, new RoutedEventArgs());
        w.Inputs["name"].Text = "Keep my pending changes";
        w.Inputs["s2"].Text = "#73664C";
        var draft = w.Session.Document.DeepClone();
        var preview = ((SolidColorBrush)w.Preview.Background).Color;
        int selected = w.Themes.SelectedIndex;
        string title = w.Title;
        void CheckDraft()
        {
            Check(w.Inputs["name"].Text == "Keep my pending changes" && w.Inputs["s2"].Text == "#73664C" &&
                w.Title == title && title.StartsWith('*') && !w.Session.Dirty && w.DraftActions.IsVisible &&
                w.Themes.SelectedIndex == selected && w.Floating != null && JsonNode.DeepEquals(w.Session.Document, draft) &&
                ((SolidColorBrush)w.Preview.Background).Color == preview && File.ReadAllBytes(input).SequenceEqual(bytes),
                "An appearance change affected the editor or live sample");
        }
        static void KeyPress(UIElement item, Key key)
        {
            var args = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(item), 0, key)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            item.RaiseEvent(args);
            Check(args.Handled, $"Palette key {key} was ignored");
        }
        static void Dialog<T>(Window owner, Button open, Action<T> inspect) where T : Window
        {
            var test = owner.Dispatcher.InvokeAsync(() =>
            {
                var dialog = owner.OwnedWindows.OfType<T>().Single();
                try { inspect(dialog); }
                finally { if (dialog.IsVisible) dialog.Close(); }
            }, DispatcherPriority.ApplicationIdle);
            open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            test.Task.GetAwaiter().GetResult();
        }
        Dialog<PalettePicker>(w, w.PaletteButton, picker =>
        {
            var cards = picker.Cards.Select(c => c.Option).ToArray();
            Check(cards[0].IsChecked == true && !picker.Cards[0].Toggle.IsVisible &&
                picker.Cards.Skip(1).Select(c => c.Preview!.Current.Name)
                    .SequenceEqual(PaletteLibraryTests.DefaultNames.Order(StringComparer.CurrentCultureIgnoreCase)) &&
                picker.Cards.Skip(1).All(c => c.Toggle.IsVisible && c.Toggle.Focusable && c.Preview!.Current.Dark == w.IsDark),
                "Expected System Default and all paired theme cards in order");
            Capture(picker, captures, "palette-defaults");
            var first = picker.Cards[1];
            ButtonBase? Hit(FrameworkElement element)
            {
                var point = element.TranslatePoint(new Point(element.ActualWidth / 2, element.ActualHeight / 2), picker);
                var hit = picker.InputHitTest(point) as DependencyObject;
                while (hit != null && hit is not ButtonBase) hit = VisualTreeHelper.GetParent(hit);
                return hit as ButtonBase;
            }
            Check(Hit(first.Option) == first.Option && Hit(first.Toggle) == first.Toggle,
                "Preview and apply buttons must have separate click targets.");
            var sky = picker.Cards.Single(c => c.Preview?.Current.Name == "Sky");
            if (w.IsDark)
            {
                sky.Toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Capture(picker, null, "");
            }
            Check(sky.Preview!.Current is { Name: "Sky", Dark: false } &&
                AutomationProperties.GetName(sky.Toggle).Contains("Dark"), "Missing preview target");
            sky.Toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Capture(picker, null, "");
            Check(!Fading(picker) && !Fading(w) && sky.Preview.Current.Dark && w.Palettes.Selected == null && profile.PaletteId == null &&
                cards[0].IsChecked == true && sky.Option.IsChecked == false &&
                AutomationProperties.GetName(sky.Toggle).Contains("Light"), "Preview applied or failed to update");
            KeyPress(sky.Option, Key.Enter);
            Check(w.Palettes.Selected is { Name: "Sky", Dark: true } && sky.Option.IsChecked == true, "Sky Dark inaccessible");
            Check(picker.Cards.Skip(1).Where(c => c != sky).All(c => c.Preview!.Current.Dark == w.IsDark),
                "Applying Sky Dark missed another linked preview.");
            bool animate = SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
            Check(Fading(picker) == animate && Fading(w) == animate && Fading(w.Floating!) == animate,
                "Picker did not switch all open windows together.");
            // The scroll viewer may still be bringing the selected card into view.
            Check(Hit(picker.Done) == picker.Done, "The fade blocked picker controls.");
            WaitForFade(picker);
            WaitForFade(w);
            WaitForFade(w.Floating!);
            w.Palettes.Select(w.Palettes.Selected!.Id);
            Check(!Fading(picker) && !Fading(w), "Reselecting the current card started another fade.");
            Capture(picker, captures, "palette-sky");
            Check(Hit(sky.Toggle) == sky.Toggle, "The selected preview was not scrolled into view.");
            sky.Toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            w.Palettes.Select(w.Palettes.Selected!.Id);
            Check(!sky.Preview.Current.Dark && sky.Option.IsChecked == false && w.Palettes.Selected is { Dark: true } &&
                profile.PaletteId == w.Palettes.Selected.Id && picker.Selection.Text.Contains("Sky (Dark)"),
                "Preview changed an active selection or marked an unapplied theme");
            CheckDraft();
        });
        Dialog<PalettePicker>(w, w.PaletteButton, picker =>
        {
            var sky = picker.Cards.Single(c => c.Preview?.Current.Name == "Sky");
            Check(sky.Option.IsChecked == w.IsDark && picker.Cards.Skip(1).All(c => c.Preview!.Current.Dark == w.IsDark),
                "Reopening did not restore the current mode on all cards.");
            if (sky.Preview!.Current.Dark) sky.Toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            sky.Option.RaiseEvent(new RoutedEventArgs(RadioButton.ClickEvent));
            Check(w.Palettes.Selected is { Name: "Sky", Dark: false } && sky.Option.IsChecked == true &&
                picker.Cards.Skip(1).Where(c => c != sky).All(c => c.Preview!.Current.Dark == w.IsDark),
                "Card did not apply the displayed variant");
            sky.Toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            KeyPress(sky.Option, Key.Enter);
        });
        var toggle = w.AppearanceButton;
        var help = AutomationProperties.GetHelpText(toggle);
        Check(help.Contains("Sky (Light)") && help.Contains("Right-click"), "Missing toggle instructions");
        toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture(w, null, "");
        Check(w.Palettes.Selected is { Name: "Sky", Dark: false } && (SystemParameters.HighContrast ||
            ((string)toggle.Content == "\uE706" && w.Background.ToString() == "#FFF5F9FC" &&
             w.Floating!.Background.ToString() == "#FFF5F9FC")), "Click lost Sky Light or failed to update both windows");
        toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture(w, null, "");
        Check(w.Palettes.Selected is { Name: "Sky", Dark: true } && (SystemParameters.HighContrast ||
            ((string)toggle.Content == "\uE708" && w.Background.ToString() == "#FF16212D")), "Click lost Sky Dark");
        var reset = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right)
            { RoutedEvent = UIElement.PreviewMouseRightButtonDownEvent };
        toggle.RaiseEvent(reset);
        Capture(w, null, "");
        Check(reset.Handled && w.Palettes.Selected == null && w.Palettes.Mode == AppAppearance.System &&
            profile.PaletteId == null && profile.LoadAppearance() == AppAppearance.System, "Right-click did not reset");
        CheckDraft();
        // Change the installed file outside the app. Reopening must reread it.
        File.WriteAllText(defaults, """{"themes":[]}""");
        Dialog<PalettePicker>(w, w.PaletteButton, picker =>
        {
            Capture(picker, captures, "palette-empty");
            Check(picker.Choices.Children.Count == 1 && picker.Manage.IsEnabled, "Cannot add to an empty library");
            Dialog<PaletteManager>(picker, picker.Manage, manager =>
            {
                Capture(manager, captures, "manager-empty");
                RunOnDispatcher(() => manager.Import(export));
                Capture(manager, captures, "palette-manager");
                Check(manager.Rows.Children.Count == 6 && manager.Status.Text.Contains("Added 6"), "Editor export failed");
                RunOnDispatcher(() => manager.Import(export));
                Check(manager.Rows.Children.Count == 6 && manager.Status.Text.Contains("Skipped 6"), "Duplicate IDs added");
                KeyPress(manager, Key.Escape);
            });
            Capture(picker, null, "");
            var cards = picker.Cards.Select(c => c.Option).ToArray();
            Check(cards.Length == 7 && cards[0].IsChecked == true && picker.Cards.All(c => !c.Toggle.IsVisible),
                "Incorrect initial selection or an unlinked card offered a preview switch");
            Check(picker.Cards.Skip(1).Select(c => c.Preview!.Current.Name)
                .SequenceEqual(["Clear Sky", "Evergreen", "Midnight", "Orchard", "Petal", "Plum"]),
                "Imported themes did not appear alphabetically below System Default");
            KeyPress(cards[0], Key.Down);
            Check(cards[1].IsChecked == true && w.Palettes.Selected?.Id == "sample-1", "First theme unavailable");
            KeyPress(cards[1], Key.Right);
            Check(cards[2].IsChecked == true && w.Palettes.Selected?.Id == "sample-4", "Right skipped Evergreen");
            KeyPress(cards[2], Key.Right);
            Capture(picker, captures, "palette-picker");
            Capture(w, captures, "palette-applied");
            Capture(w.Floating!, captures, "palette-preview");
            Check(picker.Selection.Text == "Midnight selected." && cards[3].IsChecked == true, "Keyboard selection failed");
            if (!SystemParameters.HighContrast)
            {
                static string Hex(Brush brush) => ((SolidColorBrush)brush).Color.ToString()[3..];
                Check(Hex(w.Background) == "0A1327" && Hex(w.Floating!.Background) == "0A1327" &&
                    Hex(picker.Background) == "0A1327" && Hex(w.SaveButton.Background) == "70ADFF" &&
                    Hex(w.FindTheme.Background) == "0A1327" && w.DialogScrim.Opacity == .48,
                    $"App surface mismatch: {w.Background}, {w.Floating!.Background}, {picker.Background}, {w.SaveButton.Background}, {w.FindTheme.Background}");
            }
            CheckDraft();
            foreach (var (width, columns) in new[] { (380, 1), (745, 2), (1056, 3) })
            {
                picker.Width = width;
                picker.Height = 490;
                Capture(picker, captures, "palette-" + width);
                Check(picker.Choices.ColumnDefinitions.Count == columns && Grid.GetColumnSpan(picker.Cards[0].Root) == columns &&
                    picker.Viewport.ScrollableWidth == 0 && cards.All(x => x.IsVisible && x.Focusable) &&
                    picker.Done.TranslatePoint(new Point(picker.Done.ActualWidth, 0), picker).X <= picker.ActualWidth,
                    $"Palette layout at {width}");
            }
            KeyPress(cards[3], Key.End);
            Check(cards[^1].IsChecked == true && w.Palettes.Selected?.Name == "Plum", "End ignored");
            KeyPress(cards[^1], Key.Home);
            Check(w.AppliedPalette == null && cards[0].IsChecked == true, "System reset unavailable");
            KeyPress(cards[3], Key.Enter);
            KeyPress(picker, Key.Escape);
        });
        CheckDraft();
        Check(w.DialogScrim.Background == null && w.Palettes.Selected?.Id == "sample-2", "Escape lost selection");
        w.AskToSave = () => MessageBoxResult.No;
        w.Close();
        w = Launch();
        Capture(w, captures, "palette-editor");
        Check(w.Palettes.Selected?.Id == "sample-2" && w.Themes.Items.Count == 22, "Selection did not survive restart");
        w.ChangeAppearance(false);
        Check(w.Palettes.Selected == null && w.Palettes.Mode != AppAppearance.System, "Manual switch failed");
        w.Palettes.Select("sample-2");
        w.ChangeAppearance(true);
        Check(w.Palettes.Selected == null && w.Palettes.Mode == AppAppearance.System, "System reset failed");
        w.Palettes.Select("sample-2");
        Dialog<PalettePicker>(w, w.PaletteButton, picker =>
        {
            Check(picker.Cards[3].Option.IsChecked == true && picker.Cards[3].Preview?.Current.Id == "sample-2",
                "Reopening checked the wrong card after sorting");
            Dialog<PaletteManager>(picker, picker.Manage, manager =>
            {
                var remove = (Button)((FrameworkElement)manager.Rows.Children[2]).FindName("Request");
                PressSpace(manager, remove);
                Capture(manager, captures, "palette-confirm");
                Check(manager.Confirm.IsVisible && !manager.Rows.IsEnabled, "Removal needs confirmation");
                KeyPress(manager, Key.Escape);
                Check(!manager.Confirm.IsVisible && manager.Rows.Children.Count == 6, "Cancel removed a palette");
                PressSpace(manager, remove);
                PressSpace(manager, manager.Remove);
                Check(w.Palettes.Selected == null && manager.Rows.Children.Count == 5 && manager.Status.Text.Contains("System Default"),
                    "Active removal did not restore System Default");
                PressSpace(manager, manager.Dismiss);
            });
            Check(picker.Choices.Children.Count == 6 && picker.Cards[0].Option.IsChecked == true,
                "Picker did not refresh after removal");
            PressSpace(picker, picker.Done);
        });
        // Distinct names on a linked pair move its card across the other imported themes.
        var pair = PaletteSamples.Create()["themes"]!.AsArray();
        var light = pair[0]!.DeepClone();
        var dark = pair[1]!.DeepClone();
        light["id"] = "paired-light";
        dark["pairedThemeId"] = "paired-light";
        dark["id"] = "paired-dark";
        light["pairedThemeId"] = "paired-dark";
        light["name"] = "alpha";
        dark["name"] = "Zulu";
        var pairFile = Path.Combine(dir, "pair.json");
        ThemeFile.Save(pairFile, new JsonObject { ["themes"] = new JsonArray(light, dark) }, null);
        w.Palettes.Import(pairFile);
        Dialog<PalettePicker>(w, w.PaletteButton, picker =>
        {
            var linked = picker.Cards.Single(c => c.Preview?.Alternate != null);
            Check(picker.Cards[w.IsDark ? 6 : 1] == linked, "Linked card opened in the wrong position");
            linked.Toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Capture(picker, null, "");
            int index = w.IsDark ? 1 : 6;
            int columns = picker.Choices.ColumnDefinitions.Count;
            Check(picker.Cards[index] == linked && Grid.GetRow(linked.Root) == 1 + (index - 1) / columns &&
                Grid.GetColumn(linked.Root) == (index - 1) % columns && picker.Cards[0].Option.IsChecked == true &&
                w.Palettes.Selected == null, "Preview failed to move by displayed name or changed the selection");
            KeyPress(linked.Option, index == 1 ? Key.Right : Key.Left);
            Check(w.Palettes.Selected?.Name == (index == 1 ? "Clear Sky" : "Plum"),
                "Keyboard navigation followed the old position of the linked card");
            KeyPress(picker.Cards.Single(c => c.Option.IsChecked == true).Option, Key.Home);
        });
        w.Close();
        Check(new PaletteLibrary(profile).Selected == null && File.ReadAllBytes(input).SequenceEqual(bytes),
            "Removal altered the working collection or left a stale selection");
    }
}
