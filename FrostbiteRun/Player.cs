using System;
using Microsoft.Xna.Framework;

namespace FrostbiteRun
{
    /// <summary>Run, jump, double jump, coyote time, variable jump height. Custom AABB physics at a fixed 60 Hz.</summary>
    public class Player
    {
        public const float W = 0.6f, H = 0.95f;
        const float MoveSpeed = 6f, JumpVel = 12f, Gravity = 34.335f, MaxFall = 18f;

        public float X, Y, Vx, Vy;      // X, Y = centre of the player's box
        public bool Dead;
        public int Face = 1;

        bool onGround;
        public bool OnGround { get { return onGround; } }
        public bool Landed;           // true for the one step in which the player touched down
        public float ImpactSpeed;
        float coyote;
        int jumps;

        public float Left { get { return X - W / 2f; } }
        public float Right { get { return X + W / 2f; } }
        public float Bottom { get { return Y - H / 2f; } }
        public float Top { get { return Y + H / 2f; } }

        public bool OverlapsBox(float cx, float cy, float w, float h)
        {
            return Left < cx + w / 2f && Right > cx - w / 2f && Bottom < cy + h / 2f && Top > cy - h / 2f;
        }

        bool Overlaps(RectF g)
        {
            return Left < g.X1 && Right > g.X0 && Bottom < g.Top - 0.001f && Top > g.Bottom;
        }

        /// <summary>Stand the player on a surface (used by the level checker).</summary>
        public void Place(float x, float topY)
        {
            X = x; Y = topY + H / 2f; Vx = Vy = 0f;
            onGround = true; coyote = 0.1f; jumps = 0; Dead = false; Landed = false;
        }

        public void Update(float dt, IWorld lv, float move, bool jumpPressed, bool jumpHeld)
        {
            bool grounded = onGround && Vy <= 0.1f;
            if (grounded) { coyote = 0.1f; jumps = 0; }
            else
            {
                coyote -= dt;
                if (coyote <= 0f && jumps == 0) jumps = 1;   // walked off a ledge: only the air jump is left
            }

            Vx = move * MoveSpeed;
            if (move > 0.1f) Face = 1; else if (move < -0.1f) Face = -1;

            if (jumpPressed)
            {
                if (coyote > 0f) { Vy = JumpVel; jumps = 1; coyote = 0f; lv.Puff(X, Bottom); Sfx.Jump(); }
                else if (jumps < 2) { Vy = JumpVel * 0.95f; jumps = 2; lv.Puff(X, Bottom); Sfx.DoubleJump(); }   // double jump
            }
            if (!jumpHeld && Vy > 4f) Vy *= 0.9f;      // release early = shorter hop

            Vy = MathF.Max(Vy - Gravity * dt, -MaxFall);

            // ---- horizontal
            X += Vx * dt;
            X = Math.Clamp(X, -5.6f + W / 2f, lv.LevelEnd - W / 2f);
            foreach (var g in lv.Ground)
            {
                if (!Overlaps(g)) continue;
                if (Vx > 0f) X = g.X0 - W / 2f;
                else if (Vx < 0f) X = g.X1 + W / 2f;
            }

            // ---- vertical
            float prevBottom = Bottom;
            bool wasOnGround = onGround;
            float vyBefore = Vy;
            Y += Vy * dt;
            onGround = false;
            foreach (var g in lv.Ground)
            {
                if (!Overlaps(g)) continue;
                if (Vy <= 0f && prevBottom >= g.Top - 0.05f) { Y = g.Top + H / 2f; Vy = 0f; onGround = true; }
                else if (Vy > 0f) { Y = g.Bottom - H / 2f; Vy = 0f; }
            }
            foreach (var l in lv.Ledges)   // one-way: land from above, pass through from below and the sides
            {
                if (Vy <= 0f && prevBottom >= l.Top - 0.02f && Bottom <= l.Top && Right > l.X0 && Left < l.X1)
                { Y = l.Top + H / 2f; Vy = 0f; onGround = true; }
            }

            Landed = onGround && !wasOnGround && vyBefore < -3f;   // for the landing sound
            ImpactSpeed = -vyBefore;
        }

        public Player Clone() { return (Player)MemberwiseClone(); }

        public void Draw()
        {
            float f = Face;
            Color legs = new Color(0.11f, 0.18f, 0.33f), scarf = new Color(1f, 0.82f, 0.29f);
            Gfx.Rect(X - 0.13f * f, Y - 0.35f, 0.2f, 0.25f, legs);
            Gfx.Rect(X + 0.13f * f, Y - 0.35f, 0.2f, 0.25f, legs);
            Gfx.Rect(X, Y - 0.05f, 0.6f, 0.45f, new Color(0.85f, 0.23f, 0.23f));
            Gfx.Rect(X, Y + 0.2f, 0.62f, 0.12f, scarf);
            Gfx.Rect(X - 0.36f * f, Y + 0.1f, 0.14f, 0.3f, scarf);
            Gfx.Rect(X, Y + 0.3f, 0.46f, 0.22f, new Color(0.95f, 0.79f, 0.63f));
            Gfx.Rect(X + 0.12f * f, Y + 0.31f, 0.06f, 0.08f, Color.Black);
            Gfx.Rect(X, Y + 0.43f, 0.52f, 0.13f, new Color(0.17f, 0.23f, 0.42f));
            Gfx.Disc(X, Y + 0.52f, 0.15f, 0.15f, Color.White);
        }
    }
}
