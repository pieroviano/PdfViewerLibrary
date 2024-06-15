// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-09-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 05-16-2020
// ***********************************************************************
// <copyright file="PdfViewer.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using WindowsFormsLibrary.Forms;
using PdfViewerLibrary.Controls;

namespace PdfViewerLibrary.Forms
{
    /// <summary>
    /// Class PdfViewer.
    /// Implements the <see cref="WindowsFormsLibrary.Forms.HiddenForm" />
    /// Implements the <see cref="IPdfViewer" />
    /// </summary>
    /// <seealso cref="WindowsFormsLibrary.Forms.HiddenForm" />
    /// <seealso cref="IPdfViewer" />
    public partial class PdfViewer : HiddenForm, IPdfViewer
    {
        /// <summary>
        /// The instance
        /// </summary>
        public PdfViewerControl Instance;

        /// <summary>
        /// Initializes a new instance of the <see cref="PdfViewer" /> class.
        /// </summary>
        public PdfViewer() : this(false)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="PdfViewer" /> class.
        /// </summary>
        /// <param name="startHidden">if set to <c>true</c> [start hidden].</param>
        public PdfViewer(bool startHidden) : base(startHidden)
        {
            Hidden = startHidden;
            InitializeComponent();
            Instance = new PdfViewerControl();
            Instance.Dock = DockStyle.Fill;
            Controls.Add(Instance);
            Instance.PdfLoadCompeted += Instance_PdfLoadCompeted;
            if (IsHidden)
            {
                HandleAvailable+=OnHandleAvailable;
            }
        }

        private void OnHandleAvailable(object sender, EventArgs e)
        {
            HandleAvailable -= OnHandleAvailable;
            if (!string.IsNullOrEmpty(PdfFileName))
            {
                bool result = false;
                LoadPdf(ref result, PdfFileName);
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether open visible.
        /// </summary>
        /// <value><c>true</c> if open visible; otherwise, <c>false</c>.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool OpenVisible
        {
            get => Instance.OpenVisible;
            set => Instance.OpenVisible = value;
        }

        /// <summary>
        /// Occurs when PDF load is competed.
        /// </summary>
        public event EventHandler PdfLoadCompeted;

        /// <summary>
        /// Gets or sets the entry assembly.
        /// </summary>
        /// <value>The entry assembly.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Assembly EntryAssembly
        {
            get => Instance.EntryAssembly;
            set => Instance.EntryAssembly = value;
        }

        /// <summary>
        /// Gets or sets the full path of the Pdf file.
        /// </summary>
        /// <value>The full path of the Pdf file.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string PdfFullPath
        {
            get => Instance.PdfFullPath;
            set => Instance.PdfFullPath = value;
        }

        /// <summary>
        /// Gets or sets the hinstance.
        /// </summary>
        /// <value>The hinstance.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IntPtr Hinstance
        {
            get => Instance.Hinstance;
            set => Instance.Hinstance = value;
        }

        /// <summary>
        /// Gets the page text.
        /// </summary>
        /// <value>The page text.</value>
        public string PageText => Instance.PageText;

        /// <summary>
        /// Loads the PDF.
        /// </summary>
        /// <param name="result">if set to <c>true</c> [result].</param>
        /// <param name="fileName"></param>
        /// <returns>System.String.</returns>
        public string LoadPdf(ref bool result, string fileName)
        {
            return Instance.LoadPdf(ref result, fileName);
        }

        /// <summary>
        /// Gets or sets a value indicating whether the status strip is visible.
        /// </summary>
        /// <value><c>true</c> if status strip is visible; otherwise, <c>false</c>.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool StatusStripVisible
        {
            get => Instance.StatusStripVisible;
            set => Instance.StatusStripVisible = value;
        }

        /// <summary>
        /// Updates the text.
        /// </summary>
        /// <param name="page">The page.</param>
        /// <returns>System.String.</returns>
        public string UpdateText(int page)
        {
            return Instance.UpdateText(page);
        }

        /// <summary>
        /// Loads the PDF.
        /// </summary>
        /// <param name="pdfFileName">Name of the PDF file.</param>
        /// <param name="render">if set to <c>true</c> [render].</param>
        /// <param name="result">if set to <c>true</c> [result].</param>
        public void LoadPdf(string pdfFileName, bool render, ref bool result)
        {
            Instance.LoadPdf(pdfFileName, render, ref result);
        }

        /// <summary>
        /// Convert a PDF document to text for each page.
        /// </summary>
        /// <returns>System.String[].</returns>
        public string[] PdfToText()
        {
            return Instance.PdfToText();
        }

        /// <summary>
        /// Gets or sets the name of the PDF file.
        /// </summary>
        /// <value>The name of the PDF file.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string PdfFileName
        {
            get => Instance.PdfFileName;
            set => Instance.PdfFileName = value;
        }

        /// <summary>
        /// Gets or sets the page separator.
        /// </summary>
        /// <value>The page separator.</value>
        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string PageSeparator
        {
            get => Instance.PageSeparator;
            set => Instance.PageSeparator = value;
        }

        /// <summary>
        /// Saves the PDF as text.
        /// </summary>
        /// <returns>System.String.</returns>
        public string SavePdfAsText()
        {
            return Instance.SavePdfAsText();
        }

        /// <summary>
        /// Saves the PDF as text.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <returns>System.String.</returns>
        /// <exception cref="NotImplementedException"></exception>
        public string SavePdfAsText(ref string fileName)
        {
            return Instance.SavePdfAsText(ref fileName);
        }

        /// <summary>
        /// Gets the PDF document.
        /// </summary>
        /// <value>The PDF document.</value>
        public IPdfWrapper PdfDocument => Instance.PdfDocument;

        /// <summary>
        /// Gets or sets the PDF initial directory.
        /// </summary>
        /// <value>The PDF initial directory.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string PdfInitialDirectory
        {
            get => Instance.PdfInitialDirectory;
            set => Instance.PageSeparator = value;
        }

        /// <summary>
        /// Gets or sets the current tab.
        /// </summary>
        /// <value>The current tab.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CurrentTab
        {
            get => Instance.CurrentTab;
            set => Instance.CurrentTab = value;
        }

        /// <summary>
        /// Gets or sets the save text initial directory.
        /// </summary>
        /// <value>The save text initial directory.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string SaveTextInitialDirectory
        {
            get => Instance.SaveTextInitialDirectory;
            set => Instance.SaveTextInitialDirectory = value;
        }

        /// <summary>
        /// Loads the stream.
        /// </summary>
        /// <param name="fileStream">The file stream.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool LoadStream(Stream fileStream)
        {
            return Instance.LoadStream(fileStream);
        }

        /// <summary>
        /// Shows the stream.
        /// </summary>
        /// <param name="fileStream">The file stream.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool ShowStream(Stream fileStream)
        {
            return Instance.ShowStream(fileStream);
        }

        /// <summary>
        /// Handles the PdfLoadCompeted event of the Instance control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
        private void Instance_PdfLoadCompeted(object sender, EventArgs e)
        {
            PdfLoadCompeted?.Invoke(this, EventArgs.Empty);
        }
    }
}