// IAfFace over the engine's font programs (Fonts/FontRenderer.cs: FontRendererFactory / CompiledFont, glyph outlines
// converted by FreeType/OutlineConversion.cs). Not FreeType code, but it reproduces what the FreeType 2.4.3 drivers hand to
// the auto-fitter (commit a5a32c15): the sfnt cmap charmap selection of sfobjs.c (sfnt_find_encoding) and ftobjs.c
// (find_unicode_charmap, FT_Select_Charmap), the face and style flags of sfobjs.c / cffobjs.c, the horizontal and
// fall-back vertical glyph metrics of ttgload.c (compute_glyph_metrics), and the psnames glyph-name charmap (pstables.h,
// psmodule.c) for name-keyed CFF faces.
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// Limits (documented, measured by the differential tests): cmap formats 2, 8, 10, 13 and 14 are not read; the vmtx
// table is ignored (vertical metrics use the OS/2 or hhea fall-back FreeType applies without vertical metrics);
// glyph advance widths of CFF faces come from the CFF parser's charstring widths (FromCff(font, cff)) or the caller;
// the outline adapter drops contours of fewer than three points (see OutlineConversion), so glyphs that have one are not
// bit-identical to FreeType's.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.FreeType.Autofit
{
    /// <summary>An <see cref="IAfFace"/> over a TrueType/OpenType font program or a CFF compiled by the engine.</summary>
    public sealed class EngineAfFace : IAfFace
    {
        private sealed class CharMap
        {
            public int PlatformId, EncodingId;
            public AfEncoding Encoding;
            public uint[] Codes;     // sorted
            public int[] Glyphs;
        }

        private readonly CompiledFont _font;
        private TtGlyfLoader _tt;
        private readonly int _glyphCount;
        private readonly int _unitsPerEm;
        private readonly bool _fixedWidth;
        private readonly bool _italic;
        private readonly Func<int, int> _advance;
        private readonly List<CharMap> _charmaps = new List<CharMap>();
        private CharMap _current;
        private readonly Dictionary<int, AfGlyph> _cache = new Dictionary<int, AfGlyph>();

        // sfnt-derived vertical metrics fall-back (ttgload.c compute_glyph_metrics)
        private readonly bool _hasOs2;
        private readonly int _typoAscender, _typoDescender, _hheaAscender, _hheaDescender;
        private readonly byte[] _sfnt;

        private EngineAfFace(CompiledFont font, int glyphCount, int unitsPerEm, bool fixedWidth, bool italic, Func<int, int> advance,
                             byte[] sfnt)
        {
            _font = font;
            _glyphCount = glyphCount;
            _unitsPerEm = unitsPerEm;
            _fixedWidth = fixedWidth;
            _italic = italic;
            _advance = advance;
            _sfnt = sfnt;
        }

        private EngineAfFace(byte[] sfnt, CompiledFont font, Tables t, int glyphCount, int unitsPerEm, bool fixedWidth, bool italic)
            : this(font, glyphCount, unitsPerEm, fixedWidth, italic, null, sfnt)
        {
            _hasOs2 = t.Os2Offset >= 0;
            if (_hasOs2 && t.Os2Length >= 72)
            {
                _typoAscender = (short)U16(sfnt, t.Os2Offset + 68);
                _typoDescender = (short)U16(sfnt, t.Os2Offset + 70);
            }
            if (t.HheaOffset >= 0)
            {
                _hheaAscender = (short)U16(sfnt, t.HheaOffset + 4);
                _hheaDescender = (short)U16(sfnt, t.HheaOffset + 6);
            }
            _numHMetrics = t.NumHMetrics;
            _hmtxOffset = t.HmtxOffset;
            _hmtxLength = t.HmtxLength;
        }

        private int _numHMetrics, _hmtxOffset = -1, _hmtxLength;

        public int UnitsPerEm { get { return _unitsPerEm; } }
        public int GlyphCount { get { return _glyphCount; } }
        public bool IsFixedWidth { get { return _fixedWidth; } }
        public bool IsItalic { get { return _italic; } }

        // ---------------------------------------------------------------------------------------------------------
        // sfnt (TrueType and OpenType/CFF)
        // ---------------------------------------------------------------------------------------------------------

        private sealed class Tables
        {
            public int CmapOffset = -1, CmapLength;
            public int HeadOffset = -1, MaxpOffset = -1, HheaOffset = -1, HmtxOffset = -1, HmtxLength, PostOffset = -1, Os2Offset = -1, Os2Length;
            public int GlyfOffset = -1, GlyfLength, LocaOffset = -1, LocaLength, CffOffset = -1;
            public int NumHMetrics;
        }

        private static int U16(byte[] d, int o) { return (d[o] << 8) | d[o + 1]; }
        private static long U32(byte[] d, int o) { return ((long)d[o] << 24) | ((long)d[o + 1] << 16) | ((long)d[o + 2] << 8) | d[o + 3]; }

        /// <summary>
        /// A face over an sfnt font program (embedded TrueType, or OpenType with a CFF table). <paramref name="advance"/>
        /// optionally replaces the hmtx advances (in font units).
        /// </summary>
        public static EngineAfFace FromSfnt(byte[] data)
        {
            if (data == null) throw new ArgumentNullException("data");
            var t = new Tables();
            int numTables = U16(data, 4);
            for (int i = 0, p = 12; i < numTables; i++, p += 16)
            {
                string tag = "" + (char)data[p] + (char)data[p + 1] + (char)data[p + 2] + (char)data[p + 3];
                int off = (int)U32(data, p + 8);
                int len = (int)U32(data, p + 12);
                switch (tag)
                {
                    case "cmap": t.CmapOffset = off; t.CmapLength = len; break;
                    case "head": t.HeadOffset = off; break;
                    case "maxp": t.MaxpOffset = off; break;
                    case "hhea": t.HheaOffset = off; break;
                    case "hmtx": t.HmtxOffset = off; t.HmtxLength = len; break;
                    case "post": t.PostOffset = off; break;
                    case "OS/2": t.Os2Offset = off; t.Os2Length = len; break;
                    case "glyf": t.GlyfOffset = off; t.GlyfLength = len; break;
                    case "loca": t.LocaOffset = off; t.LocaLength = len; break;
                    case "CFF ": t.CffOffset = off; break;
                }
            }
            if (t.HeadOffset < 0 || t.MaxpOffset < 0) throw new FormatException("The font has no head/maxp table.");

            int unitsPerEm = U16(data, t.HeadOffset + 18);
            int numGlyphs = U16(data, t.MaxpOffset + 4);
            int macStyle = U16(data, t.HeadOffset + 44);
            if (t.HheaOffset >= 0) t.NumHMetrics = U16(data, t.HheaOffset + 34);

            // sfobjs.c: style flags and FT_FACE_FLAG_FIXED_WIDTH
            bool hasOs2 = t.Os2Offset >= 0 && t.Os2Length >= 64;
            bool italic;
            if (hasOs2)
            {
                int fsSelection = U16(data, t.Os2Offset + 62);
                italic = (fsSelection & 512) != 0 || (fsSelection & 1) != 0;
            }
            else
                italic = (macStyle & 2) != 0;
            bool fixedWidth = t.PostOffset >= 0 && U32(data, t.PostOffset + 12) != 0;

            CompiledFont font = null;
            TtGlyfLoader tt = null;
            if (t.GlyfOffset >= 0 && t.LocaOffset >= 0)
                tt = new TtGlyfLoader(data, t.GlyfOffset, Math.Min(t.GlyfLength, data.Length - t.GlyfOffset), t.LocaOffset,
                                      Math.Min(t.LocaLength, data.Length - t.LocaOffset), U16(data, t.HeadOffset + 50) != 0, numGlyphs, MaxComponentDepth(data, t.MaxpOffset));
            else
            {
                // the engine's cmap reader knows only some formats and the face reads the cmap itself: hide it from the factory
                byte[] copy = (byte[])data.Clone();
                for (int i = 0, p = 12; i < numTables; i++, p += 16)
                    if (copy[p] == 'c' && copy[p + 1] == 'm' && copy[p + 2] == 'a' && copy[p + 3] == 'p') copy[p] = (byte)'x';
                font = FontRendererFactory.Create(copy, null, true, false);
            }
            var face = new EngineAfFace(data, font, t, numGlyphs, unitsPerEm, fixedWidth, italic);
            face._tt = tt;
            if (t.CmapOffset >= 0) face.ReadCmaps(data, t.CmapOffset, t.CmapLength);
            return face;
        }

        // maxp version 1.0 only; the field is clamped to 100 by tt_face_load_maxp
        private static int MaxComponentDepth(byte[] d, int maxp)
        {
            if (maxp + 32 > d.Length || U32(d, maxp) < 0x10000) return 0;
            return U16(d, maxp + 30);
        }

        private static AfEncoding FindEncoding(int platform, int encoding)
        {
            switch (platform)
            {
                case 2: return AfEncoding.Unicode;           // TT_PLATFORM_ISO
                case 0: return AfEncoding.Unicode;           // TT_PLATFORM_APPLE_UNICODE
                case 1: return encoding == 0 ? AfEncoding.AppleRoman : AfEncoding.None;
                case 3: return encoding == 1 || encoding == 10 ? AfEncoding.Unicode : AfEncoding.None;
            }
            return AfEncoding.None;
        }

        private void ReadCmaps(byte[] d, int start, int length)
        {
            if (length < 4 || start + 4 > d.Length) return;
            int n = U16(d, start + 2);
            for (int i = 0; i < n; i++)
            {
                int rec = start + 4 + 8 * i;
                if (rec + 8 > d.Length) break;
                int platform = U16(d, rec), encoding = U16(d, rec + 2);
                long offset = U32(d, rec + 4);
                try
                {
                    var map = new CharMap { PlatformId = platform, EncodingId = encoding, Encoding = FindEncoding(platform, encoding) };
                    if (!ReadSubtable(d, start + (int)offset, map)) continue;
                    _charmaps.Add(map);
                }
                catch (IndexOutOfRangeException) { }
            }
        }

        private bool ReadSubtable(byte[] d, int p, CharMap map)
        {
            int format = U16(d, p);
            var codes = new List<uint>();
            var gids = new List<int>();
            Action<long, int> add = (c, g) =>
            {
                if (g != 0 && g < _glyphCount) { codes.Add((uint)c); gids.Add(g); }
            };

            switch (format)
            {
                case 0:
                    for (int c = 0; c < 256; c++) add(c, d[p + 6 + c]);
                    break;
                case 4:
                    {
                        int segCountX2 = U16(d, p + 6);
                        int endBase = p + 14;
                        int startBase = endBase + segCountX2 + 2;
                        int deltaBase = startBase + segCountX2;
                        int rangeBase = deltaBase + segCountX2;
                        for (int s = 0; s < segCountX2 / 2; s++)
                        {
                            int end = U16(d, endBase + 2 * s), start = U16(d, startBase + 2 * s);
                            int delta = U16(d, deltaBase + 2 * s), range = U16(d, rangeBase + 2 * s);
                            for (int c = start; c <= end; c++)
                            {
                                if (c == 0xFFFF) continue;
                                int g;
                                if (range == 0) g = (c + delta) & 0xFFFF;
                                else
                                {
                                    int q = rangeBase + 2 * s + range + 2 * (c - start);
                                    if (q + 2 > d.Length) { g = 0; }
                                    else
                                    {
                                        g = U16(d, q);
                                        if (g != 0) g = (g + delta) & 0xFFFF;
                                    }
                                }
                                add(c, g);
                            }
                        }
                        // segments may be unsorted or overlap in broken fonts; keep the first mapping of a code like a linear search
                        Dedupe(codes, gids);
                        break;
                    }
                case 6:
                    {
                        int first = U16(d, p + 6), count = U16(d, p + 8);
                        for (int i = 0; i < count; i++) add(first + i, U16(d, p + 10 + 2 * i));
                        break;
                    }
                case 12:
                    {
                        long groups = U32(d, p + 12);
                        for (long i = 0; i < groups; i++)
                        {
                            int q = p + 16 + 12 * (int)i;
                            long s = U32(d, q), e = U32(d, q + 4), g0 = U32(d, q + 8);
                            for (long c = s; c <= e && c - s < 0x110000; c++) add(c, (int)(g0 + (c - s)));
                        }
                        break;
                    }
                default:
                    return false;
            }

            var keys = codes.ToArray();
            var vals = gids.ToArray();
            Array.Sort(keys, vals);
            map.Codes = keys;
            map.Glyphs = vals;
            return true;
        }

        private static void Dedupe(List<uint> codes, List<int> gids)
        {
            var seen = new HashSet<uint>();
            for (int i = 0; i < codes.Count; i++)
            {
                if (!seen.Add(codes[i])) { codes.RemoveAt(i); gids.RemoveAt(i); i--; }
            }
        }

        // ---------------------------------------------------------------------------------------------------------
        // name-keyed CFF
        // ---------------------------------------------------------------------------------------------------------

        private const uint VariantBit = 0x80000000u;

        /// <summary>
        /// A face over a CFF font compiled by the engine (glyph ids are charstring indices). <paramref name="glyphNames"/>
        /// (null for CID-keyed fonts) feeds the psnames Unicode charmap. <paramref name="advance"/> maps a glyph id to its
        /// font-unit advance width. <paramref name="fixedWidth"/> and <paramref name="italic"/> are the CFF top dict's
        /// isFixedPitch and a non-zero ItalicAngle.
        /// </summary>
        public static EngineAfFace FromCff(CompiledFont font, IList<string> glyphNames, Func<int, int> advance, bool fixedWidth, bool italic)
        {
            if (font == null) throw new ArgumentNullException("font");
            int upem = OutlineConversion.UnitsPerEmFromFontMatrix(font.FontMatrix);
            var face = new EngineAfFace(font, font.Glyphs.Count, upem, fixedWidth, italic, advance, null);
            if (glyphNames != null) face.BuildPsNamesCharmap(glyphNames);
            return face;
        }

        /// <summary>
        /// A face over a CFF font and its compiled form. The advances are the charstring widths kept by the CFF parser,
        /// truncated like cffgload.c (nominalWidthX + (width >> 16), defaultWidthX without a width); the fixed-width and
        /// italic flags come from the top DICT like cffobjs.c (isFixedPitch, non-zero ItalicAngle).
        /// </summary>
        public static EngineAfFace FromCff(CompiledFont font, CFF cff)
        {
            if (cff == null) throw new ArgumentNullException("cff");
            List<string> names = null;
            if (!cff.IsCIDFont && cff.Charset != null)
            {
                names = new List<string>();
                foreach (object o in cff.Charset.Charset) names.Add(o as string ?? ".notdef");
            }
            List<double> widths = cff.Widths;
            Func<int, int> advance = gid =>
            {
                if (widths == null || gid < 0 || gid >= widths.Count) return 0;
                return unchecked((int)Math.Floor(widths[gid]));
            };
            bool fixedPitch = cff.TopDict.GetNumber("isFixedPitch") != 0;
            bool italic = cff.TopDict.GetNumber("ItalicAngle") != 0;
            return FromCff(font, names, advance, fixedPitch, italic);
        }

        private void BuildPsNamesCharmap(IList<string> names)
        {
            var map = new CharMap { Encoding = AfEncoding.Unicode };
            var pairs = new List<KeyValuePair<uint, int>>();
            for (int g = 0; g < names.Count && g < _glyphCount; g++)
            {
                uint u = PsUnicodeValue(names[g]);
                if ((u & ~VariantBit) != 0) pairs.Add(new KeyValuePair<uint, int>(u, g));
            }
            pairs.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Value.CompareTo(b.Value));
            var codes = new List<uint>();
            var gids = new List<int>();
            // base glyphs first (a variant only provides the character when no base glyph exists)
            var seen = new HashSet<uint>();
            foreach (var kv in pairs)
                if ((kv.Key & VariantBit) == 0 && seen.Add(kv.Key)) { codes.Add(kv.Key); gids.Add(kv.Value); }
            foreach (var kv in pairs)
                if ((kv.Key & VariantBit) != 0 && seen.Add(kv.Key & ~VariantBit)) { codes.Add(kv.Key & ~VariantBit); gids.Add(kv.Value); }
            var keys = codes.ToArray();
            var vals = gids.ToArray();
            Array.Sort(keys, vals);
            map.Codes = keys;
            map.Glyphs = vals;
            if (keys.Length > 0) _charmaps.Add(map);
        }

        private static int Hex(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        /// <summary>ps_unicode_value (psmodule.c).</summary>
        private static uint PsUnicodeValue(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;

            // "uniXXXX" / "uniXXXXXXXX" (4 uppercase hex digits, optionally followed by a variant suffix)
            if (name.Length >= 7 && name[0] == 'u' && name[1] == 'n' && name[2] == 'i')
            {
                uint value = 0;
                int count = 0;
                for (int i = 3; i < name.Length && count < 4; i++, count++)
                {
                    int h = Hex(name[i]);
                    if (h < 0) break;
                    value = (value << 4) | (uint)h;
                }
                if (count == 4 && (name.Length == 7 || name[7] == '.')) return value | (name.Length == 7 ? 0 : VariantBit);
            }

            // "uXXXX[XX]"
            if (name.Length >= 5 && name[0] == 'u')
            {
                uint value = 0;
                int count = 0;
                for (int i = 1; i < name.Length && count < 6; i++, count++)
                {
                    int h = Hex(name[i]);
                    if (h < 0) break;
                    value = (value << 4) | (uint)h;
                }
                if (count >= 4 && (name.Length == 1 + count || name[1 + count] == '.')) return value | (name.Length == 1 + count ? 0 : VariantBit);
            }

            // look for a non-initial dot in the glyph name in order to find variants like `A.swash', `e.final', etc.
            int dot = name.IndexOf('.', 1 < name.Length ? 1 : name.Length);
            string baseName = dot < 0 ? name : name.Substring(0, dot);
            int uni;
            if (!GlyphList.GetGlyphsUnicode().TryGetValue(baseName, out uni) || uni <= 0) return 0;
            return dot < 0 ? (uint)uni : ((uint)uni | VariantBit);
        }

        // ---------------------------------------------------------------------------------------------------------
        // IAfFace
        // ---------------------------------------------------------------------------------------------------------

        public bool SelectCharmap(AfEncoding encoding)
        {
            if (encoding == AfEncoding.Unicode)
            {
                // find_unicode_charmap: prefer a UCS-4 table, scanning from the last charmap
                for (int i = _charmaps.Count - 1; i >= 0; i--)
                {
                    CharMap c = _charmaps[i];
                    if (c.Encoding == AfEncoding.Unicode && ((c.PlatformId == 3 && c.EncodingId == 10) || (c.PlatformId == 0 && c.EncodingId == 4)))
                    {
                        _current = c;
                        return true;
                    }
                }
                for (int i = _charmaps.Count - 1; i >= 0; i--)
                {
                    if (_charmaps[i].Encoding == AfEncoding.Unicode) { _current = _charmaps[i]; return true; }
                }
                return false;
            }

            foreach (CharMap c in _charmaps)
            {
                if (c.Encoding == encoding) { _current = c; return true; }
            }
            return false;
        }

        public object GetCharmap() { return _current; }

        public void SetCharmap(object charmap) { _current = (CharMap)charmap; }

        public int GetCharIndex(uint charcode)
        {
            CharMap c = _current;
            if (c == null) return 0;
            int i = Array.BinarySearch(c.Codes, charcode);
            if (i < 0) return 0;
            int g = c.Glyphs[i];
            return g >= _glyphCount ? 0 : g;
        }

        public uint GetNextChar(uint charcode, out int glyphIndex)
        {
            glyphIndex = 0;
            CharMap c = _current;
            if (c == null) return 0;
            int i = Array.BinarySearch(c.Codes, charcode);
            i = i >= 0 ? i + 1 : ~i;
            if (i >= c.Codes.Length) return 0;
            glyphIndex = c.Glyphs[i];
            return c.Codes[i];
        }

        public bool LoadGlyph(int glyphIndex, out AfGlyph glyph)
        {
            glyph = null;
            if (glyphIndex < 0 || glyphIndex >= _glyphCount) return false;
            if (_cache.TryGetValue(glyphIndex, out glyph)) return glyph != null;

            try
            {
                FtOutline outline;
                int xMin = 0, yMax = 0;
                bool haveHeader = false;
                if (_tt != null)
                {
                    if (!_tt.Load(glyphIndex, out outline)) { _cache[glyphIndex] = null; return false; }
                    haveHeader = _tt.TryHeader(glyphIndex, out xMin, out yMax);
                }
                else
                {
                    byte[] code = glyphIndex < _font.Glyphs.Count ? _font.Glyphs[glyphIndex] : null;
                    GlyphOutline go = _font.CompileGlyph(code, glyphIndex);
                    outline = go.IsEmpty ? new FtOutline() : OutlineConversion.ToFontUnits(go);
                }

                var g = new AfGlyph { Outline = outline };
                FtGlyphMetrics m = new FtGlyphMetrics();
                m.HoriAdvance = Advance(glyphIndex);
                if (!haveHeader)
                {
                    FtBBox cbox;
                    FtOutlineOps.FT_Outline_Get_CBox(outline, out cbox);
                    xMin = cbox.XMin;
                    yMax = cbox.YMax;
                }
                m.HoriBearingX = xMin;
                m.HoriBearingY = yMax;
                m.VertBearingX = m.HoriBearingX - m.HoriAdvance / 2;
                if (_hasOs2 || _sfnt != null)
                {
                    m.VertBearingY = (short)((_hasOs2 ? _typoAscender : _hheaAscender) - yMax);
                    m.VertAdvance = (ushort)(_hasOs2 ? _typoAscender - _typoDescender : _hheaAscender - _hheaDescender);
                }
                g.Metrics = m;
                glyph = g;
            }
            catch (PdfException)
            {
                glyph = null;
            }
            _cache[glyphIndex] = glyph;
            return glyph != null;
        }

        private int Advance(int glyphIndex)
        {
            if (_advance != null) return _advance(glyphIndex);
            if (_sfnt == null || _hmtxOffset < 0 || _numHMetrics <= 0) return 0;
            int idx = glyphIndex < _numHMetrics ? glyphIndex : _numHMetrics - 1;
            int off = _hmtxOffset + 4 * idx;
            if (off + 2 > _sfnt.Length) return 0;
            return U16(_sfnt, off);
        }

        public bool GetAdvance(int glyphIndex, out int advance)
        {
            advance = 0;
            if (glyphIndex < 0 || glyphIndex >= _glyphCount) return false;
            advance = Advance(glyphIndex);
            return true;
        }
    }
}
