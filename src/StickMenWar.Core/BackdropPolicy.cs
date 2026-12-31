namespace StickMenWar.Core;

/// <summary>
/// Picks a battlefield image without ever leaving a dead black frame.
/// Screen capture wins, then the wallpaper, then a blue gradient.
/// </summary>
public static class BackdropPolicy
{
    public const byte GradientTopR = 14;
    public const byte GradientTopG = 58;
    public const byte GradientTopB = 120;
    public const byte GradientBottomR = 86;
    public const byte GradientBottomG = 168;
    public const byte GradientBottomB = 214;

    public enum Source
    {
        Screen,
        Wallpaper,
        Gradient
    }

    public static Source Choose(bool screenUsable, bool wallpaperUsable)
    {
        if (screenUsable) return Source.Screen;
        if (wallpaperUsable) return Source.Wallpaper;
        return Source.Gradient;
    }

    /// <summary>
    /// True when the buffer is missing or essentially black (a failed capture, or the
    /// screensaver's own fullscreen window). A merely dark wallpaper is still usable.
    /// Samples are BGRA.
    /// </summary>
    public static bool IsUnusable(ReadOnlySpan<byte> bgra, int width, int height, int stride)
    {
        if (width <= 0 || height <= 0 || stride < width * 4) return true;
        long need = (long)stride * Math.Max(0, height - 1) + (long)width * 4;
        if (bgra.Length < need) return true;

        int stepX = Math.Max(1, width / 48);
        int stepY = Math.Max(1, height / 48);
        int seen = 0;
        int black = 0;
        for (int y = 0; y < height; y += stepY)
        {
            int row = y * stride;
            for (int x = 0; x < width; x += stepX)
            {
                int i = row + x * 4;
                if ((uint)(i + 2) >= (uint)bgra.Length) continue;
                seen++;
                if (bgra[i] < 8 && bgra[i + 1] < 8 && bgra[i + 2] < 8)
                    black++;
            }
        }

        return IsBlankSample(seen, black);
    }

    public static bool IsBlankSample(int seen, int nearBlack) =>
        seen <= 0 || nearBlack * 100 >= seen * 98;
}
