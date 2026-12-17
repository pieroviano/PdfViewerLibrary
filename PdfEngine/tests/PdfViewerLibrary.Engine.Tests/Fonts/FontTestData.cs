using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    internal struct GPoint
    {
        public int X, Y;
        public bool On;
        public GPoint(int x, int y, bool on) { X = x; Y = y; On = on; }
    }

    internal sealed class Component
    {
        public int GlyphIndex;
        public int Flags;   // ARG_1_AND_2_ARE_WORDS 1, ARE_XY 2, SCALE 8, MORE 0x20, XY_SCALE 0x40, 2x2 0x80
        public int Arg1, Arg2;
        public double[] Scale; // 1, 2 or 4 values
    }

    /// <summary>Builds sfnt containers, glyf glyph records and Type 2 charstrings for the tests.</summary>
    internal static class FontTestData
    {
        public static void U16(MemoryStream s, int v) { s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }
        public static void U32(MemoryStream s, long v) { U16(s, (int)(v >> 16) & 0xffff); U16(s, (int)v & 0xffff); }

        /// <summary>Simple glyph record. With <paramref name="shortForms"/> uses the short vector/repeat/same encodings.</summary>
        public static byte[] SimpleGlyph(GPoint[][] contours, bool shortForms, byte[] instructions = null)
        {
            var s = new MemoryStream();
            var all = new List<GPoint>();
            foreach (GPoint[] c in contours) all.AddRange(c);
            U16(s, contours.Length);
            int minX = 0, minY = 0, maxX = 0, maxY = 0;
            if (all.Count > 0)
            {
                minX = maxX = all[0].X; minY = maxY = all[0].Y;
                foreach (GPoint p in all) { minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X); minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y); }
            }
            U16(s, minX & 0xffff); U16(s, minY & 0xffff); U16(s, maxX & 0xffff); U16(s, maxY & 0xffff);
            int end = -1;
            foreach (GPoint[] c in contours) { end += c.Length; U16(s, end); }
            instructions = instructions ?? new byte[0];
            U16(s, instructions.Length);
            s.Write(instructions, 0, instructions.Length);

            var flags = new List<int>();
            var xs = new MemoryStream();
            var ys = new MemoryStream();
            int px = 0, py = 0;
            foreach (GPoint p in all)
            {
                int f = p.On ? 1 : 0;
                int dx = p.X - px, dy = p.Y - py;
                if (shortForms && dx == 0) f |= 0x10;
                else if (shortForms && Math.Abs(dx) < 256) { f |= dx < 0 ? 0x02 : 0x12; xs.WriteByte((byte)Math.Abs(dx)); }
                else U16(xs, dx & 0xffff);
                if (shortForms && dy == 0) f |= 0x20;
                else if (shortForms && Math.Abs(dy) < 256) { f |= dy < 0 ? 0x04 : 0x24; ys.WriteByte((byte)Math.Abs(dy)); }
                else U16(ys, dy & 0xffff);
                flags.Add(f);
                px = p.X; py = p.Y;
            }
            for (int i = 0; i < flags.Count; i++)
            {
                int run = 0;
                while (shortForms && i + run + 1 < flags.Count && flags[i + run + 1] == flags[i] && run < 255) run++;
                if (run > 0) { s.WriteByte((byte)(flags[i] | 0x08)); s.WriteByte((byte)run); i += run; }
                else s.WriteByte((byte)flags[i]);
            }
            byte[] xb = xs.ToArray(), yb = ys.ToArray();
            s.Write(xb, 0, xb.Length);
            s.Write(yb, 0, yb.Length);
            return s.ToArray();
        }

        public static byte[] CompositeGlyph(params Component[] components)
        {
            var s = new MemoryStream();
            U16(s, 0xffff);
            for (int i = 0; i < 4; i++) U16(s, 0);
            for (int i = 0; i < components.Length; i++)
            {
                Component c = components[i];
                int flags = c.Flags & ~0x20;
                if (i < components.Length - 1) flags |= 0x20;
                U16(s, flags);
                U16(s, c.GlyphIndex);
                if ((flags & 1) != 0) { U16(s, c.Arg1 & 0xffff); U16(s, c.Arg2 & 0xffff); }
                else { s.WriteByte((byte)c.Arg1); s.WriteByte((byte)c.Arg2); }
                if (c.Scale != null) foreach (double v in c.Scale) U16(s, (int)Math.Round(v * 16384) & 0xffff);
            }
            return s.ToArray();
        }

        /// <summary>cmap with one (3,1) format 4 subtable mapping each char to the glyph via idDelta segments.</summary>
        public static byte[] CmapFormat4(IDictionary<int, int> map)
        {
            var codes = new List<int>(map.Keys);
            codes.Sort();
            var segs = new List<int[]>(); // start,end,delta
            foreach (int c in codes)
            {
                int delta = (map[c] - c) & 0xffff;
                int[] last = segs.Count > 0 ? segs[segs.Count - 1] : null;
                if (last != null && last[1] + 1 == c && last[2] == delta) last[1] = c;
                else segs.Add(new[] { c, c, delta });
            }
            segs.Add(new[] { 0xffff, 0xffff, 1 });
            var sub = new MemoryStream();
            int n = segs.Count;
            U16(sub, 4); U16(sub, 16 + n * 8); U16(sub, 0); U16(sub, n * 2); U16(sub, 0); U16(sub, 0); U16(sub, 0);
            foreach (int[] g in segs) U16(sub, g[1]);
            U16(sub, 0);
            foreach (int[] g in segs) U16(sub, g[0]);
            foreach (int[] g in segs) U16(sub, g[2]);
            foreach (int[] g in segs) U16(sub, 0);
            return WrapCmap(3, 1, sub.ToArray());
        }

        public static byte[] WrapCmap(int platform, int encoding, byte[] subtable)
        {
            var s = new MemoryStream();
            U16(s, 0); U16(s, 1);
            U16(s, platform); U16(s, encoding); U32(s, 12);
            s.Write(subtable, 0, subtable.Length);
            return s.ToArray();
        }

        public static byte[] Head(int unitsPerEm, int indexToLocFormat)
        {
            var h = new byte[54];
            h[18] = (byte)(unitsPerEm >> 8); h[19] = (byte)unitsPerEm;
            h[50] = (byte)(indexToLocFormat >> 8); h[51] = (byte)indexToLocFormat;
            return h;
        }

        public static byte[] Sfnt(params KeyValuePair<string, byte[]>[] tables)
        {
            var s = new MemoryStream();
            U32(s, 0x00010000); U16(s, tables.Length); U16(s, 0); U16(s, 0); U16(s, 0);
            long offset = 12 + 16 * tables.Length;
            foreach (var t in tables)
            {
                foreach (char ch in t.Key) s.WriteByte((byte)ch);
                U32(s, 0); U32(s, offset); U32(s, t.Value.Length);
                offset += (t.Value.Length + 3) & ~3;
            }
            foreach (var t in tables)
            {
                s.Write(t.Value, 0, t.Value.Length);
                for (int i = t.Value.Length; (i & 3) != 0; i++) s.WriteByte(0);
            }
            return s.ToArray();
        }

        public static KeyValuePair<string, byte[]> Table(string tag, byte[] data) { return new KeyValuePair<string, byte[]>(tag, data); }

        /// <summary>TrueType font with glyf/loca/head/cmap.</summary>
        public static byte[] TrueTypeFont(byte[][] glyphs, IDictionary<int, int> cmap, int unitsPerEm, bool longLoca)
        {
            var glyf = new MemoryStream();
            var loca = new MemoryStream();
            foreach (byte[] g in glyphs)
            {
                if (longLoca) U32(loca, glyf.Length); else U16(loca, (int)(glyf.Length / 2));
                glyf.Write(g, 0, g.Length);
                if ((glyf.Length & 1) != 0) glyf.WriteByte(0);
            }
            if (longLoca) U32(loca, glyf.Length); else U16(loca, (int)(glyf.Length / 2));
            return Sfnt(Table("cmap", CmapFormat4(cmap)), Table("glyf", glyf.ToArray()), Table("head", Head(unitsPerEm, longLoca ? 1 : 0)), Table("loca", loca.ToArray()));
        }

        // ---- Type 2 charstrings ----

        /// <summary>Encodes numbers (int) and operators (string name or raw 'byte' via Op).</summary>
        public static byte[] CS(params object[] items)
        {
            var s = new MemoryStream();
            foreach (object o in items)
            {
                if (o is int) Num(s, (int)o);
                else if (o is double) Fixed(s, (double)o);
                else if (o is byte[]) { byte[] b = (byte[])o; s.Write(b, 0, b.Length); }
                else if (o is string) { foreach (byte b in OpBytes((string)o)) s.WriteByte(b); }
                else throw new ArgumentException();
            }
            return s.ToArray();
        }

        private static void Fixed(MemoryStream s, double v)
        {
            s.WriteByte(255);
            int f = (int)Math.Round(v * 65536);
            U32(s, f & 0xffffffffL);
        }

        private static void Num(MemoryStream s, int n)
        {
            if (n >= -107 && n <= 107) s.WriteByte((byte)(n + 139));
            else if (n >= 108 && n <= 1131) { n -= 108; s.WriteByte((byte)(247 + (n >> 8))); s.WriteByte((byte)n); }
            else if (n <= -108 && n >= -1131) { n = -n - 108; s.WriteByte((byte)(251 + (n >> 8))); s.WriteByte((byte)n); }
            else { s.WriteByte(28); U16(s, n & 0xffff); }
        }

        private static byte[] OpBytes(string name)
        {
            switch (name)
            {
                case "hstem": return new byte[] { 1 };
                case "vstem": return new byte[] { 3 };
                case "vmoveto": return new byte[] { 4 };
                case "rlineto": return new byte[] { 5 };
                case "hlineto": return new byte[] { 6 };
                case "vlineto": return new byte[] { 7 };
                case "rrcurveto": return new byte[] { 8 };
                case "callsubr": return new byte[] { 10 };
                case "return": return new byte[] { 11 };
                case "flex": return new byte[] { 12, 35 };
                case "hflex": return new byte[] { 12, 34 };
                case "hflex1": return new byte[] { 12, 36 };
                case "flex1": return new byte[] { 12, 37 };
                case "endchar": return new byte[] { 14 };
                case "hstemhm": return new byte[] { 18 };
                case "hintmask": return new byte[] { 19 };
                case "cntrmask": return new byte[] { 20 };
                case "rmoveto": return new byte[] { 21 };
                case "hmoveto": return new byte[] { 22 };
                case "vstemhm": return new byte[] { 23 };
                case "rcurveline": return new byte[] { 24 };
                case "rlinecurve": return new byte[] { 25 };
                case "vvcurveto": return new byte[] { 26 };
                case "hhcurveto": return new byte[] { 27 };
                case "callgsubr": return new byte[] { 29 };
                case "vhcurveto": return new byte[] { 30 };
                case "hvcurveto": return new byte[] { 31 };
            }
            throw new ArgumentException(name);
        }

        public static string Dump(GlyphOutline o)
        {
            var parts = new List<string>();
            foreach (GlyphCommand c in o.Commands) parts.Add(c.ToString());
            return string.Join(" ", parts.ToArray());
        }

        public static Type2Compiled Type2(byte[][] glyphs, byte[][] subrs = null, byte[][] gsubrs = null, double[] matrix = null,
            Dictionary<int, int> cmap = null)
        {
            var ranges = new List<CmapRange>();
            if (cmap != null)
            {
                var keys = new List<int>(cmap.Keys);
                keys.Sort();
                foreach (int k in keys) ranges.Add(new CmapRange { Start = k, End = k, IdDelta = cmap[k] - k });
            }
            else ranges.Add(new CmapRange { Start = 0, End = 0, IdDelta = 0 });
            return new Type2Compiled(new CffFontInfo { Glyphs = glyphs, Subrs = subrs, Gsubrs = gsubrs }, ranges, matrix);
        }

        public static GlyphOutline Compile(Type2Compiled f, byte[] cs, int gid = 0)
        {
            return f.CompileGlyph(cs, gid);
        }
    }
}

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    internal static class CompiledFontAccess
    {
        public static int Lookup(PdfViewerLibrary.Engine.Fonts.CompiledFont f, int code)
        {
            return PdfViewerLibrary.Engine.Fonts.CompiledFont.LookupCmap(f.Cmap, code);
        }
    }
}
