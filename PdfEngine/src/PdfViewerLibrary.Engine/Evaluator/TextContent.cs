// Ported from pdf.js src/core/evaluator.js (the result of getTextContent: TextItem, TextMarkedContent, TextStyle)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine. Data only.
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Evaluator
{
    /// <summary>A run of text (pdf.js <c>TextItem</c>).</summary>
    public sealed class TextItem
    {
        public string Str { get; set; }

        /// <summary>"ltr", "rtl" or "ttb".</summary>
        public string Dir { get; set; }

        public double Width { get; set; }
        public double Height { get; set; }

        /// <summary>The 6 entries of the text transform matrix.</summary>
        public double[] Transform { get; set; }

        /// <summary>The key of the matching entry in <see cref="TextContent.Styles"/>.</summary>
        public string FontName { get; set; }

        /// <summary>True when the item is followed by an end of line.</summary>
        public bool HasEOL { get; set; }
    }

    /// <summary>A marked content begin/end marker (pdf.js <c>TextMarkedContent</c>).</summary>
    public sealed class TextMarkedContent
    {
        /// <summary>"beginMarkedContent", "beginMarkedContentProps" or "endMarkedContent".</summary>
        public string Type { get; set; }

        public string Id { get; set; }
        public string Tag { get; set; }
    }

    /// <summary>The style of a font used by <see cref="TextItem"/>s (pdf.js <c>TextStyle</c>).</summary>
    public sealed class TextStyle
    {
        public string FontFamily { get; set; }
        public double Ascent { get; set; }
        public double Descent { get; set; }
        public bool Vertical { get; set; }
    }

    /// <summary>The result of getTextContent.</summary>
    public sealed class TextContent
    {
        public TextContent()
        {
            Items = new List<object>();
            Styles = new Dictionary<string, TextStyle>();
        }

        /// <summary><see cref="TextItem"/> and <see cref="TextMarkedContent"/> objects, in content order.</summary>
        public List<object> Items { get; private set; }

        public Dictionary<string, TextStyle> Styles { get; private set; }

        /// <summary>The page /Lang, or null.</summary>
        public string Lang { get; set; }
    }
}
