// Ported from pdf.js src/shared/util.js (OPS, DrawOPS, TextRenderingMode) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// The values are those of pdf.js. Names are the pdf.js names with the first letter upper-cased (so setStrokeRGBColor is
// SetStrokeRGBColor, closeEOFillStroke is CloseEOFillStroke). The numbers 78, 79 and 82 are intentionally unused, as in pdf.js.
namespace PdfViewerLibrary.Engine.Evaluator
{
    /// <summary>The operator list operation codes (pdf.js <c>OPS</c>).</summary>
    public static class Ops
    {
        public const int Dependency = 1;
        public const int SetLineWidth = 2;
        public const int SetLineCap = 3;
        public const int SetLineJoin = 4;
        public const int SetMiterLimit = 5;
        public const int SetDash = 6;
        public const int SetRenderingIntent = 7;
        public const int SetFlatness = 8;
        public const int SetGState = 9;
        public const int Save = 10;
        public const int Restore = 11;
        public const int Transform = 12;
        public const int MoveTo = 13;
        public const int LineTo = 14;
        public const int CurveTo = 15;
        public const int CurveTo2 = 16;
        public const int CurveTo3 = 17;
        public const int ClosePath = 18;
        public const int Rectangle = 19;
        public const int Stroke = 20;
        public const int CloseStroke = 21;
        public const int Fill = 22;
        public const int EoFill = 23;
        public const int FillStroke = 24;
        public const int EoFillStroke = 25;
        public const int CloseFillStroke = 26;
        public const int CloseEOFillStroke = 27;
        public const int EndPath = 28;
        public const int Clip = 29;
        public const int EoClip = 30;
        public const int BeginText = 31;
        public const int EndText = 32;
        public const int SetCharSpacing = 33;
        public const int SetWordSpacing = 34;
        public const int SetHScale = 35;
        public const int SetLeading = 36;
        public const int SetFont = 37;
        public const int SetTextRenderingMode = 38;
        public const int SetTextRise = 39;
        public const int MoveText = 40;
        public const int SetLeadingMoveText = 41;
        public const int SetTextMatrix = 42;
        public const int NextLine = 43;
        public const int ShowText = 44;
        public const int ShowSpacedText = 45;
        public const int NextLineShowText = 46;
        public const int NextLineSetSpacingShowText = 47;
        public const int SetCharWidth = 48;
        public const int SetCharWidthAndBounds = 49;
        public const int SetStrokeColorSpace = 50;
        public const int SetFillColorSpace = 51;
        public const int SetStrokeColor = 52;
        public const int SetStrokeColorN = 53;
        public const int SetFillColor = 54;
        public const int SetFillColorN = 55;
        public const int SetStrokeGray = 56;
        public const int SetFillGray = 57;
        public const int SetStrokeRGBColor = 58;
        public const int SetFillRGBColor = 59;
        public const int SetStrokeCMYKColor = 60;
        public const int SetFillCMYKColor = 61;
        public const int ShadingFill = 62;
        public const int BeginInlineImage = 63;
        public const int BeginImageData = 64;
        public const int EndInlineImage = 65;
        public const int PaintXObject = 66;
        public const int MarkPoint = 67;
        public const int MarkPointProps = 68;
        public const int BeginMarkedContent = 69;
        public const int BeginMarkedContentProps = 70;
        public const int EndMarkedContent = 71;
        public const int BeginCompat = 72;
        public const int EndCompat = 73;
        public const int PaintFormXObjectBegin = 74;
        public const int PaintFormXObjectEnd = 75;
        public const int BeginGroup = 76;
        public const int EndGroup = 77;
        public const int BeginAnnotation = 80;
        public const int EndAnnotation = 81;
        public const int PaintImageMaskXObject = 83;
        public const int PaintImageMaskXObjectGroup = 84;
        public const int PaintImageXObject = 85;
        public const int PaintInlineImageXObject = 86;
        public const int PaintInlineImageXObjectGroup = 87;
        public const int PaintImageXObjectRepeat = 88;
        public const int PaintImageMaskXObjectRepeat = 89;
        public const int PaintSolidColorImageMask = 90;
        public const int ConstructPath = 91;
        public const int SetStrokeTransparent = 92;
        public const int SetFillTransparent = 93;
        public const int RawFillPath = 94;
    }

    /// <summary>The path sub-operations stored in the buffer of a <see cref="Ops.ConstructPath"/> operation (pdf.js <c>DrawOPS</c>).</summary>
    public static class DrawOps
    {
        public const int MoveTo = 0;
        public const int LineTo = 1;
        public const int CurveTo = 2;
        public const int QuadraticCurveTo = 3;
        public const int ClosePath = 4;
    }

    /// <summary>The text rendering modes (pdf.js <c>TextRenderingMode</c>).</summary>
    public static class TextRenderingMode
    {
        public const int Fill = 0;
        public const int Stroke = 1;
        public const int FillStroke = 2;
        public const int Invisible = 3;
        public const int FillAddToPath = 4;
        public const int StrokeAddToPath = 5;
        public const int FillStrokeAddToPath = 6;
        public const int AddToPath = 7;
        public const int FillStrokeMask = 3;
        public const int AddToPathFlag = 4;
    }
}
