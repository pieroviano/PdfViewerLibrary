using System.Windows.Forms;

namespace PdfViewerLibrary
{
    /// <summary>
    /// IPdfViewer interface
    /// Implements the <see cref="IPdfViewerControl" />
    /// </summary>
    /// <seealso cref="IPdfViewerControl" />
    public interface IPdfViewer : IPdfViewerControl
    {
        /// <summary>
        /// Occurs when handle is available.
        /// </summary>
        event System.EventHandler HandleAvailable;

        /// <summary>
        /// Shows the dialog.
        /// </summary>
        /// <returns>DialogResult.</returns>
        DialogResult ShowDialog();

        /// <summary>
        /// Gets or sets the start position.
        /// </summary>
        /// <value>The start position.</value>
        FormStartPosition StartPosition { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether [top most].
        /// </summary>
        /// <value><c>true</c> if [top most]; otherwise, <c>false</c>.</value>
        bool TopMost { get; set; }

    }
}