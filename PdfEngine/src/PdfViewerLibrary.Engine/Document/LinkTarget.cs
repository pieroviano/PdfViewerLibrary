// Ported from pdf.js src/core/catalog.js (parseDestDictionary result object) and src/core/file_spec.js
// (filename) (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Document
{
    /// <summary>State change requested by a SetOCGState action.</summary>
    public sealed class SetOcgState
    {
        /// <summary>"ON", "OFF", "Toggle" and group references (as "12R" strings).</summary>
        public List<string> State { get; set; }
        public bool PreserveRB { get; set; }
    }

    /// <summary>Fields and mode of a ResetForm action.</summary>
    public sealed class ResetFormAction
    {
        public List<string> Fields { get; set; }
        public List<string> Refs { get; set; }
        public bool Include { get; set; }
    }

    /// <summary>
    /// What <see cref="Catalog.ParseDestDictionary"/> extracts from an outline item or link annotation
    /// (the <c>resultObj</c> of pdf.js).
    /// </summary>
    public class LinkTarget
    {
        /// <summary>Validated absolute URL (http, https, ftp, mailto, tel), or null.</summary>
        public string Url { get; set; }

        /// <summary>The URL as written in the file, even when it did not validate.</summary>
        public string UnsafeUrl { get; set; }

        /// <summary>Named destination (string) or explicit destination array (<c>List&lt;object&gt;</c>), or null.</summary>
        public object Dest { get; set; }

        /// <summary>The /S action type of the action dictionary ("GoTo", "GoToR", "Launch", "URI", ...), or null.</summary>
        public string ActionType { get; set; }

        /// <summary>Named action ("NextPage", "PrevPage", "FirstPage", "LastPage", "GoBack", ...), or null.</summary>
        public string Action { get; set; }

        /// <summary>/NewWindow of GoToR and Launch actions, or the recovered JavaScript URL call.</summary>
        public bool? NewWindow { get; set; }

        public SetOcgState SetOcgState { get; set; }
        public ResetFormAction ResetForm { get; set; }
    }
}
