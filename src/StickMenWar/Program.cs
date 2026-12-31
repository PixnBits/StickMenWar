using StickMenWar.Core;

namespace StickMenWar;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (_, e) => LogAndExit(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) LogAndExit(ex);
        };

        var launch = LaunchRequest.Parse(args);
        Form form = launch.Kind switch
        {
            // Copy the desktop before the black fullscreen window exists.
            LaunchKind.Run => ScreensaverStartup.Start(
                captureDesktop: () => DesktopScene.Build(CaptureSize()),
                showFullscreen: scene => new ScreensaverForm(windowed: false, scene)),
            LaunchKind.Test => new ScreensaverForm(windowed: true),
            LaunchKind.Preview => new PreviewForm(launch.Parent),
            _ => new SettingsForm()
        };
        Application.Run(form);
    }

    static Size CaptureSize()
    {
        var bounds = Screen.PrimaryScreen?.Bounds ?? Rectangle.Empty;
        if (bounds.Width < 1 || bounds.Height < 1) return new Size(1280, 720);
        return bounds.Size;
    }

    static void LogAndExit(Exception ex)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StickMenWar");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "last-error.txt"), ex.ToString());
        }
        catch
        {
            // The screensaver must never block logout on a log failure.
        }
        Environment.Exit(1);
    }
}

enum LaunchKind
{
    Settings,
    Run,
    Preview,
    Test
}

readonly record struct LaunchRequest(LaunchKind Kind, IntPtr Parent)
{
    public static LaunchRequest Parse(string[] args)
    {
        var tokens = new List<string>();
        foreach (var arg in args)
        {
            if (string.IsNullOrWhiteSpace(arg)) continue;
            tokens.AddRange(arg.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        if (tokens.Count == 0) return new LaunchRequest(LaunchKind.Settings, IntPtr.Zero);

        LaunchKind? kind = null;
        IntPtr parent = IntPtr.Zero;
        for (int i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i].Trim().Trim('"');
            var body = token.TrimStart('/', '-');
            var split = body.Split(':', 2);
            var cmd = split[0].ToLowerInvariant();
            string? extra = split.Length > 1 ? split[1] : null;
            switch (cmd)
            {
                case "s":
                case "saver":
                case "show":
                    kind = LaunchKind.Run;
                    break;
                case "p":
                case "preview":
                    kind = LaunchKind.Preview;
                    extra ??= i + 1 < tokens.Count ? tokens[++i] : null;
                    parent = ParseHwnd(extra);
                    break;
                case "t":
                case "test":
                    kind = LaunchKind.Test;
                    break;
                case "c":
                case "config":
                    kind = LaunchKind.Settings;
                    break;
            }
        }

        return new LaunchRequest(kind ?? LaunchKind.Settings, parent);
    }

    static IntPtr ParseHwnd(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return IntPtr.Zero;
        text = text.Trim().Trim('"');
        if (long.TryParse(text, out long value)) return new IntPtr(value);
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
            long.TryParse(text.AsSpan(2), System.Globalization.NumberStyles.HexNumber, null, out value))
            return new IntPtr(value);
        return IntPtr.Zero;
    }
}
