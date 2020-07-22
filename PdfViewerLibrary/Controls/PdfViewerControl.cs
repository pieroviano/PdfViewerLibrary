using System;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using System.Windows.Forms;
using WindowsFormsLibrary.Utility;
using ConfigurationLibrary.Arguments;
using CoreLibrary.Extenders.StringManipulation;
using CoreLibrary.Logging;
using Microsoft.Win32;
using PdfViewerLibrary.Forms;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Internals;
using PdfViewerLibrary.Model;
using PdfViewerLibrary.Model.Enums;
using PdfViewerLibrary.Model.EventArgs;
using PdfViewerLibrary.Resources;
using PdfViewerLibrary.UserActivityMonitor;
using PdfViewerLibrary.Utility;

namespace PdfViewerLibrary.Controls
{
    /// <summary>
    ///     PdfViewer class
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPdfViewer" />
    public partial class PdfViewerControl : UserControl, IPdfViewerControl
    {

        /// <summary>
        /// Gets or sets a value indicating whether open visible.
        /// </summary>
        /// <value><c>true</c> if open visible; otherwise, <c>false</c>.</value>
        public bool OpenVisible
        {
            get { return tsbOpen.Visible; }
            set { tsbOpen.Visible = value; }
        }

        /// <summary>
        /// Gets the tool strip.
        /// </summary>
        /// <value>The tool strip.</value>
        public ToolStrip ToolStrip
        {
            get { return toolStrip1; }
        }

        /// <summary>
        /// Gets or sets the hinstance.
        /// </summary>
        /// <value>
        /// The hinstance.
        /// </value>
        [Browsable(false), EditorBrowsable(EditorBrowsableState.Never)]
        public IntPtr Hinstance
        {
            get { return HookManager.Hinstance; }
            set { HookManager.Hinstance = value; }
        }

        public bool StatusStripVisible
        {
            get
            {
                return statusStrip.Visible;

            }
            set
            {
                statusStrip.Visible = value;
            }
        }

        private FileStream _fs;

        /// <summary>
        ///     Initializes a new instance of the <see cref="PdfViewer" /> class.
        /// </summary>
        public PdfViewerControl()
        {
            if (LoggerFactory.Instance.MessageBox == null)
            {
                LoggerFactory.Instance.MessageBoxTimeout = 5000;
                LoggerFactory.Instance.MessageBox = new MessageBoxUtility();
            }
            InitializeComponent();

            //Update path to xpdfrc
            if (ConfigurationManager.AppSettings.Get("xpdfrc") == "xpdfrc")
            {
                // Open App.Config of executable
                var config = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None);
                // Add an Application Setting.
                config.AppSettings.Settings.Remove("xpdfrc");
                config.AppSettings.Settings.Add("xpdfrc", AppDomain.CurrentDomain.BaseDirectory + "xpdfrc");
                // Save the configuration file.
                config.Save(ConfigurationSaveMode.Modified);
                // Force a reload of a changed section.
                ConfigurationManager.RefreshSection("appSettings");
            }

            pageViewControl1.PageSize = new Size(pageViewControl1.Width, (int)(pageViewControl1.Width * 11 / 8.5));
            pageViewControl1.Visible = true;

            StatusLabel.Text = UIStrings.StatusReady;
        }

        /// <summary>
        /// Raises the <see cref="E:System.Windows.Forms.UserControl.Load" /> event.
        /// </summary>
        /// <param name="e">An <see cref="T:System.EventArgs" /> that contains the event data.</param>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (ParentForm != null)
            {
                ParentForm.FormClosed += new System.Windows.Forms.FormClosedEventHandler(this.frmPDFViewer_FormClosed);
            }

            tsbAntialias.Visible = false;
            tsbVectorAntialias.Visible = false;
        }

        /// <summary>
        ///     Gets the PDF document.
        /// </summary>
        /// <value>
        ///     The PDF document.
        /// </value>
        public IPdfWrapper PdfDocument { get; private set; }

        /// <summary>
        ///     Gets or sets the current tab.
        /// </summary>
        /// <value>
        ///     The current tab.
        /// </value>
        public int CurrentTab
        {
            get => tabView.SelectedIndex;
            set => tabView.SelectedIndex = value;
        }

        public void Close()
        {
            ParentForm.Close();

        }

        /// <summary>
        ///     Loads the stream.
        /// </summary>
        /// <param name="fileStream">The file stream.</param>
        /// <returns></returns>
        public bool LoadStream(Stream fileStream)
        {
            if (PdfDocument != null)
            {
                PdfDocument?.Dispose();
                PdfDocument = null;
            }

            //if (_pdfDoc == null)
            //{
            PdfDocument = new PdfWrapperCreator().GetPdfWrapper();
            PdfDocument.RenderNotifyFinished += _pdfDoc_RenderNotifyFinished;
            PdfDocument.PdfLoadCompeted += _pdfDoc_PDFLoadCompeted;
            PdfDocument.PdfLoadBegin += _pdfDoc_PDFLoadBegin;

            try
            {
                if (_fs != null)
                {
                    _fs.Close();
                    _fs = null;
                }

                //fs = new System.IO.FileStream(filename, System.IO.FileMode.Open);                
                //return pdfDoc.LoadPDF(fs);                
                var bRet = PdfDocument.LoadPdf(fileStream);
                PdfDocument.RenderPage(Handle);
                FillTree();
                PdfDocument.PreviousPage();
                UpdateText(PdfDocument.CurrentPage);
                PdfDocument.RenderPage(pageViewControl1.Handle);
                Render(null, null);
                return bRet;
            }
            catch (SecurityException ex)
            {
                var frm = new Password();
                if (frm.ShowDialog() == DialogResult.OK)
                {
                    if (!frm.UserPassword.Equals(string.Empty))
                    {
                        PdfDocument.UserPassword = frm.UserPassword;
                    }

                    if (!frm.OwnerPassword.Equals(string.Empty))
                    {
                        PdfDocument.OwnerPassword = frm.OwnerPassword;
                    }

                    var bRet = PdfDocument.LoadPdf(fileStream);
                    PdfDocument.RenderPage(Handle);
                    return bRet;
                }

                throw ex;
            }
        }

        /// <summary>
        ///     Shows the stream.
        /// </summary>
        /// <param name="fileStream">The file stream.</param>
        /// <returns></returns>
        public bool ShowStream(Stream fileStream)
        {
            if (LoadStream(fileStream))
            {
                Text = string.Format(UIStrings.StatusFormCaption, PdfDocument.Author, PdfDocument.Title);
                FillTree();
                PdfDocument.CurrentPage = 1;
                UpdateText(PdfDocument.CurrentPage);

                PdfDocument.FitToWidth(pageViewControl1.Handle);
                PdfDocument.RenderPage(pageViewControl1.Handle);

                Render(null, null);

                var pg = PdfDocument.Pages[1];
                listView2.TileSize = new Size(134, (int)(128 * pg.Height / pg.Width) + 10);
                listView2.BeginUpdate();
                listView2.Clear();
                for (var i = 0; i < PdfDocument.PageCount; ++i)
                {
                    listView2.Items.Add((i + 1).ToString());
                }

                listView2.EndUpdate();
                return true;
            }

            return false;
        }

        /// <summary>
        ///     Gets or sets the text associated with this control.
        /// </summary>
        public override string Text
        {
            get => base.Text;
            set
            {
                if (_text == null)
                {
                    _text = value;
                }

                base.Text = value;
            }
        }

        /// <summary>
        ///     Saves as text.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        public void SaveAsText(string fileName)
        {
            if (fileName == null)
            {
                InitializeSaveFile(out var directory, out fileName);
                fileName = Path.Combine(directory, fileName);
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }
            }
            PdfDocument?.ExportText(fileName, 1, PdfDocument.PageCount, true, true);
        }

        private void _pdfDoc_ExportJpgFinished(object sender, EventArgs e)
        {
            PdfDocument.ExportJpgProgress -= _pdfDoc_ExportJpgProgress;
            PdfDocument.ExportJpgFinished -= _pdfDoc_ExportJpgFinished;
            StatusLabel.Text = UIStrings.StatusReady;
        }

        private void _pdfDoc_ExportJpgProgress(object sender, ExportJpgProgressArgs e)
        {
            StatusLabel.Text = string.Format(UIStrings.StatusExportingPage, e.CurrentPage, e.PageCount);
            e.ReturnValue = true;
        }

        private void _pdfDoc_PDFLoadBegin(object sender, EventArgs e)
        {
            UpdateParamsUI(false);

            tvwOutline.BeforeExpand -= tvwOutline_BeforeExpand;
            tvwOutline.NodeMouseClick -= tvwOutline_NodeMouseClick;
            Resize -= frmPDFViewer_Resize;
            ParentForm.FormClosing -= frmPDFViewer_FormClosing;

            if (OpenVisible)
            {
                HookManager.MouseDown -= HookManager_MouseDown;
                HookManager.MouseUp -= HookManager_MouseUp;
                HookManager.MouseMove -= HookManager_MouseMove;
            }
        }

        public Assembly EntryAssembly
        {
            get { return HookManager.EntryAssembly; }
            set { HookManager.EntryAssembly = value; }
        }

        private void _pdfDoc_PDFLoadCompeted(object sender, EventArgs e)
        {
            tvwOutline.BeforeExpand += tvwOutline_BeforeExpand;
            tvwOutline.NodeMouseClick += tvwOutline_NodeMouseClick;
            Resize += frmPDFViewer_Resize;
            ParentForm.FormClosing += frmPDFViewer_FormClosing;

            if (OpenVisible)
            {
                HookManager.MouseDown += HookManager_MouseDown;
                HookManager.MouseUp += HookManager_MouseUp;
                HookManager.MouseMove += HookManager_MouseMove;
            }

            UpdateParamsUI();
        }

        private void _pdfDoc_RenderFinished(object sender, EventArgs e)
        {
            try
            {
                Invoke(new EventHandler(Render));
            }
            catch (Exception)
            {
            }
        }

        private void _pdfDoc_RenderNotifyFinished(object sender, RenderNotifyFinishedArgs e)
        {
            Invoke(new EventHandler<RenderNotifyFinishedArgs>(RenderNotifyFinished), this, e);
        }

        private void doubleBufferControl1_NextPage(object sender, ReturnValueArgs<bool> e)
        {
            try
            {
                using (var sb = new StatusBusy(this, UIStrings.StatusLoadingPage))
                {
                    if (PdfDocument.CurrentPage < PdfDocument.PageCount)
                    {
                        UpdateText(PdfDocument.CurrentPage);
                        PdfDocument.NextPage();
                        PdfDocument.RenderPage(pageViewControl1.Handle);
                        Render(null, null);
                        e.ReturnValue = true;
                    }
                }
            }
            catch (Exception ex)
            {
                LoggerFactory.Instance.GetLogger().Info(ex.Message);
            }
            e.ReturnValue = false;
        }

        private void doubleBufferControl1_PaintControl(object sender, PaintArgs e)
        {
            if (PdfDocument != null)
            {
                var sF = new Size(e.View.Right, e.View.Bottom);
                var r = new Rectangle(e.Location, sF);
                PdfDocument.ClientBounds = r;
                PdfDocument.CurrentX = e.View.X;
                PdfDocument.CurrentY = e.View.Y;
                PdfDocument.DrawPageHdc(e.G.GetHdc());
                e.G.ReleaseHdc();

                /*
                Size sF = new Size(view.Right, view.Bottom);
                Rectangle r = new Rectangle(location, sF);

                _pdfDoc.SliceBox = new Rectangle(Convert.ToInt32(view.X * _pdfDoc.Zoom / 72), Convert.ToInt32(view.Y * _pdfDoc.Zoom / 72), view.Width, view.Height);
                _pdfDoc.RenderPage(pageViewControl1.Handle, true);

                _pdfDoc.ClientBounds = r;
                _pdfDoc.CurrentX = 0;
                _pdfDoc.CurrentY = 0;

                _pdfDoc.DrawPageHDC(g.GetHdc());
                g.ReleaseHdc();*/
                /*
                if (_pdfDoc.RenderDPI >= g.DpiX)
                {
                    foreach (PageLink pl in _pdfDoc.GetLinks(_pdfDoc.CurrentPage))
                    {
                        //Convert coordinates
                        Point p1 = Point.Ceiling(_pdfDoc.PointUserToDev(new PointF(pl.Bounds.Left, pl.Bounds.Top)));
                        Point p2 = Point.Ceiling(_pdfDoc.PointUserToDev(new PointF(pl.Bounds.Right, pl.Bounds.Bottom)));
                        Rectangle linkLoc = new Rectangle(p1.X, p1.Y, p2.X - p1.X, p1.Y - p2.Y);
                        //Translate
                        linkLoc.Offset(-view.X, -view.Y);
                        linkLoc.Offset(r.X, r.Y);
                        linkLoc.Offset(0, p2.Y - p1.Y);
                        //Draw Rectangle
                        g.DrawRectangle(Pens.Blue, linkLoc);
                    }
                }
                */
            }
        }

        private void doubleBufferControl1_PreviousPage(object sender, PdfViewerLibrary.Model.EventArgs.ReturnValueArgs<bool> e)
        {
            try
            {
                using (var sb = new StatusBusy(this, UIStrings.StatusLoadingPage))
                {
                    if (PdfDocument.CurrentPage > 1)
                    {
                        PdfDocument.PreviousPage();
                        UpdateText(PdfDocument.CurrentPage);
                        PdfDocument.RenderPage(pageViewControl1.Handle);
                        Render(null, null);
                        e.ReturnValue = true;
                    }
                }
            }
            catch (Exception ex)
            {
                LoggerFactory.Instance.GetLogger().Info(ex.Message);
            }
            e.ReturnValue = false;
        }

        private void FitHeight()
        {
            if (PdfDocument != null && PdfDocument.CurrentPage > 0)
            {
                using (var p = new PictureBox())
                {
                    p.Width = pageViewControl1.ClientSize.Height;
                    PdfDocument.FitToHeight(p.Handle);
                }

                PdfDocument.RenderFinished -= _pdfDoc_RenderFinished;
                PdfDocument.RenderFinished += _pdfDoc_RenderFinished;
                PdfDocument.RenderPageThread(pageViewControl1.Handle, false);
            }
        }

        private void FitWidth()
        {
            if (PdfDocument != null && PdfDocument.CurrentPage > 0)
            {
                using (var p = new PictureBox())
                {
                    p.Width = pageViewControl1.ClientSize.Width;
                    PdfDocument.FitToWidth(p.Handle);
                }

                PdfDocument.RenderFinished -= _pdfDoc_RenderFinished;
                PdfDocument.RenderFinished += _pdfDoc_RenderFinished;

                PdfDocument.RenderPageThread(pageViewControl1.Handle, true);
            }
        }

        private void frmPDFViewer_FormClosed(object sender, FormClosedEventArgs e)
        {
            if (PdfDocument != null)
            {
                PdfDocument?.Dispose();
                PdfDocument = null;
            }

            GC.Collect();
        }

        private void frmPDFViewer_FormClosing(object sender, FormClosingEventArgs e)
        {
            try
            {
                if (OpenVisible)
                {
                    HookManager.MouseDown -= HookManager_MouseDown;
                    HookManager.MouseUp -= HookManager_MouseUp;
                    HookManager.MouseMove -= HookManager_MouseMove;
                }
            }
            catch (Exception exception)
            {
                LoggerFactory.Instance.GetLogger().Error(exception.Message);
            }
        }

        private void frmPDFViewer_Resize(object sender, EventArgs e)
        {
            if (PdfDocument != null)
            {
                using (var sb = new StatusBusy(this, UIStrings.StatusResizing))
                {
                    FitWidth();
                    Render(null, null);
                }
            }
        }

        private static string GetDefaultBrowserPath()
        {
            var key = @"htmlfile\shell\open\command";
            var registryKey =
                Registry.ClassesRoot.OpenSubKey(key, false);
            // get default browser path
            return ((string)registryKey.GetValue(null, null)).Split('"')[1];
        }

        /// <summary>
        ///     Gets the foreground window.
        /// </summary>
        /// <returns></returns>
        [DllImport("user32.dll")]
        private static extern int GetForegroundWindow();

        private void listView1_SelectedIndexChanged(object sender, EventArgs e)
        {
        }


        private void listView2_DrawItem(object sender, DrawListViewItemEventArgs e)
        {
            if (PdfDocument != null)
            {
                var bounds = e.Bounds;
                bounds.Offset(-1, -5);

                var shadowRect = new Rectangle(bounds.Location, bounds.Size);
                var pageRect = new Rectangle(bounds.Location, bounds.Size);

                var pgNum = e.ItemIndex + 1;
                IPdfPage pg;
                if (!PdfDocument.Pages.TryGetValue(pgNum, out pg))
                {
                    return;
                }

                pg.RenderThumbnailFinished -= pg_RenderThumbnailFinished;
                pg.RenderThumbnailFinished += pg_RenderThumbnailFinished;

                shadowRect.Offset(3, 3);
                shadowRect.Inflate(-6, -10);
                pageRect.Inflate(-6, -10);

                e.Graphics.FillRectangle(Brushes.LightGray, shadowRect);

                var bmp = pg.LoadThumbnail(128, (int)(128 * pg.Height / pg.Width));
                if (bmp != null)
                {
                    e.Graphics.DrawImageUnscaledAndClipped(bmp, pageRect);
                }

                e.Graphics.DrawRectangle(Pens.LightGray, pageRect);

                var stringFormat = new StringFormat();
                stringFormat.Alignment = StringAlignment.Center;
                stringFormat.LineAlignment = StringAlignment.Center;

                e.Graphics.DrawString(e.Item.Text, listView2.Font, Brushes.Black,
                    new RectangleF(e.Bounds.X, e.Bounds.Y + e.Bounds.Height - 10, e.Bounds.Width, 10), stringFormat);

                e.DrawFocusRectangle();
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

                //fs = new System.IO.FileStream(filename, System.IO.FileMode.Open);                
                //return pdfDoc.LoadPDF(fs);                
                var bRet = pdfDoc.LoadPdf(filename);
                return bRet;
            }
            catch (SecurityException)
            {
                var frm = new Password();
                if (frm.ShowDialog() == DialogResult.OK)
                {
                    if (!frm.UserPassword.Equals(string.Empty))
                    {
                        pdfDoc.UserPassword = frm.UserPassword;
                    }

                    if (!frm.OwnerPassword.Equals(string.Empty))
                    {
                        pdfDoc.OwnerPassword = frm.OwnerPassword;
                    }

                    return LoadFile(filename, pdfDoc);
                }

                MessageBox.Show(UIStrings.ErrorFileEncrypted, Text);
                return false;
            }
        }

        private bool PdfOK()
        {
            if (PdfDocument != null && PdfDocument.PageCount > 0)
            {
                return true;
            }

            return false;
        }

        private void pg_RenderThumbnailFinished(object sender, RenderNotifyFinishedArgs e)
        {
            Invoke(new EventHandler<RenderNotifyFinishedArgs>(pg_RenderThumbnailFinishedInvoke), this, e);
        }

        private void pg_RenderThumbnailFinishedInvoke(object sender, RenderNotifyFinishedArgs e)
        {
            if (!e.Success)
            {
                listView2.Invalidate();
            }

            listView2.Invalidate(listView2.Items[e.Page - 1].Bounds);
            //PDFPage pg = _pdfDoc.Pages[page];
            //Bitmap bmp = pg.LoadThumbnail(imageList1.ImageSize.Width, (int)(imageList1.ImageSize.Width * pg.Height / pg.Width));
        }

        private void Render(object sender, EventArgs e)
        {
            pageViewControl1.PageSize = new Size(PdfDocument.PageWidth, PdfDocument.PageHeight);
            txtPage.Text = string.Format("{0}/{1}", PdfDocument.CurrentPage, PdfDocument.PageCount);
            pageViewControl1.Refresh();
        }

        private void RenderNotifyFinished(object sender, RenderNotifyFinishedArgs e)
        {
            if (tabView.SelectedTab.Equals(tpvText) && !PdfDocument.IsBusy)
            {
                UpdateText(PdfDocument.CurrentPage);
            }
        }

        private void ScrolltoTop(int y)
        {
            var dr = pageViewControl1.ScrollPosition;
            if (PdfDocument.PageHeight > pageViewControl1.Height)
            {
                dr.Y = y;
            }

            pageViewControl1.ScrollPosition = dr;
        }

        private void tabView_Selected(object sender, TabControlEventArgs e)
        {
            if (PdfOK())
            {
                UpdateText(PdfDocument.CurrentPage);
            }
        }

        private void toolStripButton1_Click(object sender, EventArgs e)
        {
            if (!PdfOK())
            {
                return;
            }

            try
            {
                var fileName = Path.GetTempPath() + Guid.NewGuid() + ".ps";

                if (printDialog.ShowDialog() == DialogResult.OK)
                {
                    using (var sb = new StatusBusy(this, UIStrings.StatusPrinting))
                    {
                        if (printDialog.PrinterSettings.PrintToFile)
                        {
                            saveFileDialog.Filter = "PostScript File (*.ps)|*.ps";
                            if (saveFileDialog.ShowDialog() == DialogResult.OK)
                            {
                                PdfDocument.PrintToFile(saveFileDialog.FileName, 1, PdfDocument.PageCount);
                            }
                        }
                        else
                        {
                            PdfDocument.PrintToFile(fileName, 1, PdfDocument.PageCount);
                            RawPrinterHelper.SendFileToPrinter(printDialog.PrinterSettings.PrinterName, fileName);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void toolStripButton3_Click_1(object sender, EventArgs e)
        {
            FitWidth();
        }

        private void toolStripButton4_Click(object sender, EventArgs e)
        {
            if (!PdfOK())
            {
                return;
            }

            var page = PdfDocument.Pages[PdfDocument.CurrentPage];
            var list = page.WordList;
            listView1.Items.Clear();
            listView1.SuspendLayout();

            var i = 0;
            foreach (var w in list)
            {
                i++;
                listView1.Items.Add(new ListViewItem(new[]
                {
                    i.ToString(), w.Word, w.FontName, w.FontSize.ToString(), w.ForeColor.ToString(), w.Bounds.ToString()
                }));
            }

            listView1.ResumeLayout();
        }

        private void toolStripButton5_Click(object sender, EventArgs e)
        {
            listView2.Items.Clear();
            if (PdfDocument != null)
            {
                PdfDocument?.Dispose();
                PdfDocument = null;
            }

            Close();
        }

        private void tsbAbout_Click(object sender, EventArgs e)
        {
            var frm = new About();
            frm.ShowDialog();
        }

        private void tsbAntialias_Click(object sender, EventArgs e)
        {
            PdfParamHelper.GetInstance().AntiAlias = !PdfParamHelper.GetInstance().AntiAlias;
            tsbAntialias.Checked = PdfParamHelper.GetInstance().AntiAlias;
            if (!PdfOK())
            {
                return;
            }

            using (var sb = new StatusBusy(this, UIStrings.StatusLoadingPage))
            {
                if (PdfDocument != null)
                {
                    PdfDocument.RenderPage(pageViewControl1.Handle, true);
                    Render(null, null);
                    pageViewControl1.Invalidate();
                }
            }
        }

        private void tsbNext_Click(object sender, EventArgs e)
        {
            if (!PdfOK())
            {
                return;
            }

            using (var sb = new StatusBusy(this, UIStrings.StatusLoadingPage))
            {
                if (PdfDocument != null)
                {
                    PdfDocument.NextPage();
                    UpdateText(PdfDocument.CurrentPage);
                    PdfDocument.RenderPage(pageViewControl1.Handle);
                    Render(null, null);
                }
            }
        }

        private void tsbOpen_Click(object sender, EventArgs e)
        {
            bool result = false;
            LoadPdf(ref result);
        }

        public string LoadPdf(ref bool result)
        {
            try
            {
                _openFileDialog = new OpenFileDialog
                {
                    InitialDirectory = PdfInitialDirectory,
                    Filter = Properties.Resources.PdfFilter
                };
                if (_openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    var pdfTryLoader = new PdfTryLoader();
                    pdfTryLoader.AutoEvent.Reset();

                    Thread tryOpenPdfThread = new Thread(() =>
                    {
                        pdfTryLoader.TryLoadPdf(PdfFileName);
                    });
                    tryOpenPdfThread.Start();

                    pdfTryLoader.AutoEvent.WaitOne(2000);

                    if (pdfTryLoader.TryLoadPdfOk)
                    {
                        result = true;
                        LoadPdf(PdfFileName, true, ref result);
                    }
                    else
                    {
                        result = false;
                        tryOpenPdfThread.Abort();
                    }
                }
            }
            catch (IOException ex)
            {
                MessageBox.Show(ex.Message, Properties.Resources.PdfViewer_tsbOpen_Click_IOException);
            }
            catch (SecurityException ex)
            {
                MessageBox.Show(ex.Message, Properties.Resources.PdfViewer_tsbOpen_Click_SecurityException);
            }
            catch (InvalidDataException ex)
            {
                MessageBox.Show(ex.Message, Properties.Resources.PdfViewer_tsbOpen_Click_InvalidDataException);
            }

            return PdfFileName;
        }

        public void LoadPdf(string pdfFileName, bool render, ref bool result)
        {
            var pdfTryLoader = new PdfTryLoader();
            pdfTryLoader.AutoEvent.Reset();

            Thread tryOpenPdfThread = new Thread(() =>
            {
                pdfTryLoader.TryLoadPdf(pdfFileName);
            });
            tryOpenPdfThread.Start();

            pdfTryLoader.AutoEvent.WaitOne(_millisecondsTimeout);

            if (!pdfTryLoader.TryLoadPdfOk)
            {
                tryOpenPdfThread.Abort();
                result = false;
                return;
            }

            result = true;

            PdfFullPath = pdfFileName;
            PdfFileName = Path.GetFileName(pdfFileName);
            PdfInitialDirectory = Path.GetDirectoryName(pdfFileName);
            if (PdfDocument != null)
            {
                PdfDocument?.Dispose();
                PdfDocument = null;
            }

            PdfDocument = new PdfWrapperCreator().GetPdfWrapper();
            PdfDocument.RenderNotifyFinished += _pdfDoc_RenderNotifyFinished;
            PdfDocument.PdfLoadCompeted += _pdfDoc_PDFLoadCompeted;
            PdfDocument.PdfLoadBegin += _pdfDoc_PDFLoadBegin;
            PdfDocument.PdfLoadCompeted += PdfDocument_PdfLoadCompeted;
            var ts = Environment.TickCount;
            using (var sb = new StatusBusy(this, UIStrings.StatusLoadingFile))
            {
                if (LoadFile(pdfFileName, PdfDocument) && render)
                {
                    Text = string
                        .Format(
                            string.IsNullOrEmpty(_text) ? UIStrings.StatusFormCaption : _text + ": {0} - {1}",
                            PdfDocument.Author, PdfDocument.Title).Replace(":  -", ":");
                    FillTree();
                    PdfDocument.CurrentPage = 1;
                    UpdateText(PdfDocument.CurrentPage);

                    PdfDocument.FitToWidth(pageViewControl1.Handle);
                    PdfDocument.RenderPage(pageViewControl1.Handle);

                    Render(null, null);

                    var pg = PdfDocument.Pages[1];
                    listView2.TileSize = new Size(134, (int)(128 * pg.Height / pg.Width) + 10);
                    listView2.BeginUpdate();
                    listView2.Clear();
                    for (var i = 0; i < PdfDocument.PageCount; ++i)
                    {
                        listView2.Items.Add((i + 1).ToString());
                    }

                    listView2.EndUpdate();
                }
            }

            SaveToText.Enabled = true;
        }

        public string PdfFullPath { get; set; }

        public event EventHandler PdfLoadCompeted;

        private void PdfDocument_PdfLoadCompeted(object sender, EventArgs e)
        {
            PdfLoadCompeted?.Invoke(this, EventArgs.Empty);
        }

        public string PdfFileName
        {
            get
            {
                if (_openFileDialog == null)
                {
                    _openFileDialog = new OpenFileDialog();
                }
                return _openFileDialog.FileName;
            }
            set
            {
                if (_openFileDialog == null)
                {
                    _openFileDialog = new OpenFileDialog();
                }
                _openFileDialog.FileName = value;
            }
        }

        /// <summary>
        /// Gets or sets the PDF initial directory.
        /// </summary>
        /// <value>
        /// The PDF initial directory.
        /// </value>
        public string PdfInitialDirectory { get; set; }

        private void tsbPrev_Click(object sender, EventArgs e)
        {
            if (!PdfOK())
            {
                return;
            }

            using (var sb = new StatusBusy(this, UIStrings.StatusLoadingPage))
            {
                if (PdfDocument != null && !IsDisposed)
                {
                    PdfDocument.PreviousPage();
                    UpdateText(PdfDocument.CurrentPage);
                    PdfDocument.RenderPage(pageViewControl1.Handle);
                    Render(null, null);
                }
            }
        }

        private void tsbPrintAs_Click(object sender, EventArgs e)
        {
            if (!PdfOK())
            {
                return;
            }

            try
            {
                saveFileDialog.Filter =
                    "PostScript file (*.ps)|*.ps|Plain text (*.txt)|*.txt|HTML Markup(*.html)|*.html|Jpg Image (*.jpg)|*.jpg|SWF Movie Flash (*.swf)|*.swf";
                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    using (var sb = new StatusBusy(this, UIStrings.StatusExporting))
                    {
                        if (saveFileDialog.FileName.EndsWith(".ps"))
                        {
                            PdfDocument.PrintToFile(saveFileDialog.FileName, 1, PdfDocument.PageCount);
                        }
                        else if (saveFileDialog.FileName.EndsWith(".jpg"))
                        {
                            PdfDocument.ExportJpgProgress += _pdfDoc_ExportJpgProgress;
                            PdfDocument.ExportJpgFinished += _pdfDoc_ExportJpgFinished;
                            var frm = new ExportJpg(PdfDocument, saveFileDialog.FileName);
                            frm.Show();
                        }
                        else if (saveFileDialog.FileName.EndsWith(".txt"))
                        {
                            SaveAsText(saveFileDialog.FileName);
                        }
                        else if (saveFileDialog.FileName.EndsWith(".html"))
                        {
                            var exportHtmlParams = ExportHtmlParamsHelper.GetInstance();
                            exportHtmlParams.ImageExtension = "png";
                            exportHtmlParams.JpegQuality = 60;
                            PdfDocument.ExportHtml(saveFileDialog.FileName, 1, PdfDocument.PageCount,
                                exportHtmlParams);
                        }
                        else if (saveFileDialog.FileName.EndsWith(".eps"))
                        {
                            //_pdfDoc.ExportEPS(saveFileDialog1.FileName, 1, _pdfDoc.PageCount);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                PdfDocument.ExportJpgProgress -= _pdfDoc_ExportJpgProgress;
                PdfDocument.ExportJpgFinished -= _pdfDoc_ExportJpgFinished;
                MessageBox.Show(ex.ToString());
            }
        }

        private void tsbVectorAntialias_Click(object sender, EventArgs e)
        {
            PdfParamHelper.GetInstance().VectorAntiAlias = !PdfParamHelper.GetInstance().VectorAntiAlias;
            tsbVectorAntialias.Checked = PdfParamHelper.GetInstance().VectorAntiAlias;
            if (!PdfOK())
            {
                return;
            }

            using (var sb = new StatusBusy(this, UIStrings.StatusLoadingPage))
            {
                if (PdfDocument != null)
                {
                    PdfDocument.RenderPage(pageViewControl1.Handle, true);
                    Render(null, null);
                    pageViewControl1.Invalidate();
                }
            }
        }

        private void tsbZoomIn_Click(object sender, EventArgs e)
        {
            try
            {
                using (var sb = new StatusBusy(this, UIStrings.StatusLoadingPage))
                {
                    if (PdfDocument != null)
                    {
                        PdfDocument.ZoomIn();
                        PdfDocument.RenderFinished -= _pdfDoc_RenderFinished;
                        PdfDocument.RenderFinished += _pdfDoc_RenderFinished;
                        PdfDocument.RenderPageThread(pageViewControl1.Handle, false);
                        Render(null, null);
                    }
                }
            }
            catch (Exception ex)
            {
                LoggerFactory.Instance.GetLogger().Info(ex.Message);
            }
        }

        private void tsbZoomOut_Click(object sender, EventArgs e)
        {
            try
            {
                using (var sb = new StatusBusy(this, UIStrings.StatusLoadingPage))
                {
                    if (PdfDocument != null)
                    {
                        PdfDocument.ZoomOut();
                        PdfDocument.RenderFinished -= _pdfDoc_RenderFinished;
                        PdfDocument.RenderFinished += _pdfDoc_RenderFinished;
                        PdfDocument.RenderPageThread(pageViewControl1.Handle, false);
                        Render(null, null);
                    }
                }
            }
            catch (Exception ex)
            {
                LoggerFactory.Instance.GetLogger().Info(ex.Message);
            }
        }

        private void tsImagesSave_Click(object sender, EventArgs e)
        {
        }

        private void tsImagesUpdate_Click(object sender, EventArgs e)
        {
            if (!PdfOK())
            {
                return;
            }

            if (PdfDocument != null /*&& !_pdfDoc.IsBusy*/
            )
            {
                pdfImagesThumbView1.LoadImageList(PdfDocument, PdfDocument.CurrentPage);
            }

            /*else if (_pdfDoc != null && _pdfDoc.IsBusy)
            {
                MessageBox.Show("The document is busy in a background thread, try again in a moment", "PDFLibNet", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }*/
        }

        private void txtPage_KeyDown(object sender, KeyEventArgs e)
        {
            try
            {
                using (var sb = new StatusBusy(this, UIStrings.StatusLoadingPage))
                {
                    if (PdfDocument != null && e.KeyCode == Keys.Return)
                    {
                        var page = -1;
                        if (int.TryParse(txtPage.Text, out page))
                        {
                            if (page > 0 && page <= PdfDocument.PageCount)
                            {
                                PdfDocument.CurrentPage = page;
                                UpdateText(PdfDocument.CurrentPage);
                                PdfDocument.RenderPage(pageViewControl1.Handle);
                                Render(null, null);
                            }
                            else
                            {
                                page = -1;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
            }
        }

        private void UpdateParamsUI()
        {
            UpdateParamsUI(true);
        }

        private void UpdateParamsUI(bool enabled)
        {
            tsbAntialias.Enabled = PdfDocument != null && enabled;
            tsbVectorAntialias.Enabled = PdfDocument != null && enabled;

            tsbAntialias.Checked = PdfParamHelper.GetInstance().AntiAlias;
            tsbVectorAntialias.Checked = PdfParamHelper.GetInstance().VectorAntiAlias;
        }

        /// <summary>
        /// Updates the text.
        /// </summary>
        /// <param name="page"></param>
        /// <returns></returns>
        public string UpdateText(int page)
        {
            //Extract Text from Current Page
            if (tabView.SelectedTab.Equals(tpvText) && PdfDocument != null && !PdfDocument.IsBusy)
            {
                txtTextView.Font = new Font(FontFamily.GenericMonospace, (float)8.25);
                txtTextView.WordWrap = false;
                PageText = PdfDocument.Pages[page].Text?.ReplaceTabsWithSpaces().ReplaceDiacritics();
            }

            return PageText;
        }

        public string[] PdfToText()
        {
            if (PdfDocument.Pages.Count > 0)
            {
                var strings = new string[PdfDocument.Pages.Count];
                for (int i = 1; i <= PdfDocument.Pages.Count; i++)
                {
                    strings[i - 1] = PdfDocument.Pages[i].Text?.ReplaceTabsWithSpaces().ReplaceDiacritics();
                }
                return strings;
            }

            return new string[0];
        }

        /// <summary>
        /// Gets the page text.
        /// </summary>
        /// <value>
        /// The page text.
        /// </value>
        public string PageText
        {
            get => txtTextView.Text;
            private set => txtTextView.Text = value;
        }

        private class loadPagesParam
        {
            public ListView listView;
            public IPdfWrapper pdfDoc;

            public loadPagesParam(IPdfWrapper pdf, ListView lv)
            {
                pdfDoc = pdf;
                listView = lv;
            }
        }

        #region Mouse Scrolling/Navigation Private Fields

        private Rectangle _emptyRectangle = new Rectangle(-1, -1, 0, 0);
        private readonly CursorStatus _cursorStatus = CursorStatus.Move;
        private Point _pointStart = Point.Empty;
        private Point _pointCurrent = Point.Empty;

        private Point _bMouseCapturedStart = Point.Empty;
        private bool _bMouseCaptured;

        #endregion

        #region Mouse Scrolling

        private CursorStatus GetCursorStatus(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Middle)
            {
                return CursorStatus.Move;
            }

            return _cursorStatus;
        }

        private bool IsActive => GetForegroundWindow() == Handle.ToInt32();

        private bool MouseInPage(Point p)
        {
            if (IsActive)
            {
                return pageViewControl1.MouseInPage(p);
            }

            return false;
        }

        private void HookManager_MouseMove(object sender, MouseEventArgs e)
        {
            var pos = pageViewControl1.PointToClient(e.Location);
            if (PdfDocument != null)
            {
                if (MouseInPage(pos) && _bMouseCaptured)
                {
                    //Handled by the control
                }
                else if (MouseInPage(pos))
                {
                    //Check if we have the pointer on a link
                    if (GetCursorStatus(e) == CursorStatus.Move)
                    {
                        var link = SearchLink(e.Location);
                        if (link != null)
                        {
                            pageViewControl1.Cursor = Cursors.Hand;
                        }
                        else
                        {
                            pos = pageViewControl1.PointUserToPage(pos);
                            if (!PdfDocument.IsBusy && PdfDocument.Pages.Count > 0 &&
                                PdfDocument.Pages[PdfDocument.CurrentPage].HasText(pos.X, pos.Y))
                            {
                                pageViewControl1.Cursor = Cursors.IBeam;
                            }
                            else
                            {
                                pageViewControl1.Cursor = Cursors.Default;
                            }
                        }
                    }
                }
            }

            _pointCurrent = e.Location; //Update current Point
        }

        private IPageLink SearchLink(Point location)
        {
            if (PdfDocument != null)
            {
                var p = pageViewControl1.PointToClient(location);
                var links = PdfDocument.GetLinks(PdfDocument.CurrentPage);
                if (links != null)
                {
                    foreach (var pl in links)
                    {
                        //Convert coordinates
                        var p1 = Point.Ceiling(PdfDocument.PointUserToDev(new PointF(pl.Bounds.Left, pl.Bounds.Top)));
                        var p2 = Point.Ceiling(
                            PdfDocument.PointUserToDev(new PointF(pl.Bounds.Right, pl.Bounds.Bottom)));
                        var linkLoc = new Rectangle(p1.X, p1.Y, p2.X - p1.X, p1.Y - p2.Y);
                        //Translate
                        linkLoc.Offset(-pageViewControl1.CurrentView.X, -pageViewControl1.CurrentView.Y);
                        linkLoc.Offset(pageViewControl1.PageBounds.X, pageViewControl1.PageBounds.Y);
                        linkLoc.Offset(0, p2.Y - p1.Y);
                        if (linkLoc.Contains(p))
                        //Link found!
                        {
                            return pl;
                        }
                    }
                }
            }

            return null;
        }

        private void HookManager_MouseUp(object sender, MouseEventArgs e)
        {
            var pos = pageViewControl1.PointToClient(e.Location);
            if (PdfDocument != null && MouseInPage(pos) && _bMouseCaptured)
            {
                switch (GetCursorStatus(e))
                {
                    case CursorStatus.Move:

                        break;
                    case CursorStatus.Zoom:
                        if (!_pointCurrent.Equals(EmptyPoint))
                        {
                            if (e.Button == MouseButtons.Left && PdfDocument != null)
                            {
                                PdfDocument.ZoomIn();
                            }
                            else if (e.Button == MouseButtons.Right && PdfDocument != null)
                            {
                                PdfDocument.ZoomOut();
                            }
                        }

                        break;
                }

                pageViewControl1.Cursor = Cursors.Default;
            }

            ReleaseRubberFrame();
            _bMouseCaptured = false;
        }

        private void HookManager_MouseDown(object sender, MouseEventArgs e)
        {
            var pos = pageViewControl1.PointToClient(e.Location);
            if (PdfDocument != null && MouseInPage(pos) && e.Button == MouseButtons.Left)
            {
                var link = SearchLink(e.Location);
                if (link != null)
                {
                    switch (link.Action.Kind)
                    {
                        case LinkActionKind.ActionGoTo:

                            var plgo = PageLinkGoToHelper.GetInstance(link.Action.Item);
                            if (plgo.Destination != null)
                            {
                                PdfDocument.CurrentPage = plgo.Destination.Page;
                                var loc = PdfDocument.PointUserToDev(new PointF((float)plgo.Destination.Left,
                                    (float)plgo.Destination.Top));
                                if (plgo.Destination.ChangeTop)
                                {
                                    ScrolltoTop((int)loc.Y);
                                }
                                else
                                {
                                    ScrolltoTop(0);
                                }

                                PdfDocument.RenderPage(pageViewControl1.Handle);
                                Render(null, null);
                            }
                            else if (plgo.DestinationName != null)
                            {
                            }

                            break;
                        case LinkActionKind.ActionUri:
                            var uri = PageLinkUriHelper.GetInstance(link.Action.Item);
                            if (MessageBox.Show("Ejecutar aplicación externa?" + Environment.NewLine + uri.Url, Text,
                                    MessageBoxButtons.OKCancel) == DialogResult.OK)
                            {
                                var p = new Process();
                                p.StartInfo.FileName = GetDefaultBrowserPath();
                                p.StartInfo.Arguments = uri.Url;
                                p.Start();
                            }

                            break;
                    }
                }
                else
                {
                    _pointCurrent = e.Location;
                    _pointStart = e.Location;
                    _bMouseCaptured = true;
                }
            }
        }

        #endregion

        #region Outline

        private void FillTree()
        {
            tvwOutline.Nodes.Clear();

            foreach (var ol in PdfDocument.Outline)
            {
                var tn = new TreeNode(ol.Title);
                tn.Tag = ol;
                if (ol.KidsCount > 0)
                {
                    tn.Nodes.Add(new TreeNode("dummy"));
                }

                tvwOutline.Nodes.Add(tn);
            }
        }

        private void tvwOutline_NodeMouseClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            using (var sb = new StatusBusy(this, UIStrings.StatusSearchingBookmark))
            {
                var ol = OutlineItemHelper.GetInstance(e.Node.Tag);
                if (ol != null)
                {
                    ol.DoAction();
                    Console.WriteLine(ol.Destination.Page);
                    switch (ol.GetKind())
                    {
                        case LinkActionKind.ActionGoTo:
                        case LinkActionKind.ActionGoToR:
                            //Transform the coordinates
                            var loc = PdfDocument.PointUserToDev(new PointF((float)ol.Destination.Left,
                                (float)ol.Destination.Top));
                            if (ol.Destination.ChangeTop)
                            {
                                ScrolltoTop((int)loc.Y);
                            }
                            else
                            {
                                ScrolltoTop(0);
                            }

                            break;
                        case LinkActionKind.ActionLaunch:
                            break;
                        case LinkActionKind.ActionMovie:
                            break;
                        case LinkActionKind.ActionUri:
                            break;
                    }

                    PdfDocument.RenderPage(pageViewControl1.Handle);
                    Render(null, null);
                    tabView.SelectedIndex = 0;
                }
            }
        }

        private void tvwOutline_BeforeExpand(object sender, TreeViewCancelEventArgs e)
        {
            using (var sb = new StatusBusy(this, UIStrings.StatusSearchingBookmark))
            {
                var ol = OutlineItemHelper.GetInstance(e.Node.Tag);
                if (ol != null)
                {
                    if (e.Node.Nodes.Count > 0 && e.Node.Nodes[0].Text == "dummy")
                    {
                        e.Node.Nodes.Clear();
                        foreach (var col in ol.Children)
                        {
                            var tn = new TreeNode(col.Title);
                            tn.Tag = col;
                            if (col.KidsCount > 0)
                            {
                                tn.Nodes.Add(new TreeNode("dummy"));
                            }

                            e.Node.Nodes.Add(tn);
                        }
                    }
                }
            }
        }

        #endregion

        #region Searching

        private void SearchCallBack(object sender, SearchArgs e)
        {
            var lFound = 0;
            if (PdfDocument != null)
            {
                //PDFLibNet.PdfParam.Instance.ErrorQuiet = false;
                //PDFLibNet.PdfParam.Instance.ErrorFile="C:\\errorstd.log";
                PdfDocument.SearchCaseSensitive = e.Exact;

                if (e.FromBegin)
                {
                    lFound = PdfDocument.FindFirst(e.Text,
                        e.WholeDoc ? PdfSearchOrder.PdfSearchFromBegin : PdfSearchOrder.PdfSearchFromCurrent,
                        e.Up,
                        e.WholeWord);
                }
                else if (e.FindNext)
                {
                    if (e.Up)
                    {
                        lFound = PdfDocument.FindPrevious(e.Text);
                    }
                    else
                    {
                        lFound = PdfDocument.FindNext(e.Text);
                    }
                }
                else
                {
                    lFound = PdfDocument.FindText(e.Text,
                        PdfDocument.CurrentPage,
                        e.WholeDoc ? PdfSearchOrder.PdfSearchFromBegin : PdfSearchOrder.PdfSearchFromCurrent,
                        e.Exact,
                        e.Up,
                        true,
                        e.WholeWord);
                }

                if (lFound > 0)
                {
                    PdfDocument.CurrentPage = (int)PdfDocument.SearchResults[0].Page;
                    UpdateText(PdfDocument.CurrentPage);
                    PdfDocument.RenderPage(pageViewControl1.Handle);
                    FocusSearchResult(PdfDocument.SearchResults[0]);
                    Render(null, null);
                }
            }

            e.ReturnValue = lFound;
        }

        private void FocusSearchResult(IPdfSearchResult res)
        {
            var loc = res.Position.Location;
            var dr = pageViewControl1.ScrollPosition;
            if (PdfDocument.PageWidth > pageViewControl1.Width)
            {
                dr.X = (int)(loc.X * PdfDocument.RenderDpi / 72) - pageViewControl1.Width;
            }

            if (PdfDocument.PageHeight > pageViewControl1.Height)
            {
                dr.Y = (int)(loc.Y * PdfDocument.RenderDpi / 72) - pageViewControl1.Height;
            }

            pageViewControl1.ScrollPosition = dr;
        }

        private void tsbSearch_Click(object sender, EventArgs e)
        {
            try
            {
                if (!PdfOK())
                {
                    return;
                }

                var frm = new Search(SearchCallBack);
                frm.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        #endregion

        #region Rubber Frame

        private readonly Point EmptyPoint = new Point(-1, -1);
        private Point _lastPoint = new Point(-1, -1);
        private string _text;
        private OpenFileDialog _openFileDialog;
        private string _pageSeparator = ((char)0x0b).ToString();
        private int _millisecondsTimeout = ArgumentGetter.Instance.GetIntegerFromArguments("MillisecondsTimeout") ?? 10000;

        private void DrawRubberFrame()
        {
            if (!_lastPoint.Equals(EmptyPoint) ||
                _bMouseCaptured && !_pointCurrent.Equals(EmptyPoint)
            )

            {
                if (!_lastPoint.Equals(EmptyPoint))
                {
                    ReleaseRubberFrame();
                }
            }

            _lastPoint = _pointCurrent;
            DrawRubberFrame(_pointStart, _pointCurrent);
        }

        private void ReleaseRubberFrame()
        {
            if (!_lastPoint.Equals(EmptyPoint))
            {
                DrawRubberFrame(_pointStart, _lastPoint);
            }

            _lastPoint = EmptyPoint;
        }

        private void DrawRubberFrame(Point p1, Point p2)
        {
            var rc = new Rectangle();

            // Convert the points to screen coordinates.
            //p1 = PointToScreen(p1);
            //p2 = PointToScreen(p2);
            // Normalize the rectangle.
            if (p1.X < p2.X)
            {
                rc.X = p1.X;
                rc.Width = p2.X - p1.X;
            }
            else
            {
                rc.X = p2.X;
                rc.Width = p1.X - p2.X;
            }

            if (p1.Y < p2.Y)
            {
                rc.Y = p1.Y;
                rc.Height = p2.Y - p1.Y;
            }
            else
            {
                rc.Y = p2.Y;
                rc.Height = p1.Y - p2.Y;
            }

            // Draw the reversible frame.
            ControlPaint.DrawReversibleFrame(rc,
                Color.Gray, FrameStyle.Dashed);
        }

        #endregion

        private void SaveToTextClick(object sender, EventArgs e)
        {
            SavePdfAsTextGraphically();
        }

        /// <summary>
        /// Saves the PDF as text graphically.
        /// </summary>
        public void SavePdfAsTextGraphically()
        {
            var saveFileDialog = new SaveFileDialog();
            InitializeSaveFile(out var initialDirectory, out var name);
            saveFileDialog.InitialDirectory = initialDirectory;
            saveFileDialog.FileName = name;
            if (saveFileDialog.ShowDialog() == DialogResult.OK)
            {
                var fileName = saveFileDialog.FileName;
                SavePdfAsText(ref fileName);
            }
        }

        /// <summary>
        /// Saves the PDF as text.
        /// </summary>
        public string SavePdfAsText()
        {
            string fileName = null;
            return SavePdfAsText(ref fileName);
        }

        /// <summary>
        /// Saves the PDF as text.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        public string SavePdfAsText(ref string fileName)
        {
            if (fileName == null)
            {
                InitializeSaveFile(out var directory, out fileName);
                fileName = Path.Combine(directory, fileName);
            }

            tabView.SelectedIndex = 1;
            var selectedTabControl = tabView.SelectedTab.Controls[0];
            if (File.Exists(fileName))
            {
                File.Delete(fileName);
            }

            var directoryName = Path.GetDirectoryName(fileName);
            if (!Directory.Exists(directoryName) && directoryName != null)
            {
                Directory.CreateDirectory(directoryName);
            }
            var streamWriter = new StreamWriter(File.OpenWrite(fileName));
            var format = string.Join(PageSeparator, PdfToText());
            streamWriter.Write(format);
            streamWriter.Close();
            Close();
            return format;
        }

        [Browsable(false), EditorBrowsable(EditorBrowsableState.Never)]
        public new Point Location
        {
            get => (DesignMode) ? default(Point) : base.Location;
            set
            {
                if (!DesignMode)
                {
                    base.Location = value;
                }
            }
        }

        [Browsable(false), EditorBrowsable(EditorBrowsableState.Never)]
        public new string Name
        {
            get => (DesignMode) ? null : base.Name;
            set
            {
                if (!DesignMode)
                {
                    base.Name = value;
                }
            }
        }

        /// <summary>
        /// Gets or sets the page separator.
        /// </summary>
        /// <value>
        /// The page separator.
        /// </value>
        [Browsable(false), EditorBrowsable(EditorBrowsableState.Never)]
        public string PageSeparator
        {
            get => (DesignMode) ? null : _pageSeparator;
            set
            {
                if (!DesignMode)
                {
                    _pageSeparator = value;
                }
            }
        }

        private void InitializeSaveFile(out string initialDirectory, out string name)
        {
            var formattableString = string.IsNullOrEmpty(PdfFileName)
                ? $"{PdfDocument?.Title}.txt"
                : Path.ChangeExtension(PdfFileName, ".txt");
            initialDirectory = SaveTextInitialDirectory;
            name = Path.GetFileName(formattableString);
        }

        public string SaveTextInitialDirectory { get; set; }

    }
}