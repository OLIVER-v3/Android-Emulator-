using System.Windows;
using System.Windows.Threading;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnUnhandled;
        TaskScheduler.UnobservedTaskException += (_, a) => { Hub.Log?.Error("App", "Background error: " + a.Exception.GetBaseException().Message); a.SetObserved(); };
        Hub.Init();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Hub.GameMode?.RestoreSystem();
        AppDomain.CurrentDomain.UnhandledException += (_, _) => Hub.GameMode?.RestoreSystem();
        ThemeService.Apply(Hub.Settings.Current.Theme);
        base.OnStartup(e);
    }

    private static void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Hub.Log.Error("App", "Unexpected error: " + e.Exception.Message);
        MessageBox.Show(e.Exception.Message, "OLIVER Android Simulator", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Hub.Emulator?.Dispose();
        base.OnExit(e);
    }
}
