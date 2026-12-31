namespace StickMenWar.Core;

/// <summary>
/// Headless stick-figure battle. The Windows host paints this and applies terrain stamps
/// to a screenshot; nothing here touches the real desktop.
/// </summary>
public sealed class BattleWorld
{
    public const float BrickHeight = 12f;

    public BattleSettings Settings { get; }
    public Random Rng { get; }
    public DamageMap Damage { get; } = new();
    public RoundStats Stats { get; private set; } = new();

    public float Width { get; private set; }
    public float Height { get; private set; }
    public BattlePhase Phase { get; private set; } = BattlePhase.Fighting;
    public int RoundNumber { get; private set; }
    public string Banner { get; private set; } = "";
    public float BannerTime { get; private set; }
    public string SummaryText { get; private set; } = "";
    public float SummaryLeft { get; private set; }
    public bool SmallPreview { get; set; }

    /// <summary>Combat, pies, zombies, and the garden move freely. Sports and construction stay on the ground.</summary>
    public bool Roams => ModeRoams(Settings.Mode);

    public static bool ModeRoams(BattleMode mode) => mode is
        BattleMode.ClassicR or BattleMode.ClassicG or BattleMode.Pie
        or BattleMode.Zombie or BattleMode.Garden;

    public List<Stickman> Men { get; } = new();
    public List<Projectile> Projectiles { get; } = new();
    public List<Particle> Particles { get; } = new();
    public List<Ragdoll> Ragdolls { get; } = new();
    public List<Decal> Decals { get; } = new();
    public List<Flower> Flowers { get; } = new();
    public List<CoverIcon> Icons { get; } = new();
    public List<TerrainStamp> PendingTerrain { get; } = new();
    public List<SoundId> Sounds { get; } = new();
    public SportBall? Ball { get; private set; }
    public SupplyCrate? Crate { get; private set; }

    readonly List<Platform> _platforms = new();
    float _fightTime;
    float _nextEvent = 12f;
    int _nextId = 1;
    bool _restoreTerrain;

    public BattleWorld(BattleSettings settings, Random? random = null)
    {
        Settings = settings;
        Rng = random ?? new Random();
    }

    public void Configure(float width, float height)
    {
        Width = Math.Max(64f, width);
        Height = Math.Max(64f, height);
        Damage.Resize(Width, Height, 8f);
    }

    public void SetPlatforms(IEnumerable<Platform> platforms)
    {
        _platforms.RemoveAll(p => p.Kind != PlatformKind.Brick);
        foreach (var p in platforms)
        {
            if (p.W < 8f) continue;
            _platforms.Add(p);
        }
        EnsureGround();
    }

    public void SetIcons(IEnumerable<CoverIcon> icons)
    {
        Icons.Clear();
        int i = 0;
        foreach (var icon in icons)
        {
            if (i >= 48) break;
            icon.ImageIndex = i++;
            Icons.Add(icon);
        }
    }

    public bool ConsumeTerrainRestore()
    {
        if (!_restoreTerrain) return false;
        _restoreTerrain = false;
        return true;
    }

    public void Start()
    {
        RoundNumber = 0;
        Damage.Clear();
        PendingTerrain.Clear();
        Decals.Clear();
        Flowers.Clear();
        Ragdolls.Clear();
        _platforms.RemoveAll(p => p.Kind == PlatformKind.Brick);
        BeginRound();
    }

    public void Update(float dt, CursorSample? cursor)
    {
        if (dt < 0f) dt = 0f;
        if (dt > 0.05f) dt = 0.05f;
        Sounds.Clear();
        if (BannerTime > 0f) BannerTime -= dt;

        if (Width < 32f || Height < 32f) return;

        if (Phase == BattlePhase.Summary)
        {
            SummaryLeft -= dt;
            TickParticles(dt);
            TickRagdolls(dt);
            if (SummaryLeft <= 0f) BeginRound();
            return;
        }

        _fightTime += dt;
        Stats.Time += dt;
        TickEvent(dt);
        TickCrate(dt);
        TickBall(dt);

        for (int i = 0; i < Men.Count; i++)
            TickMan(Men[i], dt, cursor);

        for (int i = Projectiles.Count - 1; i >= 0; i--)
        {
            if (!TickProjectile(Projectiles[i], dt))
                Projectiles.RemoveAt(i);
        }

        SweepDead();
        TickParticles(dt);
        TickRagdolls(dt);
        Trim();
        CheckRoundEnd();
    }

    void BeginRound()
    {
        RoundNumber++;
        _fightTime = 0f;
        Phase = BattlePhase.Fighting;
        Banner = "";
        BannerTime = 0f;
        Men.Clear();
        Projectiles.Clear();
        Particles.Clear();
        Ball = null;
        Crate = null;
        Stats = new RoundStats();
        _nextEvent = SmallPreview ? 6f : 8f + (float)Rng.NextDouble() * 14f;

        if (Settings.CleanCarnage)
        {
            Decals.RemoveAll(d => d.Kind is DecalKind.Blood or DecalKind.Goo or DecalKind.Pie);
            Ragdolls.Clear();
        }

        if (Settings.ResetBackgroundEachRound && RoundNumber > 1)
        {
            Damage.Clear();
            PendingTerrain.Clear();
            Decals.Clear();
            Flowers.Clear();
            Ragdolls.Clear();
            _platforms.RemoveAll(p => p.Kind == PlatformKind.Brick);
            foreach (var icon in Icons) icon.Destroyed = false;
            _restoreTerrain = true;
        }

        EnsureGround();
        SpawnArmies();
        if (Settings.Mode == BattleMode.Sports) SpawnBall();
        Say(RoundNumber == 1 ? "Here they come" : "Next round");
    }

    void SpawnArmies()
    {
        int total = Math.Clamp((int)Settings.Army, 2, 128);
        if (SmallPreview) total = Math.Min(total, 16);
        int perSide = Math.Max(1, total / 2);
        float scale = CrowdScale(total);
        if (Roams)
            SpawnRoaming(perSide, scale);
        else
            SpawnGrounded(perSide, scale);

        if (Settings.Mode == BattleMode.Zombie && Men.Count >= 2)
        {
            ConvertNow(Men[0], silent: true);
            ConvertNow(Men[1], silent: true);
        }
    }

    void SpawnGrounded(int perSide, float scale)
    {
        float ground = SpawnGroundY();
        for (int i = 0; i < perSide; i++)
        {
            Men.Add(MakeMan(Teams.Blue, -30f - i * 18f, ground, scale, false));
            Men.Add(MakeMan(Teams.Pink, Width + 30f + i * 18f, ground, scale, false));
        }
    }

    void SpawnRoaming(int perSide, float scale)
    {
        float top = 48f;
        float bottom = Math.Max(top + 8f, Height - 28f);
        float span = bottom - top;
        for (int i = 0; i < perSide; i++)
        {
            float along = perSide == 1 ? 0.5f : i / (float)(perSide - 1);
            // Stagger back from the edge. A single shared X becomes a column the
            // moment everyone steers at the opposite side.
            float depth = (i % 5) / 4f;
            float yNudge = ((i * 2) % 5) / 4f;
            float y = top + span * (0.82f * along + 0.18f * yNudge);
            float xBlue = -36f - (i % 3) * 14f + depth * Width * 0.36f;
            float xPink = Width + 36f + (i % 3) * 14f - depth * Width * 0.36f;
            Men.Add(MakeMan(Teams.Blue, xBlue, y, scale, false));
            Men.Add(MakeMan(Teams.Pink, xPink, y, scale, false));
        }
    }

    Stickman MakeMan(int team, float x, float y, float scale, bool boss)
    {
        var weapon = boss ? WeaponKind.Rocket : PickWeapon(team);
        float hp = boss ? 30f : BaseHp();
        var man = new Stickman
        {
            Id = _nextId++,
            Team = team,
            X = x,
            Y = y,
            Facing = team == Teams.Pink ? -1f : 1f,
            Scale = boss ? scale * 2.5f : scale,
            Hp = hp,
            MaxHp = hp,
            Weapon = weapon,
            Hat = HatFor(),
            Boss = boss,
            Cooldown = 0.25f + (float)Rng.NextDouble() * 0.45f,
            RangeBias = 0.45f + (float)Rng.NextDouble() * 0.75f,
            Label = boss ? (team == Teams.Pink ? "Pink boss" : "Blue boss") : LabelFor(team, weapon)
        };
        if (boss) man.Label = team == Teams.Pink ? "Pink boss" : "Blue boss";
        Stats.Note(man.Id, man.Label);
        return man;
    }

    float BaseHp() => Settings.Mode switch
    {
        BattleMode.Construction or BattleMode.Garden => 12f,
        BattleMode.Confetti or BattleMode.Bubble => 8f,
        _ => 4f
    };

    static float CrowdScale(int total) => total switch
    {
        <= 2 => 1.7f,
        <= 8 => 1.35f,
        <= 16 => 1.15f,
        <= 32 => 1f,
        <= 64 => 0.86f,
        _ => 0.74f
    };

    WeaponKind PickWeapon(int team)
    {
        var mode = Settings.Mode;
        switch (mode)
        {
            case BattleMode.ClassicG:
                return Pick(WeaponKind.WaterBalloon, WeaponKind.WaterGun, WeaponKind.Frisbee, WeaponKind.WaterBalloon);
            case BattleMode.Pie:
                return WeaponKind.Pie;
            case BattleMode.Snowball:
                return WeaponKind.Snowball;
            case BattleMode.Confetti:
                return WeaponKind.Confetti;
            case BattleMode.Bubble:
                return WeaponKind.Bubble;
            case BattleMode.Sports:
                return Settings.Sport == SportKind.Dodgeball ? WeaponKind.Dodgeball : WeaponKind.Soccer;
            case BattleMode.Construction:
                return WeaponKind.Brick;
            case BattleMode.Garden:
                return WeaponKind.Seed;
            case BattleMode.Zombie:
                return WeaponKind.Pistol;
            case BattleMode.Holiday:
                return Settings.ResolveHoliday(DateTime.Now) switch
                {
                    HolidayTheme.Winter => WeaponKind.Snowball,
                    HolidayTheme.Halloween => Rng.Next(3) == 0 ? WeaponKind.Pumpkin : WeaponKind.Pie,
                    _ => Rng.Next(2) == 0 ? WeaponKind.Firework : WeaponKind.Confetti
                };
            default:
                return PickClassic(team);
        }
    }

    WeaponKind PickClassic(int team)
    {
        Span<WeaponKind> buf = stackalloc WeaponKind[8];
        int n = 0;
        buf[n++] = WeaponKind.Pistol;
        buf[n++] = WeaponKind.Pistol;
        bool tommy = team == Teams.Blue ? Settings.BlueTommyGun : Settings.PinkTommyGun;
        bool bomb = team == Teams.Blue ? Settings.BlueBomb : Settings.PinkBomb;
        bool rocket = team == Teams.Blue ? Settings.BlueRocket : Settings.PinkRocket;
        bool mg = team == Teams.Blue ? Settings.BlueMachineGun : Settings.PinkMachineGun;
        bool flame = team == Teams.Blue ? Settings.BlueFlame : Settings.PinkFlame;
        if (tommy) buf[n++] = WeaponKind.TommyGun;
        if (bomb) buf[n++] = WeaponKind.Bomb;
        if (rocket) buf[n++] = WeaponKind.Rocket;
        if (mg) buf[n++] = WeaponKind.MachineGun;
        if (flame) buf[n++] = WeaponKind.Flamethrower;
        return buf[Rng.Next(n)];
    }

    WeaponKind Pick(params WeaponKind[] kinds) => kinds[Rng.Next(kinds.Length)];

    HatKind HatFor()
    {
        if (Settings.Mode != BattleMode.Holiday) return HatKind.None;
        return Settings.ResolveHoliday(DateTime.Now) switch
        {
            HolidayTheme.Winter => HatKind.Santa,
            HolidayTheme.Halloween => HatKind.Witch,
            _ => HatKind.Party
        };
    }

    static string LabelFor(int team, WeaponKind weapon)
    {
        string who = team switch
        {
            Teams.Blue => "Blue",
            Teams.Pink => "Pink",
            Teams.Zombie => "Zombie",
            _ => "Icon"
        };
        return $"{who} {WeaponName(weapon)}";
    }

    public static string WeaponName(WeaponKind weapon) => weapon switch
    {
        WeaponKind.TommyGun => "tommy gun",
        WeaponKind.MachineGun => "machine gun",
        WeaponKind.Flamethrower => "flamethrower",
        WeaponKind.WaterBalloon => "water balloon",
        WeaponKind.WaterGun => "water gun",
        WeaponKind.Pistol => "pistol",
        WeaponKind.Rocket => "rocket",
        WeaponKind.Bomb => "bomb",
        WeaponKind.Frisbee => "frisbee",
        WeaponKind.Pie => "pie",
        WeaponKind.Snowball => "snowball",
        WeaponKind.Confetti => "confetti",
        WeaponKind.Bubble => "bubbles",
        WeaponKind.Brick => "brick",
        WeaponKind.Seed => "seeds",
        WeaponKind.Bite => "bite",
        WeaponKind.Pumpkin => "pumpkin",
        WeaponKind.Firework => "firework",
        WeaponKind.Dodgeball => "dodgeball",
        _ => "kick"
    };

    void TickMan(Stickman m, float dt, CursorSample? cursor)
    {
        if (m.Dead) return;
        m.Muzzle = Math.Max(0f, m.Muzzle - dt);
        m.Cooldown -= dt;
        m.KickCd = Math.Max(0f, m.KickCd - dt);
        m.Stun = Math.Max(0f, m.Stun - dt);
        if (m.DownTimer > 0f)
        {
            m.DownTimer -= dt;
            m.Pose = StickPose.Down;
            m.Vx = 0f;
            if (Roams) m.Vy = 0f;
            ApplyBody(m, dt, moving: false);
            return;
        }

        if (m.IconNpc)
        {
            TickNpc(m, dt);
            return;
        }

        if (m.DuckTimer > 0f)
        {
            m.DuckTimer -= dt;
            m.Pose = StickPose.Duck;
        }

        bool panicked = ReactToCursor(m, cursor);
        float speed = MoveSpeed(m);

        if (Settings.Mode == BattleMode.Sports && Ball != null)
        {
            ChaseBall(m, speed, panicked);
        }
        else if (!panicked && m.DuckTimer <= 0f)
        {
            var foe = NearestFoe(m);
            if (foe == null)
            {
                Wander(m, speed);
            }
            else if (Roams)
            {
                SteerRoaming(m, foe, speed);
            }
            else
            {
                float dx = foe.X - m.X;
                m.Facing = dx >= 0f ? 1f : -1f;
                float dist = Math.Abs(dx);
                float preferred = PreferredRange(m.Weapon) * m.RangeBias;
                if (dist > preferred + 36f) m.Vx = m.Facing * speed;
                else if (dist < preferred - 50f && preferred > 40f) m.Vx = -m.Facing * speed * 0.65f;
                else m.Vx *= 0.4f;

                AimAt(m, foe);
                if (m.Stun <= 0f && m.X > -8f && m.X < Width + 8f)
                    TryShoot(m, foe);
            }
        }
        else if (panicked)
        {
            m.Pose = StickPose.Stand;
        }

        if (m.DuckTimer > 0f && !panicked)
        {
            m.Vx = 0f;
            if (Roams) m.Vy = 0f;
        }

        Separate(m, dt);
        if (!Roams) EdgeTurn(m);
        ApplyBody(m, dt, Math.Abs(m.Vx) > 8f || (Roams && Math.Abs(m.Vy) > 8f));
    }

    void SteerRoaming(Stickman m, Stickman foe, float speed)
    {
        float aimX = foe.X;
        float aimY = foe.Y - 14f * foe.Scale;
        float dx = aimX - m.X;
        float dy = aimY - (m.Y - 16f * m.Scale);
        m.Facing = dx >= 0f ? 1f : -1f;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist < 0.001f) dist = 0.001f;

        // A straight chase from the side edges gives a whole team the same X, and
        // strafing perpendicular to that line only slides them up and down the column.
        // Each fighter keeps a personal point spread across the field. The foe only
        // bends that point once they are close enough to shoot, so the far target
        // cannot pull the whole side back onto one line.
        float phase = _fightTime * 0.11f + m.Id * 0.618034f;
        float u = phase - MathF.Floor(phase);
        float vPhase = m.Id * 0.7548777f + 0.2f;
        float v = vPhase - MathF.Floor(vPhase);
        float tx = Width * (0.10f + 0.80f * u);
        float ty = Height * (0.12f + 0.76f * v);
        tx += MathF.Sin(_fightTime * 0.65f + m.Id) * Width * 0.045f;
        ty += MathF.Cos(_fightTime * 0.5f + m.Id * 1.3f) * Height * 0.045f;

        bool melee = m.Weapon is WeaponKind.Bite or WeaponKind.Flamethrower;
        float preferred = Math.Max(22f, PreferredRange(m.Weapon) * m.RangeBias);
        float pull = 0f;
        if (melee || dist < WeaponRange(m.Weapon) * 1.05f)
            pull = melee ? 0.8f : 0.48f;
        if (!melee && dist < preferred * 0.5f)
            pull = 0.12f;
        tx = tx * (1f - pull) + aimX * pull;
        ty = ty * (1f - pull) + aimY * pull;
        tx = Math.Clamp(tx, 28f, Width - 28f);
        ty = Math.Clamp(ty, 36f, Height - 16f);

        float sx = tx - m.X;
        float sy = ty - (m.Y - 16f * m.Scale);
        float sd = MathF.Sqrt(sx * sx + sy * sy);
        if (sd > 16f)
        {
            m.Vx = sx / sd * speed;
            m.Vy = sy / sd * speed;
        }
        else
        {
            float spin = phase * MathF.PI * 2f;
            m.Vx = MathF.Cos(spin) * speed * 0.45f;
            m.Vy = MathF.Sin(spin) * speed * 0.45f;
        }

        AimAt(m, foe);
        if (m.Stun <= 0f && m.X > -8f && m.X < Width + 8f)
            TryShoot(m, foe);
    }

    bool ReactToCursor(Stickman m, CursorSample? cursor)
    {
        if (cursor is not { Moving: true } c) return false;
        if (!Settings.MouseReactions || m.Boss) return false;
        float dx = m.X - c.X;
        float dy = (m.Y - 16f * m.Scale) - c.Y;
        float rad = Settings.Aggression == Aggression.High ? 78f : 148f;
        if (dx * dx + dy * dy > rad * rad) return false;

        if (Settings.Aggression == Aggression.High || (Settings.Aggression == Aggression.Medium && Rng.Next(2) == 0))
        {
            m.Pose = StickPose.Duck;
            m.DuckTimer = 0.45f;
            return false;
        }

        m.Facing = dx >= 0f ? 1f : -1f;
        if (Roams)
        {
            float len = MathF.Sqrt(dx * dx + dy * dy);
            if (len < 1f) len = 1f;
            float sp = MoveSpeed(m) * 1.4f;
            m.Vx = dx / len * sp;
            m.Vy = dy / len * sp;
        }
        else
        {
            m.Vx = m.Facing * MoveSpeed(m) * 1.4f;
        }
        m.Pose = StickPose.Stand;
        return true;
    }

    void ChaseBall(Stickman m, float speed, bool panicked)
    {
        if (Ball == null || panicked) return;
        float dx = Ball.X - m.X;
        m.Facing = dx >= 0f ? 1f : -1f;
        float reach = 22f * m.Scale + Ball.Radius;
        if (Math.Abs(dx) < reach && Math.Abs(Ball.Y - (m.Y - 10f)) < 36f * m.Scale && m.KickCd <= 0f)
        {
            int dir = m.Team == Teams.Pink ? -1 : 1;
            bool dodge = Settings.Sport == SportKind.Dodgeball;
            Ball.Vx = dir * (dodge ? 680f : 460f) + (float)(Rng.NextDouble() * 70 - 35);
            Ball.Vy = dodge ? -90f : -240f;
            Ball.LastTeam = m.Team;
            Ball.LastId = m.Id;
            m.KickCd = 0.38f;
            m.Aim = dir > 0 ? 0f : MathF.PI;
            m.Muzzle = 0.12f;
            Sounds.Add(SoundId.Thud);
        }
        else
        {
            m.Vx = m.Facing * speed * 1.05f;
            m.Aim = m.Facing > 0 ? -0.4f : MathF.PI + 0.4f;
        }
    }

    void TickNpc(Stickman m, float dt)
    {
        m.NpcLife -= dt;
        m.WalkPhase += dt * 8f;
        m.Vx = MathF.Sin(m.WalkPhase) * 36f;
        m.Facing = m.Vx >= 0 ? 1f : -1f;
        m.Vy = MathF.Sin(m.WalkPhase * 2f) * 18f;
        ApplyBody(m, dt, true);
        if (m.NpcLife <= 0f)
        {
            m.Dead = true;
            Burst(m.X, m.Y - 20f, ParticleKind.Dust, 8, unchecked((int)0xFFDDDDDD));
        }
    }

    void Wander(Stickman m, float speed)
    {
        if (Roams)
        {
            if (Rng.NextDouble() < 0.03 || (m.Vx == 0f && m.Vy == 0f))
                m.Aim = (float)(Rng.NextDouble() * MathF.PI * 2f);
            m.Vx = MathF.Cos(m.Aim) * speed * 0.55f;
            m.Vy = MathF.Sin(m.Aim) * speed * 0.55f;
            m.Facing = m.Vx >= 0f ? 1f : -1f;
            return;
        }

        if (Rng.NextDouble() < 0.02)
            m.Facing = Rng.Next(2) == 0 ? -1f : 1f;
        m.Vx = m.Facing * speed * 0.55f;
        m.Aim = m.Facing > 0 ? 0f : MathF.PI;
    }

    void AimAt(Stickman m, Stickman foe)
    {
        float sx = m.X + m.Facing * 8f * m.Scale;
        float sy = m.Y - 20f * m.Scale;
        float tx = foe.X;
        float ty = foe.Y - 16f * foe.Scale;
        m.Aim = MathF.Atan2(ty - sy, tx - sx);
    }

    void TryShoot(Stickman m, Stickman foe)
    {
        if (m.Weapon is WeaponKind.Soccer or WeaponKind.Dodgeball) return;
        if (m.Cooldown > 0f && m.BurstLeft <= 0) return;
        float dx = foe.X - m.X;
        float dy = (foe.Y - 16f * foe.Scale) - (m.Y - 20f * m.Scale);
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist > WeaponRange(m.Weapon) || dist < 8f) return;

        if (m.Weapon == WeaponKind.Bite)
        {
            if (dist < 30f * m.Scale)
            {
                ConvertNow(foe, silent: false);
                m.Cooldown = Reload(WeaponKind.Bite);
                m.Muzzle = 0.1f;
            }
            return;
        }

        if (m.BurstLeft > 0)
        {
            m.BurstLeft--;
            FireOne(m, foe, dist);
            m.Cooldown = 0.045f;
            if (m.BurstLeft == 0)
                m.Cooldown = Reload(m.Weapon);
            return;
        }

        if (m.Weapon == WeaponKind.TommyGun)
        {
            m.BurstLeft = 4;
            m.Cooldown = 0.04f;
            return;
        }
        if (m.Weapon == WeaponKind.MachineGun)
        {
            m.BurstLeft = 11;
            m.Cooldown = 0.04f;
            return;
        }
        if (m.Weapon == WeaponKind.Flamethrower)
        {
            if (m.Heat > 1.3f)
            {
                m.Heat = -0.7f;
                m.Cooldown = 0.7f;
                return;
            }
            m.Heat += 0.08f;
        }

        FireOne(m, foe, dist);
        m.Cooldown = Reload(m.Weapon);
    }

    void FireOne(Stickman m, Stickman foe, float dist)
    {
        float accuracy = Settings.Aggression switch
        {
            Aggression.Low => 0.42f,
            Aggression.High => 0.9f,
            _ => 0.72f
        };
        accuracy *= Math.Clamp(1.15f - dist / 900f, 0.35f, 1f);
        if (BehindIcon(foe)) accuracy *= 0.4f;
        float miss = Rng.NextDouble() > accuracy ? (float)(Rng.NextDouble() * 0.7 - 0.35) : (float)(Rng.NextDouble() * 0.08 - 0.04);
        float aim = m.Aim + miss;
        bool lob = IsLob(m.Weapon);

        var p = new Projectile
        {
            Kind = m.Weapon,
            Team = m.Team,
            OwnerId = m.Id,
            X = m.X + m.Facing * 10f * m.Scale,
            Y = m.Y - 18f * m.Scale,
            Life = lob ? 2.4f : m.Weapon == WeaponKind.Flamethrower ? 0.28f : 0.85f,
            Radius = RadiusFor(m.Weapon),
            Damage = DamageFor(m.Weapon),
            Gravity = lob,
            Flame = m.Weapon == WeaponKind.Flamethrower,
            Argb = ProjectileColor(m.Weapon, m.Team)
        };

        if (lob)
        {
            float dx = foe.X - p.X;
            if (Roams)
            {
                float dy = (foe.Y - 14f * foe.Scale) - p.Y;
                float lobDist = MathF.Sqrt(dx * dx + dy * dy);
                float t = Math.Clamp(lobDist / 280f, 0.35f, 1.2f);
                const float g = 980f;
                p.Vx = dx / t;
                p.Vy = dy / t - 0.5f * g * t;
            }
            else
            {
                float t = Math.Clamp(Math.Abs(dx) / 240f, 0.45f, 1.25f);
                p.Vx = dx / t;
                p.Vy = m.Weapon == WeaponKind.Bomb || m.Weapon == WeaponKind.Pumpkin ? -360f : -300f;
            }
        }
        else if (m.Weapon == WeaponKind.Bubble)
        {
            p.Vx = MathF.Cos(aim) * 90f;
            p.Vy = -50f - (float)Rng.NextDouble() * 30f;
            p.Life = 2.6f;
            p.Gravity = false;
        }
        else if (m.Weapon == WeaponKind.Flamethrower)
        {
            aim += (float)(Rng.NextDouble() * 0.5 - 0.25);
            p.Vx = MathF.Cos(aim) * 240f;
            p.Vy = MathF.Sin(aim) * 240f;
        }
        else
        {
            float sp = MuzzleSpeed(m.Weapon);
            p.Vx = MathF.Cos(aim) * sp;
            p.Vy = MathF.Sin(aim) * sp;
        }

        Projectiles.Add(p);
        Stats.Shots++;
        m.Muzzle = 0.07f;
        Sounds.Add(SoundFor(m.Weapon));

        if (m.Weapon == WeaponKind.Confetti)
            Burst(p.X, p.Y, ParticleKind.Confetti, 14, unchecked((int)0xFFFFFFFF));
        if (m.Weapon == WeaponKind.Rocket || m.Weapon == WeaponKind.Firework)
            Sounds.Add(SoundId.Whistle);
    }

    bool TickProjectile(Projectile p, float dt)
    {
        if (p.Flame)
        {
            p.Life -= dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Vx *= 0.96f;
            p.Vy *= 0.96f;
            if (Rng.NextDouble() < 0.45)
                AddStamp(StampKind.Burn, p.X, p.Y, 10f + (float)Rng.NextDouble() * 8f);
            HurtRadius(p.X, p.Y, 16f, p, p.Damage);
            Burst(p.X, p.Y, ParticleKind.Spark, 1, unchecked((int)0xFFFF8A2A));
            return p.Life > 0f && p.X > -40f && p.X < Width + 40f;
        }

        p.Life -= dt;
        if (p.Gravity) p.Vy += 980f * dt;
        if (p.Kind == WeaponKind.Frisbee && !Roams)
            p.Vy = MathF.Sin(p.Life * 9f) * 50f;
        p.X += p.Vx * dt;
        p.Y += p.Vy * dt;
        p.Spin += dt * 8f;

        if (p.Kind == WeaponKind.Rocket || p.Kind == WeaponKind.Firework)
            Burst(p.X, p.Y, ParticleKind.Smoke, 1, unchecked((int)0xFFB0B0B0));

        if (p.X < -80f || p.X > Width + 80f || p.Y > Height + 80f)
            return false;

        var hit = FindHit(p);
        if (hit != null)
        {
            Impact(p, hit);
            return false;
        }

        if (p.Gravity && p.Vy > 0f && TrySupport(p.X, p.Y, 6f, Math.Max(12f, p.Vy * dt + 6f), out float gy, out _))
        {
            if (p.Y >= gy - 2f)
            {
                p.Y = gy;
                Impact(p, null);
                return false;
            }
        }

        if (p.Life <= 0f)
        {
            Impact(p, null);
            return false;
        }

        return true;
    }

    Stickman? FindHit(Projectile p)
    {
        Stickman? best = null;
        float bestD = float.MaxValue;
        foreach (var m in Men)
        {
            if (m.Dead || m.Id == p.OwnerId) continue;
            if (p.Team == m.Team && p.Kind != WeaponKind.Bite && !FriendlyFire()) continue;
            float rad = (m.Pose == StickPose.Duck ? 8f : 13f) * m.Scale + p.Radius;
            float cy = m.Y - 16f * m.Scale;
            float dx = p.X - m.X;
            float dy = p.Y - cy;
            float d2 = dx * dx + dy * dy;
            if (d2 <= rad * rad && d2 < bestD)
            {
                bestD = d2;
                best = m;
            }
        }
        return best;
    }

    void Impact(Projectile p, Stickman? direct)
    {
        switch (p.Kind)
        {
            case WeaponKind.Rocket:
            case WeaponKind.Firework:
                if (direct != null) Hurt(direct, p, p.Kind == WeaponKind.Rocket ? 4.2f : 3.2f, knockout: false);
                Explode(p.X, p.Y, p.Kind == WeaponKind.Firework ? 46f : 52f, p, goryHole: p.Kind == WeaponKind.Rocket && Gory());
                break;
            case WeaponKind.Bomb:
            case WeaponKind.Pumpkin:
                if (direct != null) Hurt(direct, p, 4.2f, knockout: false);
                Explode(p.X, p.Y, p.Kind == WeaponKind.Pumpkin ? 58f : 68f, p, goryHole: p.Kind == WeaponKind.Bomb && Gory());
                if (p.Kind == WeaponKind.Pumpkin)
                    AddDecal(DecalKind.Orange, p.X, p.Y, 26f, unchecked((int)0xFFFF7A18));
                break;
            case WeaponKind.WaterBalloon:
            case WeaponKind.WaterGun:
                Splash(p, direct, DecalKind.Water, unchecked((int)0xFF3AA0FF), 30f);
                Sounds.Add(SoundId.Splash);
                break;
            case WeaponKind.Pie:
                Splash(p, direct, DecalKind.Pie, unchecked((int)0xFFF2D2A2), 24f);
                Sounds.Add(SoundId.Pop);
                break;
            case WeaponKind.Snowball:
                Splash(p, direct, DecalKind.Snow, unchecked((int)0xFFF4FBFF), 18f);
                Sounds.Add(SoundId.Thud);
                break;
            case WeaponKind.Frisbee:
                if (direct != null) Hurt(direct, p, p.Damage, knockout: true);
                Sounds.Add(SoundId.Pop);
                break;
            case WeaponKind.Brick:
                if (direct != null) Hurt(direct, p, NonLethal() ? 0f : 1.4f, knockout: false);
                PlaceBrick(p.X, p.Y);
                Sounds.Add(SoundId.Thud);
                break;
            case WeaponKind.Seed:
                if (direct != null) Hurt(direct, p, 0f, knockout: false);
                Plant(p.X, direct?.X ?? p.X, direct != null ? direct.Y : p.Y);
                break;
            case WeaponKind.Confetti:
                if (direct != null) Hurt(direct, p, 0f, knockout: false);
                Burst(p.X, p.Y, ParticleKind.Confetti, 10, unchecked((int)0xFFFF5AD8));
                break;
            case WeaponKind.Bubble:
                Burst(p.X, p.Y, ParticleKind.Bubble, 4, unchecked((int)0xFF9EE7FF));
                if (direct != null) Hurt(direct, p, 0.6f, knockout: false);
                Sounds.Add(SoundId.Pop);
                break;
            default:
                AddStamp(Gory() ? StampKind.Hole : StampKind.Burn, p.X, p.Y, 7f);
                MarkIcons(p.X, p.Y, 12f);
                if (direct != null) Hurt(direct, p, p.Damage, knockout: false);
                if (direct != null && Gory())
                    AddDecal(DecalKind.Blood, direct.X, direct.Y - 12f, 8f + (float)Rng.NextDouble() * 10f, unchecked((int)0xFFE10600));
                break;
        }
    }

    void Splash(Projectile p, Stickman? direct, DecalKind kind, int argb, float radius)
    {
        AddDecal(kind, p.X, p.Y, radius, argb);
        Burst(p.X, p.Y, kind == DecalKind.Snow ? ParticleKind.Snow : ParticleKind.Water, 8, argb);
        if (direct != null) Hurt(direct, p, p.Damage, knockout: p.Kind is WeaponKind.WaterBalloon or WeaponKind.Pie);
    }

    void Explode(float x, float y, float radius, Projectile? source, bool goryHole)
    {
        AddStamp(goryHole ? StampKind.Hole : StampKind.Burn, x, y, radius);
        if (goryHole)
            AddStamp(StampKind.Burn, x, y, radius * 0.55f);
        Damage.Carve(x, y, radius);
        MarkIcons(x, y, radius);
        Stats.StructuralHits++;
        _platforms.RemoveAll(p => p.Kind == PlatformKind.Brick && Vec2.Dist(x, y, p.X + p.W * 0.5f, p.Y) < radius);
        Burst(x, y, ParticleKind.Smoke, 10, unchecked((int)0xFF9A9A9A));
        Burst(x, y, ParticleKind.Spark, 8, unchecked((int)0xFFFFB020));
        Sounds.Add(SoundId.Boom);

        int team = source?.Team ?? -1;
        int owner = source?.OwnerId ?? 0;
        float dmg = source?.Kind == WeaponKind.Firework ? 2.4f : 3.4f;
        foreach (var m in Men)
        {
            if (m.Dead) continue;
            float d = Vec2.Dist(x, y, m.X, m.Y - 12f);
            if (d > radius + 10f * m.Scale) continue;
            var fake = source ?? new Projectile { Team = team, OwnerId = owner, Damage = dmg, Vx = m.X - x, Vy = (m.Y - 12f) - y, Kind = WeaponKind.Rocket };
            Hurt(m, fake, dmg * (1f - d / (radius + 20f)), knockout: false);
            if (Roams)
            {
                float ex = m.X - x;
                float ey = (m.Y - 12f) - y;
                float em = MathF.Sqrt(ex * ex + ey * ey);
                if (em < 1f) em = 1f;
                m.Vx += ex / em * 180f;
                m.Vy += ey / em * 180f;
            }
            else
            {
                m.Vx += Math.Sign(m.X - x) * 160f;
                m.Vy -= 80f;
            }
        }
    }

    void HurtRadius(float x, float y, float radius, Projectile p, float dmg)
    {
        foreach (var m in Men)
        {
            if (m.Dead) continue;
            if (Vec2.Dist(x, y, m.X, m.Y - 14f * m.Scale) <= radius + 8f * m.Scale)
                Hurt(m, p, dmg, knockout: false);
        }
    }

    void Hurt(Stickman m, Projectile p, float dmg, bool knockout)
    {
        if (m.Dead) return;
        if (m.Id == p.OwnerId) return;
        if (p.Team == m.Team && !FriendlyFire()) return;

        m.LastHitTeam = p.Team;
        m.LastHitId = p.OwnerId;
        if (Roams)
        {
            float kx = p.Vx;
            float ky = p.Vy;
            float mag = MathF.Sqrt(kx * kx + ky * ky);
            if (mag < 1f)
            {
                kx = m.X - p.X;
                ky = (m.Y - 12f) - p.Y;
                mag = MathF.Sqrt(kx * kx + ky * ky);
            }
            if (mag < 1f) mag = 1f;
            m.Vx += kx / mag * 110f;
            m.Vy += ky / mag * 110f;
        }
        else
        {
            m.Vx += Math.Sign(p.Vx == 0 ? m.X - p.X : p.Vx) * 50f;
        }

        if (m.IconNpc)
        {
            Kill(m, p.Team, p.OwnerId, gory: false);
            return;
        }

        if (m.Weapon == WeaponKind.Bite && m.Team == Teams.Zombie) { /* still hurtable */ }

        bool soft = NonLethal() || (dmg <= 0f && !knockout);
        if (soft && !knockout)
        {
            m.Stun = Math.Max(m.Stun, 0.55f);
            m.Downs++;
            Stats.Credit(p.OwnerId);
            if (m.Downs >= 3 && Settings.Mode is BattleMode.Confetti or BattleMode.Bubble)
                Kill(m, p.Team, p.OwnerId, gory: false);
            else
            {
                m.Pose = StickPose.Down;
                m.DownTimer = 0.9f;
            }
            return;
        }

        float amount = knockout ? m.Hp : dmg;
        m.Hp -= Math.Max(0.2f, amount);
        if (m.Hp <= 0f)
            Kill(m, p.Team, p.OwnerId, Gory());
    }

    void Kill(Stickman m, int byTeam, int byId, bool gory)
    {
        if (m.Dead) return;
        m.Dead = true;
        m.Hp = 0f;
        if (m.IconNpc)
        {
            Stats.IconPops++;
            Burst(m.X, m.Y - 16f, ParticleKind.Dust, 8, unchecked((int)0xFFEFEFEF));
            Sounds.Add(SoundId.Pop);
            return;
        }

        if (m.Team == Teams.Blue) Stats.BlueKos++;
        else if (m.Team == Teams.Pink) Stats.PinkKos++;
        else if (m.Team == Teams.Zombie) Stats.ZombieKos++;

        if (byTeam >= 0 && byTeam < 4 && byTeam != m.Team)
            Stats.KillsByTeam[byTeam]++;
        Stats.Credit(byId);
        SpawnRagdoll(m);

        if (gory)
            AddDecal(DecalKind.Blood, m.X, m.Y - 8f, 14f + (float)Rng.NextDouble() * 18f, unchecked((int)0xFFE10600));
        else if (Settings.Mode == BattleMode.Zombie)
            AddDecal(DecalKind.Goo, m.X, m.Y - 6f, 12f, unchecked((int)0xFF8DDC4A));
        else if (Settings.Mode == BattleMode.ClassicG)
            AddDecal(DecalKind.Water, m.X, m.Y - 4f, 16f, unchecked((int)0xFF3AA0FF));
        else if (Settings.Mode == BattleMode.Pie)
            AddDecal(DecalKind.Pie, m.X, m.Y - 4f, 18f, unchecked((int)0xFFF2D2A2));
        else if (Settings.Mode is BattleMode.Snowball or BattleMode.Holiday)
            AddDecal(DecalKind.Snow, m.X, m.Y - 4f, 14f, unchecked((int)0xFFF7FBFF));
    }

    void ConvertNow(Stickman m, bool silent)
    {
        if (m.Dead || m.Team == Teams.Zombie || m.IconNpc || m.Boss) return;
        m.Team = Teams.Zombie;
        m.Weapon = WeaponKind.Bite;
        m.Hp = 5f;
        m.MaxHp = 5f;
        m.Hat = HatKind.None;
        m.Label = "Zombie";
        m.Downs = 0;
        Stats.Note(m.Id, m.Label);
        Stats.Conversions++;
        AddDecal(DecalKind.Goo, m.X, m.Y - 10f, 10f, unchecked((int)0xFF8DDC4A));
        if (!silent)
        {
            Sounds.Add(SoundId.Bite);
            Say("braaaains");
        }
    }

    void SpawnRagdoll(Stickman m)
    {
        if (Ragdolls.Count > 48) Ragdolls.RemoveAt(0);
        var r = new Ragdoll { Team = m.Team, Scale = m.Scale, Boss = m.Boss };
        float s = m.Scale;
        float hipY = m.Y - 12f * s;
        float shY = m.Y - 24f * s;
        float headY = m.Y - 32f * s;
        SetPoint(r, 0, m.X, headY);
        SetPoint(r, 1, m.X, shY);
        SetPoint(r, 2, m.X, hipY);
        SetPoint(r, 3, m.X - 8f * s, shY + 6f * s);
        SetPoint(r, 4, m.X + 8f * s, shY + 4f * s);
        SetPoint(r, 5, m.X - 5f * s, m.Y);
        SetPoint(r, 6, m.X + 5f * s, m.Y);
        for (int i = 0; i < 7; i++)
        {
            float jx = m.Vx * 0.02f + (float)(Rng.NextDouble() * 6 - 3);
            float jy = m.Vy * 0.02f + (float)(Rng.NextDouble() * 6 - 8);
            r.Px[i] = r.X[i] - jx;
            r.Py[i] = r.Y[i] - jy;
        }
        Ragdolls.Add(r);
    }

    static void SetPoint(Ragdoll r, int i, float x, float y)
    {
        r.X[i] = x;
        r.Y[i] = y;
        r.Px[i] = x;
        r.Py[i] = y;
    }

    void TickRagdolls(float dt)
    {
        float damp = 0.985f;
        // head-shoulder, shoulder-hip, shoulder-hands, hip-feet
        ReadOnlySpan<byte> linkA = stackalloc byte[] { 0, 1, 1, 1, 2, 2 };
        ReadOnlySpan<byte> linkB = stackalloc byte[] { 1, 2, 3, 4, 5, 6 };
        ReadOnlySpan<float> linkR = stackalloc float[] { 8f, 12f, 10f, 10f, 14f, 14f };
        for (int n = Ragdolls.Count - 1; n >= 0; n--)
        {
            var r = Ragdolls[n];
            r.Age += dt;
            float s = r.Scale;
            float gravity = Roams ? 0f : 1400f;
            for (int i = 0; i < 7; i++)
            {
                float vx = (r.X[i] - r.Px[i]) * damp;
                float vy = (r.Y[i] - r.Py[i]) * damp;
                r.Px[i] = r.X[i];
                r.Py[i] = r.Y[i];
                r.X[i] += vx;
                r.Y[i] += vy + gravity * dt * dt;
            }
            for (int k = 0; k < 4; k++)
            {
                for (int li = 0; li < linkA.Length; li++)
                {
                    int a = linkA[li];
                    int b = linkB[li];
                    float dx = r.X[b] - r.X[a];
                    float dy = r.Y[b] - r.Y[a];
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    float target = linkR[li] * s;
                    if (d < 0.001f) continue;
                    float diff = (d - target) / d * 0.5f;
                    float ox = dx * diff;
                    float oy = dy * diff;
                    r.X[a] += ox;
                    r.Y[a] += oy;
                    r.X[b] -= ox;
                    r.Y[b] -= oy;
                }
            }
            for (int i = 0; i < 7; i++)
            {
                if (Roams)
                {
                    if (r.X[i] < 2f) { r.X[i] = 2f; r.Px[i] = r.X[i]; }
                    else if (r.X[i] > Width - 2f) { r.X[i] = Width - 2f; r.Px[i] = r.X[i]; }
                    if (r.Y[i] < 2f) { r.Y[i] = 2f; r.Py[i] = r.Y[i]; }
                    else if (r.Y[i] > Height - 2f) { r.Y[i] = Height - 2f; r.Py[i] = r.Y[i]; }
                    continue;
                }

                if (TrySupport(r.X[i], r.Y[i], 4f, 20f, out float gy, out _) && r.Y[i] > gy)
                {
                    r.Y[i] = gy;
                    r.Py[i] = gy;
                    r.Px[i] = r.X[i] - (r.X[i] - r.Px[i]) * 0.5f;
                }
            }
            if (r.Age > 20f) Ragdolls.RemoveAt(n);
        }
    }

    void ApplyBody(Stickman m, float dt, bool moving)
    {
        if (Roams)
        {
            ApplyRoamingBody(m, dt, moving);
            return;
        }

        if (m.X < -60f) { m.X = -60f; m.Facing = 1f; }
        if (m.X > Width + 60f) { m.X = Width + 60f; m.Facing = -1f; }

        m.X += m.Vx * dt;
        bool grounded = TrySupport(m.X, m.Y, 18f, 12f, out float gy, out _);
        if (grounded && m.Vy >= 0f && m.Y >= gy - 6f && m.Y <= gy + 14f)
        {
            m.Y = gy;
            m.Vy = 0f;
            if (m.Pose == StickPose.Air) m.Pose = StickPose.Stand;
        }
        else
        {
            m.Vy += 1500f * dt;
            float prev = m.Y;
            m.Y += m.Vy * dt;
            float drop = Math.Max(16f, m.Vy * dt + 8f);
            if (m.Vy > 0f && TrySupport(m.X, m.Y, 8f, drop, out float land, out _) && prev <= land + 2f && m.Y >= land)
            {
                m.Y = land;
                m.Vy = 0f;
                m.Pose = m.DuckTimer > 0f ? StickPose.Duck : StickPose.Stand;
            }
            else
            {
                m.Pose = StickPose.Air;
            }
        }

        if (m.Y > Height + 48f)
        {
            Kill(m, m.LastHitTeam, m.LastHitId, Gory());
            return;
        }

        if (moving && m.Pose != StickPose.Air && m.Pose != StickPose.Down)
            m.WalkPhase += dt * (10f + Math.Abs(m.Vx) * 0.05f);
        else if (m.Pose != StickPose.Down)
            m.WalkPhase += dt * 2f;

        if (m.Pose != StickPose.Duck && m.Pose != StickPose.Down && m.DuckTimer <= 0f && m.Pose != StickPose.Air)
            m.Pose = StickPose.Stand;
    }

    void ApplyRoamingBody(Stickman m, float dt, bool moving)
    {
        if (m.DownTimer > 0f)
        {
            m.Vx = 0f;
            m.Vy = 0f;
            m.Pose = StickPose.Down;
            return;
        }

        m.X += m.Vx * dt;
        m.Y += m.Vy * dt;

        float marginX = 10f;
        float top = 28f * Math.Max(0.8f, m.Scale);
        float bottom = Height - 6f;
        if (m.X < marginX)
        {
            m.X = marginX;
            if (m.Vx < 0f) m.Vx = -m.Vx * 0.4f;
            m.Facing = 1f;
        }
        else if (m.X > Width - marginX)
        {
            m.X = Width - marginX;
            if (m.Vx > 0f) m.Vx = -m.Vx * 0.4f;
            m.Facing = -1f;
        }

        if (m.Y < top)
        {
            m.Y = top;
            if (m.Vy < 0f) m.Vy = -m.Vy * 0.4f;
        }
        else if (m.Y > bottom)
        {
            m.Y = bottom;
            if (m.Vy > 0f) m.Vy = -m.Vy * 0.4f;
        }

        if (moving && m.Pose != StickPose.Down)
            m.WalkPhase += dt * (10f + (Math.Abs(m.Vx) + Math.Abs(m.Vy)) * 0.04f);
        else if (m.Pose != StickPose.Down)
            m.WalkPhase += dt * 2f;

        if (m.DuckTimer > 0f)
            m.Pose = StickPose.Duck;
        else
            m.Pose = StickPose.Stand;
    }

    void Separate(Stickman m, float dt)
    {
        for (int i = 0; i < Men.Count; i++)
        {
            var o = Men[i];
            if (o == m || o.Dead) continue;
            float dx = m.X - o.X;
            float dy = m.Y - o.Y;
            if (Roams)
            {
                float min = 30f * m.Scale;
                float d2 = dx * dx + dy * dy;
                if (d2 <= min * min)
                {
                    if (d2 < 0.25f)
                    {
                        dx = m.Id < o.Id ? -1f : 1f;
                        dy = (m.Id & 1) == 0 ? 0.65f : -0.65f;
                        d2 = dx * dx + dy * dy;
                    }
                    float d = MathF.Sqrt(d2);
                    float push = 80f * dt;
                    m.X += dx / d * push;
                    m.Y += dy / d * push;
                }
                else if (o.Team == m.Team && Math.Abs(dx) < 42f * m.Scale && Math.Abs(dy) < 150f)
                {
                    // Teammates stacked on one vertical lane slide sideways.
                    float side = Math.Abs(dx) > 1f ? Math.Sign(dx) : (m.Id < o.Id ? -1f : 1f);
                    m.X += side * 42f * dt;
                }
                continue;
            }

            if (Math.Abs(dx) > 26f * m.Scale || Math.Abs(dy) > 28f) continue;
            if (Math.Abs(dx) < 0.5f) dx = m.Id < o.Id ? -1f : 1f;
            m.X += Math.Sign(dx) * 70f * dt;
        }
    }

    void EdgeTurn(Stickman m)
    {
        if (m.X < 18f && m.Vx < 0f) m.Facing = 1f;
        if (m.X > Width - 18f && m.Vx > 0f) m.Facing = -1f;
    }

    Stickman? NearestFoe(Stickman m)
    {
        Stickman? best = null;
        float bestD = float.MaxValue;
        foreach (var o in Men)
        {
            if (o.Dead || o.Id == m.Id || o.IconNpc) continue;
            if (!IsFoe(m, o)) continue;
            float d = Roams
                ? Vec2.Dist(o.X, o.Y, m.X, m.Y)
                : Math.Abs(o.X - m.X) + Math.Abs(o.Y - m.Y) * 0.35f;
            if (d < bestD)
            {
                bestD = d;
                best = o;
            }
        }
        return best;
    }

    bool IsFoe(Stickman a, Stickman b)
    {
        if (Settings.Mode == BattleMode.Zombie)
            return (a.Team == Teams.Zombie) != (b.Team == Teams.Zombie);
        return a.Team != b.Team;
    }

    bool FriendlyFire() => Settings.Mode is BattleMode.ClassicR or BattleMode.ClassicG
        or BattleMode.Pie or BattleMode.Snowball or BattleMode.Holiday;

    bool Gory() => Settings.Mode == BattleMode.ClassicR;

    bool NonLethal() => Settings.Mode is BattleMode.Confetti or BattleMode.Bubble
        or BattleMode.Construction or BattleMode.Garden;

    bool BehindIcon(Stickman m)
    {
        if (!Settings.IconsAsCover) return false;
        foreach (var icon in Icons)
        {
            if (icon.Destroyed) continue;
            if (m.X >= icon.X && m.X <= icon.X + icon.W && m.Y >= icon.Y && m.Y <= icon.Y + icon.H + 8f)
                return true;
        }
        return false;
    }

    float MoveSpeed(Stickman m)
    {
        float s = Settings.Aggression switch
        {
            Aggression.Low => 46f,
            Aggression.High => 86f,
            _ => 64f
        };
        if (m.Boss) s = 38f;
        return s * Math.Clamp(m.Scale, 0.7f, 1.4f);
    }

    float Reload(WeaponKind w)
    {
        float t = w switch
        {
            WeaponKind.Pistol => 0.55f,
            WeaponKind.TommyGun => 0.85f,
            WeaponKind.MachineGun => 1.05f,
            WeaponKind.Rocket => 1.7f,
            WeaponKind.Bomb => 1.85f,
            WeaponKind.Flamethrower => 0.07f,
            WeaponKind.WaterBalloon => 1.15f,
            WeaponKind.WaterGun => 0.22f,
            WeaponKind.Frisbee => 0.8f,
            WeaponKind.Pie => 0.95f,
            WeaponKind.Snowball => 0.7f,
            WeaponKind.Confetti => 0.55f,
            WeaponKind.Bubble => 0.32f,
            WeaponKind.Brick => 0.85f,
            WeaponKind.Seed => 0.7f,
            WeaponKind.Bite => 0.65f,
            WeaponKind.Pumpkin => 1.4f,
            WeaponKind.Firework => 1.2f,
            _ => 0.8f
        };
        if (Settings.Aggression == Aggression.High) t *= 0.72f;
        if (Settings.Aggression == Aggression.Low) t *= 1.35f;
        return t;
    }

    static float WeaponRange(WeaponKind w) => w switch
    {
        WeaponKind.Flamethrower => 150f,
        WeaponKind.Bite => 34f,
        WeaponKind.WaterGun => 230f,
        WeaponKind.Pistol => 560f,
        WeaponKind.TommyGun => 520f,
        WeaponKind.MachineGun => 560f,
        WeaponKind.Rocket => 680f,
        WeaponKind.Bomb => 420f,
        WeaponKind.Frisbee => 480f,
        WeaponKind.Brick => 340f,
        WeaponKind.Seed => 300f,
        WeaponKind.Bubble => 280f,
        WeaponKind.Firework => 640f,
        _ => 460f
    };

    static float PreferredRange(WeaponKind w)
    {
        float r = WeaponRange(w);
        if (w is WeaponKind.Flamethrower or WeaponKind.Bite) return r * 0.7f;
        if (w is WeaponKind.Brick or WeaponKind.Seed or WeaponKind.Bomb or WeaponKind.Pie) return r * 0.55f;
        return r * 0.62f;
    }

    static bool IsLob(WeaponKind w) => w is WeaponKind.Bomb or WeaponKind.WaterBalloon or WeaponKind.Pie
        or WeaponKind.Snowball or WeaponKind.Brick or WeaponKind.Seed or WeaponKind.Pumpkin;

    static float MuzzleSpeed(WeaponKind w) => w switch
    {
        WeaponKind.Pistol => 780f,
        WeaponKind.TommyGun => 840f,
        WeaponKind.MachineGun => 920f,
        WeaponKind.Rocket => 460f,
        WeaponKind.WaterGun => 540f,
        WeaponKind.Frisbee => 500f,
        WeaponKind.Firework => 420f,
        WeaponKind.Confetti => 360f,
        _ => 500f
    };

    static float RadiusFor(WeaponKind w) => w switch
    {
        WeaponKind.Rocket or WeaponKind.Firework => 5f,
        WeaponKind.Bomb or WeaponKind.Pumpkin => 7f,
        WeaponKind.WaterBalloon or WeaponKind.Pie => 7f,
        WeaponKind.Frisbee => 6f,
        WeaponKind.Bubble => 6f,
        WeaponKind.Brick => 6f,
        _ => 3f
    };

    static float DamageFor(WeaponKind w) => w switch
    {
        WeaponKind.Pistol => 1.6f,
        WeaponKind.TommyGun => 1.15f,
        WeaponKind.MachineGun => 0.85f,
        WeaponKind.Rocket => 8f,
        WeaponKind.Bomb => 8f,
        WeaponKind.WaterBalloon => 4f,
        WeaponKind.WaterGun => 1.3f,
        WeaponKind.Frisbee => 4f,
        WeaponKind.Pie => 4f,
        WeaponKind.Snowball => 2.3f,
        WeaponKind.Firework => 4f,
        WeaponKind.Pumpkin => 5f,
        WeaponKind.Bubble => 0.8f,
        _ => 1f
    };

    static int ProjectileColor(WeaponKind w, int team) => w switch
    {
        WeaponKind.WaterBalloon or WeaponKind.WaterGun => unchecked((int)0xFF3AA0FF),
        WeaponKind.Pie => unchecked((int)0xFFF2D2A2),
        WeaponKind.Snowball => unchecked((int)0xFFFFFFFF),
        WeaponKind.Pumpkin => unchecked((int)0xFFFF7A18),
        WeaponKind.Firework => unchecked((int)0xFFFFE14A),
        WeaponKind.Brick => unchecked((int)0xFFC47A4A),
        WeaponKind.Seed => unchecked((int)0xFF67B14A),
        WeaponKind.Bubble => unchecked((int)0xFFB7F1FF),
        WeaponKind.Rocket => unchecked((int)0xFFCC3333),
        _ => Teams.HeadColor(team)
    };

    static SoundId SoundFor(WeaponKind w) => w switch
    {
        WeaponKind.Rocket or WeaponKind.Bomb or WeaponKind.Pumpkin or WeaponKind.Firework => SoundId.Whistle,
        WeaponKind.Flamethrower => SoundId.Flame,
        WeaponKind.WaterBalloon or WeaponKind.WaterGun => SoundId.Splash,
        WeaponKind.Brick or WeaponKind.Snowball => SoundId.Thud,
        WeaponKind.Bite => SoundId.Bite,
        WeaponKind.Pie or WeaponKind.Frisbee or WeaponKind.Bubble or WeaponKind.Confetti or WeaponKind.Seed => SoundId.Pop,
        _ => SoundId.Shot
    };

    void TickBall(float dt)
    {
        if (Ball == null || Settings.Mode != BattleMode.Sports) return;
        var b = Ball;
        b.Vy += 980f * dt;
        b.X += b.Vx * dt;
        b.Y += b.Vy * dt;
        b.Vx *= 0.996f;
        b.Spin += b.Vx * dt * 0.02f;

        if (TrySupport(b.X, b.Y + b.Radius, 6f, Math.Max(18f, b.Vy * dt + 8f), out float gy, out _) && b.Y + b.Radius >= gy && b.Vy > 0f)
        {
            b.Y = gy - b.Radius;
            b.Vy *= -0.5f;
            b.Vx *= 0.9f;
        }

        foreach (var m in Men)
        {
            if (m.Dead) continue;
            float d = Vec2.Dist(b.X, b.Y, m.X, m.Y - 12f * m.Scale);
            if (d > b.Radius + 12f * m.Scale) continue;
            float speed = MathF.Sqrt(b.Vx * b.Vx + b.Vy * b.Vy);
            if (Settings.Sport == SportKind.Dodgeball && speed > 360f && m.Team != b.LastTeam)
            {
                var fake = new Projectile
                {
                    Team = b.LastTeam < 0 ? (m.Team == Teams.Blue ? Teams.Pink : Teams.Blue) : b.LastTeam,
                    OwnerId = b.LastId,
                    Vx = b.Vx,
                    Damage = 8f,
                    Kind = WeaponKind.Dodgeball
                };
                Kill(m, fake.Team, fake.OwnerId, gory: false);
                b.Vx *= 0.3f;
                b.Vy *= 0.3f;
            }
            else
            {
                m.Vx += Math.Sign(m.X - b.X) * 40f;
            }
        }

        if (b.X < b.Radius)
        {
            Stats.PinkGoals++;
            Stats.Credit(b.LastId, 2);
            Say("Pink scores");
            Sounds.Add(SoundId.Goal);
            ResetBall(toLeft: false);
        }
        else if (b.X > Width - b.Radius)
        {
            Stats.BlueGoals++;
            Stats.Credit(b.LastId, 2);
            Say("Blue scores");
            Sounds.Add(SoundId.Goal);
            ResetBall(toLeft: true);
        }
    }

    void SpawnBall()
    {
        int icon = -1;
        if (Icons.Count > 0)
        {
            int pick = Rng.Next(Icons.Count);
            icon = Icons[pick].ImageIndex;
        }
        Ball = new SportBall
        {
            X = Width * 0.5f,
            Y = Height * 0.42f,
            Radius = Settings.Sport == SportKind.Dodgeball ? 18f : 16f,
            IconIndex = icon
        };
    }

    void ResetBall(bool toLeft)
    {
        if (Ball == null) return;
        Ball.X = Width * 0.5f;
        Ball.Y = Height * 0.38f;
        Ball.Vx = toLeft ? -40f : 40f;
        Ball.Vy = -20f;
    }

    void TickCrate(float dt)
    {
        if (Crate == null) return;
        var c = Crate;
        if (!c.Open)
        {
            c.Y += c.Vy * dt;
            float ground = SpawnGroundY();
            if (TrySupport(c.X, c.Y, 10f, 40f, out float gy, out _)) ground = gy;
            if (c.Y >= ground)
            {
                c.Y = ground;
                c.Open = true;
                c.Age = 0f;
                Say("Supply drop");
                Sounds.Add(SoundId.Thud);
                int gifted = 0;
                foreach (var m in Men.OrderBy(m => Math.Abs(m.X - c.X)))
                {
                    if (m.Dead || m.IconNpc || m.Boss) continue;
                    m.Weapon = Rng.Next(2) == 0 ? WeaponKind.Rocket : WeaponKind.Flamethrower;
                    m.Label = LabelFor(m.Team, m.Weapon);
                    Stats.Note(m.Id, m.Label);
                    if (++gifted >= 4) break;
                }
            }
        }
        else
        {
            c.Age += dt;
            if (c.Age > 2.5f) Crate = null;
        }
    }

    void TickEvent(float dt)
    {
        if (!Settings.RandomEvents) return;
        if (Settings.Mode is BattleMode.Sports or BattleMode.Construction or BattleMode.Garden) return;
        _nextEvent -= dt;
        if (_nextEvent > 0f) return;
        _nextEvent = SmallPreview ? 10f : 16f + (float)Rng.NextDouble() * 18f;

        int roll = Rng.Next(3);
        if (roll == 0 && Crate == null)
        {
            Crate = new SupplyCrate
            {
                X = 80f + (float)Rng.NextDouble() * (Width - 160f),
                Y = -20f,
                Vy = 70f
            };
            Say("Supply drop inbound");
        }
        else if (roll == 1 && !Men.Any(m => m.Boss && !m.Dead))
        {
            int team = Rng.Next(2) == 0 ? Teams.Blue : Teams.Pink;
            float x = team == Teams.Blue ? -40f : Width + 40f;
            float y = Roams
                ? 48f + (float)Rng.NextDouble() * Math.Max(8f, Height - 96f)
                : SpawnGroundY();
            var boss = MakeMan(team, x, y, CrowdScale(Math.Clamp((int)Settings.Army, 2, 128)), boss: true);
            Men.Add(boss);
            Say("A big one showed up");
            Sounds.Add(SoundId.Stomp);
        }
        else if (Icons.Count > 0 && !Men.Any(m => m.IconNpc && !m.Dead))
        {
            WakeIcons();
        }
        else if (Crate == null)
        {
            Crate = new SupplyCrate
            {
                X = Width * 0.5f,
                Y = -10f,
                Vy = 80f
            };
            Say("Supply drop inbound");
        }
    }

    void WakeIcons()
    {
        int spawned = 0;
        foreach (var icon in Icons.OrderBy(_ => Rng.Next()))
        {
            if (icon.Destroyed) continue;
            var npc = new Stickman
            {
                Id = _nextId++,
                Team = Teams.Icon,
                X = icon.X + icon.W * 0.5f,
                Y = icon.Y + icon.H,
                Scale = 0.85f,
                Hp = 2f,
                MaxHp = 2f,
                IconNpc = true,
                NpcLife = 8f,
                Weapon = WeaponKind.Confetti,
                Label = "Desktop icon",
                Facing = Rng.Next(2) == 0 ? -1f : 1f
            };
            Stats.Note(npc.Id, npc.Label);
            Men.Add(npc);
            if (++spawned >= 5) break;
        }
        if (spawned > 0) Say("The icons woke up");
    }

    void CheckRoundEnd()
    {
        if (Phase != BattlePhase.Fighting) return;
        bool timeUp = _fightTime > (SmallPreview ? 28f : 90f);
        switch (Settings.Mode)
        {
            case BattleMode.Sports:
                int need = Settings.Sport == SportKind.Dodgeball ? 0 : 5;
                bool dodgeDone = Settings.Sport == SportKind.Dodgeball && _fightTime > 6f && (Count(Teams.Blue) == 0 || Count(Teams.Pink) == 0);
                if (dodgeDone || Stats.BlueGoals >= 5 || Stats.PinkGoals >= need && Settings.Sport == SportKind.Soccer || _fightTime > 70f)
                    EndRound();
                break;
            case BattleMode.Construction:
            case BattleMode.Garden:
                if (_fightTime > (SmallPreview ? 18f : 50f)) EndRound();
                break;
            case BattleMode.Zombie:
                if (_fightTime > 6f && (Count(Teams.Zombie) == 0 || Count(Teams.Blue) + Count(Teams.Pink) == 0))
                    EndRound();
                else if (timeUp) EndRound();
                break;
            default:
                if (_fightTime > 6f && (Count(Teams.Blue) == 0 || Count(Teams.Pink) == 0))
                    EndRound();
                else if (timeUp) EndRound();
                break;
        }
    }

    void EndRound()
    {
        if (Phase == BattlePhase.Summary) return;
        Phase = BattlePhase.Summary;
        SummaryLeft = SmallPreview ? 3.4f : 6.5f;
        Stats.BlueAlive = Count(Teams.Blue);
        Stats.PinkAlive = Count(Teams.Pink);
        Stats.ZombieAlive = Count(Teams.Zombie);
        SummaryText = BuildSummary();
        Say("Round over");
    }

    string BuildSummary()
    {
        string headline = Settings.Mode switch
        {
            BattleMode.Sports when Settings.Sport == SportKind.Soccer && Stats.BlueGoals > Stats.PinkGoals => "Blue takes the match",
            BattleMode.Sports when Settings.Sport == SportKind.Soccer && Stats.PinkGoals > Stats.BlueGoals => "Pink takes the match",
            BattleMode.Sports when Settings.Sport == SportKind.Soccer => "The match is a draw",
            BattleMode.Sports => Stats.BlueAlive == Stats.PinkAlive
                ? "Dodgeball fizzles out"
                : Stats.BlueAlive > Stats.PinkAlive ? "Blue still standing" : "Pink still standing",
            BattleMode.Construction => "The site is a beautiful mess",
            BattleMode.Garden => "Something grew in the craters",
            BattleMode.Zombie when Stats.ZombieAlive > 0 && Stats.BlueAlive + Stats.PinkAlive == 0 => "The desktop is all zombies",
            BattleMode.Zombie when Stats.ZombieAlive == 0 => "The outbreak is over",
            BattleMode.Zombie => "Nobody looks healthy",
            _ when Stats.BlueAlive > 0 && Stats.PinkAlive == 0 => "Blue holds the desktop",
            _ when Stats.PinkAlive > 0 && Stats.BlueAlive == 0 => "Pink holds the desktop",
            _ => "Both sides are a mess"
        };

        var lines = new List<string> { headline };
        if (Settings.Mode == BattleMode.Sports && Settings.Sport == SportKind.Soccer)
            lines.Add($"Blue {Stats.BlueGoals}    Pink {Stats.PinkGoals}");
        else
            lines.Add($"Blue down {Stats.BlueKos}    Pink down {Stats.PinkKos}");
        lines.Add($"Shots {Stats.Shots}    desktop hits {Stats.StructuralHits}");
        if (Settings.Mode == BattleMode.Construction) lines.Add($"Bricks laid {Stats.Bricks}");
        if (Settings.Mode == BattleMode.Garden) lines.Add($"Flowers planted {Stats.FlowersPlanted}");
        if (Settings.Mode == BattleMode.Zombie) lines.Add($"Converted {Stats.Conversions}");
        lines.Add(Stats.MvpScore > 0 ? $"MVP {Stats.Mvp} ({Stats.MvpScore})" : "MVP — nobody stood out");
        return string.Join('\n', lines);
    }

    int Count(int team)
    {
        int n = 0;
        foreach (var m in Men)
            if (!m.Dead && !m.IconNpc && m.Team == team)
                n++;
        return n;
    }

    void SweepDead()
    {
        Men.RemoveAll(m => m.Dead);
    }

    void PlaceBrick(float x, float y)
    {
        float support = y;
        if (TrySupport(x, y + 4f, 30f, 80f, out float gy, out _))
            support = gy;
        float top = support - BrickHeight;
        var platform = new Platform
        {
            X = x - 12f,
            Y = top,
            W = 24f,
            Kind = PlatformKind.Brick
        };
        _platforms.Add(platform);
        Damage.FillRect(platform.X, top, platform.W, BrickHeight);
        PendingTerrain.Add(new TerrainStamp
        {
            Kind = StampKind.Brick,
            X = platform.X,
            Y = top,
            W = platform.W,
            H = BrickHeight
        });
        Stats.Bricks++;
        Stats.StructuralHits++;
    }

    void Plant(float hintX, float x, float y)
    {
        float gy;
        if (Roams)
            gy = Math.Clamp(y, 8f, Math.Max(8f, Height - 4f));
        else if (!TrySupport(x, y, 20f, 100f, out gy, out _))
            gy = SpawnGroundY();
        Damage.Heal(x, gy, 18f);
        AddStamp(StampKind.Sod, x, gy, 16f);
        Flowers.Add(new Flower
        {
            X = x,
            Y = gy,
            Scale = 0.8f + (float)Rng.NextDouble() * 0.6f,
            Phase = (float)Rng.NextDouble() * MathF.PI,
            Petal = Rng.Next(3) switch
            {
                0 => unchecked((int)0xFFFF5A8A),
                1 => unchecked((int)0xFFFFD23A),
                _ => unchecked((int)0xFFB388FF)
            }
        });
        Stats.FlowersPlanted++;
        Sounds.Add(SoundId.Pop);
        _ = hintX;
    }

    void AddStamp(StampKind kind, float x, float y, float radius)
    {
        PendingTerrain.Add(new TerrainStamp { Kind = kind, X = x, Y = y, Radius = radius });
        if (kind is StampKind.Hole or StampKind.Burn)
        {
            Damage.Carve(x, y, kind == StampKind.Hole ? radius * 0.85f : radius * 0.45f);
            Stats.StructuralHits++;
            MarkIcons(x, y, radius);
        }
    }

    void AddDecal(DecalKind kind, float x, float y, float radius, int argb)
    {
        if (Decals.Count > 420) Decals.RemoveAt(0);
        Decals.Add(new Decal
        {
            Kind = kind,
            X = x,
            Y = y,
            Radius = radius,
            Rotation = (float)(Rng.NextDouble() * MathF.PI),
            Argb = argb
        });
    }

    void Burst(float x, float y, ParticleKind kind, int count, int argb)
    {
        for (int i = 0; i < count; i++)
        {
            if (Particles.Count > 640) Particles.RemoveAt(0);
            float a = (float)(Rng.NextDouble() * MathF.PI * 2f);
            float sp = 20f + (float)Rng.NextDouble() * 90f;
            Particles.Add(new Particle
            {
                Kind = kind,
                X = x,
                Y = y,
                Vx = MathF.Cos(a) * sp,
                Vy = MathF.Sin(a) * sp - 20f,
                Life = 0.35f + (float)Rng.NextDouble() * 0.55f,
                Max = 0.8f,
                Size = 2f + (float)Rng.NextDouble() * 4f,
                Argb = kind == ParticleKind.Confetti ? ConfettiColor() : argb,
                Gravity = kind is ParticleKind.Dust or ParticleKind.Spark or ParticleKind.Water or ParticleKind.Snow
            });
        }
    }

    int ConfettiColor() => Rng.Next(5) switch
    {
        0 => unchecked((int)0xFFFF4E6A),
        1 => unchecked((int)0xFF3AA0FF),
        2 => unchecked((int)0xFFFFD23A),
        3 => unchecked((int)0xFF7CFF6A),
        _ => unchecked((int)0xFFFF4EC8)
    };

    void TickParticles(float dt)
    {
        if (Settings.Mode == BattleMode.Holiday && Settings.ResolveHoliday(DateTime.Now) == HolidayTheme.Winter && Rng.NextDouble() < 0.5)
        {
            Particles.Add(new Particle
            {
                Kind = ParticleKind.Snow,
                X = (float)Rng.NextDouble() * Width,
                Y = -6f,
                Vx = -15f,
                Vy = 40f + (float)Rng.NextDouble() * 40f,
                Life = 4f,
                Max = 4f,
                Size = 2f,
                Argb = unchecked((int)0xFFFFFFFF),
                Gravity = false
            });
        }

        for (int i = Particles.Count - 1; i >= 0; i--)
        {
            var p = Particles[i];
            p.Life -= dt;
            if (p.Gravity) p.Vy += 500f * dt;
            if (p.Kind == ParticleKind.Bubble) p.Vy -= 20f * dt;
            if (p.Kind == ParticleKind.Smoke) { p.Vy -= 15f * dt; p.Vx *= 0.98f; }
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            if (p.Life <= 0f) Particles.RemoveAt(i);
        }
    }

    void MarkIcons(float x, float y, float radius)
    {
        foreach (var icon in Icons)
        {
            if (icon.Destroyed) continue;
            float cx = icon.X + icon.W * 0.5f;
            float cy = icon.Y + icon.H * 0.45f;
            if (Vec2.Dist(x, y, cx, cy) < radius + Math.Min(icon.W, icon.H) * 0.25f)
                icon.Destroyed = true;
        }
    }

    void Trim()
    {
        if (Projectiles.Count > 240)
            Projectiles.RemoveRange(0, Projectiles.Count - 240);
        if (PendingTerrain.Count > 800)
            PendingTerrain.RemoveRange(0, PendingTerrain.Count - 800);
    }

    void Say(string text)
    {
        Banner = text;
        BannerTime = 2.4f;
    }

    void EnsureGround()
    {
        if (!_platforms.Any(p => p.Kind is PlatformKind.Taskbar or PlatformKind.Ground))
        {
            _platforms.Add(new Platform
            {
                X = -200f,
                Y = Height - 2f,
                W = Width + 400f,
                Kind = PlatformKind.Ground
            });
        }
    }

    float SpawnGroundY()
    {
        float best = Height - 2f;
        bool found = false;
        foreach (var p in _platforms)
        {
            if (p.Kind == PlatformKind.Brick) continue;
            if (p.Kind == PlatformKind.Window) continue;
            if (p.Y < best)
            {
                best = p.Y;
                found = true;
            }
        }
        return found ? best : Height - 2f;
    }

    bool TrySupport(float x, float feetY, float stepUp, float maxDrop, out float groundY, out PlatformKind kind)
    {
        groundY = 0f;
        kind = PlatformKind.Ground;
        if ((x < 8f || x > Width - 8f) && feetY >= SpawnGroundY() - stepUp && feetY <= SpawnGroundY() + Math.Max(maxDrop, 24f))
        {
            groundY = SpawnGroundY();
            kind = PlatformKind.Ground;
            return true;
        }
        bool found = false;
        float best = float.MaxValue;
        foreach (var p in _platforms)
        {
            if (!Spans(p, x)) continue;
            if (p.Y < feetY - stepUp) continue;
            if (p.Y > feetY + maxDrop) continue;
            if (p.Kind != PlatformKind.Brick && Damage.IsHole(x, p.Y - 3f)) continue;
            if (p.Y < best)
            {
                best = p.Y;
                kind = p.Kind;
                found = true;
            }
        }
        if (!found) return false;
        groundY = best;
        return true;
    }

    static bool Spans(Platform p, float x)
    {
        if (p.Kind is PlatformKind.Ground or PlatformKind.Taskbar)
            return x >= p.X && x <= p.X + p.W;
        return x >= p.X && x <= p.X + p.W;
    }
}
