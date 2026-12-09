using Microsoft.Win32;
using Windows.Storage;

namespace BatteryViewer.WinUI;

internal sealed class ViewerPreferences
{
    private const string LegacyPath = @"HKEY_CURRENT_USER\Software\Varun Manoj Kumar\Battery Viewer";
    private readonly ApplicationDataContainer settings = ApplicationData.Current.LocalSettings;

    private string Read(string name, string fallback)
    {
        if (settings.Values.TryGetValue(name, out var saved) && saved is string value)
            return value;

        var legacy = Registry.GetValue(LegacyPath, name, null) as string;
        return legacy ?? fallback;
    }

    private void Save(string name, string value) => settings.Values[name] = value;

    private int IntSetting(string name, int fallback, int min, int max) =>
        int.TryParse(Read(name, ""), out var parsed) ? Math.Clamp(parsed, min, max) : fallback;

    internal int Size
    {
        get => IntSetting("PercentageFontSize", Read("Size", "") switch
        {
            "Large" => 69,
            "Maximum" => 129,
            _ => 99
        }, 48, 180);
        set => Save("PercentageFontSize", value.ToString());
    }

    internal string Theme
    {
        get => Read("Theme", "System") switch { "Light" => "Light", "Dark" => "Dark", _ => "System" };
        set => Save("Theme", value);
    }

    internal string Voice
    {
        get => Read("Voice", "");
        set => Save("Voice", value);
    }

    internal bool AnnouncePower
    {
        get => Read("Power", "0") == "1";
        set => Save("Power", value ? "1" : "0");
    }

    internal bool AnnounceLow
    {
        get => Read("Low", "0") == "1";
        set => Save("Low", value ? "1" : "0");
    }

    internal int LowThreshold
    {
        get => IntSetting("LowBatteryThreshold", 20, 1, 100);
        set => Save("LowBatteryThreshold", value.ToString());
    }

    internal bool RunInBackground
    {
        get => Read("RunInBackground", "0") == "1";
        set => Save("RunInBackground", value ? "1" : "0");
    }
}
