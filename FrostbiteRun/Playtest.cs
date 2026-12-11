using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;

namespace FrostbiteRun
{
    /// <summary>
    /// Headless playtest: a bot plays the REAL Level (ceiling icicles, exploding snowflakes and all) many times and
    /// reports how often it clears each level. The bot follows a route proven by LevelVerifier and sidesteps
    /// falling icicles and snowflakes while it is on the ground. It cannot dodge in mid-air, so the clear rate
    /// is a rough lower bound for a good human, not an exact figure. Run: FrostbiteRun.exe --play report.txt
    /// </summary>
    public static class Playtest
    {
        public sealed class Step { public int To; public float X; public int Dir, Ja, Hold, Da; }

        public sealed class Plan
        {
            public List<RectF> Plats; public int GroundCount;
            public Step[] Next;    // best first step from each platform toward the goal (null = none)
        }

        static Plan MakePlan(LevelDef def)
        {
            var edges = LevelVerifier.Edges(def, out var plats, out int groundCount);
            int P = plats.Count, goal = groundCount - 1;
            var dist = new int[P]; for (int i = 0; i < P; i++) dist[i] = int.MaxValue;
            dist[goal] = 0;
            for (bool changed = true; changed;)
            {
                changed = false;
                foreach (var kv in edges)
                {
                    int a = kv.Key.Item1, b = kv.Key.Item2;
                    if (dist[b] != int.MaxValue && dist[b] + 1 < dist[a]) { dist[a] = dist[b] + 1; changed = true; }
                }
            }
            var next = new Step[P];
            foreach (var kv in edges)
            {
                int a = kv.Key.Item1, b = kv.Key.Item2;
                if (dist[b] == int.MaxValue || dist[b] + 1 != dist[a]) continue;
                if (next[a] != null) continue;
                var s = kv.Value; s.To = b; next[a] = s;
            }
            return new Plan { Plats = plats, GroundCount = groundCount, Next = next };
        }

        public struct Outcome { public bool Cleared; public string Cause; public float Time; }

        public static Outcome PlayOnce(int levelIndex, Plan plan, float heat)
        {
            Director.Enabled = true; Director.Heat = heat; Director.StartLevel(levelIndex);
            var lv = new Level(levelIndex);
            var p = lv.Player;
            const float dt = 1f / 60f;
            int macroFrame = -1; Step macro = null; bool air = false;
            int goalPlat = plan.GroundCount - 1;

            for (int frame = 0; frame < 60 * 150; frame++)
            {
                float move = 0f; bool jp = false, jh = false;

                if (macro != null)
                {
                    int f = macroFrame++;
                    jp = f == macro.Ja || f == macro.Da;
                    jh = (macro.Ja >= 0 && f >= macro.Ja && f < macro.Ja + macro.Hold) || (macro.Da >= 0 && f >= macro.Da && f < macro.Da + macro.Hold);
                    move = macro.Dir;
                    if (!p.OnGround) air = true;
                    else if (air && f > 0) macro = null;
                    if (f > 260) macro = null;
                }
                else if (p.OnGround)
                {
                    int cur = -1;
                    for (int i = 0; i < plan.Plats.Count; i++)
                    {
                        var r = plan.Plats[i];
                        if (MathF.Abs(p.Bottom - r.Top) < 0.03f && p.X >= r.X0 - 0.05f && p.X <= r.X1 + 0.05f) { cur = i; break; }
                    }
                    if (cur == goalPlat) move = 1f;
                    else if (cur >= 0 && plan.Next[cur] != null)
                    {
                        var s = plan.Next[cur];
                        float dx = s.X - p.X;
                        if (MathF.Abs(dx) <= 0.1f && IcicleNear(lv, p)) move = 0f;       // wait for icicles to land before committing to a jump
                        else if (MathF.Abs(dx) <= 0.1f) { p.X = s.X; macro = s; macroFrame = 1; air = false; move = s.Dir; jp = jh = s.Ja == 0; }
                        else move = dx > 0 ? 1f : -1f;
                    }
                    // sidestep hazards that are about to hit us (only while walking, never off the platform)
                    float dodge = Dodge(lv, p, out bool hold);
                    if (hold && dodge == 0f && macro == null) move = 0f;
                    if (dodge != 0f && macro == null)
                    {
                        float nx = p.X + dodge * 0.5f;
                        var r = cur >= 0 ? plan.Plats[cur] : default(RectF);
                        if (cur < 0 || (nx > r.X0 + 0.35f && nx < r.X1 - 0.35f)) move = dodge;
                    }
                }

                lv.Update(dt, move, jp, jh);
                if (lv.Completed) return new Outcome { Cleared = true, Cause = "", Time = lv.Time };
                if (p.Dead) { string ex = macro != null ? " step{to=" + macro.To + " x=" + macro.X.ToString("0.00") + " dir=" + macro.Dir + " ja=" + macro.Ja + " hold=" + macro.Hold + " da=" + macro.Da + " f=" + macroFrame + "}" : " nomacro"; if (Environment.GetEnvironmentVariable("FR_DEBUG") != null) foreach (var ic in lv.IcicleList) if (MathF.Abs(ic.X - p.X) < 3f) ex += " [ic st" + ic.St + " dx" + (ic.X - p.X).ToString("0.00") + " tip" + (ic.Cy - ic.Len / 2f - p.Bottom).ToString("0.0") + " macro=" + (macro != null) + " onG=" + p.OnGround + "]"; return new Outcome { Cleared = false, Cause = lv.DeathReason + " x=" + p.X.ToString("0.0") + ex, Time = lv.Time }; }
            }
            return new Outcome { Cleared = false, Cause = "Stuck / timed out", Time = lv.Time };
        }

        static bool IcicleNear(Level lv, Player p)
        {
            foreach (var ic in lv.IcicleList)
                if (((ic.St == 1 && MathF.Abs(ic.X - p.X) < 9f) || (ic.St == 2 && MathF.Abs(ic.X - p.X) < 4.5f)) && ic.Cy - ic.Len / 2f > p.Bottom) return true;
            return false;
        }

        static float Dodge(Level lv, Player p, out bool hold)
        {
            hold = false;
            foreach (var ic in lv.IcicleList)
            {
                if (ic.St != 2) continue;
                float dx = ic.X - p.X, tip = ic.Cy - ic.Len / 2f;
                if (tip < p.Bottom - 0.2f || tip > p.Top + 6f) continue;      // already below us, or still far up
                if (MathF.Abs(dx) < 0.9f) return dx > 0f ? -1f : 1f;       // too close: step away
                if (MathF.Abs(dx) < 2.6f) hold = true;                      // close: wait for it to land
            }
            foreach (var f in lv.FlakeList)
            {
                float dx = f.X - p.X;
                if (MathF.Abs(dx) < 1.4f && f.Y > p.Y - 0.5f && f.Y < p.Y + 3.5f) return dx > 0f ? -1f : 1f;
            }
            return 0f;
        }

        public static string Run(int trials)
        {
            if (Environment.GetEnvironmentVariable("FR_NOHAZ") != null) for (int q = 0; q < LevelDef.Count; q++) { LevelDef.Get(q).Icicles.Clear(); LevelDef.Get(q).DeadlyEvery = 1e9f; }
            var sb = new StringBuilder();
            sb.AppendLine("Bot playtest on the real game (" + trials + " runs per cell). Clear rate of a ground-only dodging bot; humans can also dodge in the air.");
            sb.AppendLine();
            for (int i = 0; i < LevelDef.Count; i++)
            {
                var def = LevelDef.Get(i);
                var plan = MakePlan(def);
                sb.Append(def.Name.PadRight(24));
                if (Environment.GetEnvironmentVariable("FR_DEBUG") != null) { for (int k = 0; k < 4; k++) sb.AppendLine("  dbg: " + PlayOnce(i, plan, 0.2f).Cause); }
                var causes = new Dictionary<string, int>();
                foreach (float heat in new[] { 0.2f, 1.0f })
                {
                    int ok = 0;
                    for (int t = 0; t < trials; t++)
                    {
                        var o = PlayOnce(i, plan, heat);
                        if (o.Cleared) ok++;
                        else { var c = o.Cause.Contains("icicle") && o.Cause.Contains("falling") ? "falling icicle" : o.Cause.Contains("snowflake") ? "snowflake" : o.Cause.Contains("Stuck") ? "stuck" : "fell/spike"; causes[c] = causes.GetValueOrDefault(c) + 1; }
                    }
                    sb.Append((heat < 0.5f ? "  heat 0.2: " : "  heat 1.0: ") + (100 * ok / trials).ToString().PadLeft(3) + "%");
                }
                sb.AppendLine("   losses: " + string.Join(", ", causes.OrderByDescending(k => k.Value).Select(k => k.Key + " " + k.Value)));
            }
            return sb.ToString();
        }
    }
}
