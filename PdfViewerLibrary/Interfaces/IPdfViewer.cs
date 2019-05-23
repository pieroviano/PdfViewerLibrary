using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using PdfViewerLibrary.UserActivityMonitor;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    ///     IPdfViewer interface
    /// </summary>
    public interface IPdfViewer
    {
        /// <summary>
        /// Gets or sets the entry assembly.
        /// </summary>
        /// <value>
        /// The entry assembly.
        /// </value>
        Assembly EntryAssembly
        {
            get ;
            set ;
        }

        /// <summary>
        /// Gets or sets the hinstance.
        /// </summary>
        /// <value>
        /// The hinstance.
        /// </value>
        IntPtr Hinstance { get; set; }

        /// <summary>
        /// Occurs when [load].
        /// </summary>
        event EventHandler Load;

        /// <summary>
        /// Loads the PDF.
        /// </summary>
        string LoadPdf();

        /// <summary>
        /// Loads the PDF.
        /// </summary>
        /// <param name="pdfFileName">Name of the PDF file.</param>
        /// <param name="render"></param>
        void LoadPdf(string pdfFileName, bool render);

        /// <summary>
        /// Gets or sets the name of the PDF file.
        /// </summary>
        /// <value>
        /// The name of the PDF file.
        /// </value>
        string PdfFileName
        {
            get;
            set;
        }

        /// <summary>
        /// Saves the PDF as text.
        /// </summary>
        void SavePdfAsText();

        /// <summary>
        /// Saves the PDF as text.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        void SavePdfAsText(string fileName);
        
        /// <summary>
        ///     Gets the PDF document.
        /// </summary>
        /// <value>
        ///     The PDF document.
        /// </value>
        IPdfWrapper PdfDocument { get; }

        /// <summary>
        /// Gets or sets the PDF initial directory.
        /// </summary>
        /// <value>
        /// The PDF initial directory.
        /// </value>
        string PdfInitialDirectory { get; set; }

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

        string SaveTextInitialDirectory { get; set; }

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