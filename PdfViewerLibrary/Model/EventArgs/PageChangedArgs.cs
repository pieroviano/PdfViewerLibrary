namespace PdfViewerLibrary.Model.EventArgs
{
    /// <summary>
    ///     PageChangedArgs class
    /// </summary>
    public class PageChangedArgs: System.EventArgs
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PageChangedArgs"/> class.
        /// </summary>
        /// <param name="lastPage">The last page.</param>
        /// <param name="newPage">The new page.</param>
        PageChangedArgs(int lastPage, int newPage)
        {
            LastPage =lastPage;
            NewPage = newPage;
        }

        /// <summary>
        /// Creates new page.
        /// </summary>
        /// <value>
        /// The new page.
        /// </value>
        public int NewPage { get; }

        /// <summary>
        /// Gets the last page.
        /// </summary>
        /// <value>
        /// The last page.
        /// </value>
        public int LastPage { get; }
    } 
}