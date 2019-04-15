namespace PdfViewerLibrary.Model.EventArgs
{
    /// <summary>
    /// ExportJpgProgressArgs class
    /// </summary>
    /// <seealso cref="System.EventArgs" />
    public class ExportJpgProgressArgs: ReturnValueArgs<bool>{
        /// <summary>
        /// Initializes a new instance of the <see cref="ExportJpgProgressArgs"/> class.
        /// </summary>
        /// <param name="pageCount">The page count.</param>
        /// <param name="currentPage">The current page.</param>
        public ExportJpgProgressArgs(int pageCount, int currentPage)
        {
            PageCount = pageCount;
            CurrentPage = currentPage;
        }

        /// <summary>
        /// Gets or sets the current page.
        /// </summary>
        /// <value>
        /// The current page.
        /// </value>
        public int CurrentPage { get; set; }

        /// <summary>
        /// Gets or sets the page count.
        /// </summary>
        /// <value>
        /// The page count.
        /// </value>
        public int PageCount { get; set; }
    }
}