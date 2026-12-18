// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code: the outlines used to draw fonts that are not
// embedded. As PDFium does for the standard 14 fonts and for substituted fonts, the glyphs come from the Foxit fonts
// bundled in Fonts/Substitute (PDFium core/fxge/fontdata/chromefontdata, BSD-3, see NOTICE), looked up by Unicode through
// the glyph names of the font program.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>A bundled substitute font program: outlines by Unicode.</summary>
    internal sealed class SubstituteFont
    {
        private static readonly Dictionary<string, SubstituteFont> Cache = new Dictionary<string, SubstituteFont>(StringComparer.Ordinal);

        private CompiledFont _renderer;
        private readonly byte[] _data;
        private FreeType.Autofit.EngineAfFace _sfnt;
        private readonly Dictionary<int, int> _glyphByUnicode = new Dictionary<int, int>();
        private readonly Dictionary<int, GlyphOutline> _outlines = new Dictionary<int, GlyphOutline>();

        private SubstituteFont(byte[] data, bool dingbats)
        {
            _data = data;
            CffFontInfo info = FontRendererFactory.ParseCff(data, 0, data.Length, false, true);
            _renderer = new Type2Compiled(info, null, new[] { 0.001, 0, 0, 0.001, 0, 0 });
            List<object> charset = new CFFFont(new Core.Stream(data), new FontProperties()).GetCharset();
            Dictionary<string, int> names = dingbats ? GlyphList.GetDingbatsGlyphsUnicode() : GlyphList.GetGlyphsUnicode();
            for (int gid = 1; gid < charset.Count; gid++)
            {
                string name = charset[gid] as string;
                if (name == null) continue;
                int unicode = Unicode.GetUnicodeForGlyph(name, names);
                if (unicode > 0 && !_glyphByUnicode.ContainsKey(unicode)) _glyphByUnicode[unicode] = gid;
            }
        }

        /// <summary>True for an installed Windows TrueType font (see <see cref="ForSystem"/>), false for the bundled Foxit CFF.</summary>
        internal bool IsSystem { get { return _sfnt != null; } }

        private SubstituteFont(byte[] ttf)
        {
            _data = ttf;
            _sfnt = FreeType.Autofit.EngineAfFace.FromSfnt(ttf);
            _sfnt.SelectCharmap(FreeType.Autofit.AfEncoding.Unicode);
        }

        /// <summary>The auto-hinter's view of a system font.</summary>
        internal FreeType.Autofit.EngineAfFace Sfnt { get { return _sfnt; } }

        /// <summary>The installed Windows font that replaces the Foxit one (Arial, Times New Roman, Courier New); null when it is missing.</summary>
        public static SubstituteFont ForSystem(Font font)
        {
            string resource = ResourceNameOf(font);
            string file = SystemFontFile(resource);
            if (file == null) return null;
            return LoadSystem(file);
        }

        private static readonly string[] CjkFiles = { "simsun.ttc", "msgothic.ttc", "msyh.ttc", "mingliub.ttc" };

        /// <summary>
        /// An installed CJK font that has a glyph for <paramref name="unicode"/> (Hangul: Malgun Gothic first); null when none has.
        /// The bundled Foxit fonts cover Latin only, so CJK text of fonts that are not embedded is drawn with these.
        /// </summary>
        public static SubstituteFont ForCjk(int unicode)
        {
            bool hangul = (unicode >= 0xAC00 && unicode <= 0xD7AF) || (unicode >= 0x1100 && unicode <= 0x11FF) || (unicode >= 0x3130 && unicode <= 0x318F);
            if (hangul)
            {
                SubstituteFont h = LoadSystem("malgun.ttf");
                if (h != null && h.GetGlyphId(unicode) > 0) return h;
            }
            foreach (string file in CjkFiles)
            {
                SubstituteFont f = LoadSystem(file);
                if (f != null && f.GetGlyphId(unicode) > 0) return f;
            }
            return null;
        }

        /// <summary>Whether the code point belongs to a script of the CJK fonts (ideographs, kana, Hangul, CJK punctuation, full width forms).</summary>
        public static bool IsCjk(int c)
        {
            return (c >= 0x2E80 && c <= 0x9FFF) || (c >= 0xAC00 && c <= 0xD7AF) || (c >= 0xF900 && c <= 0xFAFF) || (c >= 0xFE30 && c <= 0xFE4F)
                || (c >= 0xFF00 && c <= 0xFFEF) || (c >= 0x1100 && c <= 0x11FF) || (c >= 0x2000 && c <= 0x2BFF) || (c >= 0x20000 && c <= 0x2FFFF);
        }

        private static SubstituteFont LoadSystem(string file)
        {
            string key = "sys:" + file;
            lock (Cache)
            {
                SubstituteFont result;
                if (Cache.TryGetValue(key, out result)) return result;
                try
                {
                    string dir = Environment.GetEnvironmentVariable("windir");
                    string path = string.IsNullOrEmpty(dir) ? null : Path.Combine(Path.Combine(dir, "Fonts"), file);
                    result = path != null && File.Exists(path) ? new SubstituteFont(FirstFace(File.ReadAllBytes(path))) : null;
                }
                catch (Exception ex)
                {
                    PdfLog.Warn("Cannot load the system font " + file + ": " + ex.Message);
                    result = null;
                }
                Cache[key] = result;
                return result;
            }
        }

        /// <summary>
        /// The font file as a plain sfnt: a TrueType collection gets the table directory of its first font written to the start of
        /// the buffer (the tables keep their absolute offsets; the collection header and directories are not needed any more).
        /// </summary>
        internal static byte[] FirstFace(byte[] d)
        {
            if (d.Length < 16 || d[0] != (byte)'t' || d[1] != (byte)'t' || d[2] != (byte)'c' || d[3] != (byte)'f') return d;
            int off = (d[12] << 24) | (d[13] << 16) | (d[14] << 8) | d[15];
            int numTables = (d[off + 4] << 8) | d[off + 5];
            int length = 12 + 16 * numTables;
            if (off < 0 || off + length > d.Length) throw new InvalidDataException("Bad TrueType collection.");
            byte[] dir = new byte[length];
            Buffer.BlockCopy(d, off, dir, 0, length);
            Buffer.BlockCopy(dir, 0, d, 0, length);
            return d;
        }

        private static string SystemFontFile(string resource)
        {
            switch (resource)
            {
                case "FoxitSans": return "arial.ttf";
                case "FoxitSansBold": return "arialbd.ttf";
                case "FoxitSansItalic": return "ariali.ttf";
                case "FoxitSansBoldItalic": return "arialbi.ttf";
                case "FoxitSerif": return "times.ttf";
                case "FoxitSerifBold": return "timesbd.ttf";
                case "FoxitSerifItalic": return "timesi.ttf";
                case "FoxitSerifBoldItalic": return "timesbi.ttf";
                case "FoxitFixed": return "cour.ttf";
                case "FoxitFixedBold": return "courbd.ttf";
                case "FoxitFixedItalic": return "couri.ttf";
                case "FoxitFixedBoldItalic": return "courbi.ttf";
                default: return null;
            }
        }

        /// <summary>The substitute for a font without a font program; null when the bundled data is unavailable.</summary>
        public static SubstituteFont For(Font font)
        {
            string resource = ResourceNameOf(font);
            lock (Cache)
            {
                SubstituteFont result;
                if (Cache.TryGetValue(resource, out result)) return result;
                try
                {
                    using (System.IO.Stream s = typeof(SubstituteFont).Assembly.GetManifestResourceStream(
                        "PdfViewerLibrary.Engine.Fonts.Substitute." + resource + ".cff"))
                    {
                        if (s == null) result = null;
                        else
                        {
                            var ms = new MemoryStream();
                            byte[] buffer = new byte[8192];
                            int n;
                            while ((n = s.Read(buffer, 0, buffer.Length)) > 0) ms.Write(buffer, 0, n);
                            result = new SubstituteFont(ms.ToArray(), resource == "FoxitDingbats");
                        }
                    }
                }
                catch (Exception ex)
                {
                    PdfLog.Warn("Cannot load the substitute font " + resource + ": " + ex.Message);
                    result = null;
                }
                Cache[resource] = result;
                return result;
            }
        }

        private static string ResourceNameOf(Font font)
        {
            string std = font.StandardFontName ?? string.Empty;
            string name = font.Name ?? string.Empty;
            if (std.IndexOf("Symbol", StringComparison.OrdinalIgnoreCase) >= 0 || (std.Length == 0 && name.IndexOf("Symbol", StringComparison.OrdinalIgnoreCase) >= 0))
                return "FoxitSymbol";
            if (std.IndexOf("Dingbats", StringComparison.OrdinalIgnoreCase) >= 0 || (std.Length == 0 && name.IndexOf("Dingbats", StringComparison.OrdinalIgnoreCase) >= 0))
                return "FoxitDingbats";
            string family;
            if (std.StartsWith("Courier", StringComparison.Ordinal)) family = "Fixed";
            else if (std.StartsWith("Times", StringComparison.Ordinal)) family = "Serif";
            else if (std.StartsWith("Helvetica", StringComparison.Ordinal)) family = "Sans";
            else family = font.IsMonospace ? "Fixed" : (font.IsSerifFont ? "Serif" : "Sans");
            bool bold = font.Bold || std.IndexOf("Bold", StringComparison.Ordinal) >= 0;
            bool italic = font.Italic || std.IndexOf("Italic", StringComparison.Ordinal) >= 0 || std.IndexOf("Oblique", StringComparison.Ordinal) >= 0;
            return "Foxit" + family + (bold ? "Bold" : "") + (italic ? "Italic" : "");
        }

        /// <summary>The glyph renderer of the program (for the auto-hinter's view of the font).</summary>
        internal CompiledFont Renderer { get { return _renderer; } }

        /// <summary>The bare CFF program (for the FreeType glyph loaders).</summary>
        internal byte[] Data { get { return _data; } }

        /// <summary>The glyph id of a Unicode code point in <see cref="Data"/>; -1 when the substitute has none.</summary>
        internal int GetGlyphId(int unicode)
        {
            int gid;
            if (_sfnt != null)
            {
                gid = _sfnt.GetCharIndex((uint)unicode);
                return gid > 0 ? gid : -1;
            }
            if (_glyphByUnicode.TryGetValue(unicode, out gid)) return gid;
            if (unicode == 0xA0 && _glyphByUnicode.TryGetValue(0x20, out gid)) return gid;
            return -1;
        }

        /// <summary>The outline of a Unicode code point; null when the substitute has no glyph for it.</summary>
        public GlyphOutline GetOutline(int unicode)
        {
            int gid;
            if (!_glyphByUnicode.TryGetValue(unicode, out gid))
            {
                if (unicode == 0xA0 && _glyphByUnicode.TryGetValue(0x20, out gid)) { }
                else return null;
            }
            lock (_outlines)
            {
                GlyphOutline outline;
                if (_outlines.TryGetValue(gid, out outline)) return outline;
                try
                {
                    outline = _renderer.CompileGlyph(_renderer.Glyphs[gid], gid);
                }
                catch (Exception)
                {
                    outline = null;
                }
                _outlines[gid] = outline;
                return outline;
            }
        }
    }
}
