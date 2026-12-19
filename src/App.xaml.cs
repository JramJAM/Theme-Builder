using System.Windows;

namespace JAMThemeBuilder;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var window = new MainWindow();
        window.Show();
        window.Start(e.Args.Length == 0 ? null : e.Args[0]);
    }
}
