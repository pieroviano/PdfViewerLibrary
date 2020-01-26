using System.Drawing;
using PdfViewerLibrary.Interfaces;
using PDFLibNet64;
using PdfLibNetLibrary;

namespace PdfViewerLibrary.Wrapping.x64
{
    /// <summary>
    ///     PdfSearchResult class
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPdfSearchResult" />
    public class PdfSearchResult : IPdfSearchResult
    {
        private readonly PdfLibNetLibrary.PdfSearchResult _item;

        /// <summary>
        ///     Initializes a new instance of the <see cref="PdfSearchResult" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PdfSearchResult(PdfLibNetLibrary.PdfSearchResult item)
        {
            _item = item;
        }

        /// <summary>
        ///     Gets the page.
        /// </summary>
        /// <value>
        ///     The page.
        /// </value>
        public long Page => _item.Page;

        /// <summary>
        ///     Gets the position.
        /// </summary>
        /// <value>
        ///     The position.
        /// </value>
        public Rectangle Position => _item.Position;
    }
}