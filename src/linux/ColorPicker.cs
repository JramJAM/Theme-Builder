// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;

namespace JAMThemeBuilder;

internal sealed class ColorPicker
{
    internal Gtk.Window Window { get; } = Gtk.Window.New();
    internal Entry HexInput { get; } = Entry.New();
    internal Button Accept { get; } = Button.NewWithLabel("Use color");

    private readonly TaskCompletionSource<string?> completion = new();
    private readonly Action<string> preview;
    private readonly DrawingArea field = DrawingArea.New();
    private readonly DrawingArea sample = DrawingArea.New();
    private readonly Label sampleHex = Label.New("");
    private readonly Label hint = Label.New("Use #RRGGBB");
    private readonly Scale hue = Scale.NewWithRange(Orientation.Horizontal, 0, 360, 1);
    private readonly Scale saturation = Scale.NewWithRange(Orientation.Horizontal, 0, 100, 1);
    private readonly Scale brightness = Scale.NewWithRange(Orientation.Horizontal, 0, 100, 1);
    private RgbColor current;
    private bool updating;
    private string? result;

    internal ColorPicker(Gtk.Window owner, string hex, Action<string> preview)
    {
        this.preview = preview;
        if (!RgbColor.TryParse(hex, out var original)) throw new ArgumentException("Invalid color", nameof(hex));
        current = original;
        Window.Title = "Choose a color";
        Window.TransientFor = owner;
        Window.DestroyWithParent = true;
        Window.Modal = true;
        Window.SetDefaultSize(430, -1);
        Window.OnUnrealize += (_, _) => completion.TrySetResult(result);

        var scroll = ScrolledWindow.New();
        scroll.PropagateNaturalHeight = true;
        scroll.SetPolicy(PolicyType.Never, PolicyType.Automatic);
        Window.Child = scroll;
        var body = Box.New(Orientation.Vertical, 12);
        body.MarginTop = body.MarginBottom = body.MarginStart = body.MarginEnd = 18;
        scroll.Child = body;

        var samples = Box.New(Orientation.Horizontal, 16);
        samples.Homogeneous = true;
        samples.Append(Swatch("Original", DrawingArea.New(), Label.New(original.Hex), () => original));
        samples.Append(Swatch("New color", sample, sampleHex, () => current));
        body.Append(samples);

        field.ContentHeight = 164;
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
        body.Append(field);

        var spectrum = DrawingArea.New();
        spectrum.ContentHeight = 9;
        spectrum.SetDrawFunc(DrawSpectrum);
        body.Append(spectrum);

        var grid = Grid.New();
        grid.ColumnSpacing = 10;
        AddScale(grid, 0, "_Hue", hue, "°");
        AddScale(grid, 1, "_Saturation", saturation, "%");
        AddScale(grid, 2, "_Brightness", brightness, "%");
        grid.Attach(Mnemonic("He_x", HexInput), 0, 3, 1, 1);
        var input = Box.New(Orientation.Horizontal, 10);
        input.Append(HexInput);
        input.Append(hint);
        grid.Attach(input, 1, 3, 1, 1);
        body.Append(grid);
        HexInput.ActivatesDefault = true;
        HexInput.OnChanged += (_, _) => EnterHex();
        HexInput.SetText(current.Hex);

        var buttons = Box.New(Orientation.Horizontal, 10);
        buttons.Homogeneous = true;
        var cancel = Button.NewWithLabel("Cancel");
        cancel.OnClicked += (_, _) => Window.Close();
        Accept.AddCssClass("suggested-action");
        Accept.OnClicked += (_, _) =>
        {
            if (!Accept.Sensitive) return;
            result = current.Hex;
            Window.Close();
        };
        buttons.Append(cancel);
        buttons.Append(Accept);
        body.Append(buttons);
        Window.DefaultWidget = Accept;
        var keys = EventControllerKey.New();
        keys.OnKeyPressed += (_, args) =>
        {
            if (args.Keyval != Gdk.Constants.KEY_Escape) return false;
            Window.Close();
            return true;
        };
        Window.AddController(keys);
    }

    internal Task<string?> ShowAsync()
    {
        Window.Present();
        return completion.Task;
    }

    private static Box Swatch(string title, DrawingArea area, Label hex, Func<RgbColor> color)
    {
        var column = Box.New(Orientation.Vertical, 6);
        column.Append(Label.New(title));
        area.ContentHeight = 40;
        area.SetDrawFunc((_, context, _, _) =>
        {
            var rgb = color();
            context.SetSourceRgb(rgb.R / 255d, rgb.G / 255d, rgb.B / 255d);
            context.Paint();
        });
        column.Append(area);
        column.Append(hex);
        return column;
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

    private void EnterHex()
    {
        if (updating) return;
        if (!RgbColor.TryParse(HexInput.GetText(), out var color))
        {
            hint.Visible = true;
            Accept.Sensitive = false;
            return;
        }
        updating = true;
        var hsv = color.ToHsv(hue.GetValue());
        hue.SetValue(hsv.Hue);
        saturation.SetValue(hsv.Saturation * 100);
        brightness.SetValue(hsv.Brightness * 100);
        Display(color, typing: true);
    }

    private void Pick(double x, double y)
    {
        updating = true;
        saturation.SetValue(Math.Clamp(x / field.GetWidth(), 0, 1) * 100);
        brightness.SetValue(Math.Clamp(1 - y / field.GetHeight(), 0, 1) * 100);
        Slide();
    }

    private void Slide() => Display(RgbColor.FromHsv(hue.GetValue(), saturation.GetValue() / 100,
        brightness.GetValue() / 100));

    private void Display(RgbColor color, bool typing = false)
    {
        updating = true;
        bool changed = current != color;
        current = color;
        field.QueueDraw();
        sample.QueueDraw();
        sampleHex.SetText(current.Hex);
        if (!typing) HexInput.SetText(current.Hex);
        hint.Visible = false;
        Accept.Sensitive = true;
        updating = false;
        if (changed) preview(current.Hex);
    }

    private static void DrawSpectrum(DrawingArea _, Cairo.Context context, int width, int height)
    {
        using var rainbow = new Cairo.LinearGradient(0, 0, width, 0);
        for (int i = 0; i <= 6; i++)
        {
            var rgb = RgbColor.FromHsv(i * 60, 1, 1);
            rainbow.AddColorStopRgb(i / 6d, rgb.R / 255d, rgb.G / 255d, rgb.B / 255d);
        }
        context.SetSource(rainbow);
        context.Paint();
    }

    private void DrawField(DrawingArea _, Cairo.Context context, int width, int height)
    {
        var rgb = RgbColor.FromHsv(hue.GetValue(), 1, 1);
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
