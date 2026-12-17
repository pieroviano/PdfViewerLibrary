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
        }

        /// <summary>Output resolution; 72 maps one PDF unit to one pixel.</summary>
        public double Dpi { get; set; }

        /// <summary>Extra clockwise rotation in degrees, added to the page /Rotate: 0, 90, 180 or 270.</summary>
        public int Rotation { get; set; }

        public bool AntiAlias { get; set; }

        /// <summary>The colour the page is cleared with, as ARGB (0xAARRGGBB). Default opaque white.</summary>
        public uint Background { get; set; }
    }
}
