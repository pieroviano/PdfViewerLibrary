// Ported from pdf.js src/shared/util.js (AnnotationFieldFlag, PermissionFlag)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>The /Ff field flag bits (PDF 32000-1 tables 221, 226, 228, 230).</summary>
    public static class AnnotationFieldFlag
    {
        public const int ReadOnly = 0x0000001;
        public const int Required = 0x0000002;
        public const int NoExport = 0x0000004;
        public const int Multiline = 0x0001000;
        public const int Password = 0x0002000;
        public const int NoToggleToOff = 0x0004000;
        public const int Radio = 0x0008000;
        public const int PushButton = 0x0010000;
        public const int Combo = 0x0020000;
        public const int Edit = 0x0040000;
        public const int Sort = 0x0080000;
        public const int FileSelect = 0x0100000;
        public const int MultiSelect = 0x0200000;
        public const int DoNotSpellCheck = 0x0400000;
        public const int DoNotScroll = 0x0800000;
        public const int Comb = 0x1000000;
        public const int RichText = 0x2000000;
        public const int RadiosInUnison = 0x2000000;
        public const int CommitOnSelChange = 0x4000000;
    }

    /// <summary>The user access permission bits of the encryption dictionary's /P entry (PDF 32000-1 table 22).</summary>
    public static class PermissionFlag
    {
        public const int Print = 0x04;
        public const int ModifyContents = 0x08;
        public const int Copy = 0x10;
        public const int ModifyAnnotations = 0x20;
        public const int FillInteractiveForms = 0x100;
        public const int CopyForAccessibility = 0x200;
        public const int Assemble = 0x400;
        public const int PrintHighQuality = 0x800;
    }

    /// <summary>What kind of control a terminal field is, from /FT and /Ff.</summary>
    public enum AcroFormFieldKind
    {
        /// <summary>Not a known /FT, or not a field dictionary.</summary>
        Unknown,
        Text,
        CheckBox,
        RadioButton,
        PushButton,
        ComboBox,
        ListBox,
        Signature,
    }
}
