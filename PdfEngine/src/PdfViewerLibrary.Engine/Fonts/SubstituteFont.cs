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

        private readonly CompiledFont _renderer;
        private readonly byte[] _data;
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
