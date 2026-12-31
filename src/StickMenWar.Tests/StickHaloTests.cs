using System.Drawing;
using System.Drawing.Imaging;
using StickMenWar.Core;

namespace StickMenWar.Tests;

public class StickHaloTests
{
    [Fact]
    public void Halo_is_wider_than_the_black_ink()
    {
        Assert.True(StickOutline.Width(2f) > 2f);
        Assert.True(StickOutline.R > 220 && StickOutline.G > 220 && StickOutline.B > 220);
        Assert.InRange(StickOutline.Alpha, 160, 255);
    }

    [Fact]
    public void Dark_background_shows_a_light_halo_and_black_ink_on_a_stick_figure()
    {
        var world = QuietWorld();
        var man = world.Men[0];
        man.X = 150f;
        man.Y = 120f;
        man.Scale = 1.8f;
        man.Weapon = WeaponKind.Pistol;
        man.Aim = 0f;
        man.Facing = 1f;
        man.Pose = StickPose.Stand;
        man.Team = Teams.Blue;
        world.Men.Clear();
        world.Men.Add(man);
        world.Projectiles.Clear();
        world.Particles.Clear();
        world.Decals.Clear();
        world.Ragdolls.Clear();

        using var frame = Render(world);
        var (light, ink) = Count(frame);
        Assert.True(light > 30, $"expected a light halo, found {light} light pixels and {ink} ink pixels");
        Assert.True(ink > 30, $"expected black stick ink, found {ink} ink pixels and {light} light pixels");

        int weaponLight = 0;
        int weaponInk = 0;
        for (int y = 78; y <= 108; y++)
        {
            for (int x = 176; x <= 210; x++)
            {
                var c = frame.GetPixel(x, y);
                if (c.R > 170 && c.G > 170 && c.B > 170) weaponLight++;
                if (c.R < 50 && c.G < 50 && c.B < 50) weaponInk++;
            }
        }

        Assert.True(weaponLight > 0, "pistol had no light halo");
        Assert.True(weaponInk > 0, "pistol had no black ink");
    }

    [Fact]
    public void Dark_background_shows_a_light_halo_on_a_ragdoll()
    {
        var world = QuietWorld();
        world.Men.Clear();
        world.Projectiles.Clear();
        world.Particles.Clear();
        world.Decals.Clear();
        var rag = new Ragdoll { Team = Teams.Pink, Scale = 1.6f };
        float[] xs = { 160, 160, 160, 138, 182, 146, 176 };
        float[] ys = { 70, 92, 116, 100, 102, 142, 144 };
        for (int i = 0; i < 7; i++)
        {
            rag.X[i] = xs[i];
            rag.Y[i] = ys[i];
        }
        world.Ragdolls.Add(rag);

        using var frame = Render(world);
        var (light, ink) = Count(frame);
        Assert.True(light > 20, $"ragdoll halo missing, light {light} ink {ink}");
        Assert.True(ink > 20, $"ragdoll ink missing, light {light} ink {ink}");
    }

    static BattleWorld QuietWorld()
    {
        var settings = new BattleSettings
        {
            Mode = BattleMode.ClassicR,
            Army = ArmyPreset.Duel,
            RandomEvents = false,
            MouseReactions = false,
            Sound = false
        };
        var world = new BattleWorld(settings, new Random(1));
        world.Configure(320, 200);
        world.SetPlatforms(new[]
        {
            new Platform { X = -20, Y = 190, W = 400, Kind = PlatformKind.Ground }
        });
        world.Start();
        foreach (var man in world.Men)
            man.Cooldown = 100f;
        while (world.BannerTime > 0f)
            world.Update(0.05f, null);
        return world;
    }

    static Bitmap Render(BattleWorld world)
    {
        int w = (int)world.Width;
        int h = (int)world.Height;
        var backdrop = Color.FromArgb(12, 18, 32);
        using var terrain = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(terrain))
            g.Clear(backdrop);
        var frame = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(frame))
        {
            g.Clear(backdrop);
            BattlePainter.Draw(g, world, terrain, Array.Empty<Bitmap>(), null);
        }
        return frame;
    }

    static (int Light, int Ink) Count(Bitmap frame)
    {
        int light = 0;
        int ink = 0;
        for (int y = 0; y < frame.Height; y++)
        {
            for (int x = 0; x < frame.Width; x++)
            {
                var c = frame.GetPixel(x, y);
                if (c.R > 170 && c.G > 170 && c.B > 170) light++;
                else if (c.R < 8 && c.G < 8 && c.B < 8) ink++;
            }
        }
        return (light, ink);
    }
}
