// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace JAMThemeBuilder;

public partial class ColorPicker : Window
{
    private readonly Action<string> preview;
    private bool updating = true;
    public string Hex { get; private set; }

    public ColorPicker(string hex, Action<string> preview)
    {
        this.preview = preview;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        Hex = hex.ToUpperInvariant();
        var initial = (Color)ColorConverter.ConvertFromString(Hex);
        Original.Background = new SolidColorBrush(initial);
        OriginalHex.Text = Hex;
        SetSliders(initial);
        Display(initial);
    }

    private void SetSliders(Color color)
    {
        var hsv = new RgbColor(color.R, color.G, color.B).ToHsv(Hue.Value);
        Brightness.Value = hsv.Brightness * 100;
        Saturation.Value = hsv.Saturation * 100;
        Hue.Value = hsv.Hue;
    }

    private Color FromSliders(double saturation, double value)
    {
        var rgb = RgbColor.FromHsv(Hue.Value, saturation, value);
        return Color.FromRgb(rgb.R, rgb.G, rgb.B);
    }

    private void Display(Color color, bool typing = false)
    {
        updating = true;
        Field.Background = new SolidColorBrush(FromSliders(1, 1));
        AlignMarker();
        Sample.Background = new SolidColorBrush(color);
        string next = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        SampleHex.Text = next;
        if (!typing) HexInput.Text = next;
        Accept.IsEnabled = true;
        Hint.Visibility = Visibility.Hidden;
        updating = false;
        if (Hex == next) return;
        Hex = next;
        preview(Hex);
    }

    private void EnterHex(object sender, TextChangedEventArgs e)
    {
        if (updating) return;
        if (!RgbColor.TryParse(HexInput.Text, out var rgb))
        {
            Accept.IsEnabled = false;
            Hint.Visibility = Visibility.Visible;
            return;
        }
        var color = Color.FromRgb(rgb.R, rgb.G, rgb.B);
        updating = true;
        SetSliders(color);
        Display(color, typing: true);
    }

    private void Slide(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!updating) Display(FromSliders(Saturation.Value / 100, Brightness.Value / 100));
    }

    private void FieldResized(object sender, SizeChangedEventArgs e) => AlignMarker();

    private void AlignMarker()
    {
        Canvas.SetLeft(Marker, Field.ActualWidth * Saturation.Value / 100);
        Canvas.SetTop(Marker, Field.ActualHeight * (1 - Brightness.Value / 100));
    }

    private void BeginPick(object sender, MouseButtonEventArgs e)
    {
        Field.CaptureMouse();
        DragPick(sender, e);
    }

    private void DragPick(object sender, MouseEventArgs e)
    {
        if (!Field.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
        Point pointer = e.GetPosition(Field);
        updating = true;
        Saturation.Value = Math.Clamp(pointer.X / Field.ActualWidth, 0, 1) * 100;
        Brightness.Value = Math.Clamp(1 - pointer.Y / Field.ActualHeight, 0, 1) * 100;
        Display(FromSliders(Saturation.Value / 100, Brightness.Value / 100));
    }

    private void EndPick(object sender, MouseButtonEventArgs e) => Field.ReleaseMouseCapture();
    private void Confirm(object sender, RoutedEventArgs e) => DialogResult = true;
}
