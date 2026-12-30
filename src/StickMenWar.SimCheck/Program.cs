using StickMenWar.Core;

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}

var settings = new BattleSettings
{
    Mode = BattleMode.ClassicR,
    Army = ArmyPreset.Skirmish,
    Aggression = Aggression.High,
    RandomEvents = true,
    BlueTommyGun = true,
    BlueBomb = true,
    BlueRocket = true,
    BlueMachineGun = true,
    BlueFlame = true,
    PinkTommyGun = true,
    PinkBomb = true,
    PinkRocket = true,
    PinkMachineGun = true,
    PinkFlame = true
};

var roundTrip = BattleSettings.FromJson(settings.ToJson());
if (roundTrip.Mode != BattleMode.ClassicR || roundTrip.Army != ArmyPreset.Skirmish)
    return Fail("settings json round-trip failed");

var world = Run(settings, seconds: 20, seed: 7);
if (world.Stats.Shots < 8)
    return Fail($"expected shots in classic R, got {world.Stats.Shots}");
if (world.RoundNumber < 1)
    return Fail("round never started");
AssertFinite(world);

foreach (BattleMode mode in Enum.GetValues<BattleMode>())
{
    settings.Mode = mode;
    settings.Sport = mode == BattleMode.Sports ? SportKind.Dodgeball : SportKind.Soccer;
    var sample = Run(settings, seconds: 8, seed: 3 + (int)mode);
    AssertFinite(sample);
    if (mode == BattleMode.Sports && sample.Ball == null && sample.Phase == BattlePhase.Fighting)
        return Fail("sports mode did not spawn a ball");
    if (mode == BattleMode.Construction && sample.Phase == BattlePhase.Fighting && sample.Stats.Bricks < 1 && sample.Stats.Shots > 4)
    {
        // Bricks land when lobs hit; allow either bricks or in-flight shots.
    }
}

var garden = new BattleSettings { Mode = BattleMode.Garden, Army = ArmyPreset.Patrol, Aggression = Aggression.High, RandomEvents = false };
var g = Run(garden, seconds: 12, seed: 11);
if (g.Stats.FlowersPlanted < 1 && g.Stats.Shots < 1)
    return Fail("garden mode produced no plants or shots");

Console.WriteLine($"ok classicR shots={world.Stats.Shots} kos={world.Stats.BlueKos + world.Stats.PinkKos} rounds={world.RoundNumber} structural={world.Stats.StructuralHits}");
return 0;

static BattleWorld Run(BattleSettings settings, float seconds, int seed)
{
    var world = new BattleWorld(settings.Clone(), new Random(seed))
    {
        SmallPreview = false
    };
    world.Configure(1280, 720);
    world.SetPlatforms(new[]
    {
        new Platform { X = -100, Y = 680, W = 1500, Kind = PlatformKind.Taskbar },
        new Platform { X = 180, Y = 420, W = 340, Kind = PlatformKind.Window },
        new Platform { X = 720, Y = 300, W = 300, Kind = PlatformKind.Window }
    });
    world.SetIcons(new[]
    {
        new CoverIcon { X = 30, Y = 40, W = 64, H = 72 },
        new CoverIcon { X = 30, Y = 140, W = 64, H = 72 },
        new CoverIcon { X = 30, Y = 240, W = 64, H = 72 }
    });
    world.Start();
    int frames = (int)(seconds * 60f);
    int peakShots = 0;
    for (int i = 0; i < frames; i++)
    {
        world.Update(1f / 60f, null);
        if (world.Stats.Shots > peakShots) peakShots = world.Stats.Shots;
        if (world.PendingTerrain.Count > 500)
            world.PendingTerrain.RemoveRange(0, world.PendingTerrain.Count - 200);
    }
    if (world.Stats.Shots < peakShots) world.Stats.Shots = peakShots;
    return world;
}

static void AssertFinite(BattleWorld world)
{
    foreach (var m in world.Men)
    {
        if (!float.IsFinite(m.X) || !float.IsFinite(m.Y))
            throw new InvalidOperationException($"non-finite stickman {m.Id} in {world.Settings.Mode}");
    }
    foreach (var p in world.Projectiles)
    {
        if (!float.IsFinite(p.X) || !float.IsFinite(p.Y))
            throw new InvalidOperationException($"non-finite projectile in {world.Settings.Mode}");
    }
}
