using System.IO;
using System.Windows.Forms;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    ///     IPdfViewer interface
    /// </summary>
    public interface IPdfViewer
    {
        /// <summary>
        ///     Gets the PDF document.
        /// </summary>
        /// <value>
        ///     The PDF document.
        /// </value>
        IPdfWrapper PdfDocument { get; }

        /// <summary>
        ///     Gets or sets the current tab.
        /// </summary>
        /// <value>
        ///     The current tab.
        /// </value>
        int CurrentTab { get; set; }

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

        /// <summary>
        ///     Gets or sets the height.
        /// </summary>
        /// <value>
        ///     The height.
        /// </value>
        int Height { get; set; }

        /// <summary>
        ///     Gets or sets the width.
        /// </summary>
        /// <value>
        ///     The width.
        /// </value>
        int Width { get; set; }

        /// <summary>
        ///     Gets or sets the text.
        /// </summary>
        /// <value>
        ///     The text.
        /// </value>
        string Text { get; set; }

        /// <summary>
        ///     Closes this instance.
        /// </summary>
        void Close();

        /// <summary>
        ///     Loads the stream.
        /// </summary>
        /// <param name="fileStream">The file stream.</param>
        /// <returns></returns>
        bool LoadStream(Stream fileStream);

        /// <summary>
        ///     Shows the dialog.
        /// </summary>
        /// <returns></returns>
        DialogResult ShowDialog();

        /// <summary>
        ///     Shows the stream.
        /// </summary>
        /// <param name="fileStream">The file stream.</param>
        /// <returns></returns>
        bool ShowStream(Stream fileStream);
    }
}