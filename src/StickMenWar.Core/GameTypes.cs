namespace StickMenWar.Core;

public enum BattleMode
{
    ClassicR = 0,
    ClassicG = 1,
    Pie = 2,
    Snowball = 3,
    Confetti = 4,
    Bubble = 5,
    Sports = 6,
    Construction = 7,
    Garden = 8,
    Zombie = 9,
    Holiday = 10
}

/// <summary>Total stickmen, split evenly. Matches the old "number of men" presets.</summary>
public enum ArmyPreset
{
    Duel = 2,
    Patrol = 8,
    Skirmish = 16,
    Battle = 32,
    War = 64,
    WorldWar = 128
}

public enum Aggression
{
    Low = 0,
    Medium = 1,
    High = 2
}

public enum SportKind
{
    Soccer = 0,
    Dodgeball = 1
}

public enum HolidayTheme
{
    Auto = 0,
    Winter = 1,
    Halloween = 2,
    Fireworks = 3
}

public enum WeaponKind
{
    Pistol,
    TommyGun,
    MachineGun,
    Rocket,
    Bomb,
    Flamethrower,
    WaterBalloon,
    WaterGun,
    Frisbee,
    Pie,
    Snowball,
    Confetti,
    Bubble,
    Brick,
    Seed,
    Bite,
    Pumpkin,
    Firework,
    Soccer,
    Dodgeball
}

public enum PlatformKind
{
    Ground,
    Taskbar,
    Window,
    Brick
}

public enum StickPose
{
    Stand,
    Duck,
    Down,
    Air
}

public enum HatKind
{
    None,
    Santa,
    Witch,
    Party
}

public enum StampKind
{
    Hole,
    Burn,
    Brick,
    Sod
}

public enum DecalKind
{
    Blood,
    Water,
    Pie,
    Snow,
    Goo,
    Orange
}

public enum ParticleKind
{
    Smoke,
    Spark,
    Water,
    Confetti,
    Bubble,
    Snow,
    Dust,
    Goo
}

public enum SoundId
{
    Shot,
    Boom,
    Splash,
    Pop,
    Flame,
    Whistle,
    Goal,
    Thud,
    Bite,
    Stomp
}

public enum BattlePhase
{
    Fighting,
    Summary
}

public static class Teams
{
    public const int Blue = 0;
    public const int Pink = 1;
    public const int Zombie = 2;
    public const int Icon = 3;

    public static int HeadColor(int team) => team switch
    {
        Blue => unchecked((int)0xFF2F74FF),
        Pink => unchecked((int)0xFFFF4EC8),
        Zombie => unchecked((int)0xFF73E234),
        _ => unchecked((int)0xFFE6E6E6)
    };
}
