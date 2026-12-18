using System;
using System.Drawing;

namespace PdfViewerLibrary.Wrapping.x64
{
    /// <summary>
    /// PdfSearchResult class
    /// </summary>
    /// <seealso cref="IPdfSearchResult" />
    [Obsolete("The native engine will be removed in the next major version; use the managed engine.")]
    public class PdfSearchResult : IPdfSearchResult
    {
        /// <summary>
        /// The item
        /// </summary>
        private readonly PdfLibNetLibrary.PdfSearchResult _item;

        /// <summary>
        /// Initializes a new instance of the <see cref="PdfSearchResult" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PdfSearchResult(PdfLibNetLibrary.PdfSearchResult item)
        {
            _item = item;
        }

        /// <summary>
        /// Gets the page.
        /// </summary>
        /// <value>The page.</value>
        public long Page => _item.Page;

        /// <summary>
        /// Gets the position.
        /// </summary>
        /// <value>The position.</value>
        public Rectangle Position => _item.Position;
    }
}