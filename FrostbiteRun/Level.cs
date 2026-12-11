using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace FrostbiteRun
{
    struct Prim
    {
        public int Kind;            // 0 rect, 1 triangle, 2 disc
        public float X, Y, W, H, Rot;
        public Color C;
        public bool Flip;
    }

    /// <summary>A background layer that scrolls at a fraction (F) of the camera speed.</summary>
    class Layer
    {
        public float F;
        public int Z;
        public List<Prim> Prims = new List<Prim>();
        public float PulseSpeed, PulseDepth, PulsePhase;
    }

    struct PitSpike { public float X, Y, W, H; public Color C; }

    /// <summary>One playable level: builds the world from a LevelDef, simulates it and draws it.</summary>
    public class Level : IWorld
    {
        static readonly Random Rng = new Random();
        public static float R(float a, float b) { return a + (float)Rng.NextDouble() * (b - a); }

        const float PitFloorTop = -5.6f;   // solid floor at the bottom of every gap
        const float PitKillY = -2.6f;      // icicle tips: touching below this height kills

        public LevelDef Def;
        public Player Player;
        public List<RectF> Ground { get; } = new List<RectF>();
        public List<RectF> Ledges { get; } = new List<RectF>();
        public float LevelEnd { get { return levelEnd; } }
        public float Time, CamX = 5f, CamY = 2.5f;
        public bool Completed;
        public string DeathReason = "";

        float baseX = 5f, baseY = 2.5f, shake, shakeX, shakeY;
        float levelEnd, spawnTimer = 2f, stepTimer;

        readonly List<Vector2> spikes = new List<Vector2>();
        readonly List<Icicle> icicles = new List<Icicle>();
        readonly List<Flake> flakes = new List<Flake>();
        public IReadOnlyList<Icicle> IcicleList { get { return icicles; } }
        public IReadOnlyList<Flake> FlakeList { get { return flakes; } }
        readonly List<Particle> parts = new List<Particle>();
        readonly List<Stain> stains = new List<Stain>();
        readonly List<SnowDot> snow = new List<SnowDot>();
        readonly List<Layer> layers = new List<Layer>();
        readonly List<PitSpike> pitBack = new List<PitSpike>(), pitFront = new List<PitSpike>();
        readonly List<Vector2> teeth = new List<Vector2>();
        readonly List<List<Vector2>> bumps = new List<List<Vector2>>(), drips = new List<List<Vector2>>();

        Random vr;   // visuals only, seeded so each level always looks the same
        float VR(float a, float b) { return a + (float)vr.NextDouble() * (b - a); }

        public Level(int index)
        {
            Def = LevelDef.Get(index);
            levelEnd = Def.LevelEnd;
            vr = new Random(1000 + index);
            Build();
        }

        // ======================================================================= building

        void Build()
        {
            foreach (var g in Def.Ground)
            {
                Ground.Add(new RectF(g.X, g.X + g.W, g.Y, g.Y - 14f));
                var b = new List<Vector2>();
                for (float x = -g.W / 2f + 0.3f; x < g.W / 2f - 0.2f; x += VR(0.7f, 1.3f)) b.Add(new Vector2(x, VR(0.3f, 0.55f)));
                bumps.Add(b);
            }
            foreach (var l in Def.Ledges)
            {
                Ledges.Add(new RectF(l.X, l.X + l.W, l.Y, l.Y - 0.3f));
                var d = new List<Vector2>();
                for (float x = -l.W / 2f + 0.25f; x < l.W / 2f - 0.1f; x += 0.55f) d.Add(new Vector2(x, VR(0.2f, 0.45f)));
                drips.Add(d);
            }
            foreach (var s in Def.Spikes)
                for (int i = 0; i < s.N; i++) spikes.Add(new Vector2(s.X + i * 0.55f, s.Y));

            for (float x = -12f; x < levelEnd + 12f; x += 0.7f) teeth.Add(new Vector2(x, VR(0.15f, 0.5f)));
            foreach (float x in Def.Icicles) icicles.Add(new Icicle(x, Def.CeilingY, R(1.2f, 1.8f)));

            BuildPit();
            BuildDecor();

            Player = new Player { X = 0f, Y = Def.GroundY(0f) + Player.H / 2f + 0.1f };

            for (int i = 0; i < Def.SnowCount; i++)
                snow.Add(new SnowDot
                {
                    X = baseX + R(-13f, 13f), Y = baseY + R(-7f, 7f), Speed = R(0.3f, 1.1f), Phase = R(0f, 6.28f),
                    Size = R(0.04f, 0.13f), Alpha = R(0.35f, 0.9f)
                });
        }

        void BuildPit()
        {
            float x0 = -10f, x1 = levelEnd + 10f;
            Color deep = Gfx.Lerp(Def.GroundColor, Color.Black, 0.7f);
            for (float x = x0; x < x1; x += 0.5f)
            {
                float h = VR(2.2f, 2.6f), w = VR(0.6f, 0.85f);
                pitBack.Add(new PitSpike { X = x + 0.25f, Y = PitFloorTop + h / 2f - 0.05f, W = w, H = h, C = Gfx.Lerp(Def.IceColor, deep, 0.7f) });
            }
            for (float x = x0; x < x1; x += 0.42f)
            {
                float h = VR(2.6f, 3.0f), w = VR(0.5f, 0.7f);
                pitFront.Add(new PitSpike { X = x + VR(-0.08f, 0.08f), Y = PitFloorTop + h / 2f - 0.05f, W = w, H = h, C = Gfx.Lerp(Def.IceColor, Def.GroundColor, VR(0f, 0.35f)) });
            }
        }

        // ---------------------------------------------------------------- themed background

        Layer AddLayer(float f, int z)
        {
            var l = new Layer { F = f, Z = z };
            layers.Add(l);
            return l;
        }

        float SpanEnd(float f) { return levelEnd * (1f - f) + 18f; }

        static Prim P(int kind, float x, float y, float w, float h, Color c, bool flip = false, float rotDeg = 0f)
        {
            return new Prim { Kind = kind, X = x, Y = y, W = w, H = h, C = c, Flip = flip, Rot = MathHelper.ToRadians(rotDeg) };
        }

        void BuildDecor()
        {
            // sky gradient (fixed to the camera)
            var sky = AddLayer(1f, -300);
            const int bands = 15;
            for (int i = 0; i < bands; i++)
                sky.Prims.Add(P(0, 0f, -4.5f + i + 0.5f, 34f, 1.05f, Gfx.Lerp(Def.SkyBottom, Def.SkyTop, i / (float)(bands - 1))));

            switch (Def.Theme)
            {
                case Theme.Forest:
                    Stars(70);
                    Mountains(AddLayer(0.15f, -200), Def.FarColor, 0.15f, -4f, 5f, 8f, 6f, 10f);
                    Mountains(AddLayer(0.3f, -150), Def.NearColor, 0.3f, -3.6f, 3f, 5.5f, 5f, 8f);
                    Pines(AddLayer(0.55f, -100), 0.55f);
                    break;
                case Theme.Cavern:
                    Stalactites(AddLayer(0.35f, -200), 0.35f, Def.FarColor, 2f, 4.5f);
                    Stalactites(AddLayer(0.6f, -150), 0.6f, Def.NearColor, 1.2f, 3f);
                    Crystals(AddLayer(0.7f, -120), 0.7f);
                    break;
                case Theme.Blizzard:
                    Mountains(AddLayer(0.15f, -200), Def.FarColor, 0.15f, -4f, 6f, 10f, 7f, 11f);
                    Mountains(AddLayer(0.3f, -150), Def.NearColor, 0.3f, -3.6f, 4f, 7f, 6f, 9f);
                    break;
                case Theme.Aurora:
                    Stars(90);
                    AuroraBands();
                    Mountains(AddLayer(0.15f, -200), Def.FarColor, 0.15f, -4f, 6f, 10f, 7f, 11f);
                    Mountains(AddLayer(0.3f, -150), Def.NearColor, 0.3f, -3.6f, 4f, 7f, 6f, 9f);
                    break;
            }
            layers.Sort((a, b) => a.Z.CompareTo(b.Z));
        }

        void Stars(int n)
        {
            var l = AddLayer(1f, -250);
            l.PulseSpeed = 1.2f; l.PulseDepth = 0.5f;
            for (int i = 0; i < n; i++)
            {
                float s = VR(0.03f, 0.09f);
                l.Prims.Add(P(2, VR(-12f, 12f), VR(2.5f, 8.2f), s, s, new Color(1f, 1f, 1f, VR(0.3f, 0.9f))));
            }
        }

        void Mountains(Layer l, Color col, float f, float baseY, float hMin, float hMax, float wMin, float wMax)
        {
            for (float x = -16f; x < SpanEnd(f); x += VR(wMin, wMax) * 0.6f)
            {
                float w = VR(wMin, wMax), h = VR(hMin, hMax);
                l.Prims.Add(P(1, x, baseY + h / 2f, w, h, col));
                l.Prims.Add(P(1, x, baseY + h * 0.85f, w * 0.3f, h * 0.3f, new Color(1f, 1f, 1f, 0.5f)));
            }
        }

        void Pines(Layer l, float f)
        {
            var trunk = new Color(0.16f, 0.12f, 0.12f);
            var leaf = Gfx.Lerp(Def.FarColor, Color.Black, 0.45f);
            for (float x = -14f; x < SpanEnd(f); x += VR(1.6f, 3.2f))
            {
                float s = VR(0.8f, 1.5f), b = -1.6f;
                l.Prims.Add(P(0, x, b + 0.25f * s, 0.2f * s, 0.5f * s, trunk));
                l.Prims.Add(P(1, x, b + 1.0f * s, 1.8f * s, 1.2f * s, leaf));
                l.Prims.Add(P(1, x, b + 1.7f * s, 1.4f * s, 1.2f * s, leaf));
                l.Prims.Add(P(1, x, b + 2.4f * s, 1.0f * s, 1.2f * s, leaf));
            }
        }

        void Stalactites(Layer l, float f, Color col, float lMin, float lMax)
        {
            for (float x = -14f; x < SpanEnd(f); x += VR(0.8f, 1.8f))
            {
                float len = VR(lMin, lMax), w = VR(0.7f, 1.5f);
                l.Prims.Add(P(1, x, Def.CeilingY + 0.3f - len / 2f, w, len, col, true));
            }
        }

        void Crystals(Layer l, float f)
        {
            l.PulseSpeed = 1.5f; l.PulseDepth = 0.5f;
            for (float x = -14f; x < SpanEnd(f); x += VR(1.5f, 3.5f))
            {
                float h = VR(0.6f, 1.6f);
                var c = new Color(0.27f, 0.88f, 1f, VR(0.35f, 0.7f));
                l.Prims.Add(P(1, x, -1.3f + h / 2f, VR(0.3f, 0.6f), h, c, false, VR(-15f, 15f)));
            }
        }

        void AuroraBands()
        {
            Color[] cols = { new Color(0.25f, 1f, 0.6f, 0.16f), new Color(0.6f, 0.4f, 1f, 0.14f), new Color(0.3f, 0.9f, 1f, 0.12f) };
            for (int k = 0; k < cols.Length; k++)
            {
                var l = AddLayer(0.85f, -240);
                l.PulseSpeed = 0.5f + k * 0.2f; l.PulseDepth = 0.6f; l.PulsePhase = k * 2f;
                for (float x = -14f; x < SpanEnd(0.85f) + 6f; x += 1.2f)
                    l.Prims.Add(P(0, x, 5.2f + k * 1.0f + MathF.Sin(x * 0.4f + k * 1.7f) * 0.7f, 1.6f, 2.4f, cols[k], false,
                        MathF.Cos(x * 0.4f + k * 1.7f) * 12f));
            }
        }

        // ======================================================================= queries

        public bool PointSolid(float x, float y)
        {
            if (y < PitFloorTop) return true;
            foreach (var g in Ground) if (x > g.X0 && x < g.X1 && y < g.Top && y > g.Bottom) return true;
            foreach (var l in Ledges) if (x > l.X0 && x < l.X1 && y < l.Top && y > l.Bottom) return true;
            return false;
        }

        public bool BoxSolid(float cx, float cy, float w, float h)
        {
            float x0 = cx - w / 2f, x1 = cx + w / 2f, y0 = cy - h / 2f, y1 = cy + h / 2f;
            if (y0 < PitFloorTop) return true;
            foreach (var g in Ground) if (x0 < g.X1 && x1 > g.X0 && y0 < g.Top && y1 > g.Bottom) return true;
            foreach (var l in Ledges) if (x0 < l.X1 && x1 > l.X0 && y0 < l.Top && y1 > l.Bottom) return true;
            return false;
        }

        // ======================================================================= effects

        void Spawn(float x, float y, Color c, float size, float vx, float vy, bool sticky, float life)
        {
            parts.Add(new Particle { X = x, Y = y, C = c, Size = size, Vx = vx, Vy = vy, Sticky = sticky, Life = life });
        }

        static Vector2 RandVel(float min, float max, float up)
        {
            float a = R(0f, MathHelper.TwoPi), s = R(min, max) * R(0.5f, 1f);
            return new Vector2(MathF.Cos(a) * s, MathF.Sin(a) * s + R(0f, up));
        }

        public void Blood(float x, float y)
        {
            Color[] cols = { new Color(0.70f, 0.07f, 0.10f), new Color(0.54f, 0.04f, 0.07f), new Color(0.83f, 0.12f, 0.16f), new Color(0.43f, 0.04f, 0.06f) };
            for (int i = 0; i < 90; i++)
            {
                var v = RandVel(2f, 11f, 5f);
                Spawn(x, y, cols[Rng.Next(cols.Length)], R(0.07f, 0.22f), v.X, v.Y, true, 0f);
            }
        }

        public void Explosion(float x, float y, bool big)
        {
            Sfx.Explosion(x, CamX, big);
            Color[] cols = { new Color(1f, 0.82f, 0.48f), new Color(1f, 0.48f, 0.24f), new Color(1f, 0.95f, 0.78f), new Color(1f, 0.30f, 0.18f) };
            int n = big ? 50 : 18;
            for (int i = 0; i < n; i++)
            {
                var v = RandVel(2f, big ? 10f : 6f, 2f);
                Spawn(x, y, cols[Rng.Next(cols.Length)], R(0.08f, 0.2f), v.X, v.Y, false, R(0.4f, 0.9f));
            }
        }

        public void Shatter(float x, float y)
        {
            Sfx.Shatter(x, CamX);
            Color[] cols = { new Color(0.75f, 0.91f, 1f), Color.White, new Color(0.56f, 0.83f, 1f) };
            for (int i = 0; i < 16; i++)
            {
                var v = RandVel(1.5f, 6f, 3f);
                Spawn(x, y, cols[Rng.Next(cols.Length)], R(0.06f, 0.16f), v.X, v.Y, false, R(0.5f, 1f));
            }
        }

        public void Puff(float x, float y)
        {
            for (int i = 0; i < 8; i++)
                Spawn(x, y, new Color(1f, 1f, 1f, 0.8f), R(0.05f, 0.12f), R(-2f, 2f), R(0f, 1.5f), false, 0.35f);
        }

        public void Kill(string reason)
        {
            if (Player.Dead) return;
            Player.Dead = true;
            DeathReason = reason;
            Sfx.Death();
            Director.OnDeath();
            Blood(Player.X, Player.Y + 0.1f);
            shake = 0.4f;
        }

        // ======================================================================= simulation

        public void Update(float dt, float move, bool jumpPressed, bool jumpHeld)
        {
            Time += dt;

            if (!Player.Dead && !Completed)
            {
                Player.Update(dt, this, move, jumpPressed, jumpHeld);

                // landing thud and footsteps in the snow
                if (Player.Landed) Sfx.Land(Player.ImpactSpeed);
                if (Player.OnGround && MathF.Abs(Player.Vx) > 0.5f)
                {
                    stepTimer -= dt;
                    if (stepTimer <= 0f) { Sfx.Step(); stepTimer = 0.27f; }
                }
                else stepTimer = 0.05f;

                CheckHazards();
                Director.Tick(dt, MathF.Abs(Player.Vx) > 1f);
            }

            foreach (var ic in icicles) ic.Update(dt, this);
            icicles.RemoveAll(i => i.Gone);

            // periodic exploding snowflake, dropped from above the screen
            if (!Player.Dead && Player.X >= 6f)
            {
                spawnTimer -= dt;
                if (spawnTimer <= 0f)
                {
                    float h = Director.Effective;
                    spawnTimer = Def.DeadlyEvery * R(0.7f, 1.3f) * (1f - 0.55f * h);
                    // with some probability (rising with heat) the flake is aimed ahead of the player
                    float fx = R(0f, 1f) < 0.8f * h
                        ? Player.X + Player.Vx * R(0.8f, 1.4f) + R(-1.2f, 1.2f)
                        : baseX + R(-3f, 13f);
                    flakes.Add(new Flake(fx, baseY + 7f));
                }
            }
            foreach (var f in flakes) f.Update(dt, this);
            flakes.RemoveAll(f => f.Gone);

            UpdateSnow(dt);
            UpdateParticles(dt);
            UpdateCamera(dt);
        }

        void CheckHazards()
        {
            var p = Player;

            // the icicle pit between platforms
            if (p.Bottom < Rules.PitKillY) { Sfx.Stab(); Kill("Fell onto the icicles below"); return; }

            // floor icicles: only landing on the TIP kills; walking through is safe
            foreach (var s in spikes)
                if (Rules.TipHit(p, s.X, s.Y)) { Sfx.Stab(); Kill("Impaled on an icicle"); return; }

            // the flag
            float gy = Def.GroundY(Def.GoalX);
            if (p.OverlapsBox(Def.GoalX + 0.3f, gy + 2f, 1.4f, 4f)) Completed = true;
        }

        void UpdateSnow(float dt)
        {
            foreach (var s in snow)
            {
                s.Y -= s.Speed * dt;
                s.X += (Def.Wind + MathF.Sin(Time * 0.8f + s.Phase) * 0.3f) * dt;
                if (s.Y < CamY - 7.2f) { s.Y = CamY + 7.2f; s.X = CamX + R(-13f, 13f); }
                if (s.X < CamX - 14f) s.X += 28f;
                if (s.X > CamX + 14f) s.X -= 28f;
            }
        }

        void UpdateParticles(float dt)
        {
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var p = parts[i];
                p.Age += dt;
                p.Vy -= 22f * dt;
                float nx = p.X + p.Vx * dt, ny = p.Y + p.Vy * dt;
                if (p.Sticky && PointSolid(nx, ny))
                {
                    bool onTop = MathF.Abs(p.Vy) >= MathF.Abs(p.Vx);
                    stains.Add(new Stain
                    {
                        X = p.X, Y = p.Y, C = p.C,
                        W = onTop ? p.Size * 1.8f : p.Size * 0.5f, H = onTop ? p.Size * 0.5f : p.Size * 1.6f
                    });
                    parts.RemoveAt(i);
                    continue;
                }
                p.X = nx; p.Y = ny;
                if (p.Life > 0f && p.Age > p.Life) parts.RemoveAt(i);
            }
            if (stains.Count > 2500) stains.RemoveRange(0, stains.Count - 2500);
        }

        void UpdateCamera(float dt)
        {
            float tx = Math.Clamp(Player.X + 2f, 3f, MathF.Max(3f, levelEnd - 6f));
            float ty = Math.Clamp(Player.Y + 2f, 2.5f, 6f);
            float k = 1f - MathF.Exp(-6f * dt);
            baseX += (tx - baseX) * k;
            baseY += (ty - baseY) * k;
            shake *= MathF.Exp(-8f * dt);
            shakeX = R(-1f, 1f) * shake;
            shakeY = R(-1f, 1f) * shake;
            CamX = baseX; CamY = baseY;
        }

        public void SnapCamera()
        {
            baseX = Math.Clamp(Player.X + 2f, 3f, MathF.Max(3f, levelEnd - 6f));
            baseY = Math.Clamp(Player.Y + 2f, 2.5f, 6f);
            CamX = baseX; CamY = baseY;
        }

        // ======================================================================= drawing

        public void Draw()
        {
            float cx = baseX + shakeX, cy = baseY + shakeY;

            // parallax background layers
            foreach (var l in layers)
            {
                Gfx.CamX = cx * (1f - l.F);
                Gfx.CamY = 2.5f + (cy - 2.5f) * (1f - l.F);
                float k = l.PulseDepth > 0f ? 1f - l.PulseDepth * 0.5f * (1f + MathF.Sin(Time * l.PulseSpeed + l.PulsePhase)) : 1f;
                foreach (var p in l.Prims)
                {
                    Color c = k < 1f ? Gfx.WithA(p.C, p.C.A / 255f * k) : p.C;
                    if (p.Kind == 0) Gfx.Rect(p.X, p.Y, p.W, p.H, c, p.Rot);
                    else if (p.Kind == 1) Gfx.Triangle(p.X, p.Y, p.W, p.H, c, p.Flip, p.Rot);
                    else Gfx.Disc(p.X, p.Y, p.W, p.H, c);
                }
            }

            Gfx.CamX = cx; Gfx.CamY = cy;
            DrawPit();
            DrawGround();
            DrawLedges();
            DrawSpikes();
            foreach (var s in stains) Gfx.Disc(s.X, s.Y, s.W, s.H, s.C);
            DrawCeiling();
            foreach (var ic in icicles) DrawIcicle(ic);
            DrawGoal();
            if (!Player.Dead) Player.Draw();
            foreach (var f in flakes) f.Draw(Time);
            foreach (var s in snow) Gfx.Disc(s.X, s.Y, s.Size, s.Size, new Color(1f, 1f, 1f, s.Alpha));
            foreach (var p in parts)
            {
                Color c = p.Life > 0f ? Gfx.WithA(p.C, p.C.A / 255f * (1f - p.Age / p.Life)) : p.C;
                Gfx.Disc(p.X, p.Y, p.Size, p.Size, c);
            }
        }

        void DrawPit()
        {
            float x0 = -10f, x1 = levelEnd + 10f, mid = (x0 + x1) / 2f, len = x1 - x0;
            Gfx.Rect(mid, PitFloorTop - 6f, len, 12f, Gfx.Lerp(Def.GroundColor, Color.Black, 0.65f));
            foreach (var s in pitBack) Gfx.Triangle(s.X, s.Y, s.W, s.H, s.C);
            foreach (var s in pitFront) Gfx.Triangle(s.X, s.Y, s.W, s.H, s.C);
            // darkness that thickens toward the bottom, so the pit reads as deep
            for (int i = 0; i < 8; i++)
            {
                float a = MathHelper.Lerp(0.8f, 0f, i / 7f);
                Gfx.Rect(mid, PitFloorTop + 0.2f + i * 0.45f, len, 0.5f, new Color(0.01f, 0.02f, 0.05f, a));
            }
        }

        void DrawGround()
        {
            Color shade = Gfx.Lerp(Def.GroundColor, Color.Black, 0.4f);
            for (int i = 0; i < Ground.Count; i++)
            {
                var g = Ground[i];
                float w = g.X1 - g.X0, cx = g.X0 + w / 2f;
                Gfx.Rect(cx, g.Top - 7f, w, 14f, Def.GroundColor);
                Gfx.Rect(cx, g.Top - 8.5f, w, 11f, shade);
                Gfx.Rect(cx, g.Top - 0.175f, w + 0.2f, 0.35f, Def.SnowColor);
                foreach (var b in bumps[i]) Gfx.Disc(cx + b.X, g.Top - 0.4f, b.Y, b.Y, Def.SnowColor);
            }
        }

        void DrawLedges()
        {
            Color slab = Gfx.Lerp(Def.GroundColor, Def.SnowColor, 0.35f);
            for (int i = 0; i < Ledges.Count; i++)
            {
                var l = Ledges[i];
                float w = l.X1 - l.X0, cx = l.X0 + w / 2f;
                Gfx.Rect(cx, l.Top - 0.15f, w, 0.3f, slab);
                Gfx.Rect(cx, l.Top - 0.06f, w + 0.1f, 0.14f, Def.SnowColor);
                foreach (var d in drips[i]) Gfx.Triangle(cx + d.X, l.Top - 0.3f - d.Y / 2f, 0.17f, d.Y, Def.IceColor, true);
            }
        }

        void DrawSpikes()
        {
            Color shine = new Color(1f, 1f, 1f, 0.6f);
            foreach (var s in spikes)
            {
                Gfx.Triangle(s.X, s.Y + 0.5f, 0.5f, 1f, Def.IceColor);
                Gfx.Triangle(s.X, s.Y + 0.45f, 0.125f, 0.8f, shine);
            }
        }

        void DrawCeiling()
        {
            float x0 = -12f, x1 = levelEnd + 12f, mid = (x0 + x1) / 2f, len = x1 - x0;
            Gfx.Rect(mid, Def.CeilingY + 0.5f, len, 1f, Def.CeilingColor);
            Gfx.Rect(mid, Def.CeilingY + 0.95f, len, 0.2f, Gfx.Lerp(Def.CeilingColor, Color.Black, 0.35f));
            foreach (var t in teeth) Gfx.Triangle(t.X, Def.CeilingY - t.Y / 2f + 0.02f, 0.45f, t.Y, Def.CeilingColor, true);
        }

        void DrawIcicle(Icicle ic)
        {
            Color c = Def.IceColor;
            if (ic.St == 1) c = Gfx.Lerp(c, new Color(1f, 0.6f, 0.55f), MathHelper.Clamp(MathF.Abs(((ic.T * 6f) % 2f) - 1f), 0f, 1f));
            Gfx.Triangle(ic.X + ic.OffX, ic.Cy, 0.55f, ic.Len, c, true);
        }

        void DrawGoal()
        {
            float gx = Def.GoalX, gy = Def.GroundY(gx);
            Gfx.Disc(gx + 0.3f, gy + 2f, 3f, 3f, new Color(1f, 0.9f, 0.5f, 0.2f));
            Gfx.Rect(gx, gy + 1.6f, 0.09f, 3.2f, new Color(0.85f, 0.85f, 0.9f));
            Gfx.Rect(gx + 0.45f, gy + 2.85f, 0.9f, 0.6f, new Color(1f, 0.78f, 0.2f));
        }
    }
}
