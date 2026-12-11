using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;

namespace FrostbiteRun
{
    public class VerifyResult
    {
        public bool Solvable;           // the goal platform can be reached
        public int Margin;              // how forgiving the tightest crossing is (number of working jump variants)
        public int Reached, Total;      // platforms reached / platforms in the level
    }

    /// <summary>
    /// A bot that proves a level can be beaten. Starting from the spawn it explores, with the real player
    /// physics, every "run, jump, double-jump" combination from every spot on every platform, honouring the
    /// spike-tip and pit rules, and checks the goal platform can be reached. (Ceiling icicles and snowflakes
    /// are timing hazards and are not part of the check.)
    /// </summary>
    public static class LevelVerifier
    {
        sealed class World : IWorld
        {
            public List<RectF> Ground { get; } = new List<RectF>();
            public List<RectF> Ledges { get; } = new List<RectF>();
            public float LevelEnd { get; set; }
            public void Puff(float x, float y) { }
        }

        static readonly int[] Dirs = { 1, -1 };
        static readonly int[] DoubleAt = { -1, 6, 11, 17, 24, 32 };    // frame of the second jump (-1 = none)
        static readonly int[] JumpAt = { -1, 0 };                       // -1 = just walk off the edge
        static readonly int[] Hold = { 99, 7 };                          // jump held fully / tapped

        public static VerifyResult Verify(LevelDef def, bool singleOnly)
        {
            var w = new World { LevelEnd = def.LevelEnd };
            foreach (var g in def.Ground) w.Ground.Add(new RectF(g.X, g.X + g.W, g.Y, g.Y - 14f));
            foreach (var l in def.Ledges) w.Ledges.Add(new RectF(l.X, l.X + l.W, l.Y, l.Y - 0.3f));

            var spikes = new List<Vector2>();
            foreach (var s in def.Spikes) for (int i = 0; i < s.N; i++) spikes.Add(new Vector2(s.X + i * 0.55f, s.Y));

            var plats = new List<RectF>();
            plats.AddRange(w.Ground);
            plats.AddRange(w.Ledges);
            int P = plats.Count, groundCount = w.Ground.Count, goal = groundCount - 1;

            var visited = new bool[P];
            var best = new int[P, P];
            var queue = new Queue<int>();
            visited[0] = true; queue.Enqueue(0);

            var player = new Player();
            while (queue.Count > 0)
            {
                int a = queue.Dequeue();
                var r = plats[a];
                for (float x = r.X0 + 0.3f; x <= r.X1 - 0.3f + 0.001f; x += 0.4f)
                    foreach (int dir in Dirs)
                        foreach (int ja in JumpAt)
                            foreach (int hold in Hold)
                                foreach (int da in DoubleAt)
                                {
                                    if (singleOnly && da >= 0) continue;
                                    if (ja < 0 && da < 0 && hold != 99) continue;      // a pure walk has just one variant
                                    int b = Simulate(player, w, plats, spikes, x, r.Top, dir, ja, hold, da);
                                    if (b < 0 || b == a) continue;
                                    best[a, b]++;
                                    if (!visited[b]) { visited[b] = true; queue.Enqueue(b); }
                                }
            }

            var res = new VerifyResult { Total = P, Solvable = visited[goal] };
            foreach (bool v in visited) if (v) res.Reached++;

            // margin = for the tightest ground crossing, how many different jump variants make it
            int margin = int.MaxValue;
            for (int b = 1; b < groundCount; b++)
            {
                if (!visited[b]) continue;
                int top = 0;
                for (int a = 0; a < P; a++) top = Math.Max(top, best[a, b]);
                margin = Math.Min(margin, top);
            }
            res.Margin = margin == int.MaxValue ? 0 : margin;
            return res;
        }


        /// <summary>For the playtest bot: one representative working jump macro for every platform-to-platform crossing.</summary>
        public static Dictionary<(int, int), Playtest.Step> Edges(LevelDef def, out List<RectF> platsOut, out int groundCountOut)
        {
            var w = new World { LevelEnd = def.LevelEnd };
            foreach (var g in def.Ground) w.Ground.Add(new RectF(g.X, g.X + g.W, g.Y, g.Y - 14f));
            foreach (var l in def.Ledges) w.Ledges.Add(new RectF(l.X, l.X + l.W, l.Y, l.Y - 0.3f));
            var spikes = new List<Vector2>();
            foreach (var s in def.Spikes) for (int i = 0; i < s.N; i++) spikes.Add(new Vector2(s.X + i * 0.55f, s.Y));
            var plats = new List<RectF>(); plats.AddRange(w.Ground); plats.AddRange(w.Ledges);
            platsOut = plats; groundCountOut = w.Ground.Count;

            var found = new Dictionary<(int, int), List<Playtest.Step>>();
            var player = new Player();
            for (int a = 0; a < plats.Count; a++)
            {
                var r = plats[a];
                for (float x = r.X0 + 0.3f; x <= r.X1 - 0.3f + 0.001f; x += 0.4f)
                    foreach (int dir in Dirs) foreach (int ja in JumpAt) foreach (int hold in Hold) foreach (int da in DoubleAt)
                    {
                        if (ja < 0 && da < 0 && hold != 99) continue;
                        int b = Simulate(player, w, plats, spikes, x, r.Top, dir, ja, hold, da);
                        if (b < 0 || b == a) continue;
                        if (!found.TryGetValue((a, b), out var list)) found[(a, b)] = list = new List<Playtest.Step>();
                        list.Add(new Playtest.Step { X = x, Dir = dir, Ja = ja, Hold = hold, Da = da, To = b });
                    }
            }
            // per crossing choose the jump style that works from the most spots, started from the middle of those spots
            var result = new Dictionary<(int, int), Playtest.Step>();
            foreach (var kv in found)
            {
                var best = kv.Value.GroupBy(s => (s.Dir, s.Ja, s.Hold, s.Da)).OrderByDescending(g => g.Count()).First()
                                   .OrderBy(s => s.X).ToList();
                result[kv.Key] = best[best.Count / 2];
            }
            return result;
        }
        /// <summary>Plays one macro (hold a direction, jump / double-jump at fixed frames). Returns the platform landed on, or -1.</summary>
        static int Simulate(Player p, World w, List<RectF> plats, List<Vector2> spikes, float x, float top, int dir, int jumpAt, int hold, int doubleAt)
        {
            p.Place(x, top);
            const float dt = 1f / 60f;
            bool air = false;
            for (int f = 0; f < 260; f++)
            {
                bool jp = f == jumpAt || f == doubleAt;
                bool jh = (jumpAt >= 0 && f >= jumpAt && f < jumpAt + hold) || (doubleAt >= 0 && f >= doubleAt && f < doubleAt + hold);
                p.Update(dt, w, dir, jp, jh);

                if (p.Bottom < Rules.PitKillY) return -1;
                foreach (var s in spikes)
                {
                    if (MathF.Abs(s.X - p.X) > 1f) continue;
                    if (Rules.TipHit(p, s.X, s.Y)) return -1;
                }

                if (!p.OnGround) { air = true; continue; }
                if (!air) continue;

                for (int i = 0; i < plats.Count; i++)   // landed: which surface?
                {
                    var r = plats[i];
                    if (MathF.Abs(p.Bottom - r.Top) < 0.03f && p.X >= r.X0 - 0.05f && p.X <= r.X1 + 0.05f) return i;
                }
                return -1;
            }
            return -1;
        }

        public static string Describe(LevelDef d, VerifyResult any, VerifyResult single)
        {
            var sb = new StringBuilder();
            float gapSum = 0f, gapMax = 0f; int gaps = 0, spikeCount = 0;
            for (int i = 1; i < d.Ground.Count; i++)
            {
                float gap = d.Ground[i].X - (d.Ground[i - 1].X + d.Ground[i - 1].W);
                gapSum += gap; gapMax = MathF.Max(gapMax, gap); gaps++;
            }
            foreach (var s in d.Spikes) spikeCount += s.N;
            float avgW = 0f; foreach (var g in d.Ground) avgW += g.W; avgW /= d.Ground.Count;
            sb.Append(d.Name.PadRight(22));
            sb.Append(" len " + d.LevelEnd.ToString("0").PadLeft(3));
            sb.Append("  plat " + d.Ground.Count.ToString().PadLeft(2));
            sb.Append("  avgW " + avgW.ToString("0.0"));
            sb.Append("  gap avg/max " + (gapSum / gaps).ToString("0.0") + "/" + gapMax.ToString("0.0"));
            sb.Append("  spikes " + spikeCount.ToString().PadLeft(2));
            sb.Append("  ledges " + d.Ledges.Count.ToString().PadLeft(2));
            sb.Append("  icicles " + d.Icicles.Count.ToString().PadLeft(2));
            sb.Append("  flake/" + d.DeadlyEvery.ToString("0.0") + "s");
            sb.Append("  solvable " + (any.Solvable ? "yes" : "NO"));
            sb.Append("  margin " + any.Margin.ToString().PadLeft(3));
            sb.Append("  single-jump-only " + (single.Solvable ? "yes" : "no"));
            return sb.ToString();
        }
    }
}
