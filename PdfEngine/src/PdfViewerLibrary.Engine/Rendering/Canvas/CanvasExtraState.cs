// Ported from pdf.js src/display/canvas.js (class CanvasExtraState), PDF.js commit 79cabe3657648676ceaeb76d3677fd1abff73e77,
// Apache-2.0, Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
// What is kept: the text state, colours, alphas, line width, blend mode, soft mask and font of the graphics state.
// What is left out: the path bounding box and clip box bookkeeping (minMax, clipBox, tilingPatternDims), which only
// drive canvas compositing and dirty rectangles; the clip itself lives in the AGG device driver. The line cap, join,
// miter limit and dash, kept on the 2D context in pdf.js, are kept here because there is no context object.
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    internal sealed class CanvasExtraState
    {
        public static readonly double[] FontIdentityMatrix = { 1, 0, 0, 1, 0, 0 };

        public bool AlphaIsShape;
        public double FontSize;
        public double FontSizeScale = 1;
        public double[] TextMatrix;
        public double TextMatrixScale = 1;
        public double[] FontMatrix = FontIdentityMatrix;
        public double Leading;

        // Current point (in user coordinates).
        public double X, Y;

        // Start of text line (in text coordinates).
        public double LineX, LineY;

        public double CharSpacing;
        public double WordSpacing;
        public double TextHScale = 1;
        public int TextRenderingMode = Evaluator.TextRenderingMode.Fill;
        public double TextRise;

        /// <summary>0xAARRGGBB; alpha 0 is "transparent".</summary>
        public uint FillColor = 0xFF000000;
        public uint StrokeColor = 0xFF000000;

        /// <summary>The pattern of a pattern colour (a <see cref="PatternPaint"/>), valid when PatternFill is set.</summary>
        public PatternPaint FillPattern;
        public PatternPaint StrokePattern;
        public bool PatternFill;
        public bool PatternStroke;

        public double FillAlpha = 1;
        public double StrokeAlpha = 1;
        public double LineWidth = 1;
        public int LineCap;
        public int LineJoin;
        public double MiterLimit = 10;
        public double[] Dash = new double[0];
        public double DashPhase;

        public SoftMaskState ActiveSMask;
        public BlendMode BlendMode = BlendMode.Normal;

        public object Font;
        public int FontDirection = 1;

        public CanvasExtraState Clone()
        {
            return (CanvasExtraState)MemberwiseClone();
        }
    }

    /// <summary>A pattern selected as fill or stroke colour: a tiling pattern or a shading pattern.</summary>
    internal sealed class PatternPaint
    {
        public Shading.TilingPatternIR Tiling;
        public Shading.ShadingIR ShadingIr;

        /// <summary>The /Matrix of a shading pattern (pattern space to the base transform's space).</summary>
        public double[] Matrix;
    }
}
