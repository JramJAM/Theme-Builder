// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Windows;

namespace JAMThemeBuilder;

public partial class PreviewWindow : Window
{
    internal PreviewWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => StateLabel.Visibility = ActualWidth < 535 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ReturnToEditor(object sender, RoutedEventArgs e) => Close();

    internal void Display(ThemeDraft? theme)
    {
        var active = theme != null;
        Gallery.Visibility = Readout.Visibility = Options.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        Empty.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
        Heading.Text = theme == null ? "" : theme["name"] + "   ·   " + theme.Appearance;
        Heading.ToolTip = theme?["description"];
        Title = (theme == null ? "Live preview" : theme["name"] + " — Live preview") + " — JAM Theme Builder";
    }
}
