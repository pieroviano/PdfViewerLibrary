using System;
using System.Drawing;
using System.IO;
using System.Security;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Model.EventArgs;
using PdfViewerLibrary.Utility;

namespace PdfViewerLibrary.Controls
{
    /// <summary>
    ///     PdfViewerCtrl class
    /// </summary>
    /// <seealso cref="PageViewer" />
    public partial class PdfViewerCtrl : PageViewer
    {
        private FileStream _fs;
        private string _ownerPassword = string.Empty;
        private IPdfWrapper _pdfDoc;
        private string _userPassword = string.Empty;

        /// <summary>
        ///     Initializes a new instance of the <see cref="PdfViewerCtrl" /> class.
        /// </summary>
        public PdfViewerCtrl()
        {
            InitializeComponent();
        }

        /// <summary>
        ///     Path to to the xpdfrc file
        /// </summary>
        public string ConfigFile { get; set; } = "xpdfrc";

        /// <summary>
        ///     Enable/disable Antialias
        /// </summary>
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
        ///     Enable/Disable vect orantialias
        /// </summary>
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
        ///     Page count
        /// </summary>
        public int PageCount
        {
            get
            {
                CheckStatus();
                return _pdfDoc.PageCount;
            }
        }

        /// <summary>
        ///     Owner password
        /// </summary>
        public string OwnerPassword
        {
            set
            {
                CheckStatus();
                _ownerPassword = value;
            }
        }

        /// <summary>
        ///     User password
        /// </summary>
        public string UserPassword
        {
            set
            {
                CheckStatus();
                _userPassword = value;
            }
        }

        /// <summary>
        ///     Occurs when [file loaded].
        /// </summary>
        public event EventHandler FileLoaded;

        /// <summary>
        ///     Occurs when [file rendered].
        /// </summary>
        public event EventHandler FileRendered;

        /// <summary>
        ///     Go to page number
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
        ///     Load PDF from stream
        /// </summary>
        /// <param name="stream">System Stream</param>
        public void LoadPdf(Stream stream)
        {
        }

        /// <summary>
        ///     Load PDF from file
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
        ///     Go to next page
        /// </summary>
        public new void NextPage()
        {
            CheckStatus();
            _pdfDoc.NextPage();
            _pdfDoc.RenderPage(Handle);
            Invalidate();
        }

        /// <summary>
        ///     Go to previous page
        /// </summary>
        public new void PreviousPage()
        {
            CheckStatus();
            _pdfDoc.PreviousPage();
            _pdfDoc.RenderPage(Handle);
            Invalidate();
        }

        /// <summary>
        ///     Scroll page to position y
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
        ///     Auto ZoomIN
        /// </summary>
        public override void ZoomIn()
        {
            CheckStatus();
            _pdfDoc.ZoomOut();
            _pdfDoc.RenderPage(Handle);
            Invalidate();
        }

        /// <summary>
        ///     Auto ZoomOut
        /// </summary>
        public override void ZoomOut()
        {
            CheckStatus();
            _pdfDoc.ZoomIn();
            _pdfDoc.RenderPage(Handle);
            Invalidate();
        }

        private void _pdfDoc_PDFLoadBegin(object sender, EventArgs e)
        {
        }

        private void _pdfDoc_PDFLoadCompeted(object sender, EventArgs e)
        {
        }

        private void _pdfDoc_RenderNotifyFinished(object sender, RenderNotifyFinishedArgs e)
        {
        }

        private void CheckStatus()
        {
            if (_pdfDoc == null)
            {
                throw new NullReferenceException("No file open");
            }
        }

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