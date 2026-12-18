#pragma warning disable CS0618 // the native engine is deprecated but still selectable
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
            if (item is Wrapping.Managed.ManagedLinkTarget)
            {
                return new Wrapping.Managed.PageLinkUri(item);
            }

            if (X64Detector.Is64BitProcess)
            {
                return PageLinkUriX64(item);
            }

            return PageLinkUriX86(item);
        }

        /// <summary>
        /// Pages the link URI X86.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IPageLinkUri.</returns>
        private static IPageLinkUri PageLinkUriX86(object item)
        {
            return new Wrapping.x86.PageLinkUri(item);
        }

        /// <summary>
        /// Pages the link URI X64.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IPageLinkUri.</returns>
        private static IPageLinkUri PageLinkUriX64(object item)
        {
            return new PageLinkUri(item);
        }
    }
}