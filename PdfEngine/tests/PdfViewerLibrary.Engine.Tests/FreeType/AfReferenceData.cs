// Reader of AfReference.bin, written by Reference/af/afref.c from the real FreeType 2.4.3 (see Reference/af/README.txt).
using System;
using System.Collections.Generic;
using System.IO;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    internal sealed class AfRefBlue { public int Ref, Shoot, Flags; }

    internal sealed class AfRefAxis
    {
        public int[] Widths;
        public int EdgeThreshold, StandardWidth;
        public AfRefBlue[] Blues;
    }

    internal sealed class AfRefScript
    {
        public int Index, UnitsPerEm, DigitsSameWidth;
        public AfRefAxis[] Axes = new AfRefAxis[2];
    }

    internal sealed class AfRefGlyph
    {
        public int Gid, Script, OutlineHash, Points, Advance, BearingX, BearingY;
    }

    internal sealed class AfRefFull
    {
        public int Gid, Mode, Ppem, Points, Contours;
        public int[] ContourEnds;
        public int[] Xs, Ys, Tags;
        public int Width, Height, BearingX, BearingY, Advance, AdvanceX, LinearHori, LsbDelta, RsbDelta;
    }

    internal sealed class AfRefFont
    {
        public string Pdf, Ext;
        public int Object, GlyphCount, UnitsPerEm, Fixed, Italic, HasUnicode, ScriptHash;
        public AfRefScript[] Scripts;
        public AfRefGlyph[] Glyphs;
        public int[] Sizes, XScales, YScales, Modes;
        public int[] Hashes;                       // [mode][size][glyph]
        public List<AfRefFull> Full = new List<AfRefFull>();

        public string Name { get { return Pdf + "_" + Object + "." + Ext; } }

        public int Hash(int mode, int size, int glyph)
        {
            return Hashes[(mode * Sizes.Length + size) * Glyphs.Length + glyph];
        }
    }

    internal static class AfReferenceData
    {
        private static List<AfRefFont> _fonts;

        public static string FilePath
        {
            get
            {
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FreeType", "Reference", "af", "AfReference.bin");
            }
        }

        public static List<AfRefFont> Fonts
        {
            get
            {
                if (_fonts == null) _fonts = Read(File.ReadAllBytes(FilePath));
                return _fonts;
            }
        }

        private sealed class R
        {
            private readonly BinaryReader _r;
            public R(byte[] data) { _r = new BinaryReader(new MemoryStream(data)); }
            public int I() { return _r.ReadInt32(); }
            public string S() { int n = I(); return System.Text.Encoding.ASCII.GetString(_r.ReadBytes(n)); }
            public int[] A(int n) { var a = new int[n]; for (int i = 0; i < n; i++) a[i] = I(); return a; }
        }

        internal static List<AfRefFont> Read(byte[] data)
        {
            var r = new R(data);
            if (r.I() != 0x32524641) throw new InvalidDataException("AFR2 expected");
            int count = r.I();
            var fonts = new List<AfRefFont>();
            for (int f = 0; f < count; f++)
            {
                var font = new AfRefFont();
                font.Pdf = r.S(); font.Object = r.I(); font.Ext = r.S();
                font.GlyphCount = r.I(); font.UnitsPerEm = r.I(); font.Fixed = r.I(); font.Italic = r.I();
                font.HasUnicode = r.I(); font.ScriptHash = r.I();
                int ns = r.I();
                font.Scripts = new AfRefScript[ns];
                for (int s = 0; s < ns; s++)
                {
                    var sc = new AfRefScript { Index = r.I(), UnitsPerEm = r.I(), DigitsSameWidth = r.I() };
                    for (int d = 0; d < 2; d++)
                    {
                        var ax = new AfRefAxis();
                        ax.Widths = r.A(r.I());
                        ax.EdgeThreshold = r.I(); ax.StandardWidth = r.I();
                        ax.Blues = new AfRefBlue[r.I()];
                        for (int b = 0; b < ax.Blues.Length; b++) ax.Blues[b] = new AfRefBlue { Ref = r.I(), Shoot = r.I(), Flags = r.I() };
                        sc.Axes[d] = ax;
                    }
                    font.Scripts[s] = sc;
                }
                int ng = r.I();
                font.Glyphs = new AfRefGlyph[ng];
                for (int g = 0; g < ng; g++)
                    font.Glyphs[g] = new AfRefGlyph { Gid = r.I(), Script = r.I(), OutlineHash = r.I(), Points = r.I(), Advance = r.I(), BearingX = r.I(), BearingY = r.I() };
                int nsz = r.I();
                font.Sizes = new int[nsz]; font.XScales = new int[nsz]; font.YScales = new int[nsz];
                for (int i = 0; i < nsz; i++) { font.Sizes[i] = r.I(); font.XScales[i] = r.I(); font.YScales[i] = r.I(); }
                font.Modes = r.A(r.I());
                font.Hashes = r.A(font.Modes.Length * nsz * ng);
                if (r.I() != 0xF00D) throw new InvalidDataException("marker");
                while (r.I() == 1)
                {
                    var fu = new AfRefFull { Gid = r.I(), Mode = r.I(), Ppem = r.I(), Points = r.I(), Contours = r.I() };
                    fu.ContourEnds = r.A(fu.Contours);
                    fu.Xs = new int[fu.Points]; fu.Ys = new int[fu.Points]; fu.Tags = new int[fu.Points];
                    for (int p = 0; p < fu.Points; p++) { fu.Xs[p] = r.I(); fu.Ys[p] = r.I(); fu.Tags[p] = r.I(); }
                    fu.Width = r.I(); fu.Height = r.I(); fu.BearingX = r.I(); fu.BearingY = r.I(); fu.Advance = r.I();
                    fu.AdvanceX = r.I(); fu.LinearHori = r.I(); fu.LsbDelta = r.I(); fu.RsbDelta = r.I();
                    font.Full.Add(fu);
                }
                fonts.Add(font);
            }
            return fonts;
        }
    }
}
