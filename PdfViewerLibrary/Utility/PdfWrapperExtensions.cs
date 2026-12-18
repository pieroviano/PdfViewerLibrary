using System;

namespace PdfViewerLibrary
{
    /// <summary>
    /// Access to the handle-free rendering of an <see cref="IPdfWrapper" />.
    /// </summary>
    internal static class PdfWrapperExtensions
    {
        /// <summary>
        /// Gets <paramref name="wrapper" /> as <see cref="IPdfPortableRendering" />.
        /// </summary>
        /// <exception cref="InvalidOperationException">The wrapper does not implement <see cref="IPdfPortableRendering" />.</exception>
        public static IPdfPortableRendering Portable(this IPdfWrapper wrapper)
        {
            if (wrapper is IPdfPortableRendering portable)
            {
                return portable;
            }

            throw new InvalidOperationException(
                wrapper.GetType().FullName + " does not implement " + nameof(IPdfPortableRendering) + ".");
        }
    }
}
