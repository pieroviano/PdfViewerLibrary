namespace PdfViewerLibrary.Model.EventArgs
{
    /// <summary>
    /// RenderNotifyFinishedArgs class
    /// </summary>
    public class RenderNotifyFinishedArgs: System.EventArgs
    {

        /// <summary>
        ///     RenderNotifyFinishedHandler delegate
        /// </summary>
        /// <param name="page">The page.</param>
        /// <param name="success">if set to <c>true</c> success.</param>
        public RenderNotifyFinishedArgs(int page, bool success)
        {
            Page = page;
            Success = success;
        }

        /// <summary>
        /// Gets a value indicating whether this <see cref="RenderNotifyFinishedArgs"/> is success.
        /// </summary>
        /// <value>
        ///   <c>true</c> if success; otherwise, <c>false</c>.
        /// </value>
        public bool Success { get; }

        /// <summary>
        /// Gets the page.
        /// </summary>
        /// <value>
        /// The page.
        /// </value>
        public int Page { get; }
    }
}