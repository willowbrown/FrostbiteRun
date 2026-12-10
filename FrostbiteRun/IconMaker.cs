using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace FrostbiteRun
{
    /// <summary>
    /// Draws the program icon in code (a 32x32 pixel-art scene: night sky, hanging icicles, the runner in the snow)
    /// and writes it as a multi-size .ico (16 to 256 px, PNG-compressed). Run: FrostbiteRun.exe --icon FrostbiteRun.ico
    /// </summary>
    public static class IconMaker
    {
        const int G = 32;   // art grid

        // ---- the art, as a function of grid cell -> RGBA
        static uint Rgb(int hex, int a = 255) { return (uint)(a << 24 | hex); }

        static uint Cell(int x, int y)
        {
            // rounded-square mask
            const int r = 6;
            int cx = Math.Min(Math.Max(x, r), G - 1 - r), cy = Math.Min(Math.Max(y, r), G - 1 - r);
            int dx = x - cx, dy = y - cy;
            if (dx * dx + dy * dy > r * r + 2) return 0;

            // snow ground
            if (y >= 25) return y == 25 ? Rgb(0xffffff) : (y >= 29 ? Rgb(0xb9d6f0) : Rgb(0xe8f4ff));

            // runner (6 wide, from y=15 to y=24)
            if (x >= 14 && x <= 17)
            {
                if (y == 13 && (x == 15 || x == 16)) return Rgb(0xffffff);       // pom-pom
                if (y == 14 || y == 15) return Rgb(0x1f3a7a);                    // beanie
                if (y == 16) return (x == 14 || x == 15) ? Rgb(0xf4c9a0) : Rgb(0xf4c9a0);
                if (y == 17) return Rgb(0xf4c9a0);
                if (y == 18) return Rgb(0xffcf33);                               // scarf
            }
            if (x >= 13 && x <= 18 && y >= 19 && y <= 22) return (x == 13 || x == 18) && y == 19 ? Rgb(0xffcf33) : Rgb(0xdc3a30);   // coat
            if (x >= 14 && x <= 17 && (y == 23 || y == 24)) return (x == 15 || x == 16) && y == 24 ? Rgb(0x14203d) : Rgb(0x2a3f6e);   // legs
            if (y == 16 && (x == 13)) return Rgb(0xffcf33);

            // hanging icicles
            int[,] ic = { { 3, 9, 5 }, { 8, 12, 3 }, { 24, 13, 4 }, { 28, 8, 3 }, { 20, 10, 2 }, { 12, 7, 2 } };   // cx, length, half-width
            for (int i = 0; i < ic.GetLength(0); i++)
            {
                int icx = ic[i, 0], len = ic[i, 1], hw = ic[i, 2];
                int top = 0;
                if (y < top || y >= len) continue;
                int width = (int)Math.Round(hw * (1.0 - (double)y / len));
                if (width < 0) continue;
                int half = Math.Max(0, width / 2);
                if (Math.Abs(x - icx) <= half && !(width == 0 && x != icx))
                    return x < icx ? Rgb(0xeafaff) : (x == icx ? Rgb(0xbfe8ff) : Rgb(0x7cc4ea));
            }

            // a few snowflakes
            if ((x == 6 && y == 17) || (x == 26 && y == 20) || (x == 22 && y == 15) || (x == 9 && y == 22) || (x == 29 && y == 14))
                return Rgb(0xffffff);

            // night-sky gradient
            double t = y / 25.0;
            int rr = (int)(0x0c + (0x2e - 0x0c) * t), gg = (int)(0x1a + (0x5e - 0x1a) * t), bb = (int)(0x40 + (0xa4 - 0x40) * t);
            return Rgb(rr << 16 | gg << 8 | bb);
        }

        static uint Sample(int size, int px, int py)
        {
            // 2x2 supersample (nearest cell) so small sizes average neighbouring art cells
            double a = 0, r = 0, g = 0, b = 0;
            for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                {
                    int gx = Math.Min(G - 1, (int)((px + (sx + 0.5) / 2.0) * G / size));
                    int gy = Math.Min(G - 1, (int)((py + (sy + 0.5) / 2.0) * G / size));
                    uint c = Cell(gx, gy);
                    double al = (c >> 24) / 255.0;
                    a += al; r += ((c >> 16) & 255) * al; g += ((c >> 8) & 255) * al; b += (c & 255) * al;
                }
            if (a <= 0) return 0;
            return (uint)(Math.Round(a / 4 * 255)) << 24 | (uint)Math.Round(r / a) << 16 | (uint)Math.Round(g / a) << 8 | (uint)Math.Round(b / a);
        }

        // ---- minimal PNG writer (RGBA8)

        static uint[] crcTable;
        static uint Crc(byte[] d, int off, int len)
        {
            if (crcTable == null)
            {
                crcTable = new uint[256];
                for (uint n = 0; n < 256; n++) { uint c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; crcTable[n] = c; }
            }
            uint crc = 0xFFFFFFFFu;
            for (int i = off; i < off + len; i++) crc = crcTable[(crc ^ d[i]) & 255] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }

        static void Chunk(Stream s, string type, byte[] data)
        {
            var buf = new byte[4 + data.Length];
            Encoding.ASCII.GetBytes(type).CopyTo(buf, 0);
            data.CopyTo(buf, 4);
            WriteBE(s, (uint)data.Length);
            s.Write(buf, 0, buf.Length);
            WriteBE(s, Crc(buf, 0, buf.Length));
        }

        static void WriteBE(Stream s, uint v) { s.Write(new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v }, 0, 4); }

        public static byte[] Png(int size)
        {
            var raw = new byte[size * (size * 4 + 1)];
            int o = 0;
            for (int y = 0; y < size; y++)
            {
                raw[o++] = 0;
                for (int x = 0; x < size; x++)
                {
                    uint c = Sample(size, x, y);
                    raw[o++] = (byte)(c >> 16); raw[o++] = (byte)(c >> 8); raw[o++] = (byte)c; raw[o++] = (byte)(c >> 24);
                }
            }
            var ms = new MemoryStream();
            ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
            var ihdr = new MemoryStream();
            WriteBE(ihdr, (uint)size); WriteBE(ihdr, (uint)size);
            ihdr.Write(new byte[] { 8, 6, 0, 0, 0 }, 0, 5);
            Chunk(ms, "IHDR", ihdr.ToArray());
            var z = new MemoryStream();
            using (var zs = new ZLibStream(z, CompressionLevel.Optimal, true)) zs.Write(raw, 0, raw.Length);
            Chunk(ms, "IDAT", z.ToArray());
            Chunk(ms, "IEND", new byte[0]);
            return ms.ToArray();
        }

        public static void WriteIco(string path)
        {
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
            var pngs = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++) pngs[i] = Png(sizes[i]);

            using (var fs = File.Create(path))
            using (var w = new BinaryWriter(fs))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] == 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] == 256 ? 0 : sizes[i]));
                    w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                    w.Write(pngs[i].Length); w.Write(offset);
                    offset += pngs[i].Length;
                }
                foreach (var p in pngs) w.Write(p);
            }
            File.WriteAllBytes(Path.ChangeExtension(path, ".preview.png"), Png(256));
            WriteBmp(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), "Icon.bmp"), 64);
        }

        /// <summary>32-bit BMP with alpha (BITMAPV4 header). MonoGame/SDL uses an embedded "Icon.bmp" as the window icon.</summary>
        public static void WriteBmp(string path, int size)
        {
            int pixelBytes = size * size * 4;
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write((byte)'B'); w.Write((byte)'M');
                w.Write(14 + 108 + pixelBytes); w.Write(0); w.Write(14 + 108);
                w.Write(108); w.Write(size); w.Write(size);            // header size, width, height (positive = bottom-up)
                w.Write((short)1); w.Write((short)32); w.Write(3);     // planes, bpp, BI_BITFIELDS
                w.Write(pixelBytes); w.Write(2835); w.Write(2835); w.Write(0); w.Write(0);
                w.Write(0x00FF0000); w.Write(0x0000FF00); w.Write(0x000000FF); w.Write(unchecked((int)0xFF000000));   // R G B A masks
                w.Write(0x57696E20);                                   // "Win " colour space
                for (int i = 0; i < 12 + 12 + 12 + 3 * 4; i++) w.Write((byte)0);   // endpoints + gamma
                for (int y = size - 1; y >= 0; y--)
                    for (int x = 0; x < size; x++) w.Write(Sample(size, x, y));   // 0xAARRGGBB little-endian = BGRA
            }
        }
    }
}
