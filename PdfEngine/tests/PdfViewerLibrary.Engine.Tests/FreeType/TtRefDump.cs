using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.TrueType;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    /// <summary>
    /// Managed twin of Reference/truetype/tt_ref.c: loads glyphs with the C# TrueType port and produces the same hash lines and
    /// dumps, so that the output can be compared with the real FreeType 2.4.3 line by line.
    /// </summary>
    internal static class TtRefDump
    {
        public const int NSets = 11;

        private static readonly int[] AllPpems = Range(8, 72);
        private static readonly int[] SomePpems = { 8, 10, 12, 14, 16, 20, 24, 32, 48, 72 };
        private static readonly int[] OnePpem = { 16 };

        private static int[] Range(int a, int b)
        {
            var r = new int[b - a + 1];
            for (int i = 0; i < r.Length; i++) r[i] = a + i;
            return r;
        }

        public static int SetFlags(int s)
        {
            switch (s)
            {
                case 0: return FtLoad.Default | FtLoad.NoBitmap;
                case 1: return FtLoad.NoHinting | FtLoad.NoBitmap;
                case 2: return FtLoad.NoHinting | FtLoad.NoAutohint | FtLoad.NoBitmap;
                case 3: return FtLoad.TargetMono | FtLoad.NoBitmap;
                case 4: return FtLoad.VerticalLayout | FtLoad.NoBitmap;
                case 5: return FtLoad.NoScale | FtLoad.NoBitmap;
                case 6: return FtLoad.NoRecurse | FtLoad.NoBitmap;
                case 7: return FtLoad.Pedantic | FtLoad.NoBitmap;
                case 8: return FtLoad.IgnoreGlobalAdvanceWidth | FtLoad.NoBitmap;
                default: return FtLoad.Default | FtLoad.NoBitmap;
            }
        }

        public static int[] SetPpems(int s)
        {
            if (s <= 2) return AllPpems;
            if (s == 5 || s == 6) return OnePpem;
            return SomePpems;
        }

        private static int SetSize(TtFace f, int s, int ppem)
        {
            if (s == 9) return f.SetPixelSizes(ppem - 2, ppem);
            if (s == 10) return f.SetCharSize(0, ppem * 64 + 23, 100, 100);
            return f.SetPixelSizes(ppem, ppem);
        }

        private static int StrideOf(int n) { return n > 3000 ? (n + 2999) / 3000 : 1; }

        private struct Hasher
        {
            public ulong H;
            public StringBuilder Text;

            public void Byte(int b) { H ^= (byte)b; H *= 0x100000001b3UL; }

            public void Put(string name, int v)
            {
                if (Text != null) Text.Append(' ').Append(name).Append('=').Append(v.ToString(CultureInfo.InvariantCulture));
                uint u = (uint)v;
                for (int i = 0; i < 4; i++) Byte((int)((u >> (8 * i)) & 0xFF));
            }
        }

        private const ulong FnvInit = 0xcbf29ce484222325UL;

        private static void PutGlyph(ref Hasher h, int g, int err, TtGlyph sl)
        {
            if (h.Text != null) h.Text.Append('g').Append(g.ToString(CultureInfo.InvariantCulture));
            h.Put("glyph", g);
            h.Put("err", err);
            if (err == 0)
            {
                bool comp = sl.Format == FtGlyphFormat.Composite;
                h.Put("format", comp ? 1 : 0);
                if (comp)
                {
                    h.Put("nsub", sl.SubGlyphs.Length);
                    foreach (var sg in sl.SubGlyphs)
                    {
                        h.Put("idx", sg.Index); h.Put("fl", sg.Flags); h.Put("a1", sg.Arg1); h.Put("a2", sg.Arg2);
                        h.Put("xx", sg.Transform.Xx); h.Put("xy", sg.Transform.Xy); h.Put("yx", sg.Transform.Yx); h.Put("yy", sg.Transform.Yy);
                    }
                }
                else
                {
                    FtOutline o = sl.Outline;
                    h.Put("np", o.NPoints); h.Put("nc", o.NContours);
                    for (int i = 0; i < o.NPoints; i++) { h.Put("x", o.Points[i].X); h.Put("y", o.Points[i].Y); h.Put("t", o.Tags[i]); }
                    for (int i = 0; i < o.NContours; i++) h.Put("c", o.Contours[i]);
                    h.Put("of", o.Flags);
                }
                FtGlyphMetrics m = sl.Metrics;
                h.Put("w", m.Width); h.Put("h", m.Height);
                h.Put("hbx", m.HoriBearingX); h.Put("hby", m.HoriBearingY); h.Put("ha", m.HoriAdvance);
                h.Put("vbx", m.VertBearingX); h.Put("vby", m.VertBearingY); h.Put("va", m.VertAdvance);
                h.Put("ax", sl.AdvanceX); h.Put("ay", sl.AdvanceY);
                h.Put("lh", sl.LinearHoriAdvance); h.Put("lv", sl.LinearVertAdvance);
            }
            if (h.Text != null) h.Text.Append('\n');
        }

        /// <summary>The "R" and "T" lines tt_ref prints for one font and one flag set.</summary>
        public static void HashSet(string name, byte[] data, int s, List<string> lines)
        {
            TtFace face;
            int err = TtFace.Open(data, 0, out face);
            if (err != 0)
            {
                lines.Add("R " + name + " " + s + " - OPEN " + err);
                return;
            }

            ulong total = FnvInit;
            foreach (int ppem in SetPpems(s))
            {
                int n = face.NumGlyphs, st = StrideOf(n), nerr = 0, nload = 0;
                var h = new Hasher { H = FnvInit };
                err = SetSize(face, s, ppem);
                if (err != 0)
                {
                    lines.Add("R " + name + " " + s + " " + ppem + " SIZE " + err);
                    h.Put("size", err);
                    // C: hi(err) on a fresh hash
                }
                else
                {
                    for (int g = 0; g < n; g += st)
                    {
                        TtGlyph gl;
                        int e = face.LoadGlyph(g, SetFlags(s), out gl);
                        PutGlyph(ref h, g, e, gl);
                        nload++;
                        if (e != 0) nerr++;
                    }
                    lines.Add("R " + name + " " + s + " " + ppem + " OK " + nload + " " + nerr + " " + h.H.ToString("x16", CultureInfo.InvariantCulture));
                }
                ulong v = h.H;
                for (int i = 0; i < 8; i++) { total ^= (v >> (8 * i)) & 0xFF; total *= 0x100000001b3UL; }
            }
            lines.Add("T " + name + " " + s + " " + total.ToString("x16", CultureInfo.InvariantCulture));
        }

        /// <summary>All "R"/"T" lines of a font (flag sets 0..NSets-1), as tt_ref's "hash" command prints them.</summary>
        public static List<string> HashFont(string name, byte[] data)
        {
            var lines = new List<string>();
            for (int s = 0; s < NSets; s++) HashSet(name, data, s, lines);
            return lines;
        }

        /// <summary>The text tt_ref's "dump" command prints.</summary>
        public static string Dump(byte[] data, int s, int ppem, int first, int count)
        {
            TtFace face;
            int err = TtFace.Open(data, 0, out face);
            if (err != 0) return "OPEN " + err + "\n";
            err = SetSize(face, s, ppem);
            if (err != 0) return "SIZE " + err + "\n";
            var h = new Hasher { H = FnvInit, Text = new StringBuilder() };
            for (int g = first; g < first + count && g < face.NumGlyphs; g++)
            {
                TtGlyph gl;
                int e = face.LoadGlyph(g, SetFlags(s), out gl);
                PutGlyph(ref h, g, e, gl);
            }
            return h.Text.ToString();
        }
    }
}
