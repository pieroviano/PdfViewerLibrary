// Ported from pdf.js src/shared/util.js (AnnotationFlag, AnnotationBorderStyleType) (PDF.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
namespace PdfViewerLibrary.Engine.Document.Annotations
{
    /// <summary>The bits of the /F entry of an annotation (PDF 32000-1, 12.5.3).</summary>
    public static class AnnotationFlag
    {
        public const int Invisible = 0x01;
        public const int Hidden = 0x02;
        public const int Print = 0x04;
        public const int NoZoom = 0x08;
        public const int NoRotate = 0x10;
        public const int NoView = 0x20;
        public const int ReadOnly = 0x40;
        public const int Locked = 0x80;
        public const int ToggleNoView = 0x100;
        public const int LockedContents = 0x200;
    }

    /// <summary>The border styles of /BS /S.</summary>
    public enum AnnotationBorderStyleType
    {
        Solid = 1,
        Dashed = 2,
        Beveled = 3,
        Inset = 4,
        Underline = 5,
    }
}
