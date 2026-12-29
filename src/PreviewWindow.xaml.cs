// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Windows;

namespace JAMThemeBuilder;

public partial class PreviewWindow : Window
{
    internal PreviewWindow() => InitializeComponent();

    private void ReturnToEditor(object sender, RoutedEventArgs e) => Close();

    internal void Display(ThemeDraft? theme)
    {
        var active = theme != null;
        Gallery.Visibility = Readout.Visibility = States.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        Empty.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
        Title = (theme == null ? "" : $"{theme["name"]} ({theme.Appearance}) — ") + "Live preview — JAM Theme Builder";
        Header.ToolTip = theme?["description"] is { Length: > 0 } description ? description : null;
    }
}
