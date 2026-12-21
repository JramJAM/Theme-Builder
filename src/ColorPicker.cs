// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Globalization;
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
        double r = color.R, g = color.G, b = color.B;
        double max = Math.Max(r, Math.Max(g, b));
        double delta = max - Math.Min(r, Math.Min(g, b));
        Brightness.Value = 100 * max / 255;
        Saturation.Value = max == 0 ? 0 : 100 * delta / max;
        if (delta == 0) return; // Keep the current hue when typing gray.
        double sector = max == r ? (g - b) / delta
                      : max == g ? (b - r) / delta + 2 : (r - g) / delta + 4;
        Hue.Value = (sector * 60 + 360) % 360;
    }

    private Color FromSliders(double saturation, double value)
    {
        double sector = Hue.Value / 60;
        double chroma = value * saturation;
        double x = chroma * (1 - Math.Abs(sector % 2 - 1));
        var (r, g, b) = sector switch
        {
            < 1 => (chroma, x, 0d),
            < 2 => (x, chroma, 0d),
            < 3 => (0d, chroma, x),
            < 4 => (0d, x, chroma),
            < 5 => (x, 0d, chroma),
            _ => (chroma, 0d, x)
        };
        byte Channel(double amount) => (byte)Math.Round(255 * (value - chroma + amount));
        return Color.FromRgb(Channel(r), Channel(g), Channel(b));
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
        string digits = HexInput.Text.Trim();
        if (digits.StartsWith('#')) digits = digits[1..];
        if (digits.Length != 6 || !int.TryParse(digits, NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out int rgb))
        {
            Accept.IsEnabled = false;
            Hint.Visibility = Visibility.Visible;
            return;
        }
        var color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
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
