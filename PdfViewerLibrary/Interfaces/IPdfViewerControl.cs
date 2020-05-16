using System;
using System.IO;
using System.Reflection;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    ///     IPdfViewerControl interface
    /// </summary>
    public interface IPdfViewerControl : IDisposable
    {

        /// <summary>
        /// Gets or sets a value indicating whether open visible.
        /// </summary>
        /// <value><c>true</c> if open visible; otherwise, <c>false</c>.</value>
        bool OpenVisible
        {
            get;
            set;
        }

        /// <summary>
        /// Occurs when PDF load is competed.
        /// </summary>
        event EventHandler PdfLoadCompeted;

        /// <summary>
        /// Gets or sets the entry assembly.
        /// </summary>
        /// <value>
        /// The entry assembly.
        /// </value>
        Assembly EntryAssembly
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the full name of the Pdf file.
        /// </summary>
        /// <value>
        /// The full name of the Pdf file.
        /// </value>
        string PdfFullPath { get; set; }

        /// <summary>
        /// Gets or sets the hinstance.
        /// </summary>
        /// <value>
        /// The hinstance.
        /// </value>
        IntPtr Hinstance { get; set; }

        /// <summary>
        /// Gets the page text.
        /// </summary>
        /// <value>
        /// The page text.
        /// </value>
        string PageText { get; }

        /// <summary>
        /// Occurs when [load].
        /// </summary>
        event EventHandler Load;

        /// <summary>
        /// Loads the PDF.
        /// </summary>
        string LoadPdf(ref bool result);

        /// <summary>
        /// Gets or sets a value indicating whether the status strip is visible.
        /// </summary>
        /// <value><c>true</c> if status strip is visible; otherwise, <c>false</c>.</value>
        bool StatusStripVisible { get; set; }

        /// <summary>
        /// Updates the text.
        /// </summary>
        /// <param name="page"></param>
        /// <returns></returns>
        string UpdateText(int page);

        /// <summary>
        /// Loads the PDF.
        /// </summary>
        /// <param name="pdfFileName">Name of the PDF file.</param>
        /// <param name="render"></param>
        void LoadPdf(string pdfFileName, bool render, ref bool result);

        /// <summary>
        /// Convert a PDF document to text for each page.
        /// </summary>
        /// <returns></returns>
        string[] PdfToText();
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
        /// Gets or sets the page separator.
        /// </summary>
        /// <value>
        /// The page separator.
        /// </value>
        string PageSeparator
        {
            get;
            set;
        }

        /// <summary>
        /// Saves the PDF as text.
        /// </summary>
        string SavePdfAsText();

        /// <summary>
        /// Saves the PDF as text.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        string SavePdfAsText(ref string fileName);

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
        ///     Shows the stream.
        /// </summary>
        /// <param name="fileStream">The file stream.</param>
        /// <returns></returns>
        bool ShowStream(Stream fileStream);
    }
}