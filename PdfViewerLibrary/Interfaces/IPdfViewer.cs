using System.Windows.Forms;
using PdfViewerLibrary.UserActivityMonitor;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    ///     IPdfViewer interface
    /// </summary>
    public interface IPdfViewer : IPdfViewerControl
    {
        /// <summary>
        /// Occurs when handle is available.
        /// </summary>
        event System.EventHandler HandleAvailable;

        /// <summary>
        ///     Shows the dialog.
        /// </summary>
        /// <returns></returns>
        DialogResult ShowDialog();

        /// <summary>
        ///     Gets or sets the start position.
        /// </summary>
        /// <value>
        ///     The start position.
        /// </value>
        FormStartPosition StartPosition { get; set; }

        /// <summary>
        ///     Gets or sets a value indicating whether [top most].
        /// </summary>
        /// <value>
        ///     <c>true</c> if [top most]; otherwise, <c>false</c>.
        /// </value>
        bool TopMost { get; set; }

    }
}