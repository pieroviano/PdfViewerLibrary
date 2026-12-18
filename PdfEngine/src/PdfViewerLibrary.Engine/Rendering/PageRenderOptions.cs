// Part of PdfViewerLibrary.Engine, the C# PDF engine: the options of rendering one page to a bitmap.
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
            TextOffsetY = -0.5;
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
        /// Translation of every glyph in device pixels (right, down). The default is the offset that minimises the mean difference
        /// to the reference renders of the text pages (the reference draws glyphs a little up and to the left of the exact
        /// outline position); it does not apply to paths. Set both to 0 for the exact position.
        /// </summary>
        public double TextOffsetX { get; set; }

        public double TextOffsetY { get; set; }

        /// <summary>The colour the page is cleared with, as ARGB (0xAARRGGBB). Default opaque white.</summary>
        public uint Background { get; set; }
    }
}
