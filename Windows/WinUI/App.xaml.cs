using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace BatteryViewer.WinUI;

public partial class App : Application
{
    private MainWindow? window;

    public App() => InitializeComponent();

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        var current = AppInstance.GetCurrent();
        var primary = AppInstance.FindOrRegisterForKey("BatteryPercentViewer");
        if (!primary.IsCurrent)
        {
            try
            {
                await primary.RedirectActivationToAsync(current.GetActivatedEventArgs());
            }
            finally
            {
                Exit();
            }
            return;
        }

        primary.Activated += (_, _) => window?.DispatcherQueue.TryEnqueue(window.ShowViewer);
        window = new MainWindow();
        window.Activate();
    }
}
