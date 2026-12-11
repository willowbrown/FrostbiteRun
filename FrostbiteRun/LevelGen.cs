using System;
using Microsoft.Xna.Framework;

namespace FrostbiteRun
{
    /// <summary>
    /// Builds the 12 levels. Difficulty d runs from 0 (level 1) to 1 (level 12) and every ingredient gets harder
    /// with d: bigger gaps, narrower platforms, steeper climbs, more floor spikes, more ceiling icicles and
    /// more frequent exploding snowflakes. Each level has a fixed seed ("attempt") that the level checker
    /// (run the game with --tune) proved beatable and tight enough for its difficulty.
    /// </summary>
    public static class LevelGen
    {
        static readonly string[] Names =
        {
            "1. Snowfall Trail", "2. Frozen Forest", "3. Pine Gauntlet",
            "4. Crystal Cavern", "5. Glimmer Depths", "6. Stalactite Run",
            "7. Blizzard Ridge", "8. Whiteout", "9. Howling Pass",
            "10. Aurora Peak", "11. Frostfall", "12. The Frozen Summit"
        };

        static readonly string[] Hints =
        {
            "Walk through icicles, but never land on a tip!",
            "Mind the gaps. The pits are lined with icicles.",
            "Orange snowflakes explode. Keep moving!",
            "Tight ledges. Double jump to the high route!",
            "Watch the ceiling. Icicles shake before they drop.",
            "More spikes, less room. Pick your landings.",
            "Wind and exploding snowflakes. Climb the ridge!",
            "You can barely see. Stay calm and keep jumping.",
            "Long gaps, tiny platforms. Time your double jumps.",
            "Everything is out to get you!",
            "Almost there. It only gets colder.",
            "The final climb. Good luck!"
        };

        // The seed that was verified for each level (found with --tune). Change a number to get a different layout.
        static readonly int[] Attempts = { 26, 30, 14, 10, 2, 10, 2, 6, 2, 11, 16, 0 };

        public static float Lerp(float a, float b, float t) { return a + (b - a) * t; }

        public static LevelDef Make(int i) { return Build(i, Attempts[i]); }

        /// <summary>Tuning tool: tries seeds until one is beatable and has enough margin for its difficulty.</summary>
        public static int Search(int i, out LevelDef def, out VerifyResult res, out VerifyResult single)
        {
            // among a few dozen seeds, pick the beatable one whose tightest crossing is closest to the margin this
            // difficulty should have (big margin = forgiving, small margin = needs precise jumps)
            float d = Diff(i);
            float target = Lerp(MarginEasy, MarginHard, d);
            int bestAttempt = -1; float bestDiff = float.MaxValue;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                var cand = Build(i, attempt);
                var r = LevelVerifier.Verify(cand, false);
                if (!r.Solvable) continue;
                float diff = MathF.Abs(r.Margin - target);
                if (diff < bestDiff) { bestDiff = diff; bestAttempt = attempt; }
            }
            if (bestAttempt < 0) bestAttempt = 0;
            def = Build(i, bestAttempt);
            res = LevelVerifier.Verify(def, false);
            single = LevelVerifier.Verify(def, true);
            return res.Solvable ? bestAttempt : -1;
        }

        public static int MarginEasy = 80, MarginHard = 10;

        /// <summary>Difficulty 0..1 for level i. Starts at 0.72 so even level 1 is a real challenge; level 12 is 1.</summary>
        public static float Diff(int i) { return 0.72f + 0.28f * (i / 11f); }

        // ------------------------------------------------------------------------------------------------

        public static LevelDef Build(int i, int attempt)
        {
            float d = Diff(i);
            var rng = new Random(9100 + i * 131 + attempt * 7);
            Func<float, float, float> R = (a, b) => a + (float)rng.NextDouble() * (b - a);

            var def = new LevelDef { Name = Names[i], Hint = Hints[i], Theme = (Theme)(i / 3) };
            Palette(def, i / 3, i % 3);

            // ---- the platforms: a chain with gaps, rises and drops
            float shrink = attempt * 0.01f;                              // later attempts use slightly gentler gaps
            float gMin = MathF.Max(1.6f, Lerp(1.8f, 3.7f, d) - shrink);
            float gMax = MathF.Max(gMin + 0.3f, Lerp(2.4f, 5.1f, d) - shrink);
            float wMin = Lerp(6.5f, 2.8f, d), wMax = Lerp(9.5f, 4.6f, d);
            float up = Lerp(0.7f, 2.0f, d), down = Lerp(0.8f, 1.6f, d);
            int n = 5 + (int)MathF.Round(i * 0.8f);

            def.G(-6, 16, 0);
            float x = 10f, y = 0f;
            for (int k = 0; k < n; k++)
            {
                float gap = R(gMin, gMax), w = R(wMin, wMax);
                float y2 = Math.Clamp(y + R(-down, up), -0.8f, 2.8f);
                def.G(x + gap, w, y2);
                x += gap + w; y = y2;
            }
            float lastGap = R(gMin, gMax);
            def.G(x + lastGap, 14f, y);
            float finalX = x + lastGap;
            def.GoalX = finalX + 6f;

            // ---- floor icicles (only landing on a tip kills)
            int groups = (int)MathF.Round(Lerp(6f, 18f, d));
            int maxN = (int)MathF.Round(Lerp(2f, 5f, d));
            float leftFree = Lerp(2.0f, 0.9f, d), rightFree = 0.8f;
            for (int placed = 0, tries = 0; placed < groups && tries < groups * 20; tries++)
            {
                int gi = 1 + rng.Next(def.Ground.Count - 2);              // never the first or last platform
                var g = def.Ground[gi];
                if (g.W < Lerp(3.6f, 3.0f, d)) continue;
                int cnt = 1 + rng.Next(maxN);
                float span = (cnt - 1) * 0.55f;
                float lo = g.X + leftFree, hi = g.X + g.W - rightFree - span;
                if (hi <= lo) continue;
                float sx = R(lo, hi);
                if (Overlaps(def, g.Y, sx, span)) continue;
                def.Sp(sx, g.Y, cnt);
                placed++;
            }

            // ---- high ledges (reached with a double jump), some with spikes of their own
            int ledges = (int)MathF.Round(Lerp(2f, 10f, d));
            for (int k = 0; k < ledges; k++)
            {
                var g = def.Ground[rng.Next(def.Ground.Count - 1)];
                float lw = R(2.0f, 3.4f);
                float lx = g.X + R(0.2f, MathF.Max(0.3f, g.W - lw));
                def.L(lx, g.Y + R(2.9f, 3.6f), lw);
            }
            int ledgeSpikes = (int)MathF.Round(Lerp(0f, 5f, d));
            for (int k = 0, tries = 0; k < ledgeSpikes && tries < 50; tries++)
            {
                var l = def.Ledges[rng.Next(def.Ledges.Count)];
                if (l.W < 2.2f) continue;
                int cnt = l.W >= 3f ? 2 : 1;
                float span = (cnt - 1) * 0.55f;
                float sx = R(l.X + 0.7f, l.X + l.W - 0.7f - span);
                if (Overlaps(def, l.Y, sx, span)) continue;
                def.Sp(sx, l.Y, cnt);
                k++;
            }

            // ---- ceiling icicles, spread along the level
            int icicles = (int)MathF.Round(Lerp(6f, 20f, d));
            float from = 13f, to = finalX + 3f;
            icicles = Math.Min(icicles, (int)((to - from) / 5f));      // at least ~5 units between icicles, so they never gang up
            for (int k = 0; k < icicles; k++)
                def.Icicles.Add(from + (to - from) * (k + 0.5f) / icicles + R(-0.6f, 0.6f));

            // ---- exploding snowflakes
            def.DeadlyEvery = Lerp(8f, 1.6f, d);

            // ---- ceiling height clears the tallest ledge
            float maxTop = 2.8f;
            foreach (var l in def.Ledges) maxTop = MathF.Max(maxTop, l.Y);
            def.CeilingY = MathF.Max(7.6f, maxTop + 3.4f);
            return def;
        }

        static bool Overlaps(LevelDef def, float y, float sx, float span)
        {
            foreach (var s in def.Spikes)
            {
                if (MathF.Abs(s.Y - y) > 0.01f) continue;
                float e = s.X + (s.N - 1) * 0.55f;
                if (sx < e + 1.4f && sx + span > s.X - 1.4f) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------------------------------------
        // colours: 4 themes x 3 tints

        static Color C(string hex) { return Gfx.Hex(hex); }

        static void Palette(LevelDef d, int theme, int sub)
        {
            switch ((Theme)theme)
            {
                case Theme.Forest:
                    d.SnowCount = 80; d.Wind = 0.2f;
                    d.SkyTop = C("#050a1c"); d.SkyBottom = C("#1b3560"); d.FarColor = C("#1d3b66"); d.NearColor = C("#274f80");
                    d.GroundColor = C("#2b4a7a"); d.SnowColor = C("#f4faff"); d.CeilingColor = C("#b9dcf7"); d.IceColor = C("#bfe8ff");
                    Tint(d, sub, new Color(0.30f, 0.18f, 0.35f), new Color(0.05f, 0.22f, 0.22f));
                    break;
                case Theme.Cavern:
                    d.SnowCount = 30; d.Wind = 0f;
                    d.SkyTop = C("#03090d"); d.SkyBottom = C("#0f3a46"); d.FarColor = C("#0b2b34"); d.NearColor = C("#12414e");
                    d.GroundColor = C("#1d4a5a"); d.SnowColor = C("#d8f4ff"); d.CeilingColor = C("#4aa6b8"); d.IceColor = C("#aef0ff");
                    Tint(d, sub, new Color(0.30f, 0.15f, 0.40f), new Color(0.35f, 0.20f, 0.10f));
                    break;
                case Theme.Blizzard:
                    d.SnowCount = 170; d.Wind = 2.5f;
                    d.SkyTop = C("#3a4660"); d.SkyBottom = C("#aab6c8"); d.FarColor = C("#6f7e96"); d.NearColor = C("#8d9bb0");
                    d.GroundColor = C("#56657f"); d.SnowColor = C("#ffffff"); d.CeilingColor = C("#dfe9f5"); d.IceColor = C("#e4f4ff");
                    Tint(d, sub, new Color(0.40f, 0.40f, 0.55f), new Color(0.15f, 0.20f, 0.28f));
                    break;
                default:
                    d.SnowCount = 110; d.Wind = -0.4f;
                    d.SkyTop = C("#0a0620"); d.SkyBottom = C("#2a1450"); d.FarColor = C("#2a1d5a"); d.NearColor = C("#3a2a78");
                    d.GroundColor = C("#3b2f78"); d.SnowColor = C("#eaf0ff"); d.CeilingColor = C("#9d8cff"); d.IceColor = C("#d6ccff");
                    Tint(d, sub, new Color(0.08f, 0.35f, 0.30f), new Color(0.45f, 0.18f, 0.38f));
                    break;
            }
        }

        static void Tint(LevelDef d, int sub, Color t1, Color t2)
        {
            if (sub == 0) return;
            var t = sub == 1 ? t1 : t2;
            const float a = 0.4f;
            d.SkyTop = Gfx.Lerp(d.SkyTop, t, a * 0.6f); d.SkyBottom = Gfx.Lerp(d.SkyBottom, t, a);
            d.FarColor = Gfx.Lerp(d.FarColor, t, a); d.NearColor = Gfx.Lerp(d.NearColor, t, a);
            d.GroundColor = Gfx.Lerp(d.GroundColor, t, a); d.CeilingColor = Gfx.Lerp(d.CeilingColor, t, a * 0.7f);
        }
    }
}
