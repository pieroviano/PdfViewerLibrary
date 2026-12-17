// Part of PdfViewerLibrary.Engine, the C# PDF engine: the seams between the page renderer and the shading and
// transparency painters. Contracts only.
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Shading;

namespace PdfViewerLibrary.Engine.Rendering
{
    /// <summary>Paints a shading (the "sh" operator, or the fill of a shading pattern) into a bitmap.</summary>
    public interface IShadingPainter
    {
        /// <summary>
        /// Paints <paramref name="shading"/> over the pixels of <paramref name="clip"/> in <paramref name="target"/>.
        /// </summary>
        /// <param name="target">The device bitmap; its format is ARGB or RGB as the renderer created it.</param>
        /// <param name="shading">
        /// The IR the pattern port produced: <see cref="RadialAxialShadingIR"/> or <see cref="MeshShadingIR"/>. A
        /// <see cref="DummyShadingIR"/> paints nothing; a <see cref="TilingPatternIR"/> is not accepted (the renderer
        /// tiles those itself) and throws ArgumentException.
        /// </param>
        /// <param name="userToDevice">Maps the shading's coordinate space (the user space of the shading) to device pixels.</param>
        /// <param name="clip">Only pixels inside the clip box, weighted by its coverage mask if present, are modified.</param>
        /// <param name="alpha">Constant opacity 0..1 (the fill alpha of the graphics state).</param>
        /// <param name="antiAlias">False for hard edged painting.</param>
        void PaintShading(DibBitmap target, ShadingIR shading, CfxMatrix userToDevice, AggClipRgn clip, double alpha,
            bool antiAlias);
    }

    /// <summary>Applies soft masks and composites transparency groups.</summary>
    public interface ISoftMaskCompositor
    {
        /// <summary>
        /// Converts the rendered content of a soft mask group into an 8 bpp coverage mask, as in the PDF /SMask
        /// dictionary.
        /// </summary>
        /// <param name="maskGroup">The rendered /G group, same size as the result.</param>
        /// <param name="luminosity">True for /S /Luminosity (backdrop-composited luminance), false for /S /Alpha.</param>
        /// <param name="backdropArgb">For luminosity masks the /BC colour as 0xAARRGGBB the group is composited over; ignored for alpha masks.</param>
        /// <param name="transfer">The /TR function sampled at 256 inputs (output 0..255), or null for identity.</param>
        /// <returns>An 8 bpp mask bitmap the size of <paramref name="maskGroup"/>.</returns>
        DibBitmap BuildMask(DibBitmap maskGroup, bool luminosity, uint backdropArgb, byte[] transfer);

        /// <summary>
        /// Multiplies the alpha of <paramref name="group"/> by <paramref name="softMask"/> (the same size as the group,
        /// aligned with its top left corner) and composites the result onto <paramref name="target"/> with
        /// <paramref name="blendMode"/>.
        /// </summary>
        /// <param name="target">The destination bitmap.</param>
        /// <param name="group">The rendered ARGB group bitmap; it may be modified.</param>
        /// <param name="left">X of the group's top left corner in <paramref name="target"/>.</param>
        /// <param name="top">Y of the group's top left corner in <paramref name="target"/>.</param>
        /// <param name="softMask">An 8 bpp mask from <see cref="BuildMask"/>, or null for no soft mask.</param>
        /// <param name="blendMode">The blend mode of the group.</param>
        /// <param name="alpha">Constant opacity 0..1 of the group.</param>
        /// <param name="clip">The clip to composite through.</param>
        void CompositeGroup(DibBitmap target, DibBitmap group, int left, int top, DibBitmap softMask, BlendMode blendMode,
            double alpha, AggClipRgn clip);
    }
}
