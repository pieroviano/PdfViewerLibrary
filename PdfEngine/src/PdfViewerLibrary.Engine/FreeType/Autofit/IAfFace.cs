// The face access the FreeType 2.4.3 auto-fitter needs (FT_Face members and FT_Load_Glyph/FT_Get_Char_Index/
// FT_Get_Next_Char/FT_Select_Charmap/FT_Get_Advance as used by src/autofit, commit a5a32c15). Not FreeType code.
using System;

namespace PdfViewerLibrary.Engine.FreeType.Autofit
{
    /// <summary>FT_Encoding values the auto-fitter selects.</summary>
    public enum AfEncoding
    {
        None = 0,
        Unicode = 1,
        AppleRoman = 2,
        AdobeStandard = 3,
        AdobeLatin1 = 4,
    }

    /// <summary>An unhinted glyph as FT_Load_Glyph(FT_LOAD_NO_SCALE) delivers it: outline in font units and font-unit metrics.</summary>
    public sealed class AfGlyph
    {
        /// <summary>Outline in font units (integers), orientation flags as the driver would set them.</summary>
        public FtOutline Outline;

        /// <summary>Metrics in font units: horiAdvance, horiBearingX/Y, vertAdvance, vertBearingX/Y (width/height unused).</summary>
        public FtGlyphMetrics Metrics;
    }

    /// <summary>
    /// What the auto-fitter reads from a face: unhinted font-unit outlines by glyph index, glyph count, units per EM,
    /// advance widths and a character map (unicode and the legacy Latin encodings). The charmap state is the
    /// FT_Face.charmap pointer: it can be saved and restored (FT_Set_Charmap).
    /// </summary>
    public interface IAfFace
    {
        /// <summary>face->units_per_EM.</summary>
        int UnitsPerEm { get; }

        /// <summary>face->num_glyphs.</summary>
        int GlyphCount { get; }

        /// <summary>FT_IS_FIXED_WIDTH.</summary>
        bool IsFixedWidth { get; }

        /// <summary>face->style_flags &amp; FT_STYLE_FLAG_ITALIC.</summary>
        bool IsItalic { get; }

        /// <summary>FT_Select_Charmap: selects the charmap of the encoding; false when the face has none.</summary>
        bool SelectCharmap(AfEncoding encoding);

        /// <summary>The current charmap (opaque; null when none).</summary>
        object GetCharmap();

        /// <summary>FT_Set_Charmap with a value returned by <see cref="GetCharmap"/>.</summary>
        void SetCharmap(object charmap);

        /// <summary>FT_Get_Char_Index with the current charmap (0 when there is none or the code is unmapped).</summary>
        int GetCharIndex(uint charcode);

        /// <summary>FT_Get_Next_Char: the next mapped character code after <paramref name="charcode"/> (0 and glyph 0 at the end).</summary>
        uint GetNextChar(uint charcode, out int glyphIndex);

        /// <summary>FT_Load_Glyph(face, index, FT_LOAD_NO_SCALE | FT_LOAD_IGNORE_TRANSFORM...): false when the glyph cannot be loaded.</summary>
        bool LoadGlyph(int glyphIndex, out AfGlyph glyph);

        /// <summary>FT_Get_Advance(face, index, FT_LOAD_NO_SCALE | FT_LOAD_NO_HINTING | FT_LOAD_IGNORE_TRANSFORM): the font-unit advance.</summary>
        bool GetAdvance(int glyphIndex, out int advance);
    }
}
