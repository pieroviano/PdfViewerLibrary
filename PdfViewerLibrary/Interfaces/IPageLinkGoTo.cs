namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    ///     IPageLinkGoTo interface
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkAction" />
    public interface IPageLinkGoTo : IPageLinkAction
    {
        /// <summary>
        ///     Gets the name of the destination.
        /// </summary>
        /// <value>
        ///     The name of the destination.
        /// </value>
        string DestinationName { get; }

        /// <summary>
        ///     Gets the destination.
        /// </summary>
        /// <value>
        ///     The destination.
        /// </value>
        ILinkDest Destination { get; }
    }
}