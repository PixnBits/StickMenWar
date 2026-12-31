using StickMenWar.Core;

namespace StickMenWar.Tests;

public class CaptureFallbackTests
{
    [Fact]
    public void Run_mode_captures_before_the_fullscreen_window_is_shown()
    {
        var log = new List<string>();
        var form = ScreensaverStartup.Start(
            captureDesktop: () =>
            {
                log.Add("capture");
                return "desktop";
            },
            showFullscreen: scene =>
            {
                log.Add("show:" + scene);
                return "saver";
            });

        Assert.Equal(new[] { "capture", "show:desktop" }, log);
        Assert.Equal("saver", form);
    }

    [Fact]
    public void Show_is_not_called_when_capture_throws()
    {
        var shown = false;
        Assert.Throws<InvalidOperationException>(() => ScreensaverStartup.Start<string, string>(
            captureDesktop: () => throw new InvalidOperationException("capture failed"),
            showFullscreen: _ =>
            {
                shown = true;
                return "saver";
            }));
        Assert.False(shown);
    }

    [Theory]
    [InlineData(true, true, BackdropPolicy.Source.Screen)]
    [InlineData(true, false, BackdropPolicy.Source.Screen)]
    [InlineData(false, true, BackdropPolicy.Source.Wallpaper)]
    [InlineData(false, false, BackdropPolicy.Source.Gradient)]
    public void Fallback_chain_is_screen_then_wallpaper_then_gradient(bool screen, bool wallpaper, BackdropPolicy.Source expected)
    {
        Assert.Equal(expected, BackdropPolicy.Choose(screen, wallpaper));
    }

    [Fact]
    public void All_black_capture_is_unusable_and_a_dark_wallpaper_is_not()
    {
        var black = Solid(width: 64, height: 40, b: 0, g: 0, r: 0);
        var dark = Solid(width: 64, height: 40, b: 28, g: 24, r: 22);
        var blue = Solid(width: 64, height: 40, b: BackdropPolicy.GradientTopB, g: BackdropPolicy.GradientTopG, r: BackdropPolicy.GradientTopR);

        Assert.True(BackdropPolicy.IsUnusable(black, 64, 40, 64 * 4));
        Assert.False(BackdropPolicy.IsUnusable(dark, 64, 40, 64 * 4));
        Assert.False(BackdropPolicy.IsUnusable(blue, 64, 40, 64 * 4));
        Assert.True(BackdropPolicy.IsUnusable(ReadOnlySpan<byte>.Empty, 0, 0, 0));
    }

    [Fact]
    public void Padded_stride_still_sees_a_non_black_pixel()
    {
        int width = 8;
        int height = 4;
        int stride = width * 4 + 16;
        var buf = new byte[stride * height];
        int i = stride + 4;
        buf[i] = 40;
        buf[i + 1] = 80;
        buf[i + 2] = 120;
        Assert.False(BackdropPolicy.IsUnusable(buf, width, height, stride));
    }

    [Fact]
    public void Gradient_fallback_is_blue_rather_than_a_black_void()
    {
        int sumTop = BackdropPolicy.GradientTopR + BackdropPolicy.GradientTopG + BackdropPolicy.GradientTopB;
        int sumBottom = BackdropPolicy.GradientBottomR + BackdropPolicy.GradientBottomG + BackdropPolicy.GradientBottomB;
        Assert.True(sumTop > 80);
        Assert.True(sumBottom > sumTop);
        Assert.True(BackdropPolicy.GradientTopB > BackdropPolicy.GradientTopR);
        Assert.True(BackdropPolicy.GradientBottomB > 80);
    }

    static byte[] Solid(int width, int height, byte b, byte g, byte r)
    {
        var buf = new byte[width * height * 4];
        for (int i = 0; i < buf.Length; i += 4)
        {
            buf[i] = b;
            buf[i + 1] = g;
            buf[i + 2] = r;
            buf[i + 3] = 255;
        }
        return buf;
    }
}
