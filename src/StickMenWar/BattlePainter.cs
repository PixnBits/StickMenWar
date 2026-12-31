using System.Drawing;
using System.Drawing.Drawing2D;
using StickMenWar.Core;

namespace StickMenWar;

public static class BattlePainter
{
    public static void Draw(Graphics g, BattleWorld world, Bitmap terrain, IReadOnlyList<Bitmap> icons, Bitmap? ballImage)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(terrain, 0, 0, world.Width, world.Height);

        foreach (var flower in world.Flowers)
            DrawFlower(g, flower);
        foreach (var decal in world.Decals)
            DrawDecal(g, decal);
        foreach (var rag in world.Ragdolls)
            DrawRagdoll(g, rag);
        foreach (var man in world.Men)
            DrawStick(g, man);
        if (world.Crate != null)
            DrawCrate(g, world.Crate);
        if (world.Ball != null)
            DrawBall(g, world.Ball, icons, ballImage);
        foreach (var p in world.Projectiles)
            DrawProjectile(g, p);
        foreach (var p in world.Particles)
            DrawParticle(g, p);

        if (world.Settings.IconsAsCover)
        {
            for (int i = 0; i < world.Icons.Count; i++)
            {
                var icon = world.Icons[i];
                if (icon.Destroyed) continue;
                if (icon.ImageIndex < 0 || icon.ImageIndex >= icons.Count) continue;
                g.DrawImage(icons[icon.ImageIndex], icon.X, icon.Y, icon.W, icon.H);
            }
        }

        if (world.BannerTime > 0f && world.Banner.Length > 0 && world.Phase == BattlePhase.Fighting)
            DrawOutlined(g, world.Banner, world.Width * 0.5f, 28f, 22f, centered: true);

        if (world.Phase == BattlePhase.Summary)
            DrawSummary(g, world);
    }

    public static void ApplyStamp(Graphics g, TerrainStamp stamp)
    {
        var rect = stamp.Kind == StampKind.Brick
            ? new RectangleF(stamp.X, stamp.Y, stamp.W, stamp.H)
            : new RectangleF(stamp.X - stamp.Radius, stamp.Y - stamp.Radius * 0.72f, stamp.Radius * 2f, stamp.Radius * 1.44f);
        switch (stamp.Kind)
        {
            case StampKind.Hole:
                using (var dust = new SolidBrush(Color.FromArgb(150, 150, 150, 150)))
                    g.FillEllipse(dust, rect.X - 6, rect.Y - 4, rect.Width + 12, rect.Height + 8);
                using (var hole = new SolidBrush(Color.FromArgb(230, 28, 28, 32)))
                    g.FillEllipse(hole, rect);
                break;
            case StampKind.Burn:
                using (var burn = new SolidBrush(Color.FromArgb(170, 90, 48, 24)))
                    g.FillEllipse(burn, rect);
                break;
            case StampKind.Sod:
                using (var sod = new SolidBrush(Color.FromArgb(210, 70, 140, 60)))
                    g.FillEllipse(sod, rect);
                break;
            case StampKind.Brick:
                using (var brick = new SolidBrush(Color.FromArgb(196, 122, 74)))
                    g.FillRectangle(brick, rect);
                using (var edge = new Pen(Color.FromArgb(90, 48, 28), 1.5f))
                    g.DrawRectangle(edge, rect.X, rect.Y, rect.Width, rect.Height);
                break;
        }
    }

    static void DrawStick(Graphics g, Stickman m)
    {
        float s = m.Scale;
        float x = m.X;
        float foot = m.Y;
        bool down = m.Pose == StickPose.Down;
        bool duck = m.Pose == StickPose.Duck || down;
        float body = (duck ? 9f : 16f) * s;
        float hipY = foot - (down ? 3f * s : 0f);
        float shoulderY = hipY - body;
        float headR = 5.2f * s;
        float headY = shoulderY - headR - 1.2f * s;
        float width = Math.Max(1.6f, 2.15f * s * (m.Boss ? 1.35f : 1f));

        using var limb = InkPen(width);
        using var halo = HaloPen(width);
        using var head = new SolidBrush(Color.FromArgb(Teams.HeadColor(m.Team)));
        using var outline = new Pen(Color.Black, Math.Max(1f, 1.25f * s));

        float stride = (down ? 7f : 5.2f) * s;
        float swing = MathF.Sin(m.WalkPhase);
        if (down)
        {
            Limb(g, halo, limb, x, hipY, x - stride * 1.6f, hipY + 2f * s);
            Limb(g, halo, limb, x, hipY, x + stride * 0.4f, foot);
        }
        else
        {
            Limb(g, halo, limb, x, hipY, x - stride * 0.25f + swing * stride, foot);
            Limb(g, halo, limb, x, hipY, x + stride * 0.25f + MathF.Sin(m.WalkPhase + MathF.PI) * stride, foot);
        }

        Limb(g, halo, limb, x, hipY, x, shoulderY);
        float arm = 8f * s;
        Limb(g, halo, limb, x, shoulderY, x - m.Facing * arm * 0.15f, shoulderY + arm * 0.9f);
        float hx = x + MathF.Cos(m.Aim) * arm;
        float hy = shoulderY + MathF.Sin(m.Aim) * arm * (duck ? 0.65f : 1f);
        Limb(g, halo, limb, x, shoulderY, hx, hy);
        DrawWeapon(g, m, hx, hy, s);

        FillHaloEllipse(g, head, x - headR, headY - headR, headR * 2f, headR * 2f);
        g.DrawEllipse(outline, x - headR, headY - headR, headR * 2f, headR * 2f);
        DrawHat(g, m, x, headY, headR);

        if (m.Muzzle > 0f && m.Weapon is not (WeaponKind.Soccer or WeaponKind.Dodgeball or WeaponKind.Bite or WeaponKind.Seed))
        {
            using var flash = new Pen(Color.FromArgb(255, 230, 80), width);
            g.DrawLine(flash, hx, hy, hx + MathF.Cos(m.Aim) * 8f * s, hy + MathF.Sin(m.Aim) * 8f * s);
        }
    }

    static void DrawWeapon(Graphics g, Stickman m, float hx, float hy, float s)
    {
        float inkWidth = Math.Max(1.4f, 1.8f * s);
        using var ink = InkPen(inkWidth);
        using var halo = HaloPen(inkWidth);
        using var fill = new SolidBrush(Color.Black);
        switch (m.Weapon)
        {
            case WeaponKind.Pistol:
            case WeaponKind.TommyGun:
            case WeaponKind.MachineGun:
            case WeaponKind.WaterGun:
                Limb(g, halo, ink, hx, hy, hx + m.Facing * 11f * s, hy);
                FillHaloRect(g, fill, hx + m.Facing * 4f * s, hy - 2f * s, 7f * s, 3.5f * s);
                break;
            case WeaponKind.Rocket:
            case WeaponKind.Firework:
                Limb(g, halo, ink, hx, hy, hx + m.Facing * 12f * s, hy - 2f * s);
                break;
            case WeaponKind.Bomb:
            case WeaponKind.Pumpkin:
                using (var bomb = new SolidBrush(m.Weapon == WeaponKind.Pumpkin ? Color.Orange : Color.Black))
                    FillHaloEllipse(g, bomb, hx - 4f * s, hy - 4f * s, 8f * s, 8f * s);
                break;
            case WeaponKind.Flamethrower:
                Limb(g, halo, ink, hx, hy, hx + m.Facing * 12f * s, hy + 1f * s);
                break;
            case WeaponKind.WaterBalloon:
                using (var water = new SolidBrush(Color.FromArgb(70, 160, 255)))
                    FillHaloEllipse(g, water, hx - 5f * s, hy - 5f * s, 10f * s, 10f * s);
                break;
            case WeaponKind.Frisbee:
                g.DrawEllipse(halo, hx - 7.2f * s, hy - 3.2f * s, 14.4f * s, 6.4f * s);
                g.DrawEllipse(ink, hx - 6f * s, hy - 2f * s, 12f * s, 4f * s);
                break;
            case WeaponKind.Pie:
                using (var pie = new SolidBrush(Color.FromArgb(242, 210, 162)))
                    FillHaloEllipse(g, pie, hx - 5f * s, hy - 3f * s, 10f * s, 6f * s);
                break;
            case WeaponKind.Snowball:
                using (var snow = new SolidBrush(Color.White))
                    FillHaloEllipse(g, snow, hx - 4f * s, hy - 4f * s, 8f * s, 8f * s);
                break;
            case WeaponKind.Brick:
                using (var brick = new SolidBrush(Color.FromArgb(196, 122, 74)))
                    FillHaloRect(g, brick, hx - 5f * s, hy - 3f * s, 10f * s, 6f * s);
                break;
            case WeaponKind.Seed:
                using (var seed = new SolidBrush(Color.FromArgb(80, 160, 60)))
                    FillHaloEllipse(g, seed, hx - 3f * s, hy - 3f * s, 6f * s, 6f * s);
                break;
        }
    }

    static void DrawHat(Graphics g, Stickman m, float x, float headY, float headR)
    {
        if (m.Hat == HatKind.None || m.Team == Teams.Zombie) return;
        using var red = new SolidBrush(Color.FromArgb(210, 32, 42));
        using var white = new SolidBrush(Color.White);
        using var black = new SolidBrush(Color.Black);
        switch (m.Hat)
        {
            case HatKind.Santa:
                g.FillPolygon(red, new[]
                {
                    new PointF(x - headR, headY - headR * 0.4f),
                    new PointF(x + headR * 0.2f, headY - headR * 2.1f),
                    new PointF(x + headR, headY - headR * 0.2f)
                });
                g.FillEllipse(white, x + headR * 0.05f, headY - headR * 2.3f, headR * 0.7f, headR * 0.7f);
                break;
            case HatKind.Witch:
                g.FillPolygon(black, new[]
                {
                    new PointF(x - headR * 1.3f, headY - headR * 0.2f),
                    new PointF(x, headY - headR * 2.4f),
                    new PointF(x + headR * 1.3f, headY - headR * 0.2f)
                });
                break;
            case HatKind.Party:
                g.FillPolygon(red, new[]
                {
                    new PointF(x - headR * 0.7f, headY - headR * 0.5f),
                    new PointF(x, headY - headR * 2.2f),
                    new PointF(x + headR * 0.7f, headY - headR * 0.5f)
                });
                break;
        }
    }

    static void DrawRagdoll(Graphics g, Ragdoll r)
    {
        float width = Math.Max(1.5f, 2f * r.Scale);
        using var limb = InkPen(width);
        using var halo = HaloPen(width);
        void Line(int a, int b) => Limb(g, halo, limb, r.X[a], r.Y[a], r.X[b], r.Y[b]);
        Line(0, 1); Line(1, 2); Line(1, 3); Line(1, 4); Line(2, 5); Line(2, 6);
        float rad = 5f * r.Scale;
        using var head = new SolidBrush(Color.FromArgb(Teams.HeadColor(r.Team)));
        FillHaloEllipse(g, head, r.X[0] - rad, r.Y[0] - rad, rad * 2f, rad * 2f);
    }

    static Color HaloColor => Color.FromArgb(StickOutline.Alpha, StickOutline.R, StickOutline.G, StickOutline.B);

    static Pen InkPen(float width) => new(Color.Black, width) { StartCap = LineCap.Round, EndCap = LineCap.Round };

    static Pen HaloPen(float width) => new(HaloColor, StickOutline.Width(width)) { StartCap = LineCap.Round, EndCap = LineCap.Round };

    static void Limb(Graphics g, Pen halo, Pen ink, float x1, float y1, float x2, float y2)
    {
        g.DrawLine(halo, x1, y1, x2, y2);
        g.DrawLine(ink, x1, y1, x2, y2);
    }

    static void FillHaloEllipse(Graphics g, Brush fill, float x, float y, float w, float h)
    {
        using var halo = new SolidBrush(HaloColor);
        const float pad = 1.8f;
        g.FillEllipse(halo, x - pad, y - pad, w + pad * 2f, h + pad * 2f);
        g.FillEllipse(fill, x, y, w, h);
    }

    static void FillHaloRect(Graphics g, Brush fill, float x, float y, float w, float h)
    {
        using var halo = new SolidBrush(HaloColor);
        const float pad = 1.6f;
        g.FillRectangle(halo, x - pad, y - pad, w + pad * 2f, h + pad * 2f);
        g.FillRectangle(fill, x, y, w, h);
    }

    static void DrawProjectile(Graphics g, Projectile p)
    {
        var color = Color.FromArgb(p.Argb);
        switch (p.Kind)
        {
            case WeaponKind.Rocket:
            case WeaponKind.Firework:
                using (var brush = new SolidBrush(p.Kind == WeaponKind.Firework ? Color.Gold : Color.Firebrick))
                    g.FillEllipse(brush, p.X - 4, p.Y - 3, 9, 6);
                break;
            case WeaponKind.Bomb:
                using (var brush = new SolidBrush(Color.Black))
                    g.FillEllipse(brush, p.X - 6, p.Y - 6, 12, 12);
                break;
            case WeaponKind.Pumpkin:
                using (var brush = new SolidBrush(Color.Orange))
                    g.FillEllipse(brush, p.X - 7, p.Y - 7, 14, 14);
                break;
            case WeaponKind.WaterBalloon:
            case WeaponKind.WaterGun:
                using (var brush = new SolidBrush(Color.FromArgb(170, 58, 160, 255)))
                    g.FillEllipse(brush, p.X - p.Radius, p.Y - p.Radius, p.Radius * 2, p.Radius * 2);
                break;
            case WeaponKind.Pie:
                using (var brush = new SolidBrush(Color.FromArgb(242, 210, 162)))
                    g.FillEllipse(brush, p.X - 7, p.Y - 4, 14, 8);
                break;
            case WeaponKind.Snowball:
                using (var brush = new SolidBrush(Color.White))
                    g.FillEllipse(brush, p.X - 5, p.Y - 5, 10, 10);
                break;
            case WeaponKind.Frisbee:
                var frisbee = g.Save();
                g.TranslateTransform(p.X, p.Y);
                g.RotateTransform(p.Spin * 40f);
                using (var pen = new Pen(Color.White, 2f))
                    g.DrawEllipse(pen, -7, -2, 14, 4);
                g.Restore(frisbee);
                break;
            case WeaponKind.Bubble:
                using (var pen = new Pen(Color.FromArgb(180, 180, 230, 255), 1.5f))
                    g.DrawEllipse(pen, p.X - 6, p.Y - 6, 12, 12);
                break;
            case WeaponKind.Brick:
                using (var brush = new SolidBrush(Color.FromArgb(196, 122, 74)))
                    g.FillRectangle(brush, p.X - 6, p.Y - 4, 12, 8);
                break;
            case WeaponKind.Flamethrower:
                using (var brush = new SolidBrush(Color.FromArgb(200, 255, 120, 30)))
                    g.FillEllipse(brush, p.X - 7, p.Y - 7, 14, 14);
                break;
            default:
                using (var pen = new Pen(color, 2f))
                    g.DrawLine(pen, p.X, p.Y, p.X - p.Vx * 0.015f, p.Y - p.Vy * 0.015f);
                break;
        }
    }

    static void DrawParticle(Graphics g, Particle p)
    {
        float a = Math.Clamp(p.Life / Math.Max(0.05f, p.Max), 0f, 1f);
        int alpha = (int)(a * 220f);
        var color = Color.FromArgb(alpha, Color.FromArgb(p.Argb));
        using var brush = new SolidBrush(color);
        if (p.Kind == ParticleKind.Confetti)
            g.FillRectangle(brush, p.X, p.Y, p.Size, p.Size * 0.6f);
        else
            g.FillEllipse(brush, p.X, p.Y, p.Size, p.Size);
    }

    static void DrawDecal(Graphics g, Decal decal)
    {
        using var brush = new SolidBrush(Color.FromArgb(decal.Argb));
        float r = decal.Radius;
        g.FillEllipse(brush, decal.X - r, decal.Y - r * 0.72f, r * 2f, r * 1.45f);
        if (decal.Kind == DecalKind.Blood)
        {
            using var dot = new SolidBrush(Color.FromArgb(220, 180, 0, 0));
            g.FillEllipse(dot, decal.X - r * 0.35f, decal.Y - r * 0.35f, r * 0.7f, r * 0.7f);
        }
    }

    static void DrawFlower(Graphics g, Flower flower)
    {
        float s = 7f * flower.Scale;
        using var stem = new Pen(Color.FromArgb(40, 120, 50), 1.6f);
        g.DrawLine(stem, flower.X, flower.Y, flower.X, flower.Y - s * 2.2f);
        using var petal = new SolidBrush(Color.FromArgb(flower.Petal));
        float cx = flower.X;
        float cy = flower.Y - s * 2.2f;
        for (int i = 0; i < 5; i++)
        {
            float a = flower.Phase + i * MathF.PI * 2f / 5f;
            g.FillEllipse(petal, cx + MathF.Cos(a) * s * 0.7f - s * 0.35f, cy + MathF.Sin(a) * s * 0.7f - s * 0.35f, s * 0.7f, s * 0.7f);
        }
        using var center = new SolidBrush(Color.FromArgb(255, 214, 80));
        g.FillEllipse(center, cx - s * 0.25f, cy - s * 0.25f, s * 0.5f, s * 0.5f);
    }

    static void DrawCrate(Graphics g, SupplyCrate crate)
    {
        if (!crate.Open)
        {
            using var chute = new Pen(Color.White, 1.5f);
            g.DrawLine(chute, crate.X, crate.Y - 28, crate.X - 16, crate.Y - 8);
            g.DrawLine(chute, crate.X, crate.Y - 28, crate.X + 16, crate.Y - 8);
            g.DrawLine(chute, crate.X - 16, crate.Y - 8, crate.X + 16, crate.Y - 8);
        }
        using var box = new SolidBrush(Color.FromArgb(150, 98, 48));
        g.FillRectangle(box, crate.X - 10, crate.Y - 16, 20, 16);
    }

    static void DrawBall(Graphics g, SportBall ball, IReadOnlyList<Bitmap> icons, Bitmap? fallback)
    {
        Bitmap? image = null;
        if (ball.IconIndex >= 0 && ball.IconIndex < icons.Count) image = icons[ball.IconIndex];
        image ??= fallback;
        float d = ball.Radius * 2f;
        if (image == null)
        {
            using var brush = new SolidBrush(Color.White);
            g.FillEllipse(brush, ball.X - ball.Radius, ball.Y - ball.Radius, d, d);
            return;
        }
        var state = g.Save();
        g.TranslateTransform(ball.X, ball.Y);
        g.RotateTransform(ball.Spin * 57f);
        g.DrawImage(image, -ball.Radius, -ball.Radius, d, d);
        g.Restore(state);
    }

    static void DrawSummary(Graphics g, BattleWorld world)
    {
        var lines = world.SummaryText.Split('\n');
        float w = Math.Min(460f, world.Width * 0.72f);
        float h = 36f + lines.Length * 26f;
        float x = (world.Width - w) / 2f;
        float y = world.Height * 0.28f;
        using var card = new SolidBrush(Color.FromArgb(210, 250, 250, 250));
        using var edge = new Pen(Color.Black, 2f);
        g.FillRectangle(card, x, y, w, h);
        g.DrawRectangle(edge, x, y, w, h);
        using var font = new Font("Segoe UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var body = new Font("Segoe UI", 15f, FontStyle.Regular, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(Color.Black);
        float ty = y + 12f;
        for (int i = 0; i < lines.Length; i++)
        {
            var f = i == 0 ? font : body;
            var size = g.MeasureString(lines[i], f);
            g.DrawString(lines[i], f, ink, x + (w - size.Width) / 2f, ty);
            ty += i == 0 ? 28f : 24f;
        }
    }

    static void DrawOutlined(Graphics g, string text, float x, float y, float size, bool centered)
    {
        using var font = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel);
        var measured = g.MeasureString(text, font);
        float dx = centered ? x - measured.Width / 2f : x;
        using var halo = new SolidBrush(Color.FromArgb(230, 255, 255, 255));
        using var ink = new SolidBrush(Color.Black);
        for (int ox = -1; ox <= 1; ox++)
            for (int oy = -1; oy <= 1; oy++)
                if (ox != 0 || oy != 0)
                    g.DrawString(text, font, halo, dx + ox, y + oy);
        g.DrawString(text, font, ink, dx, y);
    }
}
