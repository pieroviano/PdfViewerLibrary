#pragma warning disable CS0618 // the native engine is deprecated but still selectable
using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary
{
    /// <summary>
    /// Class PageLinkGoToHelper.
    /// </summary>
    internal static class PageLinkGoToHelper
    {
        /// <summary>
        /// Gets the instance.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IPageLinkGoTo.</returns>
        public static IPageLinkGoTo GetInstance(object item)
        {
            return new Wrapping.Managed.PageLinkGoTo(item);
        }

    }
}