namespace StickMenWar.Core;

/// <summary>
/// /s must copy the desktop before any fullscreen window exists. The black topmost
/// saver form would otherwise become the battlefield.
/// </summary>
public static class ScreensaverStartup
{
    public static TForm Start<TScene, TForm>(Func<TScene> captureDesktop, Func<TScene, TForm> showFullscreen)
    {
        ArgumentNullException.ThrowIfNull(captureDesktop);
        ArgumentNullException.ThrowIfNull(showFullscreen);
        var scene = captureDesktop();
        return showFullscreen(scene);
    }
}
