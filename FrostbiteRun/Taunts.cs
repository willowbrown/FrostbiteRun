using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework.Audio;

namespace FrostbiteRun
{
    /// <summary>
    /// A voice that mocks you, mostly when you die. The clips are Voice/*.wav (embedded in the exe).
    /// Death taunts depend on what killed you, and get meaner when you keep dying on the same level.
    /// Press V in game to silence the voice. With no audio device everything quietly does nothing.
    /// </summary>
    public static class Taunts
    {
        public static bool Enabled = true;
        public static string Line = "";            // the words being said (shown on the death screen)
        public static bool Visible { get { return Line.Length > 0 && shown; } }

        sealed class Clip { public SoundEffect Fx; public string Text; }
        static readonly Dictionary<string, Clip> clips = new Dictionary<string, Clip>();
        static readonly Random Rng = new Random();
        static string lastKey = "";
        static int streakLevel = -1, streak;
        static float timer; static Clip pending; static bool shown;

        static readonly (string key, string text)[] All =
        {
            ("g1", "Ha. Is that all you've got?"), ("g2", "Pathetic."), ("g3", "Again? Really?"), ("g4", "The frost sends its regards."),
            ("g5", "You call that running?"), ("g6", "I've seen snowmen with better reflexes."), ("g7", "Oh, that must have hurt. I enjoyed it."),
            ("s1", "Maybe try a different game."), ("s2", "Do you even want to win?"), ("s3", "Ten more tries and you might get it. Might."),
            ("i1", "Look up next time."), ("i2", "It was right above you. Just saying."),
            ("f1", "Boom. Beautiful."), ("f2", "Snowflakes. Your natural predator."),
            ("p1", "Gravity one. You, zero."), ("p2", "The floor is not optional."),
            ("k1", "Ouch. Pointy things are pointy."),
            ("c1", "Fine. You win this one."), ("c2", "Lucky.")
        };

        public static void Init()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                foreach (var (key, text) in All)
                {
                    using (var s = asm.GetManifestResourceStream("Voice." + key + ".wav"))
                        if (s != null) clips[key] = new Clip { Fx = SoundEffect.FromStream(s), Text = text };
                }
            }
            catch (Exception) { clips.Clear(); }      // no audio hardware: stay silent
        }

        static string Pick(params string[] keys)
        {
            var pool = new List<string>();
            foreach (var k in keys) if (clips.ContainsKey(k) && k != lastKey) pool.Add(k);
            return pool.Count == 0 ? null : pool[Rng.Next(pool.Count)];
        }

        static void Say(string key, float delay)
        {
            if (key == null) return;
            lastKey = key; pending = clips[key]; timer = delay; shown = false; Line = pending.Text;
        }

        /// <summary>You just died. The voice comes in a moment after the death wail.</summary>
        public static void OnDeath(int level, string cause)
        {
            streak = level == streakLevel ? streak + 1 : 1; streakLevel = level;
            if (!Enabled || clips.Count == 0) { Line = ""; return; }
            string key;
            if (streak >= 4 && Rng.NextDouble() < 0.6) key = Pick("s1", "s2", "s3");
            else if (cause.Contains("icicle") && cause.Contains("falling") && Rng.NextDouble() < 0.7) key = Pick("i1", "i2");
            else if (cause.Contains("snowflake") && Rng.NextDouble() < 0.7) key = Pick("f1", "f2");
            else if (cause.Contains("Fell") && Rng.NextDouble() < 0.7) key = Pick("p1", "p2");
            else if (cause.Contains("Impaled") && Rng.NextDouble() < 0.7) key = Pick("k1");
            else key = null;
            Say(key ?? Pick("g1", "g2", "g3", "g4", "g5", "g6", "g7"), 0.75f);
        }

        /// <summary>A grudging remark now and then when you finish a level.</summary>
        public static void OnComplete()
        {
            streak = 0;
            if (Enabled && Rng.NextDouble() < 0.5) Say(Pick("c1", "c2"), 0.8f); else Line = "";
        }

        public static void Clear() { pending = null; Line = ""; shown = false; }

        public static void Update(float dt)
        {
            if (pending == null) return;
            timer -= dt;
            if (timer > 0f) return;
            shown = true;
            try { pending.Fx.Play(1f, 0f, 0f); } catch (Exception) { }
            pending = null;
        }
    }
}
