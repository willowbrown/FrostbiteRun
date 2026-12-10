using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace FrostbiteRun
{
    /// <summary>
    /// In-game controller setup: shows the connected pad, lets you rebind Jump / Restart,
    /// change the stick dead zone, toggle rumble, and test the pad live. Saved automatically on close.
    /// Open with Back / Select on the pad, or F1 on the keyboard.
    /// </summary>
    public class ControllerSetup
    {
        public bool Open;
        public bool Connected;
        public string PadName = "";

        readonly ControlSettings s;
        int row;
        bool capturing;
        string notice = "";
        float noticeTime;
        GamePadState g;                      // latest raw pad state, for the live test area

        const int RowCount = 7;
        static readonly string[] Labels = { "Jump", "Restart level", "Stick dead zone", "Rumble on death", "Sound volume", "Reset to defaults", "Close" };

        // buttons that can be assigned (Start and Back are reserved for confirm / this menu)
        static readonly Buttons[] Bindable =
        {
            Buttons.A, Buttons.B, Buttons.X, Buttons.Y, Buttons.LeftShoulder, Buttons.RightShoulder,
            Buttons.LeftTrigger, Buttons.RightTrigger, Buttons.LeftStick, Buttons.RightStick
        };

        static readonly Buttons[] Shown =
        {
            Buttons.A, Buttons.B, Buttons.X, Buttons.Y, Buttons.LeftShoulder, Buttons.RightShoulder,
            Buttons.LeftTrigger, Buttons.RightTrigger, Buttons.LeftStick, Buttons.RightStick,
            Buttons.Back, Buttons.Start, Buttons.DPadUp, Buttons.DPadDown, Buttons.DPadLeft, Buttons.DPadRight
        };

        public ControllerSetup(ControlSettings settings) { s = settings; }

        public void Show() { Open = true; row = 0; capturing = false; notice = ""; }

        void Close() { Open = false; capturing = false; s.Save(); }

        public void Update(KeyboardState k, KeyboardState pk, GamePadState gs, GamePadState pg, float dt)
        {
            g = gs;
            if (noticeTime > 0f) noticeTime -= dt;

            bool KP(Keys key) { return k.IsKeyDown(key) && pk.IsKeyUp(key); }
            bool GP(Buttons b) { return gs.IsButtonDown(b) && pg.IsButtonUp(b); }
            bool StickEdge(float now, float before, float sign) { return now * sign > 0.6f && before * sign <= 0.6f; }

            if (capturing)
            {
                if (KP(Keys.Escape) || GP(Buttons.Back)) { capturing = false; Notice("Cancelled"); return; }
                foreach (var b in Bindable)
                {
                    if (!GP(b)) continue;
                    Assign(row, b);
                    Sfx.Select();
                    capturing = false;
                    return;
                }
                return;
            }

            bool up = KP(Keys.Up) || GP(Buttons.DPadUp) || StickEdge(gs.ThumbSticks.Left.Y, pg.ThumbSticks.Left.Y, 1f);
            bool down = KP(Keys.Down) || GP(Buttons.DPadDown) || StickEdge(gs.ThumbSticks.Left.Y, pg.ThumbSticks.Left.Y, -1f);
            bool left = KP(Keys.Left) || GP(Buttons.DPadLeft) || StickEdge(gs.ThumbSticks.Left.X, pg.ThumbSticks.Left.X, -1f);
            bool right = KP(Keys.Right) || GP(Buttons.DPadRight) || StickEdge(gs.ThumbSticks.Left.X, pg.ThumbSticks.Left.X, 1f);
            bool ok = KP(Keys.Enter) || KP(Keys.Space) || GP(Buttons.A);
            bool back = KP(Keys.Escape) || KP(Keys.F1) || GP(Buttons.B) || GP(Buttons.Back) || GP(Buttons.Start);

            if (back) { Sfx.Back(); Close(); return; }
            if (up) { row = (row + RowCount - 1) % RowCount; Sfx.Tick(); }
            if (down) { row = (row + 1) % RowCount; Sfx.Tick(); }

            switch (row)
            {
                case 0:
                case 1:
                    if (ok)
                    {
                        capturing = true;
                        Sfx.Select();
                        Notice(Connected ? "Press the button you want (Esc to cancel)" : "No controller detected - plug one in first");
                    }
                    break;
                case 2:
                    if (left) s.DeadZone = MathF.Round(Math.Clamp(s.DeadZone - 0.05f, 0.05f, 0.6f), 2);
                    if (right) s.DeadZone = MathF.Round(Math.Clamp(s.DeadZone + 0.05f, 0.05f, 0.6f), 2);
                    break;
                case 3:
                    if (ok || left || right) { s.Rumble = !s.Rumble; Sfx.Tick(); }
                    break;
                case 4:
                    if (left) { s.Volume = MathF.Round(Math.Clamp(s.Volume - 0.1f, 0f, 1f), 1); VolumeChanged(); }
                    if (right) { s.Volume = MathF.Round(Math.Clamp(s.Volume + 0.1f, 0f, 1f), 1); VolumeChanged(); }
                    break;
                case 5:
                    if (ok) { s.ResetDefaults(); VolumeChanged(); Notice("Defaults restored"); }
                    break;
                case 6:
                    if (ok) { Sfx.Back(); Close(); }
                    break;
            }
        }

        void Notice(string text) { notice = text; noticeTime = 3f; }

        /// <summary>The game applies the new volume to the audio engine; we just play a blip so you can hear it.</summary>
        public Action ApplyVolume;
        void VolumeChanged() { if (ApplyVolume != null) ApplyVolume(); Sfx.Tick(); }

        void Assign(int r, Buttons b)
        {
            // if the button is already used by the other action, swap them
            if (r == 0) { if (s.Restart == b) s.Restart = s.Jump; s.Jump = b; }
            else { if (s.Jump == b) s.Jump = s.Restart; s.Restart = b; }
            Notice(Labels[r] + " is now " + ControlSettings.Name(b));
        }

        // ------------------------------------------------------------------ drawing

        public void Draw()
        {
            var white = Color.White;
            var dim = new Color(0.62f, 0.72f, 0.85f);

            Gfx.ScreenRect(0, 0, Gfx.W, Gfx.H, new Color(0.01f, 0.02f, 0.06f, 0.78f));
            Gfx.ScreenRect(240, 50, 800, 620, new Color(0.06f, 0.1f, 0.2f, 0.97f));
            Gfx.ScreenRect(240, 50, 800, 4, new Color(0.45f, 0.7f, 1f));

            Gfx.Text("Controller setup", Gfx.W / 2f, 72, 6, new Color(0.87f, 0.95f, 1f), 1);

            if (Connected) Gfx.Text("Controller: " + PadName, Gfx.W / 2f, 135, 3, new Color(0.5f, 1f, 0.7f), 1);
            else Gfx.Text("No controller detected - plug one in or press a button", Gfx.W / 2f, 135, 3, new Color(1f, 0.7f, 0.35f), 1);

            for (int i = 0; i < RowCount; i++)
            {
                float y = 180 + i * 42;
                bool sel = i == row;
                if (sel) Gfx.ScreenRect(270, y - 6, 740, 38, new Color(0.2f, 0.4f, 0.7f, 0.55f));
                Color c = sel ? white : dim;
                Gfx.Text((sel ? "> " : "  ") + Labels[i], 290, y, 4, c, 0);

                string val = "";
                switch (i)
                {
                    case 0: val = capturing && row == 0 ? "PRESS A BUTTON..." : ControlSettings.Name(s.Jump); break;
                    case 1: val = capturing && row == 1 ? "PRESS A BUTTON..." : ControlSettings.Name(s.Restart); break;
                    case 2: val = "< " + s.DeadZone.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " >"; break;
                    case 3: val = s.Rumble ? "ON" : "OFF"; break;
                    case 4: val = "< " + (int)MathF.Round(s.Volume * 10f) + " / 10 >"; break;
                }
                if (val.Length > 0) Gfx.Text(val, 990, y, 4, sel ? new Color(1f, 0.9f, 0.45f) : dim, 2);
            }

            if (noticeTime > 0f && notice.Length > 0)
                Gfx.Text(notice, Gfx.W / 2f, 478, 3, new Color(1f, 0.85f, 0.5f), 1);

            // ---- live test area
            var pressed = new List<string>();
            foreach (var b in Shown) if (g.IsButtonDown(b)) pressed.Add(ControlSettings.Name(b));
            Gfx.Text("Test - pressed: " + (pressed.Count == 0 ? "-" : string.Join(", ", pressed)), 270, 512, 3, dim, 0);

            DrawStick(270, 560, "L stick", g.ThumbSticks.Left);
            DrawStick(390, 560, "R stick", g.ThumbSticks.Right);
            DrawBar(520, 578, "LT", g.Triggers.Left);
            DrawBar(520, 618, "RT", g.Triggers.Right);

            Gfx.Text("Move: left stick or dpad", 700, 560, 2, dim, 0);
            Gfx.Text("LB / RB: previous / next level", 700, 584, 2, dim, 0);
            Gfx.Text("Start: confirm on menus", 700, 608, 2, dim, 0);
            Gfx.Text("Back or F1: open this menu", 700, 632, 2, dim, 0);
        }

        void DrawStick(float x, float y, string label, Vector2 v)
        {
            const float size = 90f;
            Gfx.Text(label, x, y - 4, 2, new Color(0.62f, 0.72f, 0.85f), 0);
            y += 14;
            Gfx.ScreenRect(x, y, size, size - 14, new Color(0.02f, 0.04f, 0.1f));
            // dead zone: the small box in the middle where input is ignored
            float dz = s.DeadZone * (size - 14);
            Gfx.ScreenRect(x + size / 2f - dz / 2f, y + (size - 14) / 2f - dz / 2f, dz, dz, new Color(0.3f, 0.12f, 0.12f));
            float px = x + size / 2f + v.X * (size / 2f - 5f);
            float py = y + (size - 14) / 2f - v.Y * ((size - 14) / 2f - 5f);
            Gfx.ScreenRect(px - 4, py - 4, 8, 8, new Color(0.5f, 1f, 0.7f));
        }

        void DrawBar(float x, float y, string label, float v)
        {
            Gfx.Text(label, x, y - 4, 2, new Color(0.62f, 0.72f, 0.85f), 0);
            Gfx.ScreenRect(x + 34, y, 100, 14, new Color(0.02f, 0.04f, 0.1f));
            Gfx.ScreenRect(x + 34, y, 100 * Math.Clamp(v, 0f, 1f), 14, new Color(0.5f, 1f, 0.7f));
        }
    }
}
