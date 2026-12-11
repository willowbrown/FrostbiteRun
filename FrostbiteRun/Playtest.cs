using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;

namespace FrostbiteRun
{
    /// <summary>
    /// Headless playtest: a bot plays the REAL Level (ceiling icicles, exploding snowflakes and all) many times and
    /// reports how often it clears each level. The bot follows a route proven by LevelVerifier. It looks ahead with
    /// the real player physics: before a jump it checks the jump will not run into a falling icicle or a snowflake
    /// (and waits if it would), and in mid-air it re-plans its steering and double jump to dodge hazards and still
    /// land safely. Run: FrostbiteRun.exe --play report.txt [runs]
    /// </summary>
    public static class Playtest
    {
        /// <summary>A scripted move: hold m1 for n frames then m2; jump at ja (-1 none); double jump at da (-1 none).</summary>
        public sealed class Act { public int To; public float X; public int M1, N, M2, Ja, Hold, Da; }
        public sealed class Step { public int To; public float X; public int Dir, Ja, Hold, Da; }

        public sealed class Plan
        {
            public List<RectF> Plats; public int GroundCount;
            public Step[] Next;
            public int[] Dist;
        }

        sealed class SimWorld : IWorld
        {
            public List<RectF> Ground { get; set; }
            public List<RectF> Ledges { get; set; }
            public float LevelEnd { get; set; }
            public void Puff(float x, float y) { }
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
                if (dist[b] == int.MaxValue || dist[b] + 1 != dist[a] || next[a] != null) continue;
                var s = kv.Value; s.To = b; next[a] = s;
            }
            return new Plan { Plats = plats, GroundCount = groundCount, Next = next, Dist = dist };
        }

        // ---- hazard prediction (a snapshot of what is falling, stepped forward with the game's own rules) ----

        struct FallIc { public float X, Cy, Vy, Len; }
        struct FlakeS { public float X, Y, Speed, Phase; }

        sealed class Hazards
        {
            public List<FallIc> Ic = new List<FallIc>(); public List<FlakeS> Fl = new List<FlakeS>();
            public float Time, Wind;
            public static Hazards Of(Level lv)
            {
                var h = new Hazards { Time = lv.Time, Wind = lv.Def.Wind };
                foreach (var ic in lv.IcicleList) if (ic.St == 2) h.Ic.Add(new FallIc { X = ic.X, Cy = ic.Cy, Vy = ic.Vy, Len = ic.Len });
                foreach (var f in lv.FlakeList) h.Fl.Add(new FlakeS { X = f.X, Y = f.Y, Speed = f.Speed, Phase = f.Phase });
                return h;
            }
            public bool Any(float px) { foreach (var i in Ic) if (MathF.Abs(i.X - px) < 9f) return true; foreach (var f in Fl) if (MathF.Abs(f.X - px) < 9f) return true; return false; }
        }

        static bool HitAt(Player p, Hazards h, int k, float dt)
        {
            // state of hazards after k frames, closed form (icicle gravity 22, cap 20; flake straight fall and sway)
            foreach (var i in h.Ic)
            {
                float vy = i.Vy, cy = i.Cy;
                for (int s = 0; s < k; s++) { vy = MathF.Max(vy - 22f * dt, -20f); cy += vy * dt; }
                if (cy < -12f) continue;
                if (p.OverlapsBox(i.X, cy - 0.07f * i.Len, 0.30f + 0.1f, 0.85f * i.Len)) return true;
            }
            foreach (var f in h.Fl)
            {
                float fy = f.Y - f.Speed * dt * k;
                float fx = f.X + h.Wind * dt * k + 0.5f * MathF.Sin((h.Time + dt * k) * 1.3f + f.Phase) * dt * k;
                float nx = Math.Clamp(fx, p.Left, p.Right), ny = Math.Clamp(fy, p.Bottom, p.Top);
                float dx = fx - nx, dy = fy - ny, r = Flake.Radius + 0.12f;
                if (dx * dx + dy * dy < r * r) return true;
            }
            return false;
        }

        /// <summary>Simulate an action from player state p. Returns the platform landed on (-1 if none / died);
        /// hit = a predicted hazard collision on the way.</summary>
        static int Sim(Player start, SimWorld w, List<RectF> plats, List<Vector2> spikes, Hazards h, Act a, int f0, out bool hit, int maxF = 150)
        {
            var p = start.Clone();
            const float dt = 1f / 60f;
            hit = false; lastFell = false; bool air = !p.OnGround;
            for (int k = 0; k < maxF; k++)
            {
                int f = f0 + k;
                int move = f < a.N ? a.M1 : a.M2;
                bool jp = f == a.Ja || f == a.Da;
                bool jh = (a.Ja >= 0 && f >= a.Ja && f < a.Ja + a.Hold) || (a.Da >= 0 && f >= a.Da && f < a.Da + a.Hold);
                p.Update(dt, w, move, jp, jh);
                if (h != null && HitAt(p, h, k + 1, dt)) hit = true;
                if (p.Bottom < Rules.PitKillY) { lastFell = true; return -1; }
                foreach (var s in spikes) { if (MathF.Abs(s.X - p.X) > 1f) continue; if (Rules.TipHit(p, s.X, s.Y)) { lastFell = true; return -1; } }
                if (!p.OnGround) { air = true; continue; }
                if (!air) continue;
                for (int i = 0; i < plats.Count; i++)
                {
                    var r = plats[i];
                    if (MathF.Abs(p.Bottom - r.Top) < 0.03f && p.X >= r.X0 - 0.05f && p.X <= r.X1 + 0.05f) return i;
                }
                return -1;
            }
            return -1;
        }

        static bool lastFell;

        static Act ToAct(Step s) { return new Act { To = s.To, X = s.X, M1 = s.Dir, N = 0, M2 = s.Dir, Ja = s.Ja, Hold = s.Hold, Da = s.Da }; }

        // candidate mid-air steering: hold m1 for n frames then m2, with the double jump at da (or none)
        static readonly int[] Ms = { -1, 0, 1 };
        static readonly int[] Ns = { 0, 6, 14, 24 };
        static readonly int[] Das = { -1, 0, 5, 10, 16, 24 };

        public struct Outcome { public bool Cleared; public string Cause; public float Time; }

        public static Outcome PlayOnce(int levelIndex, Plan plan, float heat)
        {
            Director.Enabled = true; Director.Heat = heat; Director.StartLevel(levelIndex);
            var lv = new Level(levelIndex);
            var p = lv.Player;
            const float dt = 1f / 60f;
            var world = new SimWorld { Ground = lv.Ground, Ledges = lv.Ledges, LevelEnd = lv.LevelEnd };
            var spikes = new List<Vector2>();
            foreach (var s in lv.Def.Spikes) for (int i = 0; i < s.N; i++) spikes.Add(new Vector2(s.X + i * 0.55f, s.Y));
            int goalPlat = plan.GroundCount - 1;
            var trace = Environment.GetEnvironmentVariable("FR_TRACE") != null ? new List<string>() : null;
            Act act = null; int af = 0; bool air = false; int waited = 0;
            int commitLeft = 0; float commitMove = 0f;

            for (int frame = 0; frame < 60 * 150; frame++)
            {
                float move = 0f; bool jp = false, jh = false;
                Hazards hz = null;

                if (act != null)
                {
                    // mid-air (or mid-macro): check the plan against what is falling and re-steer if it would hit
                    if (!p.OnGround)
                    {
                        hz = Hazards.Of(lv);
                        if (hz.Any(p.X))
                        {
                            Sim(p, world, plan.Plats, spikes, hz, act, af, out bool hit0);
                            int landed0 = hit0 ? -2 : 0;
                            if (hit0 || landed0 != 0)
                            {
                                Act best = null; int bestScore = int.MaxValue;
                                foreach (int m1 in Ms) foreach (int n in Ns) foreach (int m2 in Ms) foreach (int da in Das)
                                {
                                    var c = new Act { To = act.To, M1 = m1, N = n, M2 = m2, Ja = -1, Hold = 99, Da = da };
                                    int L = Sim(p, world, plan.Plats, spikes, hz, c, 0, out bool hit);
                                    if (hit || L < 0 || plan.Dist[L] == int.MaxValue) continue;
                                    int score = plan.Dist[L] * 100 + (n == 0 && m1 == act.M2 && da == act.Da ? 0 : 1);
                                    if (score < bestScore) { bestScore = score; best = c; }
                                }
                                if (best != null) { act = best; af = 0; }
                            }
                        }
                    }
                    int f = af++;
                    move = f < act.N ? act.M1 : act.M2;
                    jp = f == act.Ja || f == act.Da;
                    jh = (act.Ja >= 0 && f >= act.Ja && f < act.Ja + act.Hold) || (act.Da >= 0 && f >= act.Da && f < act.Da + act.Hold);
                    if (!p.OnGround) air = true;
                    else if (air && f > 0) act = null;
                    if (f > 260) act = null;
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
                        if (MathF.Abs(dx) <= 0.1f)
                        {
                            var a = ToAct(s);
                            p.X = s.X;
                            hz = Hazards.Of(lv);
                            bool hit = false;
                            if (hz.Any(p.X)) Sim(p, world, plan.Plats, spikes, hz, a, 0, out hit);
                            bool shaking = false;
                            foreach (var ic in lv.IcicleList) if (ic.St == 1 && ic.X - p.X > -1f && ic.X - p.X < 9f) shaking = true;      // a smart icicle is lining up: let it drop first
                            if (hit && waited < 150) { waited++; move = 0f; }          // not now: something is about to land on that jump
                            else { waited = 0; act = a; af = 1; air = false; move = a.M1; jp = jh = a.Ja == 0; }
                        }
                        else move = dx > 0 ? 1f : -1f;
                    }
                    float dodge = Dodge(lv, p, out bool hold);
                    if (act == null)
                    {
                        hz = Hazards.Of(lv);
                        if (commitLeft > 0) { commitLeft--; move = commitMove; }
                        else if (dodge != 0f || hold)
                        {
                            // look ahead: keep the planned move if nothing will hit, else try waiting, backing off, or hopping
                            int want = move > 0.1f ? 1 : move < -0.1f ? -1 : 0;
                            var tries = new List<Act>();
                            foreach (int m in new[] { want, 0, -want, 1, -1 })
                                tries.Add(new Act { To = -1, M1 = m, N = 30, M2 = 0, Ja = -1, Hold = 99, Da = -1 });
                            foreach (int m in new[] { want, 1, -1, 0 })
                                foreach (int da in new[] { -1, 12, 24 })
                                    tries.Add(new Act { To = -1, M1 = m, N = 18, M2 = m, Ja = 0, Hold = 99, Da = da });
                            Act pick = null;
                            foreach (var c in tries)
                            {
                                int L = Sim(p, world, plan.Plats, spikes, hz, c, 0, out bool hit, 60);
                                if (hit || lastFell) continue;
                                if (c.Ja >= 0 && (L < 0 || plan.Dist[L] == int.MaxValue)) continue;
                                pick = c; break;
                            }
                            if (pick != null)
                            {
                                if (pick.Ja >= 0) { act = pick; af = 1; air = false; move = pick.M1; jp = jh = true; }
                                else { move = pick.M1; commitLeft = 6; commitMove = move; }
                            }
                        }
                    }
                }

                if (trace != null) { trace.Add(frame + " x=" + p.X.ToString("0.00") + " move=" + move + " jp=" + jp + " act=" + (act != null) + " onG=" + p.OnGround + " hold? " + " ic:" + string.Join(";", lv.IcicleList.Where(q => q.St >= 1 && MathF.Abs(q.X - p.X) < 6f).Select(q => "st" + q.St + " X" + q.X.ToString("0.0") + " dx" + (q.X - p.X).ToString("0.0") + " tip" + (q.Cy - q.Len / 2f - p.Bottom).ToString("0.0")))); if (trace.Count > 45) trace.RemoveAt(0); }
                lv.Update(dt, move, jp, jh);
                if (lv.Completed) return new Outcome { Cleared = true, Cause = "", Time = lv.Time };
                if (p.Dead && trace != null) { Console.Error.WriteLine(string.Join("\n", trace)); Console.Error.WriteLine("-----"); }
                if (p.Dead) return new Outcome { Cleared = false, Cause = lv.DeathReason + " x=" + p.X.ToString("0.0") + (Environment.GetEnvironmentVariable("FR_DEBUG") != null ? " act=" + (act != null) + " onG=" + p.OnGround + " vx=" + p.Vx + " waited=" + waited + " ic:" + string.Join(";", lv.IcicleList.Where(q => MathF.Abs(q.X - p.X) < 4f).Select(q => "st" + q.St + " dx" + (q.X - p.X).ToString("0.0") + " tip" + (q.Cy - q.Len / 2f - p.Bottom).ToString("0.0"))) : ""), Time = lv.Time };
            }
            return new Outcome { Cleared = false, Cause = "Stuck / timed out", Time = lv.Time };
        }

        static float Dodge(Level lv, Player p, out bool hold)
        {
            hold = false;
            foreach (var ic in lv.IcicleList)
            {
                if (ic.St != 2) continue;
                float dx = ic.X - p.X, tip = ic.Cy - ic.Len / 2f;
                if (tip < p.Bottom - 0.2f || tip > p.Top + 6f) continue;
                if (MathF.Abs(dx) < 0.9f) return dx > 0f ? -1f : 1f;
                if (MathF.Abs(dx) < 2.6f) hold = true;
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
            if (Environment.GetEnvironmentVariable("FR_NOHAZ") != null)
                for (int q = 0; q < LevelDef.Count; q++) { LevelDef.Get(q).Icicles.Clear(); LevelDef.Get(q).DeadlyEvery = 1e9f; }
            var sb = new StringBuilder();
            sb.AppendLine("Bot playtest on the real game (" + trials + " runs per cell). The bot dodges on the ground and in mid-air; it is still not a human.");
            sb.AppendLine();
            for (int i = 0; i < LevelDef.Count; i++)
            {
                var def = LevelDef.Get(i);
                var plan = MakePlan(def);
                sb.Append(def.Name.PadRight(24));
                if (Environment.GetEnvironmentVariable("FR_ONLY") != null && i + 1 != int.Parse(Environment.GetEnvironmentVariable("FR_ONLY"))) { sb.AppendLine(); continue; }
                if (Environment.GetEnvironmentVariable("FR_DEBUG") != null) { for (int k = 0; k < 6; k++) sb.AppendLine("  dbg: " + PlayOnce(i, plan, 0.2f).Cause); }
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
