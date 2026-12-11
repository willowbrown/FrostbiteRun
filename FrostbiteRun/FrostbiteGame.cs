using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FrostbiteRun
{
    /// <summary>Window, input, level flow (death / restart / next level / win) and the HUD.</summary>
    public class FrostbiteGame : Game
    {
        enum State { Title, Play, Dead, Complete, Win }

        // title screen / level select
        const int Cols = 4, TileW = 250, TileH = 84, TileGap = 16, GridY = 290;
        int menuSel;
        bool levelArg;
        float titleTime;
        MouseState mouse, prevMouse;
        readonly bool[] done = new bool[LevelDef.Count];
        static string ProgressFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FrostbiteRun", "progress.txt"); } }

        void LoadProgress()
        {
            try
            {
                string s = File.ReadAllText(ProgressFile).Trim();
                for (int i = 0; i < done.Length && i < s.Length; i++) done[i] = s[i] == '1';
            }
            catch (Exception) { /* first run */ }
        }

        void SaveProgress()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ProgressFile));
                var c = new char[done.Length];
                for (int i = 0; i < c.Length; i++) c[i] = done[i] ? '1' : '0';
                File.WriteAllText(ProgressFile, new string(c));
            }
            catch (Exception) { /* read-only profile: progress just isn't saved */ }
        }

        void ShowTitle(int select)
        {
            menuSel = select;
            level = new Level(menuSel);          // the highlighted level is the backdrop
            Director.StartLevel(-1);
            state = State.Title;
            stateTime = titleTime = 0f;
        }

        Rectangle TileRect(int i)
        {
            int col = i % Cols, row = i / Cols;
            int x0 = (Gfx.W - (Cols * TileW + (Cols - 1) * TileGap)) / 2;
            return new Rectangle(x0 + col * (TileW + TileGap), GridY + row * (TileH + TileGap), TileW, TileH);
        }

        Point MousePos()
        {
            var bb = GraphicsDevice.PresentationParameters;
            float s = MathF.Min(bb.BackBufferWidth / (float)Gfx.W, bb.BackBufferHeight / (float)Gfx.H);
            float ox = (bb.BackBufferWidth - Gfx.W * s) / 2f, oy = (bb.BackBufferHeight - Gfx.H * s) / 2f;
            return new Point((int)((mouse.X - ox) / s), (int)((mouse.Y - oy) / s));
        }

        void UpdateTitle(float dt)
        {
            titleTime += dt;
            int sel = menuSel;
            bool left = Pressed(Keys.Left) || Pressed(Keys.A) || PadPressed(Buttons.DPadLeft);
            bool right = Pressed(Keys.Right) || Pressed(Keys.D) || PadPressed(Buttons.DPadRight);
            bool up = Pressed(Keys.Up) || Pressed(Keys.W) || PadPressed(Buttons.DPadUp);
            bool down = Pressed(Keys.Down) || Pressed(Keys.S) || PadPressed(Buttons.DPadDown);
            // left stick, one step per flick
            float sx = pad.ThumbSticks.Left.X, sy = pad.ThumbSticks.Left.Y, px = prevPad.ThumbSticks.Left.X, py = prevPad.ThumbSticks.Left.Y;
            if (sx < -0.6f && px >= -0.6f) left = true;
            if (sx > 0.6f && px <= 0.6f) right = true;
            if (sy > 0.6f && py <= 0.6f) up = true;
            if (sy < -0.6f && py >= -0.6f) down = true;
            if (PadPressed(Buttons.LeftShoulder) || Pressed(Keys.PageDown)) left = true;
            if (PadPressed(Buttons.RightShoulder) || Pressed(Keys.PageUp)) right = true;

            if (left) sel = (sel + LevelDef.Count - 1) % LevelDef.Count;
            if (right) sel = (sel + 1) % LevelDef.Count;
            if (up) sel = (sel + LevelDef.Count - Cols) % LevelDef.Count;
            if (down) sel = (sel + Cols) % LevelDef.Count;

            bool click = false;
            if (mouse.X != prevMouse.X || mouse.Y != prevMouse.Y || mouse.LeftButton == ButtonState.Pressed)
            {
                var m = MousePos();
                for (int i = 0; i < LevelDef.Count; i++)
                    if (TileRect(i).Contains(m)) { sel = i; click = mouse.LeftButton == ButtonState.Pressed && prevMouse.LeftButton == ButtonState.Released; }
            }

            if (sel != menuSel)
            {
                Sfx.Tick();
                menuSel = sel;
                level = new Level(menuSel);
            }
            level.Update(dt, 0f, false, false);

            bool start = Pressed(Keys.Enter) || Pressed(Keys.Space) || PadPressed(Buttons.A) || PadPressed(Buttons.Start) || PadPressed(settings.Jump) || click;
            if (start) { Sfx.Select(); LoadLevel(menuSel); }
            if (Pressed(Keys.Escape)) Exit();
        }

        void DrawTitle()
        {
            Gfx.ScreenRect(0, 0, Gfx.W, Gfx.H, new Color(0.02f, 0.04f, 0.12f, 0.62f));
            float bob = MathF.Sin(titleTime * 2f) * 4f;
            Gfx.Text("FROSTBITE RUN", Gfx.W / 2f, 60 + bob, 12, new Color(0.87f, 0.95f, 1f), 1);
            Gfx.Text("A SNOWY SIDE-SCROLLER IN 12 LEVELS", Gfx.W / 2f, 175, 3, new Color(1f, 0.85f, 0.5f), 1);
            Gfx.Text("SELECT A LEVEL", Gfx.W / 2f, 240, 4, Color.White, 1);

            for (int i = 0; i < LevelDef.Count; i++)
            {
                var r = TileRect(i);
                var d = LevelDef.Get(i);
                bool sel = i == menuSel;
                if (sel) { int g = 5 + (int)(MathF.Sin(titleTime * 6f) * 1.5f); Gfx.ScreenRect(r.X - g, r.Y - g, r.Width + 2 * g, r.Height + 2 * g, new Color(1f, 0.9f, 0.45f)); }
                Gfx.ScreenRect(r.X, r.Y, r.Width, r.Height, Gfx.Lerp(d.SkyBottom, Color.Black, sel ? 0.1f : 0.35f));
                Gfx.ScreenRect(r.X, r.Y + r.Height - 22, r.Width, 22, Gfx.Lerp(d.GroundColor, Color.Black, sel ? 0f : 0.3f));
                Gfx.Text((i + 1).ToString(), r.X + 14, r.Y + 10, 5, sel ? Color.White : new Color(0.8f, 0.88f, 0.98f), 0);
                string name = d.Name.Substring(d.Name.IndexOf(' ') + 1);
                Gfx.Text(name, r.X + 14, r.Y + r.Height - 17, 2, Color.White, 0);
                if (done[i]) Gfx.Text("DONE", r.X + r.Width - 12, r.Y + 14, 2, new Color(0.5f, 1f, 0.6f), 2);
                // difficulty pips
                int pips = 1 + i * 5 / (LevelDef.Count - 1);
                for (int p = 0; p < 6; p++)
                    Gfx.ScreenRect(r.X + r.Width - 14 - (5 - p) * 10 - 8, r.Y + 42, 8, 8, p < pips ? Gfx.Lerp(new Color(0.5f, 0.85f, 1f), new Color(1f, 0.3f, 0.2f), i / 11f) : new Color(0f, 0f, 0f, 0.4f));
            }

            string hint = padIndex >= 0 ? "D-PAD / STICK: CHOOSE    A: PLAY    BACK: CONTROLLER SETUP" : "ARROWS OR MOUSE: CHOOSE    ENTER / SPACE / CLICK: PLAY    ESC: QUIT";
            Gfx.Text(hint, Gfx.W / 2f, 660, 2, new Color(0.75f, 0.91f, 1f), 1);
            Gfx.Text("H: AI " + (Director.Enabled ? "ON" : "OFF") + "    M: MUTE    F1: CONTROLLER SETUP", Gfx.W / 2f, 686, 2, new Color(0.6f, 1f, 0.8f), 1);
            if (setup.Open) setup.Draw();
        }

        readonly GraphicsDeviceManager graphics;
        SpriteBatch sb;
        RenderTarget2D target;       // the game is drawn at 1280x720 and letterboxed into the window
        Level level;
        int levelIndex;
        State state;
        float stateTime, introTime;
        string deathMsg = "";
        static int deaths;
        KeyboardState prev, cur;
        GamePadState pad, prevPad;
        int padIndex = -1;
        float rumbleTime;
        readonly ControlSettings settings;
        readonly ControllerSetup setup;

        // normal alpha blending that leaves the render target's own alpha at 1 (so screenshots are opaque)
        static readonly BlendState AlphaKeep = new BlendState
        {
            ColorSourceBlend = Blend.SourceAlpha,
            ColorDestinationBlend = Blend.InverseSourceAlpha,
            AlphaSourceBlend = Blend.Zero,
            AlphaDestinationBlend = Blend.One
        };

        // optional command line, handy for automated checks:
        //   --level 2  --x 40  --run  --kill  --frames 120  --shot out.png
        readonly string[] args;
        int startLevel, shotFrames = -1, frameCount;
        float startX = float.NaN;
        string shotPath;
        bool autoRun, autoKill, openSetup;
        string dumpSfx;

        public FrostbiteGame(string[] args)
        {
            this.args = args;
            graphics = new GraphicsDeviceManager(this)
            {
                PreferredBackBufferWidth = Gfx.W,
                PreferredBackBufferHeight = Gfx.H
            };
            Window.Title = "Frostbite Run";
            Window.AllowUserResizing = true;
            IsMouseVisible = true;
            ParseArgs();
            settings = ControlSettings.Load();
            setup = new ControllerSetup(settings) { ApplyVolume = ApplyVolume };
        }

        bool muted;

        void ApplyVolume()
        {
            try { SoundEffect.MasterVolume = muted ? 0f : settings.Volume; }
            catch (Exception) { /* no audio device */ }
        }

        protected override void OnExiting(object sender, ExitingEventArgs args)
        {
            Rumble(0f);   // never leave the pad buzzing
            base.OnExiting(sender, args);
        }

        void ParseArgs()
        {
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--level": levelArg = true; startLevel = Math.Clamp(int.Parse(args[++i]) - 1, 0, LevelDef.Count - 1); break;
                    case "--x": startX = float.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--frames": shotFrames = int.Parse(args[++i]); break;
                    case "--shot": shotPath = args[++i]; break;
                    case "--run": autoRun = true; break;
                    case "--kill": autoKill = true; break;
                    case "--setup": openSetup = true; break;
                    case "--dumpsfx": dumpSfx = args[++i]; break;
                }
            }
        }

        protected override void LoadContent()
        {
            sb = new SpriteBatch(GraphicsDevice);
            Gfx.Init(GraphicsDevice, sb);
            Sfx.Init();
            Taunts.Init();
            ApplyVolume();
            if (dumpSfx != null)
            {
                File.WriteAllText(Path.Combine(dumpSfx, "report.txt"), Sfx.Dump(dumpSfx));
                Environment.Exit(0);
            }
            target = new RenderTarget2D(GraphicsDevice, Gfx.W, Gfx.H);
            LoadProgress();
            if (levelArg) LoadLevel(startLevel); else ShowTitle(FirstUnfinished());
            if (openSetup) setup.Show();
            if (!float.IsNaN(startX))
            {
                level.Player.X = startX;
                level.Player.Y = level.Def.GroundY(startX) + 1f;
                level.SnapCamera();
            }
        }

        int FirstUnfinished()
        {
            for (int i = 0; i < done.Length; i++) if (!done[i]) return i;
            return 0;
        }

        void LoadLevel(int index)
        {
            Taunts.Clear();
            levelIndex = index;
            level = new Level(index);
            Director.StartLevel(index);
            state = State.Play;
            stateTime = introTime = 0f;
        }

        bool Pressed(Keys k) { return cur.IsKeyDown(k) && prev.IsKeyUp(k); }

        // ------------------------------------------------------------------ gamepad

        /// <summary>Uses the first connected controller (any of the four slots).</summary>
        void ReadPad()
        {
            prevPad = pad;
            padIndex = -1;
            for (int i = 0; i < 4; i++)
            {
                if (GamePad.GetState(i).IsConnected) { padIndex = i; break; }
            }
            pad = padIndex >= 0 ? GamePad.GetState(padIndex, GamePadDeadZone.None) : default(GamePadState);
        }

        bool PadPressed(Buttons b) { return padIndex >= 0 && pad.IsButtonDown(b) && prevPad.IsButtonUp(b); }
        bool PadHeld(Buttons b) { return padIndex >= 0 && pad.IsButtonDown(b); }

        /// <summary>Left stick (with our own dead zone, rescaled so it ramps up smoothly) or the dpad.</summary>
        float PadMove()
        {
            if (padIndex < 0) return 0f;
            float x = pad.ThumbSticks.Left.X, dz = settings.DeadZone;
            float ax = MathF.Abs(x);
            float stick = ax < dz ? 0f : MathF.Sign(x) * MathF.Min(1f, (ax - dz) / (1f - dz));
            float dpad = (pad.IsButtonDown(Buttons.DPadRight) ? 1f : 0f) - (pad.IsButtonDown(Buttons.DPadLeft) ? 1f : 0f);
            return MathF.Abs(dpad) > MathF.Abs(stick) ? dpad : stick;
        }

        string PadName()
        {
            if (padIndex < 0) return "";
            var caps = GamePad.GetCapabilities(padIndex);
            string n = string.IsNullOrWhiteSpace(caps.DisplayName) ? caps.GamePadType.ToString() : caps.DisplayName;
            return n.Length > 40 ? n.Substring(0, 40) : n;
        }

        void Rumble(float strength)
        {
            if (padIndex >= 0) GamePad.SetVibration(padIndex, strength, strength);
            if (strength <= 0f) rumbleTime = 0f;
        }

        protected override void Update(GameTime gameTime)
        {
            const float dt = 1f / 60f;
            prev = cur;
            cur = Keyboard.GetState();
            ReadPad();

            if (rumbleTime > 0f && (rumbleTime -= dt) <= 0f) Rumble(0f);

            // ---- controller setup screen (pauses the game while open)
            if (setup.Open)
            {
                setup.Connected = padIndex >= 0;
                setup.PadName = PadName();
                setup.Update(cur, prev, pad, prevPad, dt);
                base.Update(gameTime);
                return;
            }
            if (Pressed(Keys.F1) || PadPressed(Buttons.Back))
            {
                Rumble(0f);
                setup.Connected = padIndex >= 0;
                setup.PadName = PadName();
                setup.Show();
                base.Update(gameTime);
                return;
            }

            prevMouse = mouse;
            mouse = Mouse.GetState();
            if (Pressed(Keys.M)) { muted = !muted; ApplyVolume(); }
            if (Pressed(Keys.V)) { Taunts.Enabled = !Taunts.Enabled; if (!Taunts.Enabled) Taunts.Clear(); }
            Taunts.Update(dt);
            if (Pressed(Keys.H)) { Director.Enabled = !Director.Enabled; Sfx.Tick(); }

            if (state == State.Title)
            {
                UpdateTitle(dt);
                base.Update(gameTime);
                return;
            }

            stateTime += dt;
            introTime += dt;

            if (Pressed(Keys.Escape)) { ShowTitle(levelIndex); base.Update(gameTime); return; }
            if (Pressed(Keys.R) || PadPressed(settings.Restart)) LoadLevel(levelIndex);
            for (int k = 0; k < 9; k++) if (Pressed(Keys.D1 + k)) LoadLevel(k);          // 1-9
            if (Pressed(Keys.D0)) LoadLevel(9);                                           // 0 = level 10
            if (Pressed(Keys.OemMinus)) LoadLevel(10);                                    // - = level 11
            if (Pressed(Keys.OemPlus)) LoadLevel(11);                                     // = = level 12
            if (Pressed(Keys.PageUp)) LoadLevel((levelIndex + 1) % LevelDef.Count);
            if (Pressed(Keys.PageDown)) LoadLevel((levelIndex + LevelDef.Count - 1) % LevelDef.Count);
            if (PadPressed(Buttons.LeftShoulder)) LoadLevel((levelIndex + LevelDef.Count - 1) % LevelDef.Count);
            if (PadPressed(Buttons.RightShoulder)) LoadLevel((levelIndex + 1) % LevelDef.Count);

            float move = 0f;
            if (cur.IsKeyDown(Keys.Left) || cur.IsKeyDown(Keys.A)) move -= 1f;
            if (cur.IsKeyDown(Keys.Right) || cur.IsKeyDown(Keys.D)) move += 1f;
            float padMove = PadMove();
            if (MathF.Abs(padMove) > MathF.Abs(move)) move = padMove;   // analog stick or dpad
            if (autoRun) move = 1f;
            bool jumpPressed = Pressed(Keys.Space) || Pressed(Keys.Up) || Pressed(Keys.W) || PadPressed(settings.Jump);
            bool jumpHeld = cur.IsKeyDown(Keys.Space) || cur.IsKeyDown(Keys.Up) || cur.IsKeyDown(Keys.W) || PadHeld(settings.Jump);
            bool confirm = Pressed(Keys.Space) || Pressed(Keys.Enter) || PadPressed(Buttons.A) || PadPressed(Buttons.Start) || PadPressed(settings.Jump);

            if (autoKill && frameCount == 30) level.Kill("Test death");

            level.Update(dt, state == State.Play ? move : 0f, state == State.Play && jumpPressed, jumpHeld);

            switch (state)
            {
                case State.Play:
                    if (level.Player.Dead)
                    {
                        state = State.Dead; stateTime = 0f; deathMsg = level.DeathReason; deaths++;
                        Taunts.OnDeath(levelIndex, deathMsg);
                        if (settings.Rumble && padIndex >= 0) { Rumble(0.8f); rumbleTime = 0.35f; }
                    }
                    else if (level.Completed)
                    {
                        state = levelIndex >= LevelDef.Count - 1 ? State.Win : State.Complete;
                        stateTime = 0f;
                        Director.OnComplete();
                        done[levelIndex] = true; SaveProgress();
                        if (state == State.Win) Sfx.Win(); else Sfx.Complete();
                        Taunts.OnComplete(state == State.Win);
                    }
                    break;
                case State.Dead:
                    if (stateTime > 0.7f && confirm) LoadLevel(levelIndex);
                    break;
                case State.Complete:
                    if (stateTime > MathF.Max(1.5f, Taunts.Hold) || (stateTime > 1.5f && confirm)) LoadLevel(levelIndex + 1);
                    break;
                case State.Win:
                    if (stateTime > 1f && confirm) { deaths = 0; ShowTitle(0); }
                    break;
            }

            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            // ---- game + HUD into the fixed-size render target
            GraphicsDevice.SetRenderTarget(target);
            GraphicsDevice.Clear(level.Def.SkyBottom);
            sb.Begin(SpriteSortMode.Deferred, AlphaKeep, SamplerState.LinearClamp);
            level.Draw();
            sb.End();

            sb.Begin(SpriteSortMode.Deferred, AlphaKeep, SamplerState.PointClamp);
            if (state == State.Title) DrawTitle(); else DrawHud();
            sb.End();

            // ---- letterbox it into the window
            GraphicsDevice.SetRenderTarget(null);
            GraphicsDevice.Clear(Color.Black);
            var bb = GraphicsDevice.PresentationParameters;
            float s = MathF.Min(bb.BackBufferWidth / (float)Gfx.W, bb.BackBufferHeight / (float)Gfx.H);
            int w = (int)(Gfx.W * s), h = (int)(Gfx.H * s);
            var dest = new Rectangle((bb.BackBufferWidth - w) / 2, (bb.BackBufferHeight - h) / 2, w, h);
            sb.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp);
            sb.Draw(target, dest, Color.White);
            sb.End();

            frameCount++;
            if (shotFrames >= 0 && frameCount >= shotFrames)
            {
                if (shotPath != null)
                    using (var fs = File.Create(shotPath)) target.SaveAsPng(fs, Gfx.W, Gfx.H);
                Exit();
            }

            base.Draw(gameTime);
        }

        // ------------------------------------------------------------------ HUD

        void DrawHud()
        {
            var d = level.Def;
            Gfx.Text(d.Name, 20, 14, 4, Color.White, 0);
            Gfx.Text("Level " + (levelIndex + 1) + " / " + LevelDef.Count, 20, 52, 2, new Color(0.75f, 0.91f, 1f), 0);
            // the adaptive "AI" threat meter
            {
                float h = Director.Effective;
                var hot = Gfx.Lerp(new Color(0.45f, 0.8f, 1f), new Color(1f, 0.3f, 0.2f), h);
                Gfx.Text(Director.Enabled ? "AI: " + Director.Label : "AI: OFF (H)", 20, 76, 2, hot, 0);
                Gfx.ScreenRect(20, 98, 160, 8, new Color(0f, 0f, 0f, 0.45f));
                Gfx.ScreenRect(20, 98, (int)(160 * h), 8, hot);
            }
            Gfx.Text("Deaths: " + deaths, Gfx.W - 20, 16, 3, new Color(0.75f, 0.91f, 1f), 2);
            if (muted) Gfx.Text("Muted (M)", Gfx.W - 20, 48, 2, new Color(1f, 0.7f, 0.35f), 2);

            if (introTime < 4f && state == State.Play)
            {
                float a = MathHelper.Clamp(4f - introTime, 0f, 1f);
                Gfx.Text(d.Name, Gfx.W / 2f, 200, 9, Gfx.WithA(new Color(0.87f, 0.95f, 1f), a), 1);
                Gfx.Text(d.Hint, Gfx.W / 2f, 290, 3, Gfx.WithA(new Color(1f, 0.85f, 0.5f), a), 1);
                if (levelIndex == 0)
                {
                    var white = Gfx.WithA(Color.White, a);
                    Gfx.Text("Move: Arrows / A D     Jump: Space / W / Up", Gfx.W / 2f, 350, 3, white, 1);
                    Gfx.Text("Press jump again in mid-air to double jump", Gfx.W / 2f, 385, 3, white, 1);
                    Gfx.Text("R: restart   M: mute   H: AI on/off   Esc: level select", Gfx.W / 2f, 420, 3, white, 1);
                    Gfx.Text("Levels: 1-9, 0, -, =  or PageUp / PageDown  (12 in all, each harder)", Gfx.W / 2f, 450, 3, white, 1);
                    Gfx.Text("Gamepad: stick or dpad, A to jump   Back or F1: controller setup", Gfx.W / 2f, 500, 3, Gfx.WithA(new Color(0.6f, 1f, 0.8f), a), 1);
                }
            }

            if (state == State.Dead)
            {
                Gfx.ScreenRect(0, 0, Gfx.W, Gfx.H, new Color(0.02f, 0.04f, 0.1f, 0.45f));
                Gfx.Text("You died", Gfx.W / 2f, 220, 12, new Color(1f, 0.42f, 0.42f), 1);
                Gfx.Text(deathMsg, Gfx.W / 2f, 330, 4, new Color(0.9f, 0.95f, 1f), 1);
                if (Taunts.Visible) Gfx.Text("\"" + Taunts.Line + "\"", Gfx.W / 2f, 372, 3, new Color(1f, 0.78f, 0.4f), 1);
                if (stateTime > 0.7f) Gfx.Text("Press Space or R to try again", Gfx.W / 2f, 410, 4, Color.White, 1);
            }
            else if (state == State.Complete)
            {
                Gfx.Text("Level complete!", Gfx.W / 2f, 250, 10, new Color(1f, 0.9f, 0.45f), 1);
                if (Taunts.Visible) Gfx.Text("\"" + Taunts.Line + "\"", Gfx.W / 2f, 360, 3, new Color(1f, 0.55f, 0.4f), 1);
            }
            else if (state == State.Win)
            {
                Gfx.ScreenRect(0, 0, Gfx.W, Gfx.H, new Color(0.02f, 0.04f, 0.1f, 0.55f));
                Gfx.Text("You escaped the frost!", Gfx.W / 2f, 200, 9, new Color(1f, 0.9f, 0.45f), 1);
                Gfx.Text("Total deaths: " + deaths, Gfx.W / 2f, 320, 5, Color.White, 1);
                if (Taunts.Visible) Gfx.Text("\"" + Taunts.Line + "\"", Gfx.W / 2f, 270, 3, new Color(1f, 0.55f, 0.4f), 1);
                if (stateTime > 1f) Gfx.Text("Press Space to play again", Gfx.W / 2f, 400, 4, Color.White, 1);
            }

            if (setup.Open) setup.Draw();
        }
    }
}
