using System;
using System.IO;
using System.Text.Json;
using Microsoft.Xna.Framework.Input;

namespace FrostbiteRun
{
    /// <summary>Controller preferences, saved to %AppData%\FrostbiteRun\controls.json.</summary>
    public class ControlSettings
    {
        public Buttons Jump { get; set; } = Buttons.A;
        public Buttons Restart { get; set; } = Buttons.Y;
        public float DeadZone { get; set; } = 0.25f;
        public bool Rumble { get; set; } = true;
        public float Volume { get; set; } = 0.7f;      // sound effects, 0..1

        static string FilePath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FrostbiteRun", "controls.json");
            }
        }

        public static ControlSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var s = JsonSerializer.Deserialize<ControlSettings>(File.ReadAllText(FilePath));
                    if (s != null)
                    {
                        s.DeadZone = Math.Clamp(s.DeadZone, 0.05f, 0.6f);
                        s.Volume = Math.Clamp(s.Volume, 0f, 1f);
                        return s;
                    }
                }
            }
            catch { /* corrupt or unreadable file: fall back to defaults */ }
            return new ControlSettings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { /* read-only profile etc.: settings just won't persist */ }
        }

        public void ResetDefaults()
        {
            Jump = Buttons.A; Restart = Buttons.Y; DeadZone = 0.25f; Rumble = true; Volume = 0.7f;
        }

        public static string Name(Buttons b)
        {
            switch (b)
            {
                case Buttons.LeftShoulder: return "LB";
                case Buttons.RightShoulder: return "RB";
                case Buttons.LeftTrigger: return "LT";
                case Buttons.RightTrigger: return "RT";
                case Buttons.LeftStick: return "L3 (LEFT STICK CLICK)";
                case Buttons.RightStick: return "R3 (RIGHT STICK CLICK)";
                case Buttons.DPadUp: return "DPAD UP";
                case Buttons.DPadDown: return "DPAD DOWN";
                case Buttons.DPadLeft: return "DPAD LEFT";
                case Buttons.DPadRight: return "DPAD RIGHT";
                case Buttons.Back: return "BACK";
                case Buttons.Start: return "START";
                default: return b.ToString().ToUpperInvariant();
            }
        }
    }
}
