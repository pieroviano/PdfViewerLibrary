// Ported from pdf.js src/core/encodings.js (commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0,
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// The seven 256-entry encodings (glyph names, "" for unassigned codes) are generated into
// Encodings.Generated.cs; only getEncoding() lives here.
namespace PdfViewerLibrary.Engine.Fonts
{
    public static partial class Encodings
    {
        /// <summary>The encoding for a PDF/CFF encoding name, or null when the name is unknown.</summary>
        public static string[] GetEncoding(string encodingName)
        {
            switch (encodingName)
            {
                case "WinAnsiEncoding": return WinAnsiEncoding;
                case "StandardEncoding": return StandardEncoding;
                case "MacRomanEncoding": return MacRomanEncoding;
                case "SymbolSetEncoding": return SymbolSetEncoding;
                case "ZapfDingbatsEncoding": return ZapfDingbatsEncoding;
                case "ExpertEncoding": return ExpertEncoding;
                case "MacExpertEncoding": return MacExpertEncoding;
                default: return null;
            }
        }
    }
}
