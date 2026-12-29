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

internal sealed class Appearance : IDisposable
{
    private readonly Gtk.Settings settings = Gtk.Settings.GetDefault()!;
    private Gtk.CssProvider? fallback, custom, fade;
    private long fadeStart;
    private readonly Gio.Settings? desktop;
    internal readonly PaletteLibrary Library;
    internal string? Warning => Library.Warning;
    internal event Action? Changed;
    internal readonly Gtk.Button Toggle = Gtk.Button.New();
    internal AppAppearance Choice => Library.Mode;
    internal bool Dark { get; private set; }
    internal bool HighContrast { get; private set; }
    internal bool IsFading => fade != null;

    internal Appearance(RecentCollection recent, Action announce)
    {
        Library = new PaletteLibrary(recent);
        Library.AppearanceChanging += BeginFade;
        Library.Changed += () => { Update(); announce(); };
        Toggle.Valign = Gtk.Align.Center;
        Toggle.OnMap += (_, _) => Update();
        Toggle.OnUnmap += (_, _) => EndFade();
        Toggle.OnClicked += (_, _) =>
        {
            var modifiers = Toggle.GetDisplay().GetDefaultSeat()?.GetKeyboard()?.GetModifierState() ?? 0;
            Switch(modifiers.HasFlag(Gdk.ModifierType.ShiftMask));
        };
        var reset = Gtk.GestureClick.New();
        reset.Button = 3;
        reset.PropagationPhase = Gtk.PropagationPhase.Capture;
        reset.OnPressed += (_, _) =>
        {
            reset.SetState(Gtk.EventSequenceState.Claimed);
            Switch(system: true);
        };
        Toggle.AddController(reset);
        const string schema = "org.gnome.desktop.interface";
        if (Gio.SettingsSchemaSource.GetDefault()?.Lookup(schema, true)?.HasKey("color-scheme") == true)
        {
            desktop = Gio.Settings.New(schema);
            desktop.OnChanged += DesktopChanged;
        }
        settings.OnNotify += SettingsChanged;
        Update();
    }

    internal void Switch(bool system) => Library.ToggleAppearance(Dark, system);

    private void DesktopChanged(Gio.Settings sender, Gio.Settings.ChangedSignalArgs args)
    {
        if (args.Key == "color-scheme") Update();
    }

    private void SettingsChanged(GObject.Object sender, GObject.Object.NotifySignalArgs args)
    {
        if (args.Pspec.GetName() == "gtk-enable-animations" && !settings.GtkEnableAnimations) EndFade();
        if (args.Pspec.GetName() is "gtk-theme-name" or "gtk-interface-color-scheme"
            or "gtk-interface-contrast") Update();
    }

    private void BeginFade()
    {
        if (HighContrast || !settings.GtkEnableAnimations || !Toggle.GetMapped()) return;
        // GTK retargets a running CSS transition from its displayed colors.
        // Keep the temporary rules until the last change has had a full fade.
        fadeStart = 0;
        if (fade != null) return;
        var provider = fade = PaletteStyle.CreateFade();
        Gtk.StyleContext.AddProviderForDisplay(Toggle.GetDisplay(), provider, 599);
        Toggle.AddTickCallback((_, clock) =>
        {
            if (!ReferenceEquals(fade, provider)) return false;
            long now = clock.GetFrameTime();
            if (fadeStart == 0) fadeStart = now;
            if (now - fadeStart < AppearanceTransition.DurationMs * 1000L) return true;
            EndFade();
            return false;
        });
    }

    private void EndFade()
    {
        if (fade == null) return;
        Gtk.StyleContext.RemoveProviderForDisplay(Toggle.GetDisplay(), fade);
        fade.Dispose();
        fade = null;
    }

    private void Update()
    {
        bool modern = Gtk.Functions.GetMinorVersion() >= 22;
        HighContrast = settings.GtkThemeName?.Contains("HighContrast", StringComparison.OrdinalIgnoreCase) == true ||
            (modern && settings.GtkInterfaceContrast == Gtk.InterfaceContrast.More);
        if (HighContrast || !settings.GtkEnableAnimations) EndFade();
        ClearProviders();
        var scheme = modern ? settings.GtkInterfaceColorScheme switch
        {
            Gtk.InterfaceColorScheme.Dark => "prefer-dark",
            Gtk.InterfaceColorScheme.Light => "prefer-light",
            _ => desktop?.GetString("color-scheme")
        } : desktop?.GetString("color-scheme");
        var palette = HighContrast ? null : Library.Selected;
        bool? dark = palette?.Dark ?? Choice switch
        {
            AppAppearance.Light => false,
            AppAppearance.Dark => true,
            _ => scheme switch { "prefer-dark" => true, "prefer-light" => false, _ => null }
        };
        if (HighContrast || dark == null)
            settings.ResetProperty("gtk-application-prefer-dark-theme");
        else
            settings.GtkApplicationPreferDarkTheme = dark.Value;
        Dark = CollectionSession.DesktopIsDark;
        // Some desktop themes have only one variant (e.g. Adwaita-dark).
        // Use GTK's bundled theme only when the requested variant is absent.
        // This leaves OS notifications and higher priority user CSS intact.
        if (!HighContrast && (palette != null || Choice != AppAppearance.System) && dark != Dark)
        {
            fallback = Gtk.CssProvider.New();
            fallback.LoadNamed("Adwaita", dark == true ? "dark" : null);
            Gtk.StyleContext.AddProviderForDisplay(Toggle.GetDisplay(), fallback, 401);
            Dark = CollectionSession.DesktopIsDark;
        }
        if (palette != null)
        {
            Dark = palette.Dark;
            custom = PaletteStyle.Create(palette);
            // The authored album and color controls have their own rules at 600.
            Gtk.StyleContext.AddProviderForDisplay(Toggle.GetDisplay(), custom, 599);
        }
        Toggle.IconName = Dark ? "weather-clear-night-symbolic" : "weather-clear-symbolic";
        string source = HighContrast ? "system high contrast" :
            palette?.Name ?? (Choice == AppAppearance.System ? "System Default" : "app preference");
        string state = $"{(Dark ? "Dark" : "Light")} mode ({source})";
        Toggle.TooltipText = $"{state}. {Library.ToggleHelp(Dark)}" +
            (HighContrast ? " High contrast takes priority." : "");
        Controls.AccessibleName(Toggle, $"App appearance, {state}");
        if (Toggle.GetRoot() is Gtk.Widget window)
        {
            window.RemoveCssClass("app-dark");
            window.RemoveCssClass("app-light");
            if (!HighContrast && palette == null) window.AddCssClass(Dark ? "app-dark" : "app-light");
        }
        Changed?.Invoke();
    }

    private void ClearProviders()
    {
        if (custom != null)
        {
            Gtk.StyleContext.RemoveProviderForDisplay(Toggle.GetDisplay(), custom);
            custom.Dispose();
            custom = null;
        }
        if (fallback == null) return;
        Gtk.StyleContext.RemoveProviderForDisplay(Toggle.GetDisplay(), fallback);
        fallback.Dispose();
        fallback = null;
    }

    public void Dispose()
    {
        EndFade();
        ClearProviders();
        settings.OnNotify -= SettingsChanged;
        if (desktop != null)
        {
            desktop.OnChanged -= DesktopChanged;
            desktop.Dispose();
        }
    }
}
