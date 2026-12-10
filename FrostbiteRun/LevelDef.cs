using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace FrostbiteRun
{
    public enum Theme { Forest, Cavern, Blizzard, Aurora }

    public struct Seg
    {
        public float X, W, Y;   // left edge, width, top surface height
        public Seg(float x, float w, float y) { X = x; W = w; Y = y; }
    }

    public struct SpikeGroup
    {
        public float X, Y; public int N;   // x of first spike, surface height, how many in a row
        public SpikeGroup(float x, float y, int n) { X = x; Y = y; N = n; }
    }

    /// <summary>
    /// One level's layout and colours, in world units (the view is about 22 x 12.4 units).
    /// The 12 levels are produced by LevelGen (see that file for the difficulty ramp).
    /// </summary>
    public class LevelDef
    {
        public const int Count = 12;

        public string Name, Hint;
        public Theme Theme;
        public Color SkyTop, SkyBottom, FarColor, NearColor, GroundColor, SnowColor, CeilingColor, IceColor;
        public float CeilingY = 7.6f, GoalX, Wind, DeadlyEvery = 3f;
        public int SnowCount = 80;

        public List<Seg> Ground = new List<Seg>();       // solid ground columns (gaps between them are icicle pits)
        public List<Seg> Ledges = new List<Seg>();       // thin floating platforms you can jump up through
        public List<SpikeGroup> Spikes = new List<SpikeGroup>();
        public List<float> Icicles = new List<float>();  // x positions of ceiling icicles

        public void G(float x, float w, float y) { Ground.Add(new Seg(x, w, y)); }
        public void L(float x, float y, float w) { Ledges.Add(new Seg(x, w, y)); }
        public void Sp(float x, float y, int n) { Spikes.Add(new SpikeGroup(x, y, n)); }

        public float LevelEnd { get { var g = Ground[Ground.Count - 1]; return g.X + g.W; } }

        public float GroundY(float x)
        {
            foreach (var g in Ground) if (x >= g.X && x <= g.X + g.W) return g.Y;
            return 0f;
        }

        static LevelDef[] cache;

        /// <summary>Level 0..11. Generated once and cached.</summary>
        public static LevelDef Get(int index)
        {
            if (cache == null) cache = new LevelDef[Count];
            if (cache[index] == null) cache[index] = LevelGen.Make(index);
            return cache[index];
        }
    }
}
