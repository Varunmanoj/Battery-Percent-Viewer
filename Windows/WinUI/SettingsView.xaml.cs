using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace BatteryViewer.WinUI;

public sealed partial class SettingsView : UserControl
{
    private readonly ViewerPreferences preferences;
    private readonly MainWindow owner;
    private readonly List<string> voiceIds = [""];
    private readonly StackPanel[] panes;
    private bool ready;

    internal event Action? DismissRequested;

    internal SettingsView(MainWindow owner, ViewerPreferences preferences, string version)
    {
        this.owner = owner;
        this.preferences = preferences;
        InitializeComponent();

        panes = [DisplayPane, SpeechPane, AnnouncementsPane, BackgroundPane, AboutPane];
        Sections.SelectedIndex = 0;
        SizeSlider.Value = preferences.Size;
        ThemePicker.SelectedItem = preferences.Theme;
        VoicePicker.Items.Add("System default");
        try
        {
            foreach (var voice in SpeechOutput.Voices())
            {
                voiceIds.Add(voice.Id);
                VoicePicker.Items.Add($"{voice.DisplayName} · {voice.Language}");
            }
        }
        catch (Exception)
        {
            ToolTipService.SetToolTip(VoicePicker, "Windows could not list installed speech voices.");
        }

        VoicePicker.SelectedIndex = Math.Max(0, voiceIds.IndexOf(preferences.Voice));
        AnnouncePower.IsChecked = preferences.AnnouncePower;
        AnnounceLow.IsChecked = preferences.AnnounceLow;
        ThresholdSlider.Value = preferences.LowThreshold;
        ThresholdSlider.IsEnabled = preferences.AnnounceLow;
        BackgroundCheckBox.IsChecked = preferences.RunInBackground;
        VersionText.Text = $"Battery % Viewer, version {version}";
        UpdateSizeValue();
        UpdateThresholdValue();
        ready = true;
    }

    internal void FocusInitialControl(bool focusSize)
    {
        if (focusSize)
            SizeSlider.Focus(FocusState.Programmatic);
        else if (Sections.SelectedItem is ListViewItem item)
            item.Focus(FocusState.Programmatic);
    }

    private void SectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!ready) return;
        for (var index = 0; index < panes.Length; index++)
            panes[index].Visibility = index == Sections.SelectedIndex ? Visibility.Visible : Visibility.Collapsed;
        DetailsScroll.ChangeView(null, 0, null, disableAnimation: true);
    }

    private void PercentageSizeChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (!ready) return;
        preferences.Size = (int)Math.Round(args.NewValue);
        UpdateSizeValue();
        owner.UpdateTextSize();
    }

    private void UpdateSizeValue()
    {
        SizeValue.Text = $"{preferences.Size} pt";
        AutomationProperties.SetItemStatus(SizeSlider, $"{preferences.Size} points");
    }

    private void ThemeChanged(object sender, SelectionChangedEventArgs args)
    {
        if (ready && ThemePicker.SelectedItem is string theme) owner.SetTheme(theme);
    }

    private void VoiceChanged(object sender, SelectionChangedEventArgs args)
    {
        if (ready && VoicePicker.SelectedIndex >= 0) preferences.Voice = voiceIds[VoicePicker.SelectedIndex];
    }

    private void PreviewClicked(object sender, RoutedEventArgs args) => owner.SpeakReading();

    private void DismissClicked(object sender, RoutedEventArgs args) => DismissRequested?.Invoke();

    private void AnnouncementsChanged(object sender, RoutedEventArgs args)
    {
        if (!ready) return;
        preferences.AnnouncePower = AnnouncePower.IsChecked == true;
        preferences.AnnounceLow = AnnounceLow.IsChecked == true;
        ThresholdSlider.IsEnabled = preferences.AnnounceLow;
    }

    private void ThresholdChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (!ready) return;
        preferences.LowThreshold = (int)Math.Round(args.NewValue);
        UpdateThresholdValue();
    }

    private void UpdateThresholdValue()
    {
        ThresholdValue.Text = $"{preferences.LowThreshold}%";
        AutomationProperties.SetItemStatus(ThresholdSlider, $"{preferences.LowThreshold} percent");
    }

    private void BackgroundChanged(object sender, RoutedEventArgs args)
    {
        if (!ready) return;
        var requested = BackgroundCheckBox.IsChecked == true;
        var applied = owner.SetBackgroundMonitoring(requested);
        BackgroundStatus.Visibility = applied ? Visibility.Collapsed : Visibility.Visible;
        if (applied) return;

        BackgroundStatus.Text = "Windows could not add the notification area icon.";
        ready = false;
        BackgroundCheckBox.IsChecked = false;
        ready = true;
    }
}
