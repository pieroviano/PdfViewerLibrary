#pragma warning disable CS0618 // the native engine is deprecated but still selectable
using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary
{
    /// <summary>
    /// Class OutlineItemHelper.
    /// </summary>
    internal static class OutlineItemHelper
    {
        /// <summary>
        /// Gets the instance.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IOutlineItem.</returns>
        public static IOutlineItem GetInstance(object item)
        {
            return (Wrapping.Managed.OutlineItem)item;
        }

    }
}