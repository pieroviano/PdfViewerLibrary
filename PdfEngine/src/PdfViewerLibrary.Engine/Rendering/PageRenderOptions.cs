// Part of PdfViewerLibrary.Engine, the C# PDF engine: the options of rendering one page to a bitmap.
using PdfViewerLibrary.Engine.Document.Annotations;

namespace PdfViewerLibrary.Engine.Rendering
{
    /// <summary>The options of rendering a page.</summary>
    public sealed class PageRenderOptions
    {
        public PageRenderOptions()
        {
            Dpi = 72;
            AntiAlias = true;
            Background = 0xFFFFFFFF;
            TextOffsetX = -0.375;
            TextOffsetXNoAa = -0.625;
            TextOffsetY = 0;
            TextSnapBaseline = true;
            GlyphHinting = new GlyphHintingOptions();
            DrawAnnotations = true;
            Intent = RenderingIntent.Display;
        }

        /// <summary>Output resolution; 72 maps one PDF unit to one pixel.</summary>
        public double Dpi { get; set; }

        /// <summary>Extra clockwise rotation in degrees, added to the page /Rotate: 0, 90, 180 or 270.</summary>
        public int Rotation { get; set; }

        public bool AntiAlias { get; set; }

        /// <summary>Translation of the page in device pixels (right, down).</summary>
        public double OffsetX { get; set; }

        public double OffsetY { get; set; }

        /// <summary>
        /// Translation of every glyph in device pixels (right, down), applied after the baseline snap. The defaults are the
        /// offsets that minimise the difference to the reference renders of the text pages (the reference draws glyphs a little to
        /// the left of the exact outline position); they do not apply to paths. Set both to 0 and
        /// <see cref="TextSnapBaseline"/> to false for the exact position.
        /// </summary>
        public double TextOffsetX { get; set; }

        public double TextOffsetY { get; set; }

        /// <summary>The horizontal offset used instead of <see cref="TextOffsetX"/> when <see cref="AntiAlias"/> is false.</summary>
        public double TextOffsetXNoAa { get; set; }

        /// <summary>
        /// Truncates the baseline of upright (or 90 degree turned) text to the pixel row, as the reference does (default true);
        /// false draws every glyph at its exact vertical position.
        /// </summary>
        public bool TextSnapBaseline { get; set; }

        /// <summary>
        /// Glyph drawing with the FreeType 2.4.3 port (hinted bitmaps, glyph cache). When enabled it decides the glyph origin
        /// quantisation, so <see cref="TextSnapBaseline"/> only applies to glyphs drawn as outline paths.
        /// </summary>
        public GlyphHintingOptions GlyphHinting { get; set; }

        /// <summary>Draws the appearances of the annotations (default true), selected by <see cref="Intent"/>.</summary>
        public bool DrawAnnotations { get; set; }

        /// <summary>Display (the default) or Print: which annotations are drawn.</summary>
        public RenderingIntent Intent { get; set; }

        /// <summary>The colour the page is cleared with, as ARGB (0xAARRGGBB). Default opaque white.</summary>
        public uint Background { get; set; }
    }
}
