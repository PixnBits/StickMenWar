using System.Drawing.Imaging;
using StickMenWar.Core;

namespace StickMenWar;

sealed class DesktopScene : IDisposable
{
    public Bitmap Background { get; }
    public List<Platform> Platforms { get; }
    public List<CoverIcon> Icons { get; }
    public List<Bitmap> IconImages { get; }
    public Bitmap BallImage { get; }

    DesktopScene(Bitmap background, List<Platform> platforms, List<CoverIcon> icons, List<Bitmap> iconImages, Bitmap ball)
    {
        Background = background;
        Platforms = platforms;
        Icons = icons;
        IconImages = iconImages;
        BallImage = ball;
    }

    public static DesktopScene Build(Size destination)
    {
        var screen = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, Math.Max(640, destination.Width), Math.Max(480, destination.Height));
        Bitmap? shot = null;
        bool captured = false;
        try
        {
            shot = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(shot);
            g.CopyFromScreen(screen.Location, Point.Empty, screen.Size, CopyPixelOperation.SourceCopy);
            captured = true;
        }
        catch
        {
            shot?.Dispose();
            shot = null;
        }

        var platforms = new List<Platform>();
        var icons = new List<CoverIcon>();
        ProbeLayout(screen, platforms, icons);

        var background = new Bitmap(Math.Max(1, destination.Width), Math.Max(1, destination.Height), PixelFormat.Format32bppPArgb);
        float sx = background.Width / (float)Math.Max(1, screen.Width);
        float sy = background.Height / (float)Math.Max(1, screen.Height);
        using (var g = Graphics.FromImage(background))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
            if (shot != null)
            {
                g.DrawImage(shot, 0, 0, background.Width, background.Height);
                foreach (var p in platforms)
                {
                    p.X *= sx;
                    p.Y *= sy;
                    p.W *= sx;
                }
            }
            else
            {
                platforms.Clear();
                icons.Clear();
                PaintFakeDesktop(g, background.Size, platforms, icons);
            }
        }
        shot?.Dispose();

        if (platforms.Count == 0)
        {
            platforms.Add(new Platform
            {
                X = -40,
                Y = background.Height - 2,
                W = background.Width + 80,
                Kind = PlatformKind.Ground
            });
        }

        var images = new List<Bitmap>();
        var kept = new List<CoverIcon>();
        foreach (var icon in icons)
        {
            var rect = Rectangle.Intersect(
                new Rectangle((int)(icon.X * sx), (int)(icon.Y * sy), Math.Max(1, (int)(icon.W * sx)), Math.Max(1, (int)(icon.H * sy))),
                new Rectangle(0, 0, background.Width, background.Height));
            if (rect.Width < 8 || rect.Height < 8) continue;
            var crop = background.Clone(rect, PixelFormat.Format32bppPArgb);
            icon.X = rect.X;
            icon.Y = rect.Y;
            icon.W = rect.Width;
            icon.H = rect.Height;
            icon.ImageIndex = images.Count;
            images.Add(crop);
            kept.Add(icon);
        }

        if (kept.Count == 0 && !captured)
            AddFallbackIcons(background, kept, images);

        var ball = images.Count > 0 ? (Bitmap)images[0].Clone() : DrawFolderIcon(48);
        return new DesktopScene(background, platforms, kept, images, ball);
    }

    public void Dispose()
    {
        Background.Dispose();
        BallImage.Dispose();
        foreach (var image in IconImages) image.Dispose();
    }

    static void ProbeLayout(Rectangle screen, List<Platform> platforms, List<CoverIcon> icons)
    {
        try
        {
            var wa = Screen.PrimaryScreen?.WorkingArea ?? screen;
            if (wa.Bottom < screen.Bottom - 2)
            {
                float y = wa.Bottom - screen.Top;
                platforms.Add(new Platform { X = -80, Y = y, W = screen.Width + 160, Kind = PlatformKind.Taskbar });
                platforms.Add(new Platform { X = -80, Y = screen.Height - 2, W = screen.Width + 160, Kind = PlatformKind.Ground });
            }
            else
            {
                platforms.Add(new Platform { X = -80, Y = screen.Height - 2, W = screen.Width + 160, Kind = PlatformKind.Taskbar });
            }
        }
        catch
        {
            platforms.Add(new Platform { X = -80, Y = screen.Height - 2, W = screen.Width + 160, Kind = PlatformKind.Ground });
        }

        TryWindows(screen, platforms);
        TryIcons(screen, icons);
    }

    static void TryWindows(Rectangle screen, List<Platform> platforms)
    {
        var found = new List<Rectangle>();
        uint self = (uint)Environment.ProcessId;
        try
        {
            NativeMethods.EnumWindows((hwnd, _) =>
            {
                try
                {
                    if (!NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd)) return true;
                    NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
                    if (pid == self) return true;
                    var cls = new char[64];
                    int n = NativeMethods.GetClassName(hwnd, cls, cls.Length);
                    var name = n > 0 ? new string(cls, 0, n) : "";
                    if (name is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return true;
                    if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DwmwaCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                        return true;

                    NativeMethods.Rect rect = default;
                    if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DwmwaExtendedFrameBounds, out NativeMethods.Rect ext, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.Rect>()) == 0)
                        rect = ext;
                    else if (!NativeMethods.GetWindowRect(hwnd, out rect))
                        return true;
                    if (rect.Width < 120 || rect.Height < 48) return true;
                    var local = new Rectangle(rect.Left - screen.Left, rect.Top - screen.Top, rect.Width, rect.Height);
                    if (!local.IntersectsWith(new Rectangle(0, 0, screen.Width, screen.Height))) return true;
                    found.Add(local);
                }
                catch
                {
                    // One bad window should not blank the battlefield.
                }
                return true;
            }, IntPtr.Zero);
        }
        catch
        {
            return;
        }

        foreach (var rect in found.OrderByDescending(r => r.Width * r.Height).Take(12))
        {
            platforms.Add(new Platform
            {
                X = rect.X + 6,
                Y = Math.Max(0, rect.Y),
                W = Math.Max(40, rect.Width - 12),
                Kind = PlatformKind.Window
            });
        }
    }

    static void TryIcons(Rectangle screen, List<CoverIcon> icons)
    {
        IntPtr list = IntPtr.Zero;
        IntPtr process = IntPtr.Zero;
        IntPtr remote = IntPtr.Zero;
        try
        {
            list = FindDesktopList();
            if (list == IntPtr.Zero) return;
            int count = (int)NativeMethods.SendMessage(list, NativeMethods.LvmGetItemCount, IntPtr.Zero, IntPtr.Zero);
            if (count <= 0 || count > 400) return;
            NativeMethods.GetWindowThreadProcessId(list, out uint pid);
            process = NativeMethods.OpenProcess(
                NativeMethods.ProcessVmOperation | NativeMethods.ProcessVmRead | NativeMethods.ProcessVmWrite | NativeMethods.ProcessQueryInformation,
                false, pid);
            if (process == IntPtr.Zero) return;
            remote = NativeMethods.VirtualAllocEx(process, IntPtr.Zero, (UIntPtr)64, NativeMethods.MemCommit | NativeMethods.MemReserve, NativeMethods.PageReadWrite);
            if (remote == IntPtr.Zero) return;
            if (!NativeMethods.GetWindowRect(list, out var listRect)) return;

            for (int i = 0; i < count && icons.Count < 40; i++)
            {
                var request = new NativeMethods.Rect { Left = NativeMethods.LvirBounds };
                if (!NativeMethods.WriteProcessMemory(process, remote, ref request, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.Rect>(), out _))
                    continue;
                NativeMethods.SendMessage(list, NativeMethods.LvmGetItemRect, (IntPtr)i, remote);
                if (!NativeMethods.ReadProcessMemory(process, remote, out var item, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.Rect>(), out _))
                    continue;
                int w = item.Right - item.Left;
                int h = item.Bottom - item.Top;
                if (w < 16 || h < 16 || w > 360 || h > 240) continue;
                int x = listRect.Left + item.Left - screen.Left;
                int y = listRect.Top + item.Top - screen.Top;
                if (x > screen.Width || y > screen.Height || x + w < 0 || y + h < 0) continue;
                icons.Add(new CoverIcon { X = x, Y = y, W = w, H = h });
            }
        }
        catch
        {
            icons.Clear();
        }
        finally
        {
            if (remote != IntPtr.Zero && process != IntPtr.Zero)
                NativeMethods.VirtualFreeEx(process, remote, UIntPtr.Zero, NativeMethods.MemRelease);
            if (process != IntPtr.Zero) NativeMethods.CloseHandle(process);
        }
    }

    static IntPtr FindDesktopList()
    {
        IntPtr progman = NativeMethods.FindWindow("Progman", null);
        IntPtr list = FindList(progman);
        if (list != IntPtr.Zero) return list;
        IntPtr found = IntPtr.Zero;
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            var def = NativeMethods.FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (def == IntPtr.Zero) return true;
            found = FindList(hwnd);
            return found == IntPtr.Zero;
        }, IntPtr.Zero);
        return found;
    }

    static IntPtr FindList(IntPtr parent)
    {
        var def = NativeMethods.FindWindowEx(parent, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (def == IntPtr.Zero) return IntPtr.Zero;
        var list = NativeMethods.FindWindowEx(def, IntPtr.Zero, "SysListView32", "FolderView");
        if (list == IntPtr.Zero)
            list = NativeMethods.FindWindowEx(def, IntPtr.Zero, "SysListView32", null);
        return list;
    }

    static void PaintFakeDesktop(Graphics g, Size size, List<Platform> platforms, List<CoverIcon> icons)
    {
        using var brush = new System.Drawing.Drawing2D.LinearGradientBrush(
            new Rectangle(0, 0, size.Width, size.Height),
            Color.FromArgb(14, 58, 120),
            Color.FromArgb(86, 168, 214),
            90f);
        g.FillRectangle(brush, 0, 0, size.Width, size.Height);
        int bar = Math.Max(36, size.Height / 18);
        using var task = new SolidBrush(Color.FromArgb(28, 28, 32));
        g.FillRectangle(task, 0, size.Height - bar, size.Width, bar);
        platforms.Clear();
        platforms.Add(new Platform { X = -40, Y = size.Height - bar, W = size.Width + 80, Kind = PlatformKind.Taskbar });
        platforms.Add(new Platform { X = -40, Y = size.Height - 2, W = size.Width + 80, Kind = PlatformKind.Ground });

        DrawFakeWindow(g, platforms, 80, 70, Math.Min(420, size.Width / 3), Math.Min(260, size.Height / 3));
        DrawFakeWindow(g, platforms, size.Width / 2, 120, Math.Min(380, size.Width / 3), Math.Min(220, size.Height / 3));
        icons.Clear();
    }

    static void DrawFakeWindow(Graphics g, List<Platform> platforms, int x, int y, int w, int h)
    {
        if (w < 80 || h < 50) return;
        using var body = new SolidBrush(Color.FromArgb(236, 236, 236));
        using var title = new SolidBrush(Color.FromArgb(32, 32, 32));
        g.FillRectangle(body, x, y, w, h);
        g.FillRectangle(title, x, y, w, 28);
        platforms.Add(new Platform { X = x, Y = y, W = w, Kind = PlatformKind.Window });
    }

    static void AddFallbackIcons(Bitmap background, List<CoverIcon> icons, List<Bitmap> images)
    {
        using var g = Graphics.FromImage(background);
        for (int i = 0; i < 4; i++)
        {
            int x = 24;
            int y = 24 + i * 92;
            if (y + 72 > background.Height - 48) break;
            using var icon = DrawFolderIcon(64);
            g.DrawImage(icon, x, y, 64, 56);
            var crop = background.Clone(new Rectangle(x, y, 64, 64), PixelFormat.Format32bppPArgb);
            icons.Add(new CoverIcon { X = x, Y = y, W = 64, H = 64, ImageIndex = images.Count });
            images.Add(crop);
        }
    }

    public static Bitmap DrawFolderIcon(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        using var tab = new SolidBrush(Color.FromArgb(255, 196, 92));
        using var body = new SolidBrush(Color.FromArgb(255, 214, 102));
        using var edge = new Pen(Color.FromArgb(120, 72, 16), 2f);
        g.FillRectangle(tab, size * 0.12f, size * 0.22f, size * 0.38f, size * 0.16f);
        g.FillRectangle(body, size * 0.1f, size * 0.34f, size * 0.8f, size * 0.5f);
        g.DrawRectangle(edge, size * 0.1f, size * 0.34f, size * 0.8f, size * 0.5f);
        return bmp;
    }
}
