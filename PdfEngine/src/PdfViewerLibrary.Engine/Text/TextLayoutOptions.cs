// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code, derived empirically (see TextPageLayout).
namespace PdfViewerLibrary.Engine.Text
{
    /// <summary>The tunable constants of the text layout. The defaults are the values fitted to the reference corpus.</summary>
    public sealed class TextLayoutOptions
    {
        public TextLayoutOptions()
        {
            WordBreakGap = 0.15;
            WordBackwardGap = 0.5;
            BaselineJoinTolerance = 0.3;
            GlueGap = 0.66;
            OverlapTolerance = 0.25;
            TouchOverlap = 0.1;
            BlankLineOffset = 1.15;
            BlankLineUnit = 0.9;
            MaxBlankLines = 4;
            BlockGap = 4.2;
            FontSizeChange = 0.1;
            Dehyphenate = false;
            PitchOverride = double.NaN;
            StripeGap = 3;
            MinColumnRows = 4;
            ColumnGutterCoverage = 0.0;
            MinGutterWidth = 2;
            MinColumnWidthEm = 10;
            RowSplitGap = 2.0;
        }

        /// <summary>
        /// A gap between two glyphs of the same run, as a fraction of the font size, above which a new word starts.
        /// Not measurable in the corpus (only words were recorded).
        /// </summary>
        public double WordBreakGap { get; set; }

        /// <summary>A glyph that starts this far (font size fraction) before the end of the previous one starts a new word.</summary>
        public double WordBackwardGap { get; set; }

        /// <summary>Words whose baselines differ by at most this fraction of the smaller font size are on the same row.</summary>
        public double BaselineJoinTolerance { get; set; }

        /// <summary>
        /// Words of a row closer than this fraction of the font size are glued with exactly one space in the physical
        /// layout (measured: gaps of up to 0.63 em give one space, from 0.75 em the column position decides).
        /// </summary>
        public double GlueGap { get; set; }

        /// <summary>Blank lines between two rows = floor((baselineDistance / fontSize - Offset) / Unit), clamped.</summary>
        /// <summary>Words of a row may overlap the previous word of their segment by this fraction of the font size and still join it.</summary>
        public double OverlapTolerance { get; set; }

        /// <summary>Words that overlap the previous one by more than this fraction of the font size are written without a space (measured: 1.1 and 1.6 points at 8 pt, probes and perf_text_cff).</summary>
        public double TouchOverlap { get; set; }

        public double BlankLineOffset { get; set; }

        public double BlankLineUnit { get; set; }

        public int MaxBlankLines { get; set; }

        /// <summary>Rows further apart than this many font sizes start a new block (reading order).</summary>
        public double BlockGap { get; set; }

        /// <summary>Relative font size change between two rows that makes a line break in the reading-order text.</summary>
        public double FontSizeChange { get; set; }

        /// <summary>Columns between the end of the text of one x stripe and the start of the next.</summary>
        public int StripeGap { get; set; }

        /// <summary>Blocks with fewer rows are not split into columns.</summary>
        public int MinColumnRows { get; set; }

        /// <summary>A vertical band crossed by at most this fraction of the rows of a block is a column gutter.</summary>
        public double ColumnGutterCoverage { get; set; }

        /// <summary>Columns whose rows are narrower than this many font sizes on average are table cells, not text columns.</summary>
        public double MinColumnWidthEm { get; set; }

        /// <summary>A row that forms a block of its own is split into blocks where words are further apart than this many font sizes.</summary>
        public double RowSplitGap { get; set; }

        /// <summary>Minimum width in points of a column gutter.</summary>
        public double MinGutterWidth { get; set; }

        /// <summary>Fixed column pitch in points, or NaN to derive it from the page fonts.</summary>
        public double PitchOverride { get; set; }

        /// <summary>Unverified (no hyphenated line end in the corpus), so off by default. Join a line ending with a hyphen with the next line when that starts with a lower case letter.</summary>
        public bool Dehyphenate { get; set; }
    }
}
