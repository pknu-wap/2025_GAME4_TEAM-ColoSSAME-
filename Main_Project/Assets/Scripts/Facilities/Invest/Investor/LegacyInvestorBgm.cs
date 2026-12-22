// Compatibility for the original investor scripts. SoundManager owns playback.
public sealed class BGMController
{
    private static readonly BGMController Forwarder = new();

    public static BGMController Instance => SoundManager.Instance != null ? Forwarder : null;

    private BGMController() { }

    public void PlayLoadingBGM()
    {
        SoundManager.Instance?.PlayCurrentSceneBgm();
    }

    public void PlayDefaultBGM()
    {
        SoundManager.Instance?.PlayCurrentSceneBgm();
    }
}
