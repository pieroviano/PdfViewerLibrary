// Data types and seams of the page renderer (Rendering.Canvas), a port of the object model that pdf.js
// src/display/canvas.js (CanvasGraphics) reads from its commonObjs/objs stores, its operator arguments (group options,
// soft mask descriptors) and its optional content configuration. PDF.js commit 79cabe3657648676ceaeb76d3677fd1abff73e77,
// Apache-2.0, Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    /// <summary>
    /// The objects an operator list refers to by id (pdf.js <c>objs</c> and <c>commonObjs</c>): decoded images
    /// (<see cref="Images.ImageData"/>, <see cref="Images.ImageMaskData"/>), fonts (<see cref="Font"/> or
    /// <see cref="Type3RenderFont"/>) and shading IR (<see cref="Shading.ShadingIR"/>).
    /// </summary>
    public interface IRenderObjectStore
    {
        /// <summary>The object with this id, or null when it is not available.</summary>
        object Get(string id);
    }

    /// <summary>A store backed by a dictionary; handy for tests and for evaluators that collect their objects.</summary>
    public sealed class DictionaryObjectStore : IRenderObjectStore
    {
        private readonly Dictionary<string, object> _objects = new Dictionary<string, object>();

        public void Set(string id, object value)
        {
            _objects[id] = value;
        }

        public object Get(string id)
        {
            object value;
            return id != null && _objects.TryGetValue(id, out value) ? value : null;
        }
    }

    /// <summary>The optional content configuration (pdf.js <c>optionalContentConfig.isVisible</c>).</summary>
    public interface IOptionalContentVisibility
    {
        /// <summary>True when the content of the optional content group or membership dictionary is visible.</summary>
        bool IsVisible(object properties);
    }

    /// <summary>
    /// A Type 3 font as the renderer needs it: the font matrix and the operator list of every glyph (pdf.js
    /// <c>font.charProcOperatorList</c>, keyed by <see cref="Glyph.OperatorListId"/>).
    /// </summary>
    public sealed class Type3RenderFont
    {
        public Type3RenderFont()
        {
            FontMatrix = new double[] { 0.001, 0, 0, 0.001, 0, 0 };
            CharProcOperatorLists = new Dictionary<object, OperatorList>();
        }

        public double[] FontMatrix { get; set; }
        public bool Vertical { get; set; }
        public IDictionary<object, OperatorList> CharProcOperatorLists { get; set; }
    }

    /// <summary>A rendered soft mask group waiting to be applied (pdf.js <c>smaskStack</c> entry).</summary>
    internal sealed class SoftMaskState
    {
        public string Subtype;
        public uint Backdrop;
        public byte[] TransferMap;
        public DibBitmap Mask;
    }

    /// <summary>The seams and settings of one render.</summary>
    public sealed class CanvasRenderServices
    {
        public CanvasRenderServices()
        {
            Errors = new List<string>();
        }

        /// <summary>Images, fonts and shadings by id; may be null when the operator list has none.</summary>
        public IRenderObjectStore Objects { get; set; }

        /// <summary>Paints shadings; when null the shading operators and shading patterns paint nothing.</summary>
        public IShadingPainter ShadingPainter { get; set; }

        /// <summary>Soft masks and group compositing; when null a basic built-in compositor is used.</summary>
        public ISoftMaskCompositor SoftMaskCompositor { get; set; }

        /// <summary>Optional content; when null everything is visible.</summary>
        public IOptionalContentVisibility OptionalContent { get; set; }

        /// <summary>
        /// Messages of the operators that failed (an operator that throws is skipped and the render goes on, so one
        /// broken glyph or image does not lose the page).
        /// </summary>
        public IList<string> Errors { get; private set; }

        /// <summary>Translation of every glyph in device pixels (see PageRenderOptions.TextOffsetX).</summary>
        public double TextOffsetX { get; set; }

        public double TextOffsetY { get; set; }

        /// <summary>Replaces <see cref="TextOffsetX"/> when anti-aliasing is off.</summary>
        public double TextOffsetXNoAa { get; set; }

        /// <summary>Truncate the baseline of axis aligned text to the pixel row (see GlyphPlacement).</summary>
        public bool TextSnapBaseline { get; set; }

        /// <summary>Glyph drawing with the FreeType port (see <see cref="GlyphHintingOptions"/>); null or disabled draws outlines.</summary>
        public GlyphHintingOptions GlyphHinting { get; set; }

        /// <summary>When true an operator error is rethrown instead of recorded in <see cref="Errors"/>.</summary>
        public bool ThrowOnError { get; set; }
    }
}
