namespace PdfViewerLibrary.Delegates
{
    /// <summary>
    ///     ExportJpgProgressHandler delegate
    /// </summary>
    /// <param name="pageCount">The page count.</param>
    /// <param name="currentPage">The current page.</param>
    /// <returns></returns>
    public delegate bool ExportJpgProgressHandler(int pageCount, int currentPage);
}