// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;

namespace PdfEngine.ReferenceCompare
{
    /// <summary>Thrown by an engine for a feature it does not implement yet; the runner reports it as skipped.</summary>
    public sealed class EngineFeatureNotSupportedException : NotSupportedException
    {
        public EngineFeatureNotSupportedException(string feature) : base(feature + " is not supported yet") { }
    }

    /// <summary>A word of a page: text and bounds in points from the top left of the displayed page.</summary>
    public sealed class WordData
    {
        public string Text { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public string FontName { get; set; }
        public double FontSize { get; set; }
    }

    /// <summary>Optional: an engine that also provides word lists and export text (checked when implemented).</summary>
    public interface ITextEngineUnderTest
    {
        /// <summary>The words of a 1-based page (<c>IPdfPage.WordList</c> equivalent).</summary>
        System.Collections.Generic.IList<WordData> GetWords(int page);

        /// <summary>The text of the whole document (<c>IPdfWrapper.ExportText</c> equivalent).</summary>
        string GetExportText(bool physicalLayout);
    }

    /// <summary>The engine the harness checks against the reference. One document is open at a time.</summary>
    public interface IEngineUnderTest : IDisposable
    {
        string Name { get; }

        /// <summary>Opens the document; throws when it cannot be opened.</summary>
        void Load(byte[] pdf, string password);

        int GetPageCount();

        /// <summary>Renders a 1-based page at the given DPI (zoom = dpi, as the reference) with or without anti-aliasing.</summary>
        PixelImage RenderPage(int page, int dpi, bool antiAlias);

        /// <summary>Text of a 1-based page (<c>IPdfPage.Text</c> equivalent).</summary>
        string GetPageText(int page);

        /// <summary>Page sizes, metadata, links and outline in the form of the reference <c>document.json</c>.</summary>
        DocumentData GetDocumentData();
    }
}
