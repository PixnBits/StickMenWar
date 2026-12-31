namespace StickMenWar.Core;

/// <summary>
/// Subtle light rim drawn under black stick ink so figures stay readable on dark desktops
/// and still look crisp on light ones.
/// </summary>
public static class StickOutline
{
    public const int Alpha = 220;
    public const int R = 246;
    public const int G = 249;
    public const int B = 252;

    public static float Width(float inkWidth) => Math.Max(1f, inkWidth) + 2.6f;
}
