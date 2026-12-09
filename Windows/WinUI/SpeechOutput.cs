using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.SpeechSynthesis;

namespace BatteryViewer.WinUI;

internal sealed class SpeechOutput : IDisposable
{
    private MediaPlayer? player;
    private MediaSource? source;
    private SpeechSynthesisStream? audio;
    private int request;

    public event Action<string>? Failed;

    public static IReadOnlyList<VoiceInformation> Voices() =>
        SpeechSynthesizer.AllVoices.OrderBy(voice => voice.DisplayName).ToArray();

    public async Task SpeakAsync(string text, string voiceId)
    {
        var current = ++request;
        StopPlayback();
        try
        {
            using var synthesizer = new SpeechSynthesizer();
            if (voiceId.Length != 0)
                synthesizer.Voice = Voices().FirstOrDefault(v => v.Id == voiceId) ?? SpeechSynthesizer.DefaultVoice;
            var stream = await synthesizer.SynthesizeTextToStreamAsync(text);
            if (current != request)
            {
                stream.Dispose();
                return;
            }

            audio = stream;
            source = MediaSource.CreateFromStream(audio, audio.ContentType);
            player = new MediaPlayer();
            player.CommandManager.IsEnabled = false;
            player.MediaFailed += (_, _) =>
            {
                if (current == request) Failed?.Invoke("Windows could not play the speech audio.");
            };
            player.Source = source;
            player.Play();
        }
        catch (Exception)
        {
            if (current == request)
                Failed?.Invoke("Windows could not speak this reading. Check that a Windows speech voice is installed.");
        }
    }

    private void StopPlayback()
    {
        player?.Dispose();
        source?.Dispose();
        audio?.Dispose();
        player = null;
        source = null;
        audio = null;
    }

    public void Dispose()
    {
        ++request;
        StopPlayback();
    }
}
