namespace StickMenWar.Core;

public sealed class Stickman
{
    public int Id;
    public int Team;
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Facing = 1f;
    public float WalkPhase;
    public float Aim;
    public float Scale = 1f;
    public float Hp = 4f;
    public float MaxHp = 4f;
    public WeaponKind Weapon;
    public StickPose Pose = StickPose.Stand;
    public HatKind Hat;
    public bool Boss;
    public bool IconNpc;
    public bool Dead;
    public float Muzzle;
    public float Cooldown;
    public int BurstLeft;
    public float Heat;
    public float Stun;
    public float DuckTimer;
    public float DownTimer;
    public int Downs;
    public float NpcLife;
    public float KickCd;
    public float RangeBias = 1f;
    public int LastHitTeam = -1;
    public int LastHitId;
    public string Label = "";
}

public sealed class Projectile
{
    public WeaponKind Kind;
    public int Team;
    public int OwnerId;
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Life = 1f;
    public float Radius = 3f;
    public float Damage = 1f;
    public bool Gravity;
    public bool Flame;
    public float Spin;
    public int Argb = unchecked((int)0xFF111111);
}

public sealed class Particle
{
    public ParticleKind Kind;
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Life;
    public float Max = 1f;
    public float Size = 3f;
    public int Argb;
    public bool Gravity;
}

public sealed class Ragdoll
{
    public float[] X = new float[7];
    public float[] Y = new float[7];
    public float[] Px = new float[7];
    public float[] Py = new float[7];
    public int Team;
    public float Scale = 1f;
    public float Age;
    public bool Boss;
}

public sealed class Platform
{
    public float X;
    public float Y;
    public float W;
    public PlatformKind Kind;
}

public sealed class CoverIcon
{
    public float X;
    public float Y;
    public float W;
    public float H;
    public bool Destroyed;
    public int ImageIndex;
}

public struct TerrainStamp
{
    public StampKind Kind;
    public float X;
    public float Y;
    public float W;
    public float H;
    public float Radius;
}

public struct Decal
{
    public DecalKind Kind;
    public float X;
    public float Y;
    public float Radius;
    public float Rotation;
    public int Argb;
}

public struct Flower
{
    public float X;
    public float Y;
    public float Scale;
    public float Phase;
    public int Petal;
}

public sealed class SportBall
{
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Radius = 16f;
    public float Spin;
    public int LastTeam = -1;
    public int LastId;
    public int IconIndex = -1;
}

public sealed class SupplyCrate
{
    public float X;
    public float Y;
    public float Vy = 48f;
    public bool Open;
    public float Age;
}

public readonly struct CursorSample
{
    public float X { get; init; }
    public float Y { get; init; }
    public bool Moving { get; init; }
}

public sealed class RoundStats
{
    public int BlueKos;
    public int PinkKos;
    public int ZombieKos;
    public int Shots;
    public int StructuralHits;
    public int BlueGoals;
    public int PinkGoals;
    public int FlowersPlanted;
    public int Bricks;
    public int Conversions;
    public int IconPops;
    public int BlueAlive;
    public int PinkAlive;
    public int ZombieAlive;
    public float Time;
    public string Mvp = "—";
    public int MvpScore;
    public int[] KillsByTeam { get; } = new int[4];

    readonly Dictionary<int, int> _score = new();
    readonly Dictionary<int, string> _label = new();

    public void Note(int id, string label) => _label[id] = label;

    public void Credit(int id, int amount = 1)
    {
        if (id <= 0 || amount == 0) return;
        _score.TryGetValue(id, out int s);
        s += amount;
        _score[id] = s;
        if (s >= MvpScore)
        {
            MvpScore = s;
            Mvp = _label.TryGetValue(id, out var label) ? label : "Stickman";
        }
    }
}
