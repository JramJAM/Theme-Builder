// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    internal sealed class SidebarItem : ListBoxItem
    {
        internal ThemeRow Row { get; }
        internal Button? Toggle { get; }
        private readonly TextBlock name = new() { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center };
        private readonly UniformGrid strip = new() { Rows = 1, Height = 12, Width = 74, Margin = new Thickness(4, 0, 0, 0) };
        private readonly object instructions;

        internal SidebarItem(MainWindow owner, ThemeRow row)
        {
            Row = row;
            // Use the active Fluent list style for this derived container too.
            SetResourceReference(StyleProperty, typeof(ListBoxItem));
            ContextMenu = owner.rowMenu;
            instructions = owner.Themes.ToolTip;
            Padding = new Thickness(row.Paired ? 3 : 7, 2, 4, 2);
            MinHeight = 27;
            Margin = new Thickness(0);
            HorizontalContentAlignment = HorizontalAlignment.Stretch;
            var panel = new DockPanel();
            Content = panel;
            DockPanel.SetDock(strip, Dock.Right);
            panel.Children.Add(strip);
            if (row.Paired)
            {
                Toggle = new Button { FontFamily = owner.AppearanceButton.FontFamily, FontSize = 14,
                    Width = 27, Height = 25, MinHeight = 25, Padding = new Thickness(0), Margin = new Thickness(0, 0, 5, 0) };
                ToolTipService.SetShowOnDisabled(Toggle, true);
                Toggle.Click += (_, _) => owner.SwitchVariant(this);
                panel.Children.Add(Toggle);
            }
            else if (row.ShowMode)
                panel.Children.Add(new TextBlock { Text = Glyph, FontFamily = owner.AppearanceButton.FontFamily,
                    FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            panel.Children.Add(name);
            SizeChanged += (_, _) => strip.Width = ActualWidth < 185 ? 54 : 74;
            PreviewMouseDown += (_, e) =>
            {
                if (e.ChangedButton == MouseButton.Right || owner.editing && Toggle?.IsMouseOver != true)
                    e.Handled = true;
            };
            RenderVariant();
        }

        private string Glyph => Row.Dark ? "\uE708" : "\uE706";

        internal void SetLocked(bool locked)
        {
            if (Toggle == null) return;
            Toggle.IsEnabled = !locked;
            Toggle.ToolTip = locked ? "Apply or cancel your changes before switching variants." : Row.ToggleHelp;
        }

        internal void RenderVariant()
        {
            name.Text = Row.Name;
            AutomationProperties.SetName(this, Row.Label);
            var description = Row.Theme["description"]?.ToString();
            ToolTip = Row.Label + (string.IsNullOrEmpty(description) ? "" : "\n" + description) + "\n" + instructions;
            if (Toggle != null)
            {
                Toggle.Content = Glyph;
                AutomationProperties.SetName(Toggle, Row.ToggleHelp);
                Toggle.ToolTip = Row.ToggleHelp;
            }
            strip.Children.Clear();
            foreach (var key in ThemeFile.Swatches)
                strip.Children.Add(new Border { Background = BrushFor(Row.Theme["swatches"]![key]!.ToString()),
                    Margin = new Thickness(0, 0, 2, 0), CornerRadius = new CornerRadius(2) });
        }
    }
}
