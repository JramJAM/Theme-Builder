using System.Windows;

namespace JAMThemeBuilder;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        new MainWindow().ShowCollection(e.Args.Length == 0 ? null : e.Args[0]);
    }
}
