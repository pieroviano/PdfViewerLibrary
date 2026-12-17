// Ported from pdf.js src/core/catalog.js (#readDocumentOutline) (commit 79cabe36), Apache-2.0.
// Copyright Mozilla Foundation.
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Document
{
    /// <summary>A node of the document outline (bookmarks).</summary>
    public sealed class OutlineItem : LinkTarget
    {
        public OutlineItem()
        {
            Items = new List<OutlineItem>();
        }

        public string Title { get; set; }

        /// <summary>RGB, 3 bytes; black unless /C is a valid non-zero array.</summary>
        public byte[] Color { get; set; }

        /// <summary>/Count when it is an integer (negative = collapsed), otherwise null.</summary>
        public int? Count { get; set; }

        public bool Bold { get; set; }
        public bool Italic { get; set; }
        public List<OutlineItem> Items { get; private set; }
    }
}
