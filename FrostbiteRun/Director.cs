using System;

namespace FrostbiteRun
{
    /// <summary>
    /// The adaptive difficulty "AI". It watches how well you are playing and keeps a Heat value (0..1):
    ///  - Heat creeps up while you stay alive and keep moving,
    ///  - drops when you die,
    ///  - jumps when you finish a level with few deaths and eases when you struggled.
    /// Heat makes the hazards smarter and nastier: exploding snowflakes come more often, fall faster and are aimed
    /// at where you are running to, and ceiling icicles shake for less time and drop sooner and faster.
    /// Press H in game to switch it off (Heat 0 = the plain level).
    /// </summary>
    public static class Director
    {
        public static bool Enabled = true;
        public static float Heat = 0.2f;
        static int levelDeaths = -1, lastLevel = -1;
        static float quiet;                 // seconds alive since the last death

        public static float Effective { get { return Enabled ? Heat : 0f; } }

        public static void StartLevel(int index)
        {
            if (index != lastLevel) { levelDeaths = 0; lastLevel = index; }
            quiet = 0f;
        }

        public static void Tick(float dt, bool moving)
        {
            quiet += dt;
            if (moving) Heat = MathF.Min(1f, Heat + dt * 0.008f);      // about 2 minutes of good running = full heat
        }

        public static void OnDeath()
        {
            levelDeaths++;
            // a quick death means the player was reckless, a long run means they were nearly there: ease more on repeat deaths
            Heat = MathF.Max(0f, Heat - (0.06f + 0.03f * MathF.Min(levelDeaths, 4)));
        }

        public static void OnComplete()
        {
            if (levelDeaths <= 1) Heat += 0.12f;
            else if (levelDeaths <= 3) Heat += 0.04f;
            else Heat -= 0.08f;
            Heat = Math.Clamp(Heat, 0f, 1f);
            lastLevel = -1;
        }

        public static string Label
        {
            get
            {
                float h = Effective;
                return h < 0.2f ? "CALM" : h < 0.45f ? "WARY" : h < 0.7f ? "HUNTING" : "RELENTLESS";
            }
        }
    }
}
