// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
namespace JAMThemeBuilder;

internal sealed partial class CollectionSession
{
    // GTK 4's named theme colors work with desktop themes and contrast variants.
    private static (string Text, string Background, string Accent, string AccentText, string Control, bool Dark)
        SystemPalette()
    {
        using var sample = Gtk.Label.New("");
        var style = sample.GetStyleContext();
        style.GetColor(out var foreground);
        Gdk.RGBA Lookup(string name, Gdk.RGBA fallback) =>
            style.LookupColor(name, out var color) ? color : fallback;
        static string Hex(Gdk.RGBA c) =>
            $"#{(int)Math.Round(c.Red * 255):X2}{(int)Math.Round(c.Green * 255):X2}{(int)Math.Round(c.Blue * 255):X2}";

        var inverse = new Gdk.RGBA { Red = 1 - foreground.Red, Green = 1 - foreground.Green,
            Blue = 1 - foreground.Blue, Alpha = 1 };
        var bg = Lookup("theme_base_color", Lookup("theme_bg_color", inverse));
        var text = Lookup("theme_text_color", foreground);
        var accent = Lookup("theme_selected_bg_color", text);
        var accentText = Lookup("theme_selected_fg_color", bg);
        var control = Lookup("theme_bg_color", bg);
        return (Hex(text), Hex(bg), Hex(accent), Hex(accentText), Hex(control),
            .299 * bg.Red + .587 * bg.Green + .114 * bg.Blue < .5);
    }

    internal static bool DesktopIsDark => SystemPalette().Dark;
}

internal sealed class Appearance
{
    private readonly Gtk.Settings settings = Gtk.Settings.GetDefault()!;
    private readonly Gio.Settings? desktop;
    private bool? preference;
    internal readonly Gtk.Button Toggle = Gtk.Button.New();

    public Appearance()
    {
        const string schema = "org.gnome.desktop.interface";
        if (Gio.SettingsSchemaSource.GetDefault()?.Lookup(schema, true)?.HasKey("color-scheme") == true)
        {
            desktop = Gio.Settings.New(schema);
            desktop.OnChanged += (_, args) =>
            {
                if (args.Key == "color-scheme") Update();
            };
        }
        settings.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() is "gtk-theme-name" or "gtk-interface-color-scheme"
                or "gtk-interface-contrast") Update();
        };
        Toggle.OnClicked += (_, _) =>
        {
            preference = !CollectionSession.DesktopIsDark;
            Update();
        };
        Update();
    }

    private void Update()
    {
        bool modern = Gtk.Functions.GetMinorVersion() >= 22;
        bool contrast = settings.GtkThemeName?.Contains("HighContrast", StringComparison.OrdinalIgnoreCase) == true ||
            (modern && settings.GtkInterfaceContrast == Gtk.InterfaceContrast.More);
        var scheme = modern ? settings.GtkInterfaceColorScheme switch
        {
            Gtk.InterfaceColorScheme.Dark => "prefer-dark",
            Gtk.InterfaceColorScheme.Light => "prefer-light",
            _ => desktop?.GetString("color-scheme")
        } : desktop?.GetString("color-scheme");
        bool? dark = preference ?? scheme switch { "prefer-dark" => true, "prefer-light" => false, _ => null };
        if (contrast || dark == null)
            settings.ResetProperty("gtk-application-prefer-dark-theme");
        else
            settings.GtkApplicationPreferDarkTheme = dark.Value;
        Toggle.Sensitive = !contrast;
        var active = CollectionSession.DesktopIsDark;
        Toggle.IconName = active ? "weather-clear-night-symbolic" : "weather-clear-symbolic";
        Toggle.TooltipText = contrast ? "Desktop contrast theme is active" :
            active ? "Dark mode. Switch to light mode" : "Light mode. Switch to dark mode";
    }
}
