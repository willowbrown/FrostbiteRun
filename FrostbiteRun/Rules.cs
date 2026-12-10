using System.Collections.Generic;

namespace FrostbiteRun
{
    /// <summary>What the player physics needs from a level. Implemented by Level and by the headless level checker.</summary>
    public interface IWorld
    {
        List<RectF> Ground { get; }
        List<RectF> Ledges { get; }
        float LevelEnd { get; }
        void Puff(float x, float y);
    }

    /// <summary>Shared hazard rules, so the game and the level checker always agree.</summary>
    public static class Rules
    {
        public const float PitKillY = -2.6f;     // touching the pit's icicle tips (below this height) kills

        /// <summary>Floor icicles are not solid. Only landing exactly on a TIP kills.</summary>
        public static bool TipHit(Player p, float spikeX, float spikeBaseY)
        {
            if (p.Vy >= -0.5f) return false;                          // must be falling
            float tipCy = spikeBaseY + 0.8f;                          // 0.3 x 0.5 zone around the tip
            return p.OverlapsBox(spikeX, tipCy, 0.3f, 0.5f)
                && System.Math.Abs(p.X - spikeX) < 0.2f
                && p.Bottom > tipCy - 0.25f;
        }
    }
}
