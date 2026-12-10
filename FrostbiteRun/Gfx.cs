using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FrostbiteRun
{
    /// <summary>
    /// All drawing helpers. Every texture is generated in code (no content pipeline).
    /// World coordinates: 1 unit = S pixels, +Y is UP (same convention as the Unity version).
    /// </summary>
    public static class Gfx
    {
        public const int W = 1280, H = 720;
        public const float S = 58f;                 // pixels per world unit (view is ~22 x 12.4 units)

        public static SpriteBatch SB;
        public static Texture2D Pixel, Circle, Tri, FontTex;
        public static float CamX, CamY;             // camera centre in world units

        const string FontChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.,:!-/'()+?><[]_= ";

        // 5x7 bitmap font, 7 rows per glyph (low 5 bits), same order as FontChars
        static readonly byte[] FontData =
        {
            0x0E,0x11,0x11,0x1F,0x11,0x11,0x11, 0x1E,0x11,0x11,0x1E,0x11,0x11,0x1E, 0x0E,0x11,0x10,0x10,0x10,0x11,0x0E,
            0x1E,0x11,0x11,0x11,0x11,0x11,0x1E, 0x1F,0x10,0x10,0x1E,0x10,0x10,0x1F, 0x1F,0x10,0x10,0x1E,0x10,0x10,0x10,
            0x0E,0x11,0x10,0x17,0x11,0x11,0x0F, 0x11,0x11,0x11,0x1F,0x11,0x11,0x11, 0x0E,0x04,0x04,0x04,0x04,0x04,0x0E,
            0x07,0x02,0x02,0x02,0x02,0x12,0x0C, 0x11,0x12,0x14,0x18,0x14,0x12,0x11, 0x10,0x10,0x10,0x10,0x10,0x10,0x1F,
            0x11,0x1B,0x15,0x15,0x11,0x11,0x11, 0x11,0x19,0x15,0x13,0x11,0x11,0x11, 0x0E,0x11,0x11,0x11,0x11,0x11,0x0E,
            0x1E,0x11,0x11,0x1E,0x10,0x10,0x10, 0x0E,0x11,0x11,0x11,0x15,0x12,0x0D, 0x1E,0x11,0x11,0x1E,0x14,0x12,0x11,
            0x0F,0x10,0x10,0x0E,0x01,0x01,0x1E, 0x1F,0x04,0x04,0x04,0x04,0x04,0x04, 0x11,0x11,0x11,0x11,0x11,0x11,0x0E,
            0x11,0x11,0x11,0x11,0x11,0x0A,0x04, 0x11,0x11,0x11,0x15,0x15,0x1B,0x11, 0x11,0x11,0x0A,0x04,0x0A,0x11,0x11,
            0x11,0x11,0x0A,0x04,0x04,0x04,0x04, 0x1F,0x01,0x02,0x04,0x08,0x10,0x1F,
            // 0-9
            0x0E,0x11,0x13,0x15,0x19,0x11,0x0E, 0x04,0x0C,0x04,0x04,0x04,0x04,0x0E, 0x0E,0x11,0x01,0x02,0x04,0x08,0x1F,
            0x1F,0x02,0x04,0x02,0x01,0x11,0x0E, 0x02,0x06,0x0A,0x12,0x1F,0x02,0x02, 0x1F,0x10,0x1E,0x01,0x01,0x11,0x0E,
            0x06,0x08,0x10,0x1E,0x11,0x11,0x0E, 0x1F,0x01,0x02,0x04,0x08,0x08,0x08, 0x0E,0x11,0x11,0x0E,0x11,0x11,0x0E,
            0x0E,0x11,0x11,0x0F,0x01,0x02,0x0C,
            // . , : ! - / ' ( ) + ?
            0x00,0x00,0x00,0x00,0x00,0x0C,0x0C, 0x00,0x00,0x00,0x00,0x0C,0x04,0x08, 0x00,0x0C,0x0C,0x00,0x0C,0x0C,0x00,
            0x04,0x04,0x04,0x04,0x04,0x00,0x04, 0x00,0x00,0x00,0x1F,0x00,0x00,0x00, 0x01,0x02,0x02,0x04,0x08,0x08,0x10,
            0x04,0x04,0x08,0x00,0x00,0x00,0x00, 0x02,0x04,0x08,0x08,0x08,0x04,0x02, 0x08,0x04,0x02,0x02,0x02,0x04,0x08,
            0x00,0x04,0x04,0x1F,0x04,0x04,0x00, 0x0E,0x11,0x01,0x02,0x04,0x00,0x04,
            // > < [ ] _ =
            0x10,0x08,0x04,0x02,0x04,0x08,0x10, 0x01,0x02,0x04,0x08,0x04,0x02,0x01, 0x0E,0x08,0x08,0x08,0x08,0x08,0x0E,
            0x0E,0x02,0x02,0x02,0x02,0x02,0x0E, 0x00,0x00,0x00,0x00,0x00,0x00,0x1F, 0x00,0x00,0x1F,0x00,0x1F,0x00,0x00,
            // space
            0x00,0x00,0x00,0x00,0x00,0x00,0x00
        };

        public static void Init(GraphicsDevice gd, SpriteBatch sb)
        {
            SB = sb;
            Pixel = new Texture2D(gd, 1, 1);
            Pixel.SetData(new[] { Color.White });
            Circle = MakeTexture(gd, 64, (x, y, n) =>
            {
                float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f;
                return Math.Clamp(n / 2f - MathF.Sqrt(dx * dx + dy * dy), 0f, 1f);
            });
            // apex at the TOP (texture row 0), widening downward
            Tri = MakeTexture(gd, 64, (x, y, n) =>
            {
                float half = (n / 2f) * ((y + 0.5f) / n);
                float d = MathF.Abs(x + 0.5f - n / 2f);
                return Math.Clamp(half - d + 0.5f, 0f, 1f);
            });

            int count = FontChars.Length;
            FontTex = new Texture2D(gd, count * 6, 7);
            var px = new Color[count * 6 * 7];
            for (int g = 0; g < count; g++)
                for (int row = 0; row < 7; row++)
                    for (int col = 0; col < 5; col++)
                        if ((FontData[g * 7 + row] & (0x10 >> col)) != 0)
                            px[row * count * 6 + g * 6 + col] = Color.White;
            FontTex.SetData(px);
        }

        static Texture2D MakeTexture(GraphicsDevice gd, int n, Func<int, int, int, float> alpha)
        {
            var t = new Texture2D(gd, n, n);
            var data = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    data[y * n + x] = new Color((byte)255, (byte)255, (byte)255, (byte)(alpha(x, y, n) * 255f));
            t.SetData(data);
            return t;
        }

        // ---------------------------------------------------------------- colour helpers
        public static Color Hex(string hex)
        {
            hex = hex.TrimStart('#');
            return new Color(Convert.ToByte(hex.Substring(0, 2), 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16));
        }

        /// <summary>Same colour with a new alpha (0..1). Colour channels are NOT scaled.</summary>
        public static Color WithA(Color c, float a)
        {
            return new Color(c.R, c.G, c.B, (byte)(Math.Clamp(a, 0f, 1f) * 255f));
        }

        public static Color Lerp(Color a, Color b, float t) { return Color.Lerp(a, b, Math.Clamp(t, 0f, 1f)); }

        // ---------------------------------------------------------------- world drawing
        public static Vector2 ToScreen(float wx, float wy)
        {
            return new Vector2((wx - CamX) * S + W / 2f, H / 2f - (wy - CamY) * S);
        }

        static bool Visible(Vector2 p, float wPx, float hPx, bool rotated = false)
        {
            float hx = wPx / 2f + 4f, hy = hPx / 2f + 4f;
            if (rotated) hx = hy = MathF.Sqrt(wPx * wPx + hPx * hPx) / 2f + 4f;
            return p.X + hx > 0 && p.X - hx < W && p.Y + hy > 0 && p.Y - hy < H;
        }

        /// <summary>Centred rectangle (world units). rot is counter-clockwise radians.</summary>
        public static void Rect(float cx, float cy, float w, float h, Color c, float rot = 0f)
        {
            var p = ToScreen(cx, cy);
            if (!Visible(p, w * S, h * S, rot != 0f)) return;
            SB.Draw(Pixel, p, null, c, -rot, new Vector2(0.5f, 0.5f), new Vector2(w * S, h * S), SpriteEffects.None, 0f);
        }

        /// <summary>Triangle with apex up (flip = apex down), centred on (cx, cy).</summary>
        public static void Triangle(float cx, float cy, float w, float h, Color c, bool flip = false, float rot = 0f)
        {
            var p = ToScreen(cx, cy);
            if (!Visible(p, w * S, h * S, rot != 0f)) return;
            SB.Draw(Tri, p, null, c, -rot, new Vector2(32f, 32f), new Vector2(w * S / 64f, h * S / 64f),
                flip ? SpriteEffects.FlipVertically : SpriteEffects.None, 0f);
        }

        public static void Disc(float cx, float cy, float w, float h, Color c)
        {
            var p = ToScreen(cx, cy);
            if (!Visible(p, w * S, h * S)) return;
            SB.Draw(Circle, p, null, c, 0f, new Vector2(32f, 32f), new Vector2(w * S / 64f, h * S / 64f), SpriteEffects.None, 0f);
        }

        // ---------------------------------------------------------------- screen-space drawing (HUD)
        public static void ScreenRect(float x, float y, float w, float h, Color c)
        {
            SB.Draw(Pixel, new Vector2(x, y), null, c, 0f, Vector2.Zero, new Vector2(w, h), SpriteEffects.None, 0f);
        }

        public static float TextWidth(string s, float scale) { return MathF.Max(0f, s.Length * 6f * scale - scale); }

        /// <summary>align: 0 = left, 1 = centre, 2 = right (x is the anchor). Drawn with a soft drop shadow.</summary>
        public static void Text(string s, float x, float y, float scale, Color c, int align = 1)
        {
            s = s.ToUpperInvariant();
            float w = TextWidth(s, scale);
            float x0 = align == 1 ? x - w / 2f : align == 2 ? x - w : x;
            DrawGlyphs(s, x0 + scale * 0.7f, y + scale * 0.7f, scale, WithA(Color.Black, 0.55f * c.A / 255f));
            DrawGlyphs(s, x0, y, scale, c);
        }

        static void DrawGlyphs(string s, float x, float y, float scale, Color c)
        {
            for (int i = 0; i < s.Length; i++)
            {
                int g = FontChars.IndexOf(s[i]);
                if (g < 0 || s[i] == ' ') continue;
                SB.Draw(FontTex, new Vector2(MathF.Round(x + i * 6f * scale), MathF.Round(y)), new Rectangle(g * 6, 0, 5, 7), c, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }
        }
    }
}
