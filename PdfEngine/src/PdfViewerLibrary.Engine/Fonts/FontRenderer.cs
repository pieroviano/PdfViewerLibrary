// Ported from pdf.js src/core/font_renderer.js, PDF.js project, commit 79cabe3657648676ceaeb76d3677fd1abff73e77,
// Apache-2.0. Copyright Mozilla Foundation.
//
// Left out: Float16Array output (always the Float32 equivalent, see GlyphOutline.GetPath), compileFontPathInfo
// (obj_bin_transform_core.js; the GlyphOutline command list replaces the binary path info) and the Promise/worker
// plumbing. The CFF parser (cff_parser.js), glyphlist.js and encodings.js are separate ports: they are reached through
// FontRendererFactory.CffParser, GlyphNameToUnicode and StandardEncodingLookup, which default to those ports
// (ParseCff, GlyphList.GetGlyphsUnicode, Encodings.StandardEncoding) and can be replaced, e.g. by tests.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>FDSelect of a CID-keyed CFF font (pdf.js CFFFDSelect.getFDIndex).</summary>
    public interface ICffFdSelect
    {
        /// <summary>The font dict index of the glyph, or -1.</summary>
        int GetFDIndex(int glyphId);
    }

    /// <summary>A CFF Font DICT as needed by the renderer.</summary>
    public sealed class CffFontDictInfo
    {
        /// <summary>privateDict.subrsIndex.objects, or null.</summary>
        public byte[][] Subrs { get; set; }
        /// <summary>getByName("FontMatrix"), or null.</summary>
        public double[] FontMatrix { get; set; }
    }

    /// <summary>The result of parseCff.</summary>
    public sealed class CffFontInfo
    {
        /// <summary>charStrings.objects.</summary>
        public byte[][] Glyphs { get; set; }
        /// <summary>topDict.privateDict.subrsIndex.objects, or null.</summary>
        public byte[][] Subrs { get; set; }
        /// <summary>globalSubrIndex.objects, or null.</summary>
        public byte[][] Gsubrs { get; set; }
        public bool IsCFFCIDFont { get; set; }
        public ICffFdSelect FdSelect { get; set; }
        public IList<CffFontDictInfo> FdArray { get; set; }
    }

    public delegate CffFontInfo CffParseDelegate(byte[] data, int start, int end, bool seacAnalysisEnabled, bool validate);

    /// <summary>One segment of a parsed cmap (format 4 or 12).</summary>
    public sealed class CmapRange
    {
        public long Start, End, IdDelta;
        /// <summary>Glyph ids of the segment when idRangeOffset is used (format 4), else null.</summary>
        public int[] Ids;
    }

    /// <summary>pdf.js FontRendererFactory.</summary>
    public static class FontRendererFactory
    {
        private static CffParseDelegate _cffParser = ParseCff;
        private static Func<string, int> _glyphNameToUnicode = DefaultGlyphNameToUnicode;
        private static Func<int, string> _standardEncodingLookup = DefaultStandardEncoding;

        /// <summary>Parser for the "CFF " table (default <see cref="ParseCff"/>); null makes CFF fonts fail.</summary>
        public static CffParseDelegate CffParser { get { return _cffParser; } set { _cffParser = value; } }

        /// <summary>glyphlist.js getGlyphsUnicode(): glyph name to Unicode, or -1 (default: the glyph list). Needed for seac accents.</summary>
        public static Func<string, int> GlyphNameToUnicode { get { return _glyphNameToUnicode; } set { _glyphNameToUnicode = value; } }

        /// <summary>encodings.js StandardEncoding[code]: glyph name or null (default: StandardEncoding). Needed for seac accents.</summary>
        public static Func<int, string> StandardEncodingLookup { get { return _standardEncodingLookup; } set { _standardEncodingLookup = value; } }

        private static int DefaultGlyphNameToUnicode(string name)
        {
            int unicode;
            return name != null && GlyphList.GetGlyphsUnicode().TryGetValue(name, out unicode) ? unicode : -1;
        }

        private static string DefaultStandardEncoding(int code)
        {
            string[] encoding = Encodings.StandardEncoding;
            return code >= 0 && code < encoding.Length ? encoding[code] : null;
        }

        /// <summary>pdf.js parseCff: parses <c>data[start..end)</c> and extracts what the renderer needs.</summary>
        public static CffFontInfo ParseCff(byte[] data, int start, int end, bool seacAnalysisEnabled, bool validate)
        {
            var bytes = new byte[Math.Max(0, end - start)];
            Array.Copy(data, start, bytes, 0, bytes.Length);
            CFF cff = new CFFParser(bytes, new FontProperties(), seacAnalysisEnabled).Parse(validate);
            var info = new CffFontInfo
            {
                Glyphs = cff.CharStrings.Objects.ToArray(),
                Subrs = cff.TopDict.PrivateDict != null && cff.TopDict.PrivateDict.SubrsIndex != null
                    ? cff.TopDict.PrivateDict.SubrsIndex.Objects.ToArray() : null,
                Gsubrs = cff.GlobalSubrIndex != null ? cff.GlobalSubrIndex.Objects.ToArray() : null,
                IsCFFCIDFont = cff.IsCIDFont,
                FdSelect = cff.FdSelect,
            };
            if (cff.FdArray != null)
            {
                var fdArray = new List<CffFontDictInfo>();
                foreach (CFFTopDict fd in cff.FdArray)
                {
                    fdArray.Add(new CffFontDictInfo
                    {
                        Subrs = fd.PrivateDict != null && fd.PrivateDict.SubrsIndex != null ? fd.PrivateDict.SubrsIndex.Objects.ToArray() : null,
                        FontMatrix = fd.GetArray("FontMatrix"),
                    });
                }
                info.FdArray = fdArray;
            }
            return info;
        }

        /// <summary>
        /// pdf.js FontRendererFactory.create. <paramref name="fontMatrix"/> is <c>font.fontMatrix</c> (may be null).
        /// Returns a TrueType renderer when a glyf table exists, else a Type 2 (CFF) renderer.
        /// </summary>
        public static CompiledFont Create(byte[] fontData, double[] fontMatrix, bool seacAnalysisEnabled, bool validate = true)
        {
            byte[] data = (byte[])fontData.Clone();
            List<CmapRange> cmap = null;
            byte[] glyf = null, loca = null;
            CffFontInfo cff = null;
            int indexToLocFormat = 0, unitsPerEm = 0;
            int numTables = FontBytes.U16(data, 4);
            long p = 12;
            for (int i = 0; i < numTables; i++, p += 16)
            {
                string tag = BytesToString(data, p, p + 4);
                long offset = FontBytes.U32(data, p + 8);
                long length = FontBytes.U32(data, p + 12);
                switch (tag)
                {
                    case "cmap":
                        cmap = ParseCmap(data, offset);
                        break;
                    case "glyf":
                        glyf = FontBytes.Subarray(data, offset, offset + length);
                        break;
                    case "loca":
                        loca = FontBytes.Subarray(data, offset, offset + length);
                        break;
                    case "head":
                        unitsPerEm = FontBytes.U16(data, offset + 18);
                        indexToLocFormat = FontBytes.U16(data, offset + 50);
                        break;
                    case "CFF ":
                        {
                            CffParseDelegate parser = CffParser;
                            if (parser == null) throw new InvalidOperationException("FontRendererFactory.CffParser is not set.");
                            long end = Math.Min(offset + length, data.Length);
                            cff = parser(data, (int)Math.Min(offset, data.Length), (int)end, seacAnalysisEnabled, validate);
                            break;
                        }
                }
            }

            if (glyf != null)
            {
                double[] matrix = unitsPerEm == 0 ? fontMatrix : new double[] { 1.0 / unitsPerEm, 0, 0, 1.0 / unitsPerEm, 0, 0 };
                return new TrueTypeCompiled(ParseGlyfTable(glyf, loca, indexToLocFormat != 0), cmap, matrix);
            }
            return new Type2Compiled(cff, cmap, fontMatrix);
        }

        private static string BytesToString(byte[] d, long start, long end)
        {
            var chars = new char[end - start];
            for (long k = start; k < end; k++)
            {
                if (k < 0 || k >= d.Length) throw new FormatError("Offset is outside the bounds of the font data.");
                chars[k - start] = (char)d[k];
            }
            return new string(chars);
        }

        internal static List<CmapRange> ParseCmap(byte[] data, long start)
        {
            long offset = FontBytes.U16(data, start + 2) == 1 ? FontBytes.U32(data, start + 8) : FontBytes.U32(data, start + 16);
            int format = FontBytes.U16(data, start + offset);
            var ranges = new List<CmapRange>();
            if (format == 4)
            {
                int segCount = FontBytes.U16(data, start + offset + 6) >> 1;
                long p = start + offset + 14;
                int i;
                for (i = 0; i < segCount; i++, p += 2) ranges.Add(new CmapRange { End = FontBytes.U16(data, p) });
                p += 2;
                for (i = 0; i < segCount; i++, p += 2) ranges[i].Start = FontBytes.U16(data, p);
                for (i = 0; i < segCount; i++, p += 2) ranges[i].IdDelta = FontBytes.U16(data, p);
                for (i = 0; i < segCount; i++, p += 2)
                {
                    long idOffset = FontBytes.U16(data, p);
                    if (idOffset == 0) continue;
                    long count = ranges[i].End - ranges[i].Start + 1;
                    ranges[i].Ids = new int[Math.Max(count, 0)];
                    for (long j = 0; j < count; j++)
                    {
                        ranges[i].Ids[j] = FontBytes.U16(data, p + idOffset);
                        idOffset += 2;
                    }
                }
                return ranges;
            }
            if (format == 12)
            {
                long groups = FontBytes.U32(data, start + offset + 12);
                long p = start + offset + 16;
                for (long i = 0; i < groups; i++)
                {
                    long s = FontBytes.U32(data, p);
                    ranges.Add(new CmapRange { Start = s, End = FontBytes.U32(data, p + 4), IdDelta = FontBytes.U32(data, p + 8) - s });
                    p += 12;
                }
                return ranges;
            }
            throw new FormatError("unsupported cmap: " + format);
        }

        internal static List<byte[]> ParseGlyfTable(byte[] glyf, byte[] loca, bool isGlyphLocationsLong)
        {
            if (loca == null) throw new FormatError("Missing loca table.");
            int itemSize = isGlyphLocationsLong ? 4 : 2;
            var glyphs = new List<byte[]>();
            long startOffset = isGlyphLocationsLong ? FontBytes.U32(loca, 0) : 2L * FontBytes.U16(loca, 0);
            for (int j = itemSize; j < loca.Length; j += itemSize)
            {
                long endOffset = isGlyphLocationsLong ? FontBytes.U32(loca, j) : 2L * FontBytes.U16(loca, j);
                glyphs.Add(FontBytes.Subarray(glyf, startOffset, endOffset));
                startOffset = endOffset;
            }
            return glyphs;
        }
    }

    /// <summary>Big-endian reads over byte arrays with DataView bounds semantics (out of range throws).</summary>
    internal static class FontBytes
    {
        private static void Check(byte[] d, long off, int n)
        {
            if (off < 0 || off + n > d.Length) throw new FormatError("Offset is outside the bounds of the data.");
        }

        public static int U16(byte[] d, long off) { Check(d, off, 2); return (d[off] << 8) | d[off + 1]; }
        public static int I16(byte[] d, long off) { return (short)U16(d, off); }
        public static long U32(byte[] d, long off)
        {
            Check(d, off, 4);
            return ((long)d[off] << 24) | ((long)d[off + 1] << 16) | ((long)d[off + 2] << 8) | d[off + 3];
        }
        public static int I32(byte[] d, long off) { return (int)(uint)U32(d, off); }

        /// <summary>d[i] of a typed array: NaN when out of range (undefined in JS).</summary>
        public static double Byte(byte[] d, int i) { return i >= 0 && i < d.Length ? d[i] : double.NaN; }

        /// <summary>Uint8Array.subarray: clamps both ends, empty when end &lt;= start.</summary>
        public static byte[] Subarray(byte[] d, long start, long end)
        {
            if (start < 0) start = 0;
            if (end > d.Length) end = d.Length;
            if (start > d.Length) start = d.Length;
            if (end <= start) return new byte[0];
            var r = new byte[end - start];
            Buffer.BlockCopy(d, (int)start, r, 0, r.Length);
            return r;
        }
    }

    /// <summary>pdf.js CompiledFont.</summary>
    public abstract class CompiledFont
    {
        private readonly HashSet<int> _compiledCharCodes = new HashSet<int>();
        private readonly Dictionary<int, object> _compiledGlyphs = new Dictionary<int, object>();

        protected CompiledFont(double[] fontMatrix)
        {
            FontMatrix = fontMatrix;
        }

        public double[] FontMatrix { get; protected set; }
        public List<CmapRange> Cmap { get; protected set; }
        public IList<byte[]> Glyphs { get; protected set; }
        public bool IsCFFCIDFont { get; protected set; }
        public ICffFdSelect FdSelect { get; protected set; }
        public IList<CffFontDictInfo> FdArray { get; protected set; }

        /// <summary>
        /// pdf.js getPath(unicode): the outline of the first code point of <paramref name="unicode"/>, or null when this
        /// glyph and character were already returned. A glyph that failed to compile rethrows its error on every call.
        /// </summary>
        public GlyphOutline GetPath(string unicode)
        {
            if (string.IsNullOrEmpty(unicode)) return GetPath(-1);
            return GetPath(char.IsHighSurrogate(unicode[0]) && unicode.Length > 1 && char.IsLowSurrogate(unicode[1])
                ? char.ConvertToUtf32(unicode[0], unicode[1]) : unicode[0]);
        }

        public GlyphOutline GetPath(int codePoint)
        {
            int glyphId = LookupCmap(Cmap, codePoint);
            if (_compiledGlyphs.ContainsKey(glyphId) && _compiledCharCodes.Contains(codePoint)) return null;

            object path;
            if (!_compiledGlyphs.TryGetValue(glyphId, out path))
            {
                try
                {
                    path = CompileGlyph(glyphId >= 0 && glyphId < Glyphs.Count ? Glyphs[glyphId] : null, glyphId);
                }
                catch (Exception ex)
                {
                    path = ex; // Avoid attempting to re-compile a corrupt glyph.
                }
                _compiledGlyphs[glyphId] = path;
            }
            _compiledCharCodes.Add(codePoint);

            var error = path as Exception;
            if (error != null) throw new PdfException(error.Message, error);
            return (GlyphOutline)path;
        }

        /// <summary>True if this character's glyph was already handed out by <see cref="GetPath(int)"/>.</summary>
        public bool HasBuiltPath(int codePoint)
        {
            return _compiledCharCodes.Contains(codePoint) && _compiledGlyphs.ContainsKey(LookupCmap(Cmap, codePoint));
        }

        /// <summary>pdf.js compileGlyph(code, glyphId).</summary>
        public GlyphOutline CompileGlyph(byte[] code, int glyphId)
        {
            if (code == null || code.Length == 0 || code[0] == 14) return GlyphOutline.Empty;

            double[] fontMatrix = FontMatrix;
            if (IsCFFCIDFont)
            {
                // Top DICT's FontMatrix can be ignored because CFFCompiler always removes it and copies to FDArray DICTs.
                int fdIndex = FdSelect.GetFDIndex(glyphId);
                if (fdIndex >= 0 && fdIndex < FdArray.Count)
                    fontMatrix = FdArray[fdIndex].FontMatrix ?? new double[] { 0.001, 0, 0, 0.001, 0, 0 };
                else
                    PdfLog.Warn("Invalid fd index for glyph index.");
            }
            if (fontMatrix == null || fontMatrix.Length != 6 || Array.Exists(fontMatrix, double.IsNaN))
                throw new FormatError("Expected a valid fontMatrix.");

            var cmds = new GlyphCommands();
            cmds.Transform((double[])fontMatrix.Clone());
            CompileGlyphImpl(code, cmds, glyphId);
            cmds.Add(GlyphCommandType.ClosePath, null);
            return new GlyphOutline((double[])fontMatrix.Clone(), cmds.List);
        }

        internal abstract void CompileGlyphImpl(byte[] code, GlyphCommands cmds, int glyphId);

        /// <summary>pdf.js lookupCmap for a code point; returns the glyph id.</summary>
        internal static int LookupCmap(List<CmapRange> ranges, int code)
        {
            if (ranges == null || ranges.Count == 0) throw new FormatError("The font has no usable cmap.");
            int gid = 0, l = 0, r = ranges.Count - 1;
            while (l < r)
            {
                int c = (l + r + 1) >> 1;
                if (code < ranges[c].Start) r = c - 1;
                else l = c;
            }
            CmapRange range = ranges[l];
            if (code >= 0 && range.Start <= code && code <= range.End)
            {
                long id = range.IdDelta + (range.Ids != null ? range.Ids[code - range.Start] : code);
                gid = (int)(id & 0xffff);
            }
            return gid;
        }
    }

    /// <summary>Records commands like pdf.js <c>Commands</c>, unbaked.</summary>
    internal sealed class GlyphCommands
    {
        public readonly List<GlyphCommand> List = new List<GlyphCommand>();

        public void Add(GlyphCommandType type, double[] args)
        {
            List.Add(new GlyphCommand(type, args == null ? null : (double[])args.Clone()));
        }

        public void Transform(double[] m) { List.Add(new GlyphCommand(GlyphCommandType.Transform, m)); }
        public void Translate(double x, double y) { Transform(new double[] { 1, 0, 0, 1, x, y }); }
        public void Save() { List.Add(new GlyphCommand(GlyphCommandType.Save, null)); }
        public void Restore() { List.Add(new GlyphCommand(GlyphCommandType.Restore, null)); }
    }

    /// <summary>pdf.js TrueTypeCompiled.</summary>
    public sealed class TrueTypeCompiled : CompiledFont
    {
        public TrueTypeCompiled(IList<byte[]> glyphs, List<CmapRange> cmap, double[] fontMatrix)
            : base(fontMatrix ?? new double[] { 0.000488, 0, 0, 0.000488, 0, 0 })
        {
            Glyphs = glyphs;
            Cmap = cmap;
        }

        internal override void CompileGlyphImpl(byte[] code, GlyphCommands cmds, int glyphId)
        {
            GlyfCompiler.Compile(code, cmds, this, new List<byte[]>());
        }
    }

    /// <summary>pdf.js Type2Compiled.</summary>
    public sealed class Type2Compiled : CompiledFont
    {
        private static readonly byte[][] NoSubrs = new byte[0][];
        internal readonly byte[][] Subrs, Gsubrs;
        internal readonly int SubrsBias, GsubrsBias;
        internal readonly Func<string, int> GlyphNameMap;
        internal readonly Func<int, string> StandardEncoding;

        public Type2Compiled(CffFontInfo cffInfo, List<CmapRange> cmap, double[] fontMatrix)
            : base(fontMatrix ?? new double[] { 0.001, 0, 0, 0.001, 0, 0 })
        {
            if (cffInfo == null) throw new FormatError("The font has neither a glyf nor a CFF table.");
            Glyphs = cffInfo.Glyphs;
            Gsubrs = cffInfo.Gsubrs ?? NoSubrs;
            Subrs = cffInfo.Subrs ?? NoSubrs;
            Cmap = cmap;
            GlyphNameMap = FontRendererFactory.GlyphNameToUnicode;
            StandardEncoding = FontRendererFactory.StandardEncodingLookup;
            GsubrsBias = CharStringCompiler.GetSubroutineBias(Gsubrs);
            SubrsBias = CharStringCompiler.GetSubroutineBias(Subrs);
            IsCFFCIDFont = cffInfo.IsCFFCIDFont;
            FdSelect = cffInfo.FdSelect;
            FdArray = cffInfo.FdArray;
        }

        internal override void CompileGlyphImpl(byte[] code, GlyphCommands cmds, int glyphId)
        {
            CharStringCompiler.Compile(code, cmds, this, glyphId);
        }
    }

    /// <summary>pdf.js compileGlyf.</summary>
    internal static class GlyfCompiler
    {
        private sealed class Pt
        {
            public int Flags;
            public double X, Y;
        }

        private static double Float214(byte[] code, int off) { return FontBytes.I16(code, off) / 16384.0; }

        public static void Compile(byte[] code, GlyphCommands cmds, CompiledFont font, List<byte[]> visited)
        {
            if (code == null || code.Length == 0) return;
            foreach (byte[] v in visited)
            {
                if (ReferenceEquals(v, code))
                {
                    PdfLog.Warn("compileGlyf: skipping recursive composite glyph reference.");
                    return;
                }
            }
            visited.Add(code);

            double[] firstPoint = null;
            int i = 0;
            int numberOfContours = FontBytes.I16(code, i);
            int flags;
            double x = 0, y = 0;
            i += 10;
            if (numberOfContours < 0)
            {
                // composite glyph
                do
                {
                    flags = FontBytes.U16(code, i);
                    int glyphIndex = FontBytes.U16(code, i + 2);
                    i += 4;
                    double arg1, arg2;
                    if ((flags & 0x01) != 0)
                    {
                        if ((flags & 0x02) != 0)
                        {
                            arg1 = FontBytes.I16(code, i);
                            arg2 = FontBytes.I16(code, i + 2);
                        }
                        else
                        {
                            arg1 = FontBytes.U16(code, i);
                            arg2 = FontBytes.U16(code, i + 2);
                        }
                        i += 4;
                    }
                    else if ((flags & 0x02) != 0)
                    {
                        arg1 = (sbyte)ByteAt(code, i++);
                        arg2 = (sbyte)ByteAt(code, i++);
                    }
                    else
                    {
                        arg1 = FontBytes.Byte(code, i++);
                        arg2 = FontBytes.Byte(code, i++);
                    }
                    if ((flags & 0x02) != 0) { x = arg1; y = arg2; }
                    else { x = 0; y = 0; }
                    double scaleX = 1, scaleY = 1, scale01 = 0, scale10 = 0;
                    if ((flags & 0x08) != 0)
                    {
                        scaleX = scaleY = Float214(code, i);
                        i += 2;
                    }
                    else if ((flags & 0x40) != 0)
                    {
                        scaleX = Float214(code, i);
                        scaleY = Float214(code, i + 2);
                        i += 4;
                    }
                    else if ((flags & 0x80) != 0)
                    {
                        scaleX = Float214(code, i);
                        scale01 = Float214(code, i + 2);
                        scale10 = Float214(code, i + 4);
                        scaleY = Float214(code, i + 6);
                        i += 8;
                    }
                    byte[] subglyph = glyphIndex < font.Glyphs.Count ? font.Glyphs[glyphIndex] : null;
                    if (subglyph != null)
                    {
                        // The transform is applied even without a scale, as in pdf.js (see the TODOs there).
                        cmds.Save();
                        cmds.Transform(new[] { scaleX, scale01, scale10, scaleY, x, y });
                        Compile(subglyph, cmds, font, visited);
                        cmds.Restore();
                    }
                } while ((flags & 0x20) != 0);
            }
            else
            {
                // simple glyph
                var endPtsOfContours = new List<int>();
                int j;
                for (j = 0; j < numberOfContours; j++)
                {
                    endPtsOfContours.Add(FontBytes.U16(code, i));
                    i += 2;
                }
                int instructionLength = FontBytes.U16(code, i);
                i += 2 + instructionLength; // skipping the instructions
                int numberOfPoints = endPtsOfContours.Count == 0 ? 0 : endPtsOfContours[endPtsOfContours.Count - 1] + 1;
                var points = new List<Pt>();
                while (points.Count < numberOfPoints)
                {
                    double fb = FontBytes.Byte(code, i++);
                    flags = double.IsNaN(fb) ? 0 : (int)fb;
                    double repeat = 1;
                    if ((flags & 0x08) != 0) repeat += FontBytes.Byte(code, i++);
                    while (repeat > 0)
                    {
                        repeat--;
                        points.Add(new Pt { Flags = flags });
                    }
                }
                for (j = 0; j < numberOfPoints; j++)
                {
                    switch (points[j].Flags & 0x12)
                    {
                        case 0x00: x += FontBytes.I16(code, i); i += 2; break;
                        case 0x02: x -= FontBytes.Byte(code, i++); break;
                        case 0x12: x += FontBytes.Byte(code, i++); break;
                    }
                    points[j].X = x;
                }
                for (j = 0; j < numberOfPoints; j++)
                {
                    switch (points[j].Flags & 0x24)
                    {
                        case 0x00: y += FontBytes.I16(code, i); i += 2; break;
                        case 0x04: y -= FontBytes.Byte(code, i++); break;
                        case 0x24: y += FontBytes.Byte(code, i++); break;
                    }
                    points[j].Y = y;
                }

                int startPoint = 0;
                for (int c = 0; c < numberOfContours; c++)
                {
                    int endPoint = endPtsOfContours[c];
                    // contours might have implicit points, which is located in the middle between two neighboring off-curve points
                    var contour = new List<Pt>();
                    for (int k = startPoint; k < endPoint + 1 && k < points.Count; k++) contour.Add(points[k]);
                    if (contour.Count == 0) throw new FormatError("Invalid glyph contour.");
                    if ((contour[0].Flags & 1) != 0)
                    {
                        contour.Add(contour[0]); // using start point at the contour end
                    }
                    else if ((contour[contour.Count - 1].Flags & 1) != 0)
                    {
                        // first is off-curve point, trying to use one from the end
                        contour.Insert(0, contour[contour.Count - 1]);
                    }
                    else
                    {
                        // start and end are off-curve points, creating implicit one
                        var p = new Pt
                        {
                            Flags = 1,
                            X = (contour[0].X + contour[contour.Count - 1].X) / 2,
                            Y = (contour[0].Y + contour[contour.Count - 1].Y) / 2,
                        };
                        contour.Insert(0, p);
                        contour.Add(p);
                    }
                    // moveTo: close the current subpath in adding a straight line to the first point.
                    if (firstPoint != null) cmds.Add(GlyphCommandType.LineTo, firstPoint);
                    firstPoint = new[] { contour[0].X, contour[0].Y };
                    cmds.Add(GlyphCommandType.MoveTo, new[] { contour[0].X, contour[0].Y });
                    for (j = 1; j < contour.Count; j++)
                    {
                        if ((contour[j].Flags & 1) != 0)
                        {
                            cmds.Add(GlyphCommandType.LineTo, new[] { contour[j].X, contour[j].Y });
                        }
                        else if (j + 1 < contour.Count && (contour[j + 1].Flags & 1) != 0)
                        {
                            cmds.Add(GlyphCommandType.QuadraticCurveTo, new[] { contour[j].X, contour[j].Y, contour[j + 1].X, contour[j + 1].Y });
                            j++;
                        }
                        else if (j + 1 < contour.Count)
                        {
                            cmds.Add(GlyphCommandType.QuadraticCurveTo, new[]
                            {
                                contour[j].X, contour[j].Y,
                                (contour[j].X + contour[j + 1].X) / 2, (contour[j].Y + contour[j + 1].Y) / 2,
                            });
                        }
                        else throw new FormatError("Invalid glyph contour.");
                    }
                    startPoint = endPoint + 1;
                }
            }
            visited.RemoveAt(visited.Count - 1);
        }

        private static byte ByteAt(byte[] d, int i)
        {
            if (i < 0 || i >= d.Length) throw new FormatError("Offset is outside the bounds of the data.");
            return d[i];
        }
    }
}
