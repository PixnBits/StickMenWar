# StickMen War

A modern Windows 11 screensaver in the spirit of the ~2005 StickMen War screensaver. Two teams of stick figures (blue and pink) walk in from opposite sides of **a copy of your desktop** and make a mess of it.

Nothing in this program writes your wallpaper, moves real icons, or draws on the live desktop. When you move the mouse, press a key, or click, it exits and the real desktop is untouched.

This is an independent, clean-room reimplementation. It is not affiliated with PaintedBus, The Spencer Group, or the original screensaver.

## What it looks like

Stick figures fight across your desktop. Combat, pie fights, zombies, and the garden roam the whole screen in 2D. Sports and construction stay on the ground and use the taskbar. Each mode changes the weapons and the scenery.

![Classic R](screenshots/classic-r.png)
*Classic R — blue and pink stick armies roam the desktop and trade shots in 2D.*

![Classic G / water balloons](screenshots/classic-g.png)
*Classic G — the same full-screen roam, fought with water balloons and blue splashes.*

![Pie fight](screenshots/pie-fight.png)
*Pie fight — pies fly in open 2D space and leave cream splatters.*

![Sports](screenshots/sports.png)
*Sports — blue and pink stay on the ground and line up on either side of a ball.*

![Garden](screenshots/garden.png)
*Garden — the fight roams the screen and plants flowers where the seeds land.*

![Construction](screenshots/construction.png)
*Construction — stick builders stay on the ground and raise a brick wall.*

![Zombie](screenshots/zombie.png)
*Zombie — green zombies roam the screen and close in on the stick figures.*

These frames were rendered by the game's own BattlePainter and BattleWorld on a plain stand-in desktop background, so they show the low-fi stick-figure look without anyone's real desktop. Roaming modes are caught mid-fight across the screen.

## What you get

- Primary-monitor screenshot as the battlefield
- Vector stickmen (circle head, line body, arms, and legs) with a light halo so they stay readable on dark desktops and sharp on high-DPI displays
- Classic combat: pistols, tommy guns, machine guns, rockets, bombs, flamethrowers
- Permanent-for-the-session damage on the screenshot: craters, burns, and the big red circles
- Ragdoll knockouts, smoke, splashes, and other particles
- Taskbar and open-window title bars as ground for Sports and Construction. Combat, pie fights, zombies, and the garden steer freely in two dimensions instead
- Desktop icons as cover (stickmen draw behind them until a blast wipes that spot) and as the ball in sports modes
- Mouse movement makes nearby stickmen scatter or duck
- Random events: supply drop, a giant boss, and a short “the icons woke up”
- Army presets from 1v1 through World War (128)
- Aggression, sound, and two different “what survives the round” switches
- A summary card between rounds
- Screensaver switches: `/s` run, `/c` settings, `/p HWND` preview, `/t` windowed test

## Modes

| Mode | What they do |
| --- | --- |
| Classic R | Guns, bombs, rockets, flamethrowers, blood |
| Classic G | Water balloons, water guns, frisbees. Knockouts, no blood |
| Pie fight | Pies |
| Snowball | Snowballs |
| Confetti | Confetti bursts. Three stuns and they're out |
| Bubbles | Floating bubbles, same stun rules |
| Sports | Soccer (goals) or dodgeball (a fast hit drops them). The ball is a desktop icon |
| Construction | They brick over the damage and stack little platforms |
| Garden | Seeds patch holes and plant flowers |
| Zombie infection | A couple of zombies bite the rest. Green goo, not blood |
| Holiday | Auto-picks winter (December), Halloween (October), or fireworks |

Classic R weapon checkboxes match the old settings dialog: each side can bring tommy guns, bombs, rockets, machine guns, and flamethrowers. Pistols stay in the pool so a side with everything unchecked can still fight.

**Reset the background after each round** restores the screenshot, including craters, bricks, and flowers.

**Clean carnage off the battlefield** removes blood, goo, pies, and bodies between rounds, but leaves structural damage unless you also reset the background.

## Build

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (the .NET 9 SDK can build this project too) on Windows.

```powershell
dotnet build StickMenWar.sln -c Release
dotnet test StickMenWar.sln -c Release
dotnet run --project src/StickMenWar.SimCheck -c Release
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

`build.ps1` writes:

- `publish/StickMenWar.exe` — self-contained single-file app
- `publish/StickMenWar.scr` — the same file, renamed for Windows

The publish is `win-x64`, self-contained, so the screensaver machine does not need a separate .NET install. The file is large because the runtime is inside it. You can rename either output to `.scr`.

A windowed test (no install, Esc closes, Space pauses):

```powershell
dotnet run --project src/StickMenWar -c Release -- /t
```

Settings without going fullscreen:

```powershell
dotnet run --project src/StickMenWar -c Release -- /c
```

GitHub Actions (`.github/workflows/build.yml`) runs the headless simulation on Ubuntu and uploads `StickMenWar.scr` from the Windows build. You can download that artifact from the latest run if you don't want to build locally.

## Install on Windows 11

1. Publish or download `StickMenWar.scr`.
2. Either right-click it and choose **Install**, or copy it to `C:\Windows\System32`. A 64-bit `.scr` belongs in `System32` (not `SysWOW64`).
3. Open **Settings → Personalization → Lock screen → Screen saver**.
4. Choose **StickMenWar**. Use **Settings** for modes and **Preview** for the little monitor.

Double-clicking the `.scr` opens the settings dialog (no `/s` switch). Windows passes `/s` when the screensaver actually starts.

The screensaver closes on mouse movement, a key, or a click. The preview and the windowed test do not.

Settings are stored in `%AppData%\StickMenWar\settings.json`. If something throws, a stack trace is written to `%AppData%\StickMenWar\last-error.txt`.

## Project layout

- `src/StickMenWar.Core` — battle simulation with no Windows dependencies. This is what `StickMenWar.SimCheck` exercises, including on Linux and in CI.
- `src/StickMenWar` — WinForms host: screenshot, icon/window probe, vector drawing, sound, settings, and the screensaver protocol.
- `src/StickMenWar.SimCheck` — a short smoke test that every mode can run without blowing up.
- `src/StickMenWar.Tests` — unit tests for the desktop fallback, the stick halo, and 2D roaming versus grounded movement.

## Known limitations

- Primary monitor only. Other monitors stay on the normal desktop.
- Icon positions use the usual desktop list-view query. That allocates a small buffer inside Explorer, writes a rectangle request, and reads the result back. It does not create a remote thread. Locked-down machines, or a shell that no longer hosts icons in `SysListView32`, just skip icon cover and use a drawn folder as the sports ball.
- Sports and Construction walk along the top edge of a window. Roaming modes do not snap down onto it. Bullets do not stop on the glass; they scar the screenshot.
- “Hiding behind an icon” is draw order: the captured icon is painted again on top of stickmen until a blast marks it destroyed.
- Sound is a handful of synthesized noises, not recorded effects. The tiny preview is silent so it doesn't click inside the settings dialog.
- World War (128) on a 4K screenshot uses a noticeable amount of memory (two full-screen bitmaps plus the runtime). It is still fine on a normal desktop, but it is the heavy preset on purpose.
- High aggression and heavy weapons can end a round in a few seconds. The summary sits, then the next round starts. Uncheck **Clean carnage** and leave **Reset the background** off if you want the desktop to keep accumulating damage.
- The single-file executable unpacks native libraries on first launch. Some antivirus tools are noisy about that pattern.

## License

[MIT](LICENSE) © 2026 Nick Oliver
