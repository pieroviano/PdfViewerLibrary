// Ported from pdf.js src/core/cff_font.js (CFFFont) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>
    /// A CFF font program (FontFile3 /Type1C or /CIDFontType0C): the parsed <see cref="Cff"/>, the compiled (sanitized)
    /// CFF bytes in <see cref="Data"/>, the seac glyph pairs, and the glyph mappings.
    /// </summary>
    public class CFFFont
    {
        private readonly int _replacedGlyphId = -1;

        public bool IsCompiled;

        public FontProperties Properties;
        public CFF Cff;

        /// <summary>The glyph id glyph 0 was duplicated to (0 when the duplication was not possible).</summary>
        public int GlyphZeroId;

        /// <summary>Glyph id to (adx, ady, bchar, achar) for glyphs built with seac.</summary>
        public Dictionary<int, double[]> Seacs;

        /// <summary>The compiled CFF data, or the original data when compilation failed.</summary>
        public byte[] Data;

        public CFFFont(BaseStream file, FontProperties properties)
        {
            Properties = properties;

            var parser = new CFFParser(file, properties, FontsUtils.SeacAnalysisEnabled);
            Cff = parser.Parse();
            int charStringCount = Cff.CharStringCount;
            GlyphZeroId = Cff.DuplicateFirstGlyph(true);
            if (GlyphZeroId > 0 && GlyphZeroId < charStringCount)
            {
                // Glyph 0 replaced an existing empty glyph.
                _replacedGlyphId = GlyphZeroId;
            }
            var compiler = new CFFCompiler(Cff);
            Seacs = Cff.Seacs;
            try
            {
                Data = compiler.Compile();
                IsCompiled = true;
            }
            catch (Exception ex)
            {
                PdfLog.Warn("Failed to compile font \"" + properties.LoadedName + "\": \"" + ex.Message + "\".");
                // There may have just been an issue with the compiler, set the data anyway and hope the font loaded.
                file.Reset();
                Data = file.GetBytes();
            }
            CreateBuiltInEncoding();
        }

        public int NumGlyphs { get { return Cff.CharStrings.Count; } }

        /// <summary>The charset: glyph names (strings) or CIDs (ints) indexed by glyph id.</summary>
        public List<object> GetCharset()
        {
            return Cff.Charset.Charset;
        }

        /// <summary>Character code to glyph id.</summary>
        public Dictionary<int, int> GetGlyphMapping()
        {
            CFF cff = Cff;
            FontProperties properties = Properties;
            List<object> charsets = cff.Charset.Charset;

            if (properties.Composite)
            {
                Dictionary<int, int> invCidToGidMap = null;
                if (properties.CidToGidMap != null && properties.CidToGidMap.Count > 0)
                {
                    invCidToGidMap = new Dictionary<int, int>();
                    foreach (KeyValuePair<int, int> kv in properties.CidToGidMap) invCidToGidMap[kv.Value] = kv.Key;
                }

                var charCodeToGlyphId = new Dictionary<int, int>();
                int charCode, glyphId;
                if (cff.IsCIDFont)
                {
                    // If the font is actually a CID font then we should use the charset to map CIDs to GIDs.
                    for (glyphId = 0; glyphId < charsets.Count; glyphId++)
                    {
                        object cidObject = charsets[glyphId];
                        int cid = cidObject is int ? (int)cidObject : -1;
                        charCode = (int)properties.CMap.CharCodeOf(cid);

                        int mapped;
                        if (invCidToGidMap != null && invCidToGidMap.TryGetValue(charCode, out mapped))
                        {
                            // According to the PDF specification, see Table 117, it's not clear that a /CIDToGIDMap
                            // should be used with any non-TrueType fonts, however it's necessary to do so in order to
                            // fix issue 15559.
                            //
                            // It seems, in the CFF-case, that the /CIDToGIDMap needs to be used "inverted" compared to
                            // the TrueType-case. Here it thus seem to be a charCode mapping, rather than the normal
                            // CID to GID mapping.
                            charCode = mapped;
                        }
                        charCodeToGlyphId[charCode] = glyphId;
                    }
                }
                else
                {
                    // If it is NOT actually a CID font then CIDs should be mapped directly to GIDs.
                    for (glyphId = 0; glyphId < cff.CharStrings.Count; glyphId++)
                    {
                        charCode = (int)properties.CMap.CharCodeOf(glyphId);
                        charCodeToGlyphId[charCode] = glyphId;
                    }
                }
                return charCodeToGlyphId;
            }

            List<string> glyphNames = cff.Charset.GetGlyphNames();
            Dictionary<int, int> mapping = FontsUtils.Type1FontGlyphMapping(properties, cff.Encoding != null ? cff.Encoding.Encoding : null, glyphNames);
            // For duplicate .notdef names, use the last glyph as the fallback, matching Ghostscript.
            int notdefId = glyphNames.LastIndexOf(".notdef");
            if (notdefId > 0)
            {
                foreach (int charCode in new List<int>(mapping.Keys))
                {
                    if (mapping[charCode] == 0) mapping[charCode] = notdefId;
                }
            }
            return mapping;
        }

        public bool HasGlyphId(int id)
        {
            // Keep the replaced glyph's original characters invisible.
            return id != _replacedGlyphId && Cff.HasGlyphId(id);
        }

        private void CreateBuiltInEncoding()
        {
            CFFCharset charset = Cff.Charset;
            CFFEncoding encoding = Cff.Encoding;
            if (charset == null || encoding == null) return;
            List<object> charsets = charset.Charset;
            var map = new List<string>();
            bool any = false;

            var codes = new List<int>(encoding.Encoding.Keys);
            codes.Sort();
            foreach (int charCode in codes)
            {
                int glyphId = encoding.Encoding[charCode];
                if (glyphId >= 0 && glyphId < charsets.Count)
                {
                    var glyphName = charsets[glyphId] as string;
                    if (!string.IsNullOrEmpty(glyphName))
                    {
                        CffUtil.SetAt(map, charCode, glyphName);
                        any = true;
                    }
                }
            }
            if (any) Properties.BuiltInEncoding = map.ToArray();
        }
    }
}
