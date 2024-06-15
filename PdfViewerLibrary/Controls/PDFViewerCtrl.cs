// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="PDFViewerCtrl.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Security;
using PdfViewerLibrary.Args;

namespace PdfViewerLibrary.Controls
{
    /// <summary>
    /// PdfViewerCtrl class
    /// Implements the <see cref="PdfViewerLibrary.Controls.PageViewer" />
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Controls.PageViewer" />
    /// <seealso cref="PageViewer" />
    public partial class PdfViewerCtrl : PageViewer
    {
        /// <summary>
        /// The fs
        /// </summary>
        private FileStream _fs;
        /// <summary>
        /// The owner password
        /// </summary>
        private string _ownerPassword = string.Empty;
        /// <summary>
        /// The PDF document
        /// </summary>
        private IPdfWrapper _pdfDoc;
        /// <summary>
        /// The user password
        /// </summary>
        private string _userPassword = string.Empty;

        /// <summary>
        /// Initializes a new instance of the <see cref="PdfViewerCtrl" /> class.
        /// </summary>
        public PdfViewerCtrl()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Path to to the xpdfrc file
        /// </summary>
        /// <value>The configuration file.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string ConfigFile { get; set; } = "xpdfrc";

        /// <summary>
        /// Enable/disable Antialias
        /// </summary>
        /// <value><c>true</c> if antialias; otherwise, <c>false</c>.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Antialias
        {
            get => PdfParamHelper.GetInstance().AntiAlias;
            set
            {
                PdfParamHelper.GetInstance().AntiAlias = value;
                _pdfDoc.RenderPage(Handle, true);
                Invalidate();
            }
        }

        /// <summary>
        /// Enable/Disable vector antialias
        /// </summary>
        /// <value><c>true</c> if [vector antialias]; otherwise, <c>false</c>.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool VectorAntialias
        {
            get => PdfParamHelper.GetInstance().VectorAntiAlias;
            set
            {
                PdfParamHelper.GetInstance().VectorAntiAlias = value;
                _pdfDoc.RenderPage(Handle, true);
                Invalidate();
            }
        }

        /// <summary>
        /// Page count
        /// </summary>
        /// <value>The page count.</value>
        public int PageCount
        {
            get
            {
                CheckStatus();
                return _pdfDoc.PageCount;
            }
        }

        /// <summary>
        /// Owner password
        /// </summary>
        /// <value>The owner password.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string OwnerPassword
        {
            set
            {
                CheckStatus();
                _ownerPassword = value;
            }
        }

        /// <summary>
        /// User password
        /// </summary>
        /// <value>The user password.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string UserPassword
        {
            set
            {
                CheckStatus();
                _userPassword = value;
            }
        }

        /// <summary>
        /// Occurs when [file loaded].
        /// </summary>
        public event EventHandler FileLoaded;

        /// <summary>
        /// Occurs when [file rendered].
        /// </summary>
        public event EventHandler FileRendered;

        /// <summary>
        /// Go to page number
        /// </summary>
        /// <param name="page">Absolute page number</param>
        public void GotoPage(int page)
        {
            CheckStatus();
            _pdfDoc.CurrentPage = page;
            _pdfDoc.RenderPage(Handle);
            Invalidate();
        }

        /// <summary>
        /// Load PDF from stream
        /// </summary>
        /// <param name="stream">System Stream</param>
        public void LoadPdf(Stream stream)
        {
        }

        /// <summary>
        /// Load PDF from file
        /// </summary>
        /// <param name="sFile">File path</param>
        public void LoadPdf(string sFile)
        {
            if (_pdfDoc != null)
            {
                _pdfDoc.Dispose();
                _pdfDoc = null;
            }

            _pdfDoc = new PdfWrapperCreator().GetPdfWrapper();
            _pdfDoc.RenderNotifyFinished += _pdfDoc_RenderNotifyFinished;
            _pdfDoc.PdfLoadCompeted += _pdfDoc_PDFLoadCompeted;
            _pdfDoc.PdfLoadBegin += _pdfDoc_PDFLoadBegin;

            if (LoadFile(sFile, _pdfDoc))
            {
                FileLoaded?.Invoke(this, new EventArgs());

                _pdfDoc.CurrentPage = 1;
                _pdfDoc.FitToWidth(Handle);
                _pdfDoc.RenderPage(Handle);

                PageSize = new Size(_pdfDoc.PageWidth, _pdfDoc.PageHeight);

                FileRendered?.Invoke(this, new EventArgs());
            }
        }

        /// <summary>
        /// Go to next page
        /// </summary>
        public new void NextPage()
        {
            CheckStatus();
            _pdfDoc.NextPage();
            _pdfDoc.RenderPage(Handle);
            Invalidate();
        }

        /// <summary>
        /// Go to previous page
        /// </summary>
        public new void PreviousPage()
        {
            CheckStatus();
            _pdfDoc.PreviousPage();
            _pdfDoc.RenderPage(Handle);
            Invalidate();
        }

        /// <summary>
        /// Scroll page to position y
        /// </summary>
        /// <param name="y">Y position</param>
        public void ScrolltoTop(int y)
        {
            var dr = ScrollPosition;
            if (_pdfDoc.PageHeight > Height)
            {
                dr.Y = y;
            }

            ScrollPosition = dr;
        }

        /// <summary>
        /// Auto ZoomIN
        /// </summary>
        public override void ZoomIn()
        {
            CheckStatus();
            _pdfDoc.ZoomOut();
            _pdfDoc.RenderPage(Handle);
            Invalidate();
        }

        /// <summary>
        /// Auto ZoomOut
        /// </summary>
        public override void ZoomOut()
        {
            CheckStatus();
            _pdfDoc.ZoomIn();
            _pdfDoc.RenderPage(Handle);
            Invalidate();
        }

        /// <summary>
        /// Handles the PDFLoadBegin event of the _pdfDoc control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void _pdfDoc_PDFLoadBegin(object sender, EventArgs e)
        {
        }

        /// <summary>
        /// Handles the PDFLoadCompeted event of the _pdfDoc control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void _pdfDoc_PDFLoadCompeted(object sender, EventArgs e)
        {
        }

        /// <summary>
        /// PDFs the document render notify finished.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The e.</param>
        private void _pdfDoc_RenderNotifyFinished(object sender, RenderNotifyFinishedArgs e)
        {
        }

        /// <summary>
        /// Checks the status.
        /// </summary>
        /// <exception cref="System.NullReferenceException">No file open</exception>
        private void CheckStatus()
        {
            if (_pdfDoc == null)
            {
                throw new NullReferenceException("No file open");
            }
        }

        /// <summary>
        /// Loads the file.
        /// </summary>
        /// <param name="filename">The filename.</param>
        /// <param name="pdfDoc">The PDF document.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        private bool LoadFile(string filename, IPdfWrapper pdfDoc)
        {
            try
            {
                if (_fs != null)
                {
                    _fs.Close();
                    _fs = null;
                }

                _fs = new FileStream(filename, FileMode.Open);
                return pdfDoc.LoadPdf(_fs);
            }
            catch (SecurityException)
            {
                if (!_userPassword.Equals(string.Empty))
                {
                    pdfDoc.UserPassword = _userPassword;
                }

                if (!_ownerPassword.Equals(string.Empty))
                {
                    pdfDoc.OwnerPassword = _ownerPassword;
                }

                return LoadFile(filename, pdfDoc);
            }
        }
    }
}