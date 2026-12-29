// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace JAMThemeBuilder;

public partial class ColorPicker : UserControl
{
    private bool updating = true;
    internal event Action<string>? Picked;
    internal string Hex { get; private set; } = "";

    public ColorPicker()
    {
        InitializeComponent();
        updating = false;
    }

    internal void SetColor(string hex)
    {
        updating = true;
        Hex = hex;
        SetSliders((Color)ColorConverter.ConvertFromString(hex));
        Paint();
        updating = false;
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

    private void Paint()
    {
        Field.Background = new SolidColorBrush(FromSliders(1, 1));
        AlignMarker();
    }

    private void Publish()
    {
        Paint();
        var c = FromSliders(Saturation.Value / 100, Brightness.Value / 100);
        Hex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        updating = false;
        Picked?.Invoke(Hex);
    }

    private void Slide(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!updating) Publish();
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
        Publish();
    }

    private void EndPick(object sender, MouseButtonEventArgs e) => Field.ReleaseMouseCapture();
}
