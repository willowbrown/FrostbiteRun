using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace FrostbiteRun
{
    public struct RectF
    {
        public float X0, X1, Top, Bottom;
        public RectF(float x0, float x1, float top, float bottom) { X0 = x0; X1 = x1; Top = top; Bottom = bottom; }
    }

    /// <summary>Tiny physics-free particle. Sticky ones (blood) turn into permanent stains when they hit a solid.</summary>
    public class Particle
    {
        public float X, Y, Vx, Vy, Size, Life, Age;
        public bool Sticky;
        public Color C;
    }

    public class Stain
    {
        public float X, Y, W, H;
        public Color C;
    }

    /// <summary>Ceiling icicle: shakes when you approach, slides to where you are heading, then drops. Deadly if it hits you.</summary>
    public class Icicle
    {
        public float X, HomeX, Len, Cy, OffX, Vy, T, TriggerDist;
        public int St;           // 0 wait, 1 shake, 2 fall
        public bool Gone;

        public Icicle(float x, float ceilingY, float len)
        {
            X = HomeX = x; Len = len;
            Cy = ceilingY - len / 2f + 0.05f;
            TriggerDist = Level.R(3.0f, 4.2f) + 1.6f * Director.Effective;   // smarter: drops from further out
        }

        public void Update(float dt, Level lv)
        {
            var p = lv.Player;
            if (St == 0)
            {
                if (!p.Dead)
                {
                    float dx = X - p.X;
                    if (dx < 10f && dx > -3f) { St = 1; T = 0f; Sfx.Crack(X, lv.CamX); }
                }
            }
            else if (St == 1)
            {
                T += dt;
                OffX = MathF.Sin(T * 50f) * MathF.Min(0.06f, 0.01f + T * 0.05f);
                float h = Director.Effective;
                // aim: it leads the player, so it falls where you will be, not where you are
                // smart icicle: it creeps along the ceiling toward where you will land, then drops on that spot
                float smart = 0.5f + 0.5f * h;
                float target = p.X + p.Vx * 0.55f * (0.35f + 0.65f * h);   // calm: aims short and sloppy, hot: leads you exactly
                float step = (4f + 5f * smart) * dt;
                X = Math.Clamp(X + Math.Clamp(target - X, -step, step), HomeX - 3f, HomeX + 3f);
                bool aligned = MathF.Abs(target - X) < 0.35f;
                bool passed = p.X > HomeX + 1.0f;
                if (T > 0.4f - 0.18f * h && ((aligned && X - p.X < TriggerDist) || passed || T > 2.5f)) { St = 2; Vy = -3f - 5f * h; OffX = 0f; Sfx.Crack(X, lv.CamX); }
            }
            else
            {
                Vy = MathF.Max(Vy - 22f * dt, -20f);
                Cy += Vy * dt;
                if (Cy < -12f) { Gone = true; return; }

                // narrow box around the tapering icicle
                float hx = X, hy = Cy - 0.07f * Len, hw = 0.30f, hh = 0.85f * Len;
                if (!p.Dead && p.OverlapsBox(hx, hy, hw, hh))
                {
                    lv.Shatter(X, Cy - Len / 2f);
                    lv.Kill("Skewered by a falling icicle");
                    Gone = true;
                }
                else if (lv.BoxSolid(hx, hy, hw, hh))
                {
                    lv.Shatter(X, Cy - Len / 2f);
                    Gone = true;
                }
            }
        }
    }

    /// <summary>Glowing, pulsing snowflake that blows up on contact with the player.</summary>
    public class Flake
    {
        public float X, Y, Speed, Phase, Spin;
        public bool Gone;
        public const float Radius = 0.28f;

        public Flake(float x, float y)
        {
            X = x; Y = y;
            Speed = Level.R(1.0f, 1.6f) * (1f + 0.6f * Director.Effective);
            Phase = Level.R(0f, 6.28f);
        }

        public void Update(float dt, Level lv)
        {
            Y -= Speed * dt;
            X += (MathF.Sin(lv.Time * 1.3f + Phase) * 0.5f + lv.Def.Wind) * dt;
            Spin += 90f * dt;

            var p = lv.Player;
            if (!p.Dead)
            {
                float nx = Math.Clamp(X, p.Left, p.Right), ny = Math.Clamp(Y, p.Bottom, p.Top);
                float dx = X - nx, dy = Y - ny;
                if (dx * dx + dy * dy < Radius * Radius)
                {
                    lv.Explosion(X, Y, true);
                    lv.Kill("Blown up by an exploding snowflake");
                    Gone = true;
                    return;
                }
            }
            if (lv.PointSolid(X, Y - Radius))
            {
                lv.Explosion(X, Y, false);   // harmless pop on the ground
                Gone = true;
                return;
            }
            if (Y < -9f || X < lv.CamX - 15f) Gone = true;
        }

        public void Draw(float time)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(time * 8f + Phase);
            Gfx.Disc(X, Y, 1.6f, 1.6f, new Color(1f, 0.45f + 0.2f * pulse, 0.1f, 0.14f + 0.2f * pulse));
            for (int i = 0; i < 3; i++)
                Gfx.Rect(X, Y, 0.75f, 0.07f, Color.White, MathHelper.ToRadians(Spin + i * 60f));
            Gfx.Disc(X, Y, 0.28f, 0.28f, Color.Lerp(new Color(1f, 0.7f, 0.2f), new Color(1f, 0.25f, 0.1f), pulse));
        }
    }

    /// <summary>Decorative, harmless snow drifting around the camera.</summary>
    public class SnowDot
    {
        public float X, Y, Speed, Phase, Size, Alpha;
    }
}
