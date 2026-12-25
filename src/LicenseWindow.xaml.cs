// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Windows;

namespace JAMThemeBuilder;

public partial class LicenseWindow : Window
{
    internal LicenseWindow()
    {
        InitializeComponent();
        Document.Text = LicenseDocument.Text;
    }
}
