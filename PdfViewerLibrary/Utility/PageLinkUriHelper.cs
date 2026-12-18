using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary
{
    /// <summary>
    /// Class PageLinkUriHelper.
    /// </summary>
    internal static class PageLinkUriHelper
    {
        /// <summary>
        /// Gets the instance.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IPageLinkUri.</returns>
        public static IPageLinkUri GetInstance(object item)
        {
            return new Wrapping.Managed.PageLinkUri(item);
        }

    }
}