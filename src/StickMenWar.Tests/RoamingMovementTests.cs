using StickMenWar.Core;

namespace StickMenWar.Tests;

public class RoamingMovementTests
{
    const float Ground = 680f;

    [Theory]
    [InlineData(BattleMode.ClassicR, true)]
    [InlineData(BattleMode.ClassicG, true)]
    [InlineData(BattleMode.Pie, true)]
    [InlineData(BattleMode.Zombie, true)]
    [InlineData(BattleMode.Garden, true)]
    [InlineData(BattleMode.Sports, false)]
    [InlineData(BattleMode.Construction, false)]
    [InlineData(BattleMode.Snowball, false)]
    [InlineData(BattleMode.Confetti, false)]
    [InlineData(BattleMode.Bubble, false)]
    [InlineData(BattleMode.Holiday, false)]
    public void Only_combat_zombie_and_garden_roam(BattleMode mode, bool roams)
    {
        Assert.Equal(roams, BattleWorld.ModeRoams(mode));
        var world = NewWorld(mode);
        Assert.Equal(roams, world.Roams);
    }

    [Theory]
    [InlineData(BattleMode.ClassicR)]
    [InlineData(BattleMode.ClassicG)]
    [InlineData(BattleMode.Pie)]
    [InlineData(BattleMode.Zombie)]
    [InlineData(BattleMode.Garden)]
    public void Roaming_modes_spawn_along_the_side_edges_across_the_screen(BattleMode mode)
    {
        var world = NewWorld(mode);
        var ys = world.Men.Select(m => m.Y).ToList();
        Assert.True(ys.Max() - ys.Min() > world.Height * 0.5f, $"y spread {ys.Max() - ys.Min()}");
        Assert.Contains(world.Men, m => m.X < 0f);
        Assert.Contains(world.Men, m => m.X > world.Width);
        if (mode != BattleMode.Zombie)
        {
            Assert.Contains(world.Men, m => m.Team == Teams.Blue && m.X < 0f);
            Assert.Contains(world.Men, m => m.Team == Teams.Pink && m.X > world.Width);
        }
        Assert.Contains(world.Men, m => m.Y < world.Height * 0.35f);
        Assert.Contains(world.Men, m => m.Y > world.Height * 0.65f);
    }

    [Theory]
    [InlineData(BattleMode.Sports)]
    [InlineData(BattleMode.Construction)]
    public void Grounded_modes_spawn_on_the_taskbar(BattleMode mode)
    {
        var world = NewWorld(mode);
        Assert.NotEmpty(world.Men);
        Assert.All(world.Men, m => Assert.True(Math.Abs(m.Y - Ground) < 0.01f, $"y {m.Y}"));
    }

    [Fact]
    public void Roaming_fighters_move_on_y_and_stay_off_the_ground_line()
    {
        var world = NewWorld(BattleMode.Garden);
        var blue = world.Men.First(m => m.Team == Teams.Blue);
        var pink = world.Men.First(m => m.Team == Teams.Pink);
        world.Men.Clear();
        Place(blue, 500f, 150f);
        Place(pink, 560f, 560f);
        blue.Cooldown = 30f;
        pink.Cooldown = 30f;
        blue.RangeBias = 0.45f;
        pink.RangeBias = 0.45f;
        world.Men.Add(blue);
        world.Men.Add(pink);

        float y0 = blue.Y;
        Step(world, 1.1f);

        Assert.True(blue.Y > y0 + 25f, $"blue stayed put, y {y0} -> {blue.Y}");
        Assert.True(pink.Y < 560f - 25f, $"pink stayed put, y {pink.Y}");
        Assert.InRange(blue.Y, 12f, world.Height - 4f);
        Assert.InRange(pink.Y, 12f, world.Height - 4f);
        Assert.True(Math.Abs(blue.Y - Ground) > 80f);
    }

    [Theory]
    [InlineData(BattleMode.ClassicR)]
    [InlineData(BattleMode.ClassicG)]
    [InlineData(BattleMode.Pie)]
    [InlineData(BattleMode.Zombie)]
    [InlineData(BattleMode.Garden)]
    public void Roaming_fighters_spread_in_x_past_a_single_column(BattleMode mode)
    {
        var world = NewWorld(mode, seed: 5);
        foreach (var man in world.Men)
        {
            man.Hp = 80f;
            man.MaxHp = 80f;
            man.Cooldown = 8f;
        }

        Step(world, 4f);
        var living = world.Men.Where(m => !m.Dead && !m.IconNpc).ToList();
        Assert.True(living.Count >= 4, $"{mode} living {living.Count}");

        int judged = 0;
        foreach (var team in living.Select(m => m.Team).Distinct())
        {
            var side = living.Where(m => m.Team == team).ToList();
            if (side.Count < 3) continue;
            float span = side.Max(m => m.X) - side.Min(m => m.X);
            Assert.True(span > 200f, $"{mode} team {team} still in a column, x span {span:0}");
            var ordered = side.Select(m => m.X).OrderBy(x => x).ToList();
            float median = ordered[ordered.Count / 2];
            int onLine = side.Count(m => Math.Abs(m.X - median) < 36f);
            Assert.True(onLine < side.Count, $"{mode} team {team} still shares one x lane");
            judged++;
        }

        Assert.True(judged >= 1, $"{mode} had no team large enough to judge");
    }

    [Fact]
    public void Roaming_crowd_keeps_a_vertical_spread()
    {
        var world = NewWorld(BattleMode.ClassicR);
        foreach (var man in world.Men)
        {
            man.Hp = 80f;
            man.MaxHp = 80f;
        }
        Step(world, 2.5f);
        var living = world.Men.Where(m => !m.Dead).ToList();
        Assert.NotEmpty(living);
        float spread = living.Max(m => m.Y) - living.Min(m => m.Y);
        Assert.True(spread > 180f, $"collapsed toward the ground, spread {spread}");
        Assert.Contains(living, m => m.Y < 420f);
    }

    [Fact]
    public void Sports_and_construction_stay_near_the_ground()
    {
        foreach (var mode in new[] { BattleMode.Sports, BattleMode.Construction })
        {
            var world = NewWorld(mode);
            Step(world, 2.5f);
            var living = world.Men.Where(m => !m.Dead).ToList();
            Assert.NotEmpty(living);
            Assert.All(living, m => Assert.True(m.Y > world.Height - 120f, $"{mode} floated to {m.Y}"));
            float spread = living.Max(m => m.Y) - living.Min(m => m.Y);
            Assert.True(spread < 90f, $"{mode} spread {spread}");
        }
    }

    [Fact]
    public void Mouse_avoidance_pushes_a_roaming_fighter_on_y()
    {
        var world = NewWorld(BattleMode.ClassicR);
        world.Settings.MouseReactions = true;
        world.Settings.Aggression = Aggression.Low;
        var man = world.Men.First(m => m.Team == Teams.Blue);
        Place(man, 420f, 340f);
        float body = man.Y - 16f * man.Scale;
        float before = man.Y;
        world.Update(1f / 30f, new CursorSample { X = man.X, Y = body - 36f, Moving = true });
        Assert.True(man.Vy > 20f, $"vy {man.Vy}");
        Assert.True(man.Y > before, $"y {before} -> {man.Y}");
    }

    [Fact]
    public void Pies_travel_toward_a_target_above_the_ground()
    {
        var world = NewWorld(BattleMode.Pie, seed: 4);
        var blue = world.Men.First(m => m.Team == Teams.Blue);
        var pink = world.Men.First(m => m.Team == Teams.Pink);
        world.Men.Clear();
        Place(blue, 360f, 220f);
        Place(pink, 700f, 460f);
        blue.Weapon = WeaponKind.Pie;
        pink.Weapon = WeaponKind.Pie;
        blue.Cooldown = 0f;
        pink.Cooldown = 0f;
        blue.RangeBias = 1f;
        pink.RangeBias = 1f;
        blue.Hp = 30f;
        pink.Hp = 30f;
        world.Men.Add(blue);
        world.Men.Add(pink);

        float offGround = 0f;
        for (int i = 0; i < 180 && offGround == 0f; i++)
        {
            world.Update(1f / 60f, null);
            foreach (var shot in world.Projectiles)
            {
                if (shot.Y < Ground - 80f) offGround = shot.Y;
            }
            foreach (var decal in world.Decals)
            {
                if (decal.Y < Ground - 80f) offGround = decal.Y;
            }
        }

        Assert.True(offGround > 0f, "pie never left the ground band");
        Assert.True(offGround < Ground - 80f);
    }

    [Fact]
    public void Ragdolls_in_a_roaming_fight_do_not_snap_to_the_taskbar()
    {
        var world = NewWorld(BattleMode.ClassicR, seed: 2);
        var blue = world.Men.First(m => m.Team == Teams.Blue);
        var pink = world.Men.First(m => m.Team == Teams.Pink);
        world.Men.Clear();
        Place(blue, 480f, 260f);
        Place(pink, 540f, 300f);
        blue.Weapon = WeaponKind.Pistol;
        pink.Weapon = WeaponKind.Pistol;
        blue.Cooldown = 0f;
        pink.Cooldown = 0f;
        blue.Hp = 0.4f;
        pink.Hp = 0.4f;
        blue.RangeBias = 1f;
        pink.RangeBias = 1f;
        world.Men.Add(blue);
        world.Men.Add(pink);

        Ragdoll? doll = null;
        for (int i = 0; i < 240 && doll == null; i++)
        {
            world.Update(1f / 60f, null);
            if (world.Ragdolls.Count > 0) doll = world.Ragdolls[^1];
        }

        Assert.NotNull(doll);
        float born = doll!.Y.Average();
        Step(world, 0.6f);
        Assert.NotEmpty(world.Ragdolls);
        float settled = world.Ragdolls[0].Y.Average();
        Assert.True(settled < Ground - 120f, $"ragdoll fell to {settled} from {born}");
    }

    static BattleWorld NewWorld(BattleMode mode, int seed = 3)
    {
        var settings = new BattleSettings
        {
            Mode = mode,
            Army = ArmyPreset.Patrol,
            Aggression = Aggression.High,
            RandomEvents = false,
            MouseReactions = false,
            Sound = false,
            IconsAsCover = false,
            WindowsAsCover = false,
            Sport = SportKind.Soccer
        };
        var world = new BattleWorld(settings, new Random(seed));
        world.Configure(1280, 720);
        world.SetPlatforms(new[]
        {
            new Platform { X = -40, Y = Ground, W = 1400, Kind = PlatformKind.Taskbar },
            new Platform { X = -40, Y = 718, W = 1400, Kind = PlatformKind.Ground },
            new Platform { X = 80, Y = 70, W = 420, Kind = PlatformKind.Window }
        });
        world.Start();
        return world;
    }

    static void Place(Stickman man, float x, float y)
    {
        man.X = x;
        man.Y = y;
        man.Vx = 0f;
        man.Vy = 0f;
        man.Dead = false;
        man.Pose = StickPose.Stand;
        man.DownTimer = 0f;
        man.DuckTimer = 0f;
        man.Stun = 0f;
    }

    static void Step(BattleWorld world, float seconds)
    {
        int frames = (int)(seconds * 60f);
        for (int i = 0; i < frames; i++)
            world.Update(1f / 60f, null);
    }
}
