using System;
using Microsoft.Xna.Framework.Audio;

namespace FrostbiteRun
{
    /// <summary>
    /// All sound effects are synthesised in code at startup (no audio files).
    /// If there is no audio device, everything quietly becomes a no-op.
    /// </summary>
    public static class Sfx
    {
        const int Rate = 22050;
        const float TwoPi = MathF.PI * 2f;

        static bool ok;
        static readonly Random Rng = new Random(7);

        static SoundEffect sJump, sDouble, sLand, sStep, sDeath, sStab, sExplosion, sPop, sShatter,
                           sCrack, sComplete, sWin, sTick, sSelect, sBack;

        static float Noise() { return (float)(Rng.NextDouble() * 2.0 - 1.0); }
        static float Jit(float amount) { return Noise() * amount; }

        public static void Init()
        {
            try { Build(); ok = true; }
            catch (Exception) { ok = false; }   // no audio hardware / OpenAL missing
        }

        // ---------------------------------------------------------------- synthesis helpers

        static SoundEffect Make(float seconds, Func<float, float> sample)
        {
            int n = (int)(seconds * Rate);
            var buf = new byte[n * 2];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float s = Math.Clamp(sample(t), -1f, 1f) * 0.9f;
                s *= Math.Min(1f, (seconds - t) / 0.006f);      // tiny fade-out: no click at the end
                short v = (short)(s * 32767f);
                buf[i * 2] = (byte)(v & 0xFF);
                buf[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
            }
            Raw.Add(buf);
            return new SoundEffect(buf, Rate, AudioChannels.Mono);
        }

        // ---- optional: write every effect to .wav files (run with --dumpsfx <folder>) so they can be previewed
        static readonly System.Collections.Generic.List<byte[]> Raw = new System.Collections.Generic.List<byte[]>();
        static readonly string[] Names =
        {
            "jump", "double-jump", "land", "step", "death", "stab", "explosion", "pop", "shatter", "crack",
            "level-complete", "win", "menu-tick", "menu-select", "menu-back"
        };

        public static string Dump(string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            var report = new System.Text.StringBuilder();
            for (int i = 0; i < Raw.Count && i < Names.Length; i++)
            {
                var data = Raw[i];
                int peak = 0;
                for (int k = 0; k + 1 < data.Length; k += 2) peak = Math.Max(peak, Math.Abs((short)(data[k] | (data[k + 1] << 8))));
                using (var w = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(folder, Names[i] + ".wav"))))
                {
                    w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + data.Length); w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                    w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
                    w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(data.Length); w.Write(data);
                }
                report.AppendLine(Names[i] + ": " + (data.Length / 2f / Rate).ToString("0.00") + "s, peak " + peak + "/32767");
            }
            return report.ToString();
        }

        /// <summary>A little melody of soft bell-ish notes.</summary>
        static SoundEffect Notes(float[] freqs, float[] starts, float total, float decay, float gain)
        {
            return Make(total, t =>
            {
                float s = 0f;
                for (int i = 0; i < freqs.Length; i++)
                {
                    float tt = t - starts[i];
                    if (tt < 0f || tt > 1.2f) continue;
                    float env = MathF.Exp(-tt * decay) * MathF.Min(1f, tt / 0.005f);
                    float p = TwoPi * freqs[i] * tt;
                    s += (MathF.Sin(p) + 0.3f * MathF.Sin(3f * p) + 0.12f * MathF.Sin(5f * p)) * env * gain;
                }
                return s;
            });
        }

        static void Build()
        {
            // jump: quick rising chirp
            { float ph = 0f; sJump = Make(0.16f, t => {
                float f = 320f + 300f * (t / 0.16f); ph += TwoPi * f / Rate;
                return (MathF.Sin(ph) * 0.55f + MathF.Sin(ph * 2f) * 0.12f) * MathF.Exp(-t * 14f); }); }

            // double jump: higher, sparklier chirp
            { float ph = 0f; sDouble = Make(0.2f, t => {
                float f = 480f + 700f * (t / 0.2f); ph += TwoPi * f / Rate;
                return (MathF.Sin(ph) * 0.5f + MathF.Sin(ph * 3f) * 0.12f) * MathF.Exp(-t * 11f); }); }

            // landing: low thump + a little snow crunch
            { float ph = 0f, lp = 0f; sLand = Make(0.14f, t => {
                float f = 120f - 60f * (t / 0.14f); ph += TwoPi * f / Rate; lp += (Noise() - lp) * 0.35f;
                return MathF.Sin(ph) * MathF.Exp(-t * 28f) * 0.5f + lp * MathF.Exp(-t * 40f) * 0.8f; }); }

            // footstep in snow
            { float lp = 0f; sStep = Make(0.06f, t => { lp += (Noise() - lp) * 0.45f; return lp * MathF.Exp(-t * 60f) * 0.9f; }); }

            // THE DYING SOUND: a falling wail with vibrato, plus a wet splat at the start
            { float ph = 0f, lp = 0f; sDeath = Make(0.95f, t => {
                float vib = 1f + 0.04f * MathF.Sin(TwoPi * 9f * t);
                float f = (90f + 620f * MathF.Exp(-t * 2.4f)) * vib;
                ph += TwoPi * f / Rate;
                float wail = (MathF.Sin(ph) + 0.5f * MathF.Sin(2f * ph) + 0.28f * MathF.Sin(3f * ph)) * 0.4f;
                wail *= MathF.Min(1f, t / 0.02f) * MathF.Exp(-t * 1.7f);
                lp += (Noise() - lp) * 0.25f;
                float splat = lp * MathF.Exp(-t * 22f) * 0.6f + MathF.Sin(TwoPi * 70f * t) * MathF.Exp(-t * 25f) * 0.4f;
                return wail + splat; }); }

            // being impaled: sharp stab
            { float ph = 0f; sStab = Make(0.2f, t => {
                float f = 1800f - 1500f * (t / 0.2f); ph += TwoPi * f / Rate;
                return MathF.Sin(ph) * MathF.Exp(-t * 22f) * 0.5f + Noise() * MathF.Exp(-t * 45f) * 0.5f; }); }

            // exploding snowflake
            { float ph = 0f, lp = 0f; sExplosion = Make(0.75f, t => {
                float a = 0.04f + 0.3f * MathF.Exp(-t * 6f); lp += (Noise() - lp) * a;
                float f = 110f * MathF.Exp(-t * 3f) + 25f; ph += TwoPi * f / Rate;
                return lp * 1.3f * MathF.Exp(-t * 4.5f) + MathF.Sin(ph) * 0.45f * MathF.Exp(-t * 5f) + Noise() * 0.2f * MathF.Exp(-t * 40f); }); }

            // harmless pop of a flake hitting the ground
            { float ph = 0f; sPop = Make(0.14f, t => {
                float f = 320f - 200f * (t / 0.14f); ph += TwoPi * f / Rate;
                return MathF.Sin(ph) * MathF.Exp(-t * 28f) * 0.5f + Noise() * MathF.Exp(-t * 35f) * 0.35f; }); }

            // icicle shattering: a handful of glassy pings + a burst of hiss
            {
                var fr = new float[8]; var dec = new float[8]; var delay = new float[8]; var amp = new float[8];
                for (int k = 0; k < 8; k++)
                {
                    fr[k] = 1800f + (float)Rng.NextDouble() * 4200f; dec[k] = 9f + (float)Rng.NextDouble() * 16f;
                    delay[k] = (float)Rng.NextDouble() * 0.08f; amp[k] = 0.12f + (float)Rng.NextDouble() * 0.12f;
                }
                float lp = 0f;
                sShatter = Make(0.55f, t => {
                    float s = 0f;
                    for (int k = 0; k < 8; k++)
                    {
                        float tt = t - delay[k];
                        if (tt > 0f) s += MathF.Sin(TwoPi * fr[k] * tt) * MathF.Exp(-tt * dec[k]) * amp[k];
                    }
                    float n = Noise(); float hp = n - lp; lp += (n - lp) * 0.6f;
                    return s + hp * MathF.Exp(-t * 35f) * 0.35f; });
            }

            // ice creaking just before it drops
            { float lp = 0f; sCrack = Make(0.08f, t => { float n = Noise(); float hp = n - lp; lp += (n - lp) * 0.3f; return hp * MathF.Exp(-t * 60f) * 0.5f; }); }

            // jingles and menu blips
            sComplete = Notes(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, new[] { 0f, 0.11f, 0.22f, 0.33f }, 1.0f, 5f, 0.3f);
            sWin = Notes(new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 783.99f, 1046.5f, 1318.5f },
                         new[] { 0f, 0.12f, 0.24f, 0.36f, 0.62f, 0.74f, 0.86f }, 2.2f, 3f, 0.28f);
            sTick = Make(0.05f, t => MathF.Sin(TwoPi * 900f * t) * MathF.Exp(-t * 80f) * 0.5f);
            sSelect = Notes(new[] { 700f, 1050f }, new[] { 0f, 0.06f }, 0.3f, 14f, 0.35f);
            sBack = Notes(new[] { 520f, 340f }, new[] { 0f, 0.06f }, 0.3f, 14f, 0.35f);
        }

        // ---------------------------------------------------------------- playback

        static void Play(SoundEffect s, float vol, float pitch, float pan)
        {
            if (!ok || s == null) return;
            try { s.Play(Math.Clamp(vol, 0f, 1f), Math.Clamp(pitch, -1f, 1f), Math.Clamp(pan, -1f, 1f)); }
            catch (Exception) { /* too many instances / device lost: skip this one */ }
        }

        /// <summary>Plays a sound located in the world: quieter and panned according to distance from the camera.</summary>
        static void At(SoundEffect s, float x, float camX, float vol)
        {
            float dx = x - camX;
            float v = vol * MathF.Max(0f, 1f - MathF.Abs(dx) / 20f);
            if (v < 0.03f) return;
            Play(s, v, Jit(0.06f), dx / 12f);
        }

        public static void Jump() { Play(sJump, 0.6f, Jit(0.08f), 0f); }
        public static void DoubleJump() { Play(sDouble, 0.6f, Jit(0.05f), 0f); }
        public static void Land(float impact) { Play(sLand, Math.Clamp(impact / 14f, 0.15f, 0.8f), Jit(0.08f), 0f); }
        public static void Step() { Play(sStep, 0.25f, Jit(0.2f), 0f); }
        public static void Death() { Play(sDeath, 1f, 0f, 0f); }
        public static void Stab() { Play(sStab, 0.8f, 0f, 0f); }
        public static void Explosion(float x, float camX, bool big) { At(sExplosion, x, camX, big ? 0.9f : 0.3f); if (!big) At(sPop, x, camX, 0.5f); }
        public static void Shatter(float x, float camX) { At(sShatter, x, camX, 0.7f); }
        public static void Crack(float x, float camX) { At(sCrack, x, camX, 0.5f); }
        public static void Complete() { Play(sComplete, 0.8f, 0f, 0f); }
        public static void Win() { Play(sWin, 0.9f, 0f, 0f); }
        public static void Tick() { Play(sTick, 0.5f, 0f, 0f); }
        public static void Select() { Play(sSelect, 0.6f, 0f, 0f); }
        public static void Back() { Play(sBack, 0.6f, 0f, 0f); }
    }
}
