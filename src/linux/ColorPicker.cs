// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;
using static JAMThemeBuilder.Controls;

namespace JAMThemeBuilder;

internal sealed class ColorPicker
{
    internal readonly Box Widget = Row(12), Comparison = Column(4), Summary = Row(6);
    internal event Action<string>? Changed;
    internal event Action? Reset;
    internal readonly Scale Hue = Scale.NewWithRange(Orientation.Horizontal, 0, 360, 1);
    private readonly Scale saturation = Scale.NewWithRange(Orientation.Horizontal, 0, 100, 1);
    private readonly Scale brightness = Scale.NewWithRange(Orientation.Horizontal, 0, 100, 1);
    private readonly DrawingArea field = DrawingArea.New();
    private readonly Label slot = Text("", "swatch-name"), compactSlot = Text("", "swatch-name");
    private readonly List<(Label Label, DrawingArea Area, bool Original)> chips = [];
    private readonly CssProvider css = CssProvider.New();
    private readonly string scope = $"picker-{Guid.NewGuid():N}";
    private string original = "#000000", current = "#000000";
    private bool updating;

    internal ColorPicker()
    {
        Widget.SetName(scope);
        Widget.OnRealize += (_, _) => StyleContext.AddProviderForDisplay(Widget.GetDisplay(), css, 600);
        Widget.OnUnrealize += (_, _) => StyleContext.RemoveProviderForDisplay(Widget.GetDisplay(), css);
        field.ContentHeight = 90;
        field.ContentWidth = 110;
        field.Hexpand = true;
        field.SetCursorFromName("crosshair");
        field.TooltipText = "Drag right for more saturation or up for more brightness, or use the sliders below.";
        field.SetDrawFunc(DrawField);
        var drag = GestureDrag.New();
        drag.OnDragBegin += (_, args) => Pick(args.StartX, args.StartY);
        drag.OnDragUpdate += (_, args) =>
        {
            if (drag.GetStartPoint(out var x, out var y)) Pick(x + args.OffsetX, y + args.OffsetY);
        };
        field.AddController(drag);
        Widget.Append(field);
        var grid = Grid.New();
        grid.RowHomogeneous = true;
        grid.Hexpand = true;
        Hue.AddCssClass("hue");
        saturation.AddCssClass("saturation");
        brightness.AddCssClass("brightness");
        AddScale(grid, 0, "_Hue", Hue, "°");
        AddScale(grid, 1, "_Saturation", saturation, "%");
        AddScale(grid, 2, "_Brightness", brightness, "%");
        Widget.Append(grid);

        var top = Row();
        slot.Hexpand = slot.Wrap = compactSlot.Wrap = true;
        compactSlot.Hexpand = true;
        slot.WrapMode = compactSlot.WrapMode = Pango.WrapMode.WordChar;
        top.Append(slot);
        top.Append(ResetButton());
        Comparison.Append(top);
        var pair = Row(8);
        pair.Homogeneous = true;
        Comparison.Append(pair);
        Summary.Append(compactSlot);
        foreach (bool old in new[] { true, false })
        {
            var box = Column(4);
            Swatch(box, old, false);
            pair.Append(box);
            Swatch(Summary, old, true);
        }
        Summary.Append(ResetButton());
        Widget.Append(Comparison);
    }

    private Button ResetButton()
    {
        var button = Command("↶", () => Reset?.Invoke(), "Restore this swatch's original color");
        button.AddCssClass("flat");
        return button;
    }

    private void Swatch(Box box, bool old, bool small)
    {
        box.Append(Text(old ? "Original" : small ? "New" : "New color", "dim-label"));
        var area = Chip(() => old ? original : current, small ? 16 : 40);
        area.WidthRequest = small ? 18 : 95;
        area.Vexpand = !small;
        area.Hexpand = !small;
        var hex = Text("", "monospace");
        box.Append(area);
        box.Append(hex);
        chips.Add((hex, area, old));
    }

    private static Label Mnemonic(string caption, Widget control)
    {
        var label = Label.NewWithMnemonic(caption);
        label.MnemonicWidget = control;
        label.Xalign = 0;
        return label;
    }

    private void AddScale(Grid grid, int row, string caption, Scale scale, string unit)
    {
        scale.Hexpand = true;
        scale.DrawValue = true;
        scale.ValuePos = PositionType.Right;
        scale.RoundDigits = -1;
        scale.SetFormatValueFunc((_, value) => $"{value:F0}{unit}");
        scale.OnValueChanged += (_, _) => { if (!updating) Slide(); };
        grid.Attach(Mnemonic(caption, scale), 0, row, 1, 1);
        grid.Attach(scale, 1, row, 1, 1);
    }

    internal void SetName(string name, string hint)
    {
        slot.SetText(name);
        compactSlot.SetText(name);
        slot.TooltipText = compactSlot.TooltipText = hint;
    }

    internal void SetColor(string initial, string value)
    {
        original = initial;
        if (!updating && RgbColor.TryParse(value, out var rgb))
        {
            updating = true;
            var hsv = rgb.ToHsv(Hue.GetValue());
            Hue.SetValue(hsv.Hue);
            saturation.SetValue(hsv.Saturation * 100);
            brightness.SetValue(hsv.Brightness * 100);
            updating = false;
        }
        current = value;
        Paint();
    }

    private void Pick(double x, double y)
    {
        updating = true;
        saturation.SetValue(Math.Clamp(x / field.GetWidth(), 0, 1) * 100);
        brightness.SetValue(Math.Clamp(1 - y / field.GetHeight(), 0, 1) * 100);
        Slide();
    }

    private void Slide()
    {
        updating = true;
        var next = RgbColor.FromHsv(Hue.GetValue(), saturation.GetValue() / 100, brightness.GetValue() / 100);
        if (current != next.Hex) Changed?.Invoke(next.Hex);
        else Paint();
        updating = false;
    }

    private void Paint()
    {
        field.QueueDraw();
        foreach (var (label, area, old) in chips)
        {
            label.SetText(old ? original : current);
            area.QueueDraw();
        }
        var hue = Hue.GetValue();
        var light = RgbColor.FromHsv(hue, saturation.GetValue() / 100, 1);
#pragma warning disable CS0618 // GTK 4.10
        css.LoadFromData($$"""
            #{{scope}} .saturation trough { background: linear-gradient(to right, white, {{RgbColor.FromHsv(hue, 1, 1).Hex}}); }
            #{{scope}} .brightness trough { background: linear-gradient(to right, black, {{light.Hex}}); }
            """, -1);
#pragma warning restore CS0618
    }

    private void DrawField(DrawingArea _, Cairo.Context context, int width, int height)
    {
        var rgb = RgbColor.FromHsv(Hue.GetValue(), 1, 1);
        using var tint = new Cairo.LinearGradient(0, 0, width, 0);
        tint.AddColorStopRgb(0, 1, 1, 1);
        tint.AddColorStopRgb(1, rgb.R / 255d, rgb.G / 255d, rgb.B / 255d);
        context.SetSource(tint);
        context.Paint();
        using var shade = new Cairo.LinearGradient(0, 0, 0, height);
        shade.AddColorStopRgba(0, 0, 0, 0, 0);
        shade.AddColorStopRgb(1, 0, 0, 0);
        context.SetSource(shade);
        context.Paint();

        context.Arc(width * saturation.GetValue() / 100, height * (1 - brightness.GetValue() / 100),
            6, 0, Math.Tau);
        context.SetSourceRgb(0, 0, 0);
        context.LineWidth = 4;
        context.StrokePreserve();
        context.SetSourceRgb(1, 1, 1);
        context.LineWidth = 2;
        context.Stroke();
    }
}
