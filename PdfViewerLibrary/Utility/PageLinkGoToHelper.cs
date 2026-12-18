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
            if (item is Wrapping.Managed.ManagedLinkTarget)
            {
                return new Wrapping.Managed.PageLinkGoTo(item);
            }

            if (X64Detector.Is64BitProcess)
            {
                return PageLinkGoToX64(item);
            }

            return PageLinkGoToX86(item);
        }

        /// <summary>
        /// Pages the link go to X86.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IPageLinkGoTo.</returns>
        private static IPageLinkGoTo PageLinkGoToX86(object item)
        {
            return new Wrapping.x86.PageLinkGoTo(item);
        }

        /// <summary>
        /// Pages the link go to X64.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IPageLinkGoTo.</returns>
        private static IPageLinkGoTo PageLinkGoToX64(object item)
        {
            return new PageLinkGoTo(item);
        }
    }
}