// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code: the text model and layout rules in this folder were
// derived empirically from the recorded output of the engine being replaced (corpus reference outputs); no third-party
// source was used.
using System;

namespace PdfViewerLibrary.Engine.Text
{
    /// <summary>
    /// One positioned character (or ligature/glyph string) of a page, in page space: points, origin at the top left of the
    /// page as displayed (after the page rotation), y growing downwards.
    /// </summary>
    public sealed class TextChar
    {
        public TextChar(string unicode, double x, double y, double width, double height, double fontSize)
        {
            Unicode = unicode ?? string.Empty;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            FontSize = fontSize;
            FontName = string.Empty;
            Baseline = double.NaN;
            FontAverageWidth = double.NaN;
        }

        /// <summary>The Unicode text of the glyph (usually one char; "fi" ligatures stay a single U+FB01 string).</summary>
        public string Unicode { get; private set; }

        /// <summary>Left edge of the glyph box.</summary>
        public double X { get; set; }

        /// <summary>Top edge of the glyph box.</summary>
        public double Y { get; set; }

        /// <summary>Width of the glyph box (the advance, along the text direction when the text is rotated by 90/270).</summary>
        public double Width { get; set; }

        /// <summary>Height of the glyph box: (ascent - descent) of the font times the font size.</summary>
        public double Height { get; set; }

        public double FontSize { get; set; }

        public string FontName { get; set; }

        /// <summary>The font name the word list reports (the PDF BaseFont); null to use <see cref="FontName"/>.</summary>
        public string ReportedFontName { get; set; }

        /// <summary>
        /// Mean advance of the glyphs of the font in em units (the mean of its /Widths array, or of the standard font
        /// table, see <see cref="TextFontMetrics"/>), or NaN when unknown. The physical layout derives its column pitch
        /// from it; when NaN the mean advance of the glyphs of the page is used.
        /// </summary>
        public double FontAverageWidth { get; set; }

        /// <summary>RGB colour, 0xRRGGBB.</summary>
        public int Color { get; set; }

        /// <summary>
        /// Direction of the text in page space: 0 left to right, 1 top to bottom, 2 right to left, 3 bottom to top.
        /// </summary>
        public int Rotation { get; set; }

        /// <summary>True when the char came from a space glyph (or an inserted word space).</summary>
        public bool IsSpace { get; set; }

        private double _baseline;

        /// <summary>
        /// Position of the baseline across the text direction (page space y for horizontal text). Defaults to a
        /// typical ascent of 0.78 of the box height below the top.
        /// </summary>
        public double Baseline
        {
            get { return double.IsNaN(_baseline) ? Y + 0.78 * Height : _baseline; }
            set { _baseline = value; }
        }

        public double Right { get { return X + Width; } }

        public double Bottom { get { return Y + Height; } }

        public override string ToString()
        {
            return "'" + Unicode + "' @" + X.ToString("0.##") + "," + Y.ToString("0.##");
        }

        internal static bool IsSpaceString(string s)
        {
            if (s.Length == 0) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != ' ' && c != '\t' && c != '\u00A0' && c != '\r' && c != '\n' && !char.IsWhiteSpace(c)) return false;
            }
            return true;
        }
    }

    /// <summary>The text of one page, split in words.</summary>
    public sealed class TextWord
    {
        public string Text { get; set; }

        /// <summary>Bounding box in page space, unrounded.</summary>
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }

        public double Baseline { get; set; }
        public double FontSize { get; set; }
        public string FontName { get; set; }
        public int Color { get; set; }
        public int Rotation { get; set; }

        /// <summary>Number of glyphs of the word.</summary>
        public int Length { get; set; }

        /// <summary>True when a space glyph (or a gap that is a word space) follows the word.</summary>
        public bool SpaceAfter { get; set; }

        public double Right { get { return X + Width; } }
        public double Bottom { get { return Y + Height; } }

        // Position in the unrotated page, filled by TextPageLayout.
        internal double FrameLeft, FrameRight, FrameTop, FrameBottom, FrameBaseline;
        internal int FrameDirection;

        // Bounds as reported by IPdfTextWord.Bounds: each field truncated towards zero on its own (measured:
        // x=133.3, width 61.4 -> 133, 61; width 62.66 -> 62; y=74.8 -> 74).
        public int BoundsX { get { return (int)X; } }
        public int BoundsY { get { return (int)Y; } }
        public int BoundsWidth { get { return (int)Width; } }
        public int BoundsHeight { get { return (int)Height; } }

        public override string ToString()
        {
            return Text + " [" + BoundsX + "," + BoundsY + "," + BoundsWidth + "," + BoundsHeight + "]";
        }
    }
}
