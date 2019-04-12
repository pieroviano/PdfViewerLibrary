namespace PdfViewerLibrary.Delegates
{
    /// <summary>
    ///     PageChanged delegate
    /// </summary>
    /// <param name="lastPage">The last page.</param>
    /// <param name="newPage">The new page.</param>
    public delegate void PageChanged(int lastPage, int newPage);
}