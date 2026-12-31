using System.Runtime.CompilerServices;

namespace StickMenWar.Tests;

static class DrawingUnix
{
    [ModuleInitializer]
    internal static void EnableUnixDrawing()
    {
        AppContext.SetSwitch("System.Drawing.EnableUnixSupport", true);
    }
}
