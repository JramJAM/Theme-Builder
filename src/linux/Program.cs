// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
namespace JAMThemeBuilder;

internal static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            Gtk.Module.Initialize();
            if (Gtk.Functions.CheckVersion(4, 10, 0) != null)
            {
                Console.Error.WriteLine("JAM Theme Builder needs GTK 4.10 or newer.");
                return 1;
            }
            GLib.Functions.SetApplicationName("JAM Theme Builder");
            using var app = Gtk.Application.New("io.github.JramJAM.ThemeBuilder", Gio.ApplicationFlags.NonUnique);
            app.OnActivate += (_, _) =>
            {
                var editor = new MainWindow(app, RecentCollection.ForCurrentUser());
                editor.Start(args.FirstOrDefault());
                editor.Window.Present();
            };
            return app.RunWithSynchronizationContext([]);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or TypeInitializationException)
        {
            Console.Error.WriteLine("Could not load GTK 4.10 or newer. " + ex.GetBaseException().Message);
            return 1;
        }
    }
}
