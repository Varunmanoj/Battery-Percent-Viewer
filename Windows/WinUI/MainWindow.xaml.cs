using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Graphics;
using Windows.System;

namespace BatteryViewer.WinUI;

public sealed partial class MainWindow : Window
{
    private readonly ViewerPreferences preferences = new();
    private readonly SpeechOutput speech = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly NotificationArea tray;
    private ContentDialog? settingsDialog;
    private Reading? reading;
    private bool quitting;

    internal MainWindow()
    {
        InitializeComponent();

        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));
        tray = new NotificationArea(WinRT.Interop.WindowNative.GetWindowHandle(this),
            ShowViewer, () => SpeakReading(), () => SpeakReading(statusOnly: true), Quit);
        AppWindow.Closing += OnClosing;
        Closed += (_, _) =>
        {
            timer.Stop();
            tray.Dispose();
            speech.Dispose();
        };

        speech.Failed += message => DispatcherQueue.TryEnqueue(() =>
        {
            SpeechStatus.Text = message;
            SpeechStatus.Visibility = Visibility.Visible;
        });

        var settingsKey = new KeyboardAccelerator
        {
            Key = (VirtualKey)0xBC, // VK_OEM_COMMA
            Modifiers = VirtualKeyModifiers.Control
        };
        settingsKey.Invoked += SettingsShortcut;
        Root.KeyboardAccelerators.Add(settingsKey);

        ApplyTheme();
        UpdateTextSize();
        Refresh();
        timer.Tick += (_, _) => Refresh(automatic: true);
        timer.Start();

        if (preferences.RunInBackground && !SetBackgroundMonitoring(true))
            SpeechStatus.Text = "Windows could not add the notification area icon.";
        if (SpeechStatus.Text.Length != 0) SpeechStatus.Visibility = Visibility.Visible;
        Root.Loaded += OnRootLoaded;
    }

    private void OnRootLoaded(object sender, RoutedEventArgs args)
    {
        Root.Loaded -= OnRootLoaded;
        var scale = Root.XamlRoot.RasterizationScale;
        var display = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest);
        var workArea = display.WorkArea;
        var width = Math.Min((int)Math.Ceiling(710 * scale), workArea.Width);
        var height = Math.Min((int)Math.Ceiling(580 * scale), workArea.Height);
        AppWindow.MoveAndResize(new RectInt32(
            workArea.X + (workArea.Width - width) / 2,
            workArea.Y + (workArea.Height - height) / 2,
            width, height));
        SpeakButton.Focus(FocusState.Programmatic);
    }

    internal void ShowViewer()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            presenter.Restore();
        AppWindow.Show();
        Activate();
    }

    internal bool SetBackgroundMonitoring(bool enabled)
    {
        if (!tray.SetVisible(enabled)) return false;
        preferences.RunInBackground = enabled;
        return true;
    }

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (quitting || !preferences.RunInBackground || !tray.IsVisible) return;
        args.Cancel = true;
        settingsDialog?.Hide();
        AppWindow.Hide();
    }

    private void Quit()
    {
        quitting = true;
        settingsDialog?.Hide();
        Close();
    }

    private Reading Refresh(bool automatic = false)
    {
        var next = Reading.Current();
        var previous = reading;
        reading = next;
        if (previous?.Percent != next.Percent || previous?.Status != next.Status)
        {
            BatteryLevel.Text = next.Percent is int percent ? $"{percent}%" : "—";
            AutomationProperties.SetName(BatteryLevel, next.Percent is int level
                ? $"Battery level, {level} percent" : "Battery level unavailable");
            PowerStatus.Text = next.Status;
            Gauge.Value = next.Percent ?? 0;
            Gauge.Visibility = next.Percent.HasValue ? Visibility.Visible : Visibility.Collapsed;
        }

        if (automatic && previous is not null && next.ShouldAnnounce(previous, preferences.AnnouncePower,
                preferences.AnnounceLow ? preferences.LowThreshold : null))
            _ = speech.SpeakAsync(next.Summary, preferences.Voice);
        return next;
    }

    internal void SpeakReading(bool statusOnly = false)
    {
        var current = Refresh();
        SpeechStatus.Text = "";
        SpeechStatus.Visibility = Visibility.Collapsed;
        _ = speech.SpeakAsync(statusOnly ? current.Status : current.Summary, preferences.Voice);
    }

    internal void UpdateTextSize() => BatteryLevel.FontSize = preferences.Size * 96d / 72d;

    internal void SetTheme(string theme)
    {
        preferences.Theme = theme;
        ApplyTheme();
    }

    private void ApplyTheme()
    {
        Root.RequestedTheme = preferences.Theme switch
        {
            "Light" => ElementTheme.Light,
            "Dark" => ElementTheme.Dark,
            _ => ElementTheme.Default
        };
        if (settingsDialog is not null) settingsDialog.RequestedTheme = Root.RequestedTheme;
    }

    private async Task OpenSettingsAsync(bool focusSize = false)
    {
        if (settingsDialog is not null) return;
        var version = typeof(MainWindow).Assembly.GetName().Version?.ToString(2) ?? "";
        var view = new SettingsView(this, preferences, version);
        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            RequestedTheme = Root.RequestedTheme,
            Title = "Settings",
            Content = view
        };
        view.DismissRequested += dialog.Hide;
        dialog.Resources["ContentDialogMaxWidth"] = 600d;
        dialog.Resources["ContentDialogMinWidth"] = 0d;
        SettingsViewSizeChanged(this, null);
        SizeChanged += SettingsViewSizeChanged;
        dialog.Opened += (_, _) => view.FocusInitialControl(focusSize);
        settingsDialog = dialog;

        void SettingsViewSizeChanged(object sender, WindowSizeChangedEventArgs? args)
        {
            view.Width = Math.Clamp(Root.ActualWidth - 76, 0, 552);
        }

        try
        {
            await dialog.ShowAsync();
        }
        finally
        {
            settingsDialog = null;
            SizeChanged -= SettingsViewSizeChanged;
            SettingsButton.Focus(FocusState.Programmatic);
        }
    }

    private void SpeakClicked(object sender, RoutedEventArgs args) => SpeakReading();
    private async void SettingsClicked(object sender, RoutedEventArgs args) => await OpenSettingsAsync();
    private async void SizeClicked(object sender, RoutedEventArgs args) => await OpenSettingsAsync(focusSize: true);
    private void SystemThemeClicked(object sender, RoutedEventArgs args) => SetTheme("System");
    private void LightThemeClicked(object sender, RoutedEventArgs args) => SetTheme("Light");
    private void DarkThemeClicked(object sender, RoutedEventArgs args) => SetTheme("Dark");
    private void QuitClicked(object sender, RoutedEventArgs args) => Quit();

    private void SpeakBatteryShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        SpeakReading();
    }

    private void SpeakPowerShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        SpeakReading(statusOnly: true);
    }

    private async void SettingsShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await OpenSettingsAsync();
    }

    private void LightShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        SetTheme("Light");
    }

    private void DarkShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        SetTheme("Dark");
    }

    private void QuitShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        Quit();
    }
}
