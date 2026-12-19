// Design after the `newXrefInfo` object of pdf.js src/core/worker.js (saveDocument) (commit 79cabe36), Apache-2.0.
// Copyright Mozilla Foundation.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Writing
{
    /// <summary>What the writer needs to know about the source document to build the new xref section and trailer.</summary>
    public sealed class XRefInfo
    {
        public XRefInfo()
        {
            InfoValues = new List<string>();
        }

        /// <summary>The reference of the new xref stream (stream mode) or the unused reference sizing the table (table mode).</summary>
        public Ref NewRef { get; set; }

        /// <summary>Offset of the previous xref section (the source's startxref), or null for a self-contained section.</summary>
        public int? StartXRef { get; set; }

        /// <summary>The source trailer's /ID array; null when the source has none (the new section then has none).</summary>
        public IList<object> FileIds { get; set; }

        public object RootRef { get; set; }
        public object InfoRef { get; set; }
        public object EncryptRef { get; set; }

        /// <summary>Name that goes into the hash of the new /ID.</summary>
        public string Filename { get; set; }

        /// <summary>Decoded text of the /Info string entries, hashed into the new /ID.</summary>
        public IList<string> InfoValues { get; private set; }

        /// <summary>
        /// Offset of the "%PDF-" header in the source. The source's own xref offsets are relative to it, so the new
        /// offsets are too. 0 when the file starts with the header.
        /// </summary>
        public int HeaderOffset { get; set; }

        /// <summary>
        /// When not null the new xref section is self-contained (no /Prev): these entries of the source are listed
        /// together with the changed objects. Used when the source's own xref could not be trusted (rebuilt).
        /// </summary>
        public IList<BaseXRefEntry> BaseEntries { get; set; }

        /// <summary>The time hashed into the new /ID as Unix seconds; the current time when null (tests pin it).</summary>
        public long? UnixTime { get; set; }
    }
}

namespace PdfViewerLibrary.Engine.Writing
{
    /// <summary>An entry of the source xref carried over into a self-contained new xref section.</summary>
    public sealed class BaseXRefEntry
    {
        public int Num { get; set; }
        public int Gen { get; set; }
        public bool Free { get; set; }

        /// <summary>True for an object inside an object stream; then <see cref="Offset"/> is the stream's object number and <see cref="Gen"/> its index.</summary>
        public bool Compressed { get; set; }

        /// <summary>Byte offset (relative to the header) of an uncompressed object.</summary>
        public long Offset { get; set; }
    }
}
