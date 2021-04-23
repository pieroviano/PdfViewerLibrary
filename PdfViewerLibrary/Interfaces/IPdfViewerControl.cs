// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-09-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 05-16-2020
// ***********************************************************************
// <copyright file="IPdfViewerControl.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.IO;
using System.Reflection;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// IPdfViewerControl interface
    /// Implements the <see cref="System.IDisposable" />
    /// </summary>
    /// <seealso cref="System.IDisposable" />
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
        /// <value>The entry assembly.</value>
        Assembly EntryAssembly
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the full name of the Pdf file.
        /// </summary>
        /// <value>The full name of the Pdf file.</value>
        string PdfFullPath { get; set; }

        /// <summary>
        /// Gets or sets the hinstance.
        /// </summary>
        /// <value>The hinstance.</value>
        IntPtr Hinstance { get; set; }

        /// <summary>
        /// Gets the page text.
        /// </summary>
        /// <value>The page text.</value>
        string PageText { get; }

        /// <summary>
        /// Occurs when [load].
        /// </summary>
        event EventHandler Load;

        /// <summary>
        /// Loads the PDF.
        /// </summary>
        /// <param name="result">if set to <c>true</c> [result].</param>
        /// <param name="fileName"></param>
        /// <returns>System.String.</returns>
        string LoadPdf(ref bool result, string fileName);

        /// <summary>
        /// Gets or sets a value indicating whether the status strip is visible.
        /// </summary>
        /// <value><c>true</c> if status strip is visible; otherwise, <c>false</c>.</value>
        bool StatusStripVisible { get; set; }

        /// <summary>
        /// Updates the text.
        /// </summary>
        /// <param name="page">The page.</param>
        /// <returns>System.String.</returns>
        string UpdateText(int page);

        /// <summary>
        /// Loads the PDF.
        /// </summary>
        /// <param name="pdfFileName">Name of the PDF file.</param>
        /// <param name="render">if set to <c>true</c> [render].</param>
        /// <param name="result">if set to <c>true</c> [result].</param>
        void LoadPdf(string pdfFileName, bool render, ref bool result);

        /// <summary>
        /// Convert a PDF document to text for each page.
        /// </summary>
        /// <returns>System.String[].</returns>
        string[] PdfToText();
        /// <summary>
        /// Gets or sets the name of the PDF file.
        /// </summary>
        /// <value>The name of the PDF file.</value>
        string PdfFileName
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the page separator.
        /// </summary>
        /// <value>The page separator.</value>
        string PageSeparator
        {
            get;
            set;
        }

        /// <summary>
        /// Saves the PDF as text.
        /// </summary>
        /// <returns>System.String.</returns>
        string SavePdfAsText();

        /// <summary>
        /// Saves the PDF as text.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <returns>System.String.</returns>
        string SavePdfAsText(ref string fileName);

        /// <summary>
        /// Gets the PDF document.
        /// </summary>
        /// <value>The PDF document.</value>
        IPdfWrapper PdfDocument { get; }

        /// <summary>
        /// Gets or sets the PDF initial directory.
        /// </summary>
        /// <value>The PDF initial directory.</value>
        string PdfInitialDirectory { get; set; }

        /// <summary>
        /// Gets or sets the current tab.
        /// </summary>
        /// <value>The current tab.</value>
        int CurrentTab { get; set; }

        /// <summary>
        /// Gets or sets the height.
        /// </summary>
        /// <value>The height.</value>
        int Height { get; set; }

        /// <summary>
        /// Gets or sets the width.
        /// </summary>
        /// <value>The width.</value>
        int Width { get; set; }

        /// <summary>
        /// Gets or sets the text.
        /// </summary>
        /// <value>The text.</value>
        string Text { get; set; }

        /// <summary>
        /// Gets or sets the save text initial directory.
        /// </summary>
        /// <value>The save text initial directory.</value>
        string SaveTextInitialDirectory { get; set; }

        /// <summary>
        /// Closes this instance.
        /// </summary>
        void Close();

        /// <summary>
        /// Loads the stream.
        /// </summary>
        /// <param name="fileStream">The file stream.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        bool LoadStream(Stream fileStream);

        /// <summary>
        /// Shows the stream.
        /// </summary>
        /// <param name="fileStream">The file stream.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        bool ShowStream(Stream fileStream);
    }
}