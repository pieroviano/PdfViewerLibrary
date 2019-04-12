namespace PdfViewerLibrary.Delegates
{
    /// <summary>
    ///     ProgressInvoker class
    /// </summary>
    /// <param name="pageCount">The page count.</param>
    /// <param name="currentPage">The current page.</param>
    /// <returns></returns>
    public delegate bool ProgressInvoker(int pageCount, int currentPage);
}