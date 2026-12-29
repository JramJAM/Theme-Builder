// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Runtime.InteropServices;

namespace JAMThemeBuilder;

// GTK remembers normal size through maximization. Native Wayland deliberately
// leaves placement to the compositor. On X11 restore the frame in monitor units.
internal sealed class WindowPlacement
{
    private readonly Gtk.Window window;
    private readonly Gio.ListModel screens;
    private WindowBounds normal;
    private readonly bool x11;

    internal WindowPlacement(Gtk.Window window, WindowBounds? saved, int width, int height)
    {
        this.window = window;
        var display = window.GetDisplay();
        screens = display.GetMonitors();
        x11 = X11.Available(display);
        var target = Monitors().FirstOrDefault(m => Name(m) == saved?.Monitor) ?? Monitors().FirstOrDefault();
        normal = saved ?? new WindowBounds(0, 0, width, height, "", false);
        if (target != null) normal = Fit(target, normal);
        window.SetDefaultSize((int)normal.Width, (int)normal.Height);
        if (normal.Maximized)
        {
            window.Maximize();
            // Some WMs ignore a move on an initially maximized surface.
            // Restore its normal frame once, when the user first unmaximizes.
            if (x11) window.OnNotify += (_, args) =>
            {
                if (args.Pspec.GetName() != "maximized" || window.IsMaximized() ||
                    !window.GetMapped() || !normal.Maximized) return;
                normal = normal with { Maximized = false };
                if (Monitors().FirstOrDefault(m => Name(m) == normal.Monitor) is { } screen) Move(screen);
            };
        }
        window.OnMap += (_, _) =>
        {
            if (x11 && target != null && saved != null && target.IsValid())
                Move(target);
            if (x11) TrackNormalPosition();
        };
    }

    private IEnumerable<Gdk.Monitor> Monitors()
    {
        for (uint i = 0; i < screens.GetNItems(); i++)
            if (screens.GetObject(i) is Gdk.Monitor monitor) yield return monitor;
    }

    private static string Name(Gdk.Monitor monitor) => monitor.Connector ?? monitor.Model ?? "";

    private static WindowBounds Fit(Gdk.Monitor monitor, WindowBounds bounds)
    {
        var area = monitor.Geometry;
        var width = Math.Clamp(bounds.Width, 320, Math.Max(320, area.Width - 16));
        var height = Math.Clamp(bounds.Height, 240, Math.Max(240, area.Height - 64));
        return new WindowBounds(Math.Clamp(bounds.X, 0, Math.Max(0, area.Width - width - 4)),
            Math.Clamp(bounds.Y, 0, Math.Max(0, area.Height - height - 38)),
            width, height, Name(monitor), bounds.Maximized);
    }

    private void Move(Gdk.Monitor target)
    {
        var geometry = target.Geometry;
        var scale = window.ScaleFactor;
        X11.Move(window, (int)((geometry.X + normal.X) * scale), (int)((geometry.Y + normal.Y) * scale));
    }

    // GTK 4 does not expose a window-moved signal. Keep the last normal X11
    // frame position so that closing a maximized window preserves it.
    private async void TrackNormalPosition()
    {
        while (window.GetMapped())
        {
            await Task.Delay(500);
            if (!window.GetMapped()) break;
            var target = Monitors().FirstOrDefault(m => Name(m) == normal.Monitor);
            if (target == null && Monitors().FirstOrDefault() is { } fallback)
            {
                normal = Fit(fallback, normal);
                window.SetDefaultSize((int)normal.Width, (int)normal.Height);
                Move(fallback);
            }
            Capture();
        }
    }

    internal WindowBounds Capture()
    {
        var monitor = window.GetSurface() is { } surface ? window.GetDisplay().GetMonitorAtSurface(surface) : null;
        if (monitor == null || !window.GetMapped()) return normal;
        if (window.IsMaximized()) return normal with { Maximized = true, Monitor = Name(monitor) };
        window.GetDefaultSize(out int width, out int height);
        if (width < 1 || height < 1) return normal;
        double x = normal.X, y = normal.Y;
        if (x11 && X11.Read(window, out var px, out var py))
        {
            var area = monitor.Geometry;
            x = px / (double)window.ScaleFactor - area.X;
            y = py / (double)window.ScaleFactor - area.Y;
        }
        return normal = new WindowBounds(x, y, width, height, Name(monitor), false);
    }

    private static class X11
    {
        private const string Gtk = "libgtk-4.so.1", Xlib = "libX11.so.6";
        [DllImport(Gtk)] private static extern nuint gdk_x11_display_get_type();
        [DllImport(Gtk)] private static extern nint gdk_x11_display_get_xdisplay(nint display);
        [DllImport(Gtk)] private static extern nuint gdk_x11_surface_get_xid(nint surface);
        [DllImport("libgobject-2.0.so.0")] private static extern int g_type_check_instance_is_a(nint obj, nuint type);
        [DllImport(Xlib)] private static extern int XMoveWindow(nint display, nuint window, int x, int y);
        [DllImport(Xlib)] private static extern int XQueryTree(nint display, nuint window,
            out nuint root, out nuint parent, out nint children, out uint count);
        [DllImport(Xlib)] private static extern int XFree(nint memory);
        [DllImport(Xlib)] private static extern int XTranslateCoordinates(nint display, nuint window,
            nuint root, int x, int y, out int px, out int py, out nuint child);

        internal static bool Available(Gdk.Display display)
        {
            try { return g_type_check_instance_is_a(display.Handle.DangerousGetHandle(), gdk_x11_display_get_type()) != 0; }
            catch (EntryPointNotFoundException) { return false; } // GTK built without X11
        }

        private static nint Display(Gtk.Window window) =>
            gdk_x11_display_get_xdisplay(window.GetDisplay().Handle.DangerousGetHandle());
        private static nuint Id(Gtk.Window window) =>
            gdk_x11_surface_get_xid(window.GetSurface()!.Handle.DangerousGetHandle());

        internal static void Move(Gtk.Window window, int x, int y) => XMoveWindow(Display(window), Id(window), x, y);

        internal static bool Read(Gtk.Window window, out int x, out int y)
        {
            x = y = 0;
            var display = Display(window);
            var id = Id(window);
            if (XQueryTree(display, id, out var root, out var parent, out var children, out _) == 0) return false;
            if (children != 0) XFree(children);
            // A reparenting WM adds a title bar. Use the frame's coordinates
            // instead of accumulating the title bar height on each launch.
            return XTranslateCoordinates(display, parent == root ? id : parent, root, 0, 0, out x, out y, out _) != 0;
        }
    }
}
