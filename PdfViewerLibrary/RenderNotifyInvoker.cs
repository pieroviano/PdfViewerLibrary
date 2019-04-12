namespace PdfViewerLibrary
{
    /// <summary>
    ///     RenderNotifyInvoker class
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="isCurrent">if set to <c>true</c> [is current].</param>
    public delegate void RenderNotifyInvoker(int page, bool isCurrent);
}