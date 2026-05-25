using System.Windows;

namespace DgmlViewer;

public partial class App : Application
{
    void Application_Startup(object sender, StartupEventArgs e)
    {
        var mw = new MainWindow();
        if (e.Args is { Length: > 0 } args)
        {
            mw.SetQueuedPath(args[0]);
        }
        mw.Show();
    }
}