using ConfigurationLibrary.Arguments;
using CoreLibrary.Logging;
using CoreLibrary.StringManipulation;
using Microsoft.Win32;
using PdfLibNetLibrary;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.Enums;
using PdfViewerLibrary.Forms;
using PdfViewerLibrary.Model;
using PdfViewerLibrary.Resources;
using PdfViewerLibrary.UserActivityMonitor;
using System;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using System.Windows.Forms;
using WindowsFormsLibrary;

namespace PdfViewerLibrary.Controls
{
    /// <summary>
    /// PdfViewer class
    /// Implements the <see cref="System.Windows.Forms.UserControl" />
    /// Implements the <see cref="IPdfViewerControl" />
    /// </summary>
    /// <seealso cref="System.Windows.Forms.UserControl" />
    /// <seealso cref="IPdfViewerControl" />
    /// <seealso cref="System.Windows.Forms.Form" />
    /// <seealso cref="IPdfViewer" />
    public partial class PdfViewerControl : UserControl, IPdfViewerControl
    {
        /// <summary>
        /// Occurs when a PDF file is opened.
        /// </summary>
        public event EventHandler<FileNameEventArgs> PdfOpened;

        /// <summary>
        /// Occurs when a PDF file is closed.
        /// </summary>
        public event EventHandler<FileNameEventArgs> PdfClosed;

        /// <summary>
        /// Gets or sets a value indicating whether open visible.
        /// </summary>
        /// <value><c>true</c> if open visible; otherwise, <c>false</c>.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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
        /// <value>The hinstance.</value>
        [Browsable(false), EditorBrowsable(EditorBrowsableState.Never)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IntPtr Hinstance
        {
            get { return HookManager.Hinstance; }
            set { HookManager.Hinstance = value; }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the status strip is visible.
        /// </summary>
        /// <value><c>true</c> if status strip is visible; otherwise, <c>false</c>.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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

        /// <summary>
        /// The fs
        /// </summary>
        private FileStream _fs;

        /// <summary>
        /// Initializes a new instance of the <see cref="PdfViewer" /> class.
        /// </summary>
        public PdfViewerControl()
        {
            if (LoggerFactory.Instance.MessageBox == null)
            {
                LoggerFactory.Instance.MessageBoxTimeout = 5000;
                LoggerFactory.Instance.MessageBox = new MessageBoxUtility();
            }
            InitializeComponent();
            InitializeFormSave();
            InitializeFormFilling();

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
        /// Gets the PDF document.
        /// </summary>
        /// <value>The PDF document.</value>
        public IPdfWrapper PdfDocument { get; private set; }

        private IPdfForm _emptyForm;
        private IPdfForm _watchedForm;

        // Follows FieldChanged of the loaded document, so a value set through Form shows without navigating.
        private void WatchForm()
        {
            UnwatchForm();
            _watchedForm = (PdfDocument as IPdfFormDocument)?.Form;
            if (_watchedForm != null)
            {
                _watchedForm.FieldChanged += Form_FieldChanged;
                _watchedForm.FieldChanged += FormSave_FieldChanged;
                var managed = _watchedForm as Wrapping.Managed.ManagedForm;
                if (managed != null)
                {
                    managed.ModifiedStateChanged += FormSave_StateChanged;
                }
            }
        }

        private void UnwatchForm()
        {
            if (_watchedForm != null)
            {
                _watchedForm.FieldChanged -= Form_FieldChanged;
                _watchedForm.FieldChanged -= FormSave_FieldChanged;
                var managed = _watchedForm as Wrapping.Managed.ManagedForm;
                if (managed != null)
                {
                    managed.ModifiedStateChanged -= FormSave_StateChanged;
                }

                _watchedForm = null;
            }
        }

        private int _formRefreshPending;

        // Coalesces the refresh: a Reset raises one event per field but the page is rendered once.
        private void Form_FieldChanged(object sender, PdfFormFieldChangedArgs e)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            if (System.Threading.Interlocked.CompareExchange(ref _formRefreshPending, 1, 0) != 0)
            {
                return;
            }

            try
            {
                BeginInvoke(new Action(RefreshAfterFormChange));
            }
            catch (InvalidOperationException)
            {
                // The handle went away meanwhile.
                System.Threading.Interlocked.Exchange(ref _formRefreshPending, 0);
            }
        }

        private void RefreshAfterFormChange()
        {
            System.Threading.Interlocked.Exchange(ref _formRefreshPending, 0);
            var document = PdfDocument;
            if (document == null || IsDisposed)
            {
                return;
            }

            document.RenderPage(pageViewControl1.Handle);
            pageViewControl1.Invalidate();

            // The thumbnails are owner-drawn from the page caches that the form already dropped.
            listView2.Invalidate();
        }

        /// <summary>
        /// Gets the interactive form of the loaded document. Never <c>null</c>: without a document, or with a wrapper that
        /// does not implement <see cref="IPdfFormDocument" />, it is an empty form (<see cref="IPdfForm.HasForm" /> is
        /// <c>false</c>). The form object belongs to the loaded document: read this property again after loading another one.
        /// </summary>
        /// <value>The form.</value>
        public IPdfForm Form
        {
            get
            {
                var form = (PdfDocument as IPdfFormDocument)?.Form;
                return form ?? (_emptyForm ?? (_emptyForm = new Wrapping.Managed.ManagedForm(null)));
            }
        }

        /// <summary>
        /// Gets or sets the current tab.
        /// </summary>
        /// <value>The current tab.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CurrentTab
        {
            get => tabView.SelectedIndex;
            set => tabView.SelectedIndex = value;
        }

        /// <summary>
        /// Closes this instance.
        /// </summary>
        public void Close()
        {
            ParentForm?.Close();
        }

        /// <summary>
        /// Loads the stream.
        /// </summary>
        /// <param name="fileStream">The file stream.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise. It is also <c>false</c> when
        /// <see cref="PromptToSaveOnLoad" /> is set and the user cancelled the question about unsaved form changes.</returns>
        public bool LoadStream(Stream fileStream)
        {
            if (!ConfirmLoad())
            {
                return false;
            }

            _formFileName = null;
            if (PdfDocument != null)
            {
                UnwatchForm();
                PdfDocument?.Dispose();
                PdfDocument = null;
            }

            //if (PdfDocument == null)
            //{
            PdfDocument = new PdfWrapperCreator().GetPdfWrapper();
            PdfDocument.RenderNotifyFinished += PdfDocument_RenderNotifyFinished;
            PdfDocument.PdfLoadCompeted += PdfDocument_PDFLoadCompeted;
            PdfDocument.PdfLoadBegin += PdfDocument_PDFLoadBegin;
            WatchForm();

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
            finally
            {
                UpdateFormSaveState();
            }
        }

        /// <summary>
        /// Shows the stream.
        /// </summary>
        /// <param name="fileStream">The file stream.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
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
        /// Gets or sets the text associated with this control.
        /// </summary>
        /// <value>The text.</value>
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
        /// Saves as text.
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

        /// <summary>
        /// Handles the ExportJpgFinished event of the PdfDocument control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void PdfDocument_ExportJpgFinished(object sender, EventArgs e)
        {
            PdfDocument.ExportJpgProgress -= PdfDocument_ExportJpgProgress;
            PdfDocument.ExportJpgFinished -= PdfDocument_ExportJpgFinished;
            StatusLabel.Text = UIStrings.StatusReady;
        }

        /// <summary>
        /// PDFs the document export JPG progress.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The e.</param>
        private void PdfDocument_ExportJpgProgress(object sender, ExportJpgProgressArgs e)
        {
            StatusLabel.Text = string.Format(UIStrings.StatusExportingPage, e.CurrentPage, e.PageCount);
            e.ReturnValue = true;
        }

        /// <summary>
        /// Handles the PDFLoadBegin event of the PdfDocument control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void PdfDocument_PDFLoadBegin(object sender, EventArgs e)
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

        /// <summary>
        /// Gets or sets the entry assembly.
        /// </summary>
        /// <value>The entry assembly.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Assembly EntryAssembly
        {
            get { return HookManager.EntryAssembly; }
            set { HookManager.EntryAssembly = value; }
        }

        /// <summary>
        /// Handles the PDFLoadCompeted event of the PdfDocument control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void PdfDocument_PDFLoadCompeted(object sender, EventArgs e)
        {
            UpdateFormSaveState();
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

        /// <summary>
        /// Handles the RenderFinished event of the PdfDocument control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void PdfDocument_RenderFinished(object sender, EventArgs e)
        {
            try
            {
                Invoke(new EventHandler(Render));
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// PDFs the document render notify finished.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The e.</param>
        private void PdfDocument_RenderNotifyFinished(object sender, RenderNotifyFinishedArgs e)
        {
            InvokeFromRenderThread(true, new EventHandler<RenderNotifyFinishedArgs>(RenderNotifyFinished), this, e);
        }

        /// <summary>
        /// Marshals a native render callback to the UI thread. The callback runs on a native thread and can
        /// arrive after the control was closed; an exception there would terminate the process.
        /// </summary>
        /// <param name="wait">Whether to wait for the method to run.</param>
        /// <param name="method">The method to invoke.</param>
        /// <param name="args">The arguments.</param>
        private void InvokeFromRenderThread(bool wait, Delegate method, params object[] args)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            try
            {
                if (wait)
                {
                    Invoke(method, args);
                }
                else
                {
                    BeginInvoke(method, args);
                }
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
                // The handle was destroyed between the check and the call.
            }
        }

        /// <summary>
        /// Doubles the buffer control1 next page.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The e.</param>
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

        /// <summary>
        /// Doubles the buffer control1 paint control.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The e.</param>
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

                PdfDocument.SliceBox = new Rectangle(Convert.ToInt32(view.X * PdfDocument.Zoom / 72), Convert.ToInt32(view.Y * PdfDocument.Zoom / 72), view.Width, view.Height);
                PdfDocument.RenderPage(pageViewControl1.Handle, true);

                PdfDocument.ClientBounds = r;
                PdfDocument.CurrentX = 0;
                PdfDocument.CurrentY = 0;

                PdfDocument.DrawPageHDC(g.GetHdc());
                g.ReleaseHdc();*/
                /*
                if (PdfDocument.RenderDPI >= g.DpiX)
                {
                    foreach (PageLink pl in PdfDocument.GetLinks(PdfDocument.CurrentPage))
                    {
                        //Convert coordinates
                        Point p1 = Point.Ceiling(PdfDocument.PointUserToDev(new PointF(pl.Bounds.Left, pl.Bounds.Top)));
                        Point p2 = Point.Ceiling(PdfDocument.PointUserToDev(new PointF(pl.Bounds.Right, pl.Bounds.Bottom)));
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

        /// <summary>
        /// Doubles the buffer control1 previous page.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The e.</param>
        private void doubleBufferControl1_PreviousPage(object sender, ReturnValueArgs<bool> e)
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

        /// <summary>
        /// Fits the height.
        /// </summary>
        private void FitHeight()
        {
            if (PdfDocument != null && PdfDocument.CurrentPage > 0)
            {
                using (var p = new PictureBox())
                {
                    p.Width = pageViewControl1.ClientSize.Height;
                    PdfDocument.FitToHeight(p.Handle);
                }

                PdfDocument.RenderFinished -= PdfDocument_RenderFinished;
                PdfDocument.RenderFinished += PdfDocument_RenderFinished;
                PdfDocument.RenderPageThread(pageViewControl1.Handle, false);
            }
        }

        /// <summary>
        /// Fits the width.
        /// </summary>
        private void FitWidth()
        {
            if (PdfDocument != null && PdfDocument.CurrentPage > 0)
            {
                using (var p = new PictureBox())
                {
                    p.Width = pageViewControl1.ClientSize.Width;
                    PdfDocument.FitToWidth(p.Handle);
                }

                PdfDocument.RenderFinished -= PdfDocument_RenderFinished;
                PdfDocument.RenderFinished += PdfDocument_RenderFinished;

                PdfDocument.RenderPageThread(pageViewControl1.Handle, true);
            }
        }

        /// <summary>
        /// Handles the FormClosed event of the frmPDFViewer control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="FormClosedEventArgs"/> instance containing the event data.</param>
        private void frmPDFViewer_FormClosed(object sender, FormClosedEventArgs e)
        {
            if (PdfDocument != null)
            {
                UnwatchForm();
                PdfDocument?.Dispose();
                PdfDocument = null;
            }

            GC.Collect();
        }

        /// <summary>
        /// Handles the FormClosing event of the frmPDFViewer control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="FormClosingEventArgs"/> instance containing the event data.</param>
        private void frmPDFViewer_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.Cancel)
            {
                return;
            }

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

        /// <summary>
        /// Handles the Resize event of the frmPDFViewer control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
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

        /// <summary>
        /// Gets the default browser path.
        /// </summary>
        /// <returns>System.String.</returns>
        private static string GetDefaultBrowserPath()
        {
            var key = @"htmlfile\shell\open\command";
            var registryKey =
                Registry.ClassesRoot.OpenSubKey(key, false);
            // get default browser path
            return ((string)registryKey.GetValue(null, null)).Split('"')[1];
        }

        /// <summary>
        /// Gets the foreground window.
        /// </summary>
        /// <returns>System.Int32.</returns>
        [DllImport("user32.dll")]
        private static extern int GetForegroundWindow();

        /// <summary>
        /// Handles the SelectedIndexChanged event of the listView1 control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void listView1_SelectedIndexChanged(object sender, EventArgs e)
        {
        }


        /// <summary>
        /// Handles the DrawItem event of the listView2 control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="DrawListViewItemEventArgs"/> instance containing the event data.</param>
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

        private bool LoadFile(Stream filename, IPdfWrapper pdfDoc)
        {
            if (this._fs != null)
            {
                this._fs.Close();
                this._fs = null;
            }
            bool flag = pdfDoc.LoadPdf(filename);
            return flag;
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

        /// <summary>
        /// PDFs the ok.
        /// </summary>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        private bool PdfOK()
        {
            if (PdfDocument != null && PdfDocument.PageCount > 0)
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Pgs the render thumbnail finished.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The e.</param>
        private void pg_RenderThumbnailFinished(object sender, RenderNotifyFinishedArgs e)
        {
            // Posted, not sent: closing the document waits for the thumbnail thread, so it must never wait for the UI.
            InvokeFromRenderThread(false, new EventHandler<RenderNotifyFinishedArgs>(pg_RenderThumbnailFinishedInvoke), this, e);
        }

        /// <summary>
        /// Pgs the render thumbnail finished invoke.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The e.</param>
        private void pg_RenderThumbnailFinishedInvoke(object sender, RenderNotifyFinishedArgs e)
        {
            if (!e.Success)
            {
                listView2.Invalidate();
            }

            // The list is cleared when the document closes while thumbnails are still rendering.
            if (e.Page >= 1 && e.Page <= listView2.Items.Count)
            {
                listView2.Invalidate(listView2.Items[e.Page - 1].Bounds);
            }
            //PDFPage pg = PdfDocument.Pages[page];
            //Bitmap bmp = pg.LoadThumbnail(imageList1.ImageSize.Width, (int)(imageList1.ImageSize.Width * pg.Height / pg.Width));
        }

        /// <summary>
        /// Renders the specified sender.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void Render(object sender, EventArgs e)
        {
            pageViewControl1.PageSize = new Size(PdfDocument.PageWidth, PdfDocument.PageHeight);
            txtPage.Text = string.Format("{0}/{1}", PdfDocument.CurrentPage, PdfDocument.PageCount);
            pageViewControl1.Refresh();
        }

        /// <summary>
        /// Renders the notify finished.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The e.</param>
        private void RenderNotifyFinished(object sender, RenderNotifyFinishedArgs e)
        {
            if (tabView.SelectedTab.Equals(tpvText) && !PdfDocument.IsBusy)
            {
                UpdateText(PdfDocument.CurrentPage);
            }
        }

        /// <summary>
        /// Scrolltoes the top.
        /// </summary>
        /// <param name="y">The y.</param>
        private void ScrolltoTop(int y)
        {
            var dr = pageViewControl1.ScrollPosition;
            if (PdfDocument.PageHeight > pageViewControl1.Height)
            {
                dr.Y = y;
            }

            pageViewControl1.ScrollPosition = dr;
        }

        /// <summary>
        /// Handles the Selected event of the tabView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="TabControlEventArgs"/> instance containing the event data.</param>
        private void tabView_Selected(object sender, TabControlEventArgs e)
        {
            if (PdfOK())
            {
                UpdateText(PdfDocument.CurrentPage);
            }
        }

        /// <summary>
        /// Handles the Click event of the toolStripButton1 control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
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

        /// <summary>
        /// Handles the 1 event of the toolStripButton3_Click control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void toolStripButton3_Click_1(object sender, EventArgs e)
        {
            FitWidth();
        }

        /// <summary>
        /// Handles the Click event of the toolStripButton4 control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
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

        /// <summary>
        /// Handles the Click event of the toolStripButton5 control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void toolStripButton5_Click(object sender, EventArgs e)
        {
            listView2.Items.Clear();
            if (PdfDocument != null)
            {
                UnwatchForm();
                PdfDocument?.Dispose();
                PdfDocument = null;
            }

            Close();
        }

        /// <summary>
        /// Handles the Click event of the tsbAbout control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void tsbAbout_Click(object sender, EventArgs e)
        {
            var frm = new About();
            frm.ShowDialog();
        }

        /// <summary>
        /// Handles the Click event of the tsbAntialias control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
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

        /// <summary>
        /// Handles the Click event of the tsbNext control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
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

        /// <summary>
        /// Handles the Click event of the tsbOpen control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void tsbOpen_Click(object sender, EventArgs e)
        {
            bool result = false;
            LoadPdf(ref result, null);
        }

        // Saving unsaved changes overwrites PdfFileName, so the chosen file is set again after the prompt.
        internal void LoadChosenFile(string chosen, string previousName, out bool result)
        {
            result = false;
            if (ConfirmUnsavedFormChanges())
            {
                PdfFileName = chosen;
                _loadConfirmed = true;
                try
                {
                    TryLoad(out result);
                }
                finally
                {
                    _loadConfirmed = false;
                }
            }
            else
            {
                PdfFileName = previousName;
            }
        }

        /// <summary>
        /// Loads the PDF.
        /// </summary>
        /// <param name="result">if set to <c>true</c> [result].</param>
        /// <param name="fileName"></param>
        /// <returns>System.String.</returns>
        public string LoadPdf(ref bool result, string fileName)
        {
            try
            {
                if (!string.IsNullOrEmpty(fileName))
                {
                    if (!ConfirmLoad())
                    {
                        result = false;
                        return PdfFileName;
                    }

                    PdfFileName = fileName;
                    _loadConfirmed = true;
                    try
                    {
                        TryLoad(out result);
                    }
                    finally
                    {
                        _loadConfirmed = false;
                    }
                }
                else
                {
                    var previousName = PdfFileName;
                    _openFileDialog = new System.Windows.Forms.OpenFileDialog
                    {
                        InitialDirectory = PdfInitialDirectory,
                        Filter = Properties.Resources.PdfFilter
                    };
                    if (_openFileDialog.ShowDialog() == DialogResult.OK)
                    {
                        LoadChosenFile(_openFileDialog.FileName, previousName, out result);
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

        private void TryLoad(out bool result)
        {
            var pdfTryLoader = new PdfTryLoader();
            pdfTryLoader.AutoEvent.Reset();

            Thread tryOpenPdfThread = new Thread(() => { pdfTryLoader.TryLoadPdf(PdfFileName); });
            tryOpenPdfThread.Start();

            pdfTryLoader.AutoEvent.WaitOne(ArgumentGetter.Instance.IntegerFromArguments["PdfLoadTimeout", 5000]);

            if (pdfTryLoader.TryLoadPdfOk)
            {
                result = true;
                LoadPdf(PdfFileName, true, ref result);
            }
            else
            {
                result = false;
#if NET5_0_OR_GREATER
                tryOpenPdfThread.Interrupt();
                tryOpenPdfThread.Join();
#else
                tryOpenPdfThread.Abort();
#endif
            }
        }

        /// <summary>
        /// Loads the PDF.
        /// </summary>
        /// <param name="pdfFileName">Name of the PDF file.</param>
        /// <param name="render">if set to <c>true</c> [render].</param>
        /// <param name="result">if set to <c>true</c> [result].</param>
        /// <remarks>With <see cref="PromptToSaveOnLoad" /> set, the user is asked about unsaved form changes first;
        /// if the user cancels, nothing is loaded and <paramref name="result" /> is <c>false</c>.</remarks>
        public void LoadPdf(string pdfFileName, bool render, ref bool result)
        {
            if (!ConfirmLoad())
            {
                result = false;
                return;
            }

            var pdfTryLoader = new PdfTryLoader();
            pdfTryLoader.AutoEvent.Reset();

            Thread tryOpenPdfThread = new Thread(() =>
            {
                pdfTryLoader.TryLoadPdf(pdfFileName);
            });
            tryOpenPdfThread.SetApartmentState(ApartmentState.STA);
            tryOpenPdfThread.Start();

            pdfTryLoader.AutoEvent.WaitOne(_millisecondsTimeout);

            if (!pdfTryLoader.TryLoadPdfOk)
            {
#if NET5_0_OR_GREATER
                tryOpenPdfThread.Interrupt();
                tryOpenPdfThread.Join();
#else
                tryOpenPdfThread.Abort();
#endif
                result = false;
                return;
            }

            result = true;

            PdfFullPath = pdfFileName;
            _formFileName = Path.GetFullPath(pdfFileName);
            if (PdfFileName != pdfFileName)
            {
                PdfFileName = Path.GetFileName(pdfFileName);
            }
            PdfInitialDirectory = Path.GetDirectoryName(pdfFileName);
            if (PdfDocument != null)
            {
                UnwatchForm();
                PdfDocument?.Dispose();
                PdfDocument = null;
            }

            PdfDocument = new PdfWrapperCreator().GetPdfWrapper();
            PdfDocument.RenderNotifyFinished += PdfDocument_RenderNotifyFinished;
            PdfDocument.PdfLoadCompeted += PdfDocument_PDFLoadCompeted;
            PdfDocument.PdfLoadBegin += PdfDocument_PDFLoadBegin;
            PdfDocument.PdfLoadCompeted += PdfDocument_PdfLoadCompeted;
            WatchForm();
            var ts = Environment.TickCount;
            try
            {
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
            }
            finally
            {
                // The old document is gone even when the new one did not load: the Save button and the title follow.
                UpdateFormSaveState();
            }

            SaveToText.Enabled = true;
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool PrintVisible
        {
            get => tsbPrint.Visible;
            set => tsbPrint.Visible = value;
        }

        /// <summary>
        /// Gets or sets the full name of the Pdf file.
        /// </summary>
        /// <value>The full name of the Pdf file.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string PdfFullPath
        {
            get => _pdfFullPath;
            set
            {
                _pdfFullPath = value;
                toolStripButtonSaveImages.Enabled = !string.IsNullOrEmpty(value);
            }
        }

        /// <summary>
        /// Occurs when PDF load is competed.
        /// </summary>
        public event EventHandler PdfLoadCompeted;

        /// <summary>
        /// Handles the PdfLoadCompeted event of the PdfDocument control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void PdfDocument_PdfLoadCompeted(object sender, EventArgs e)
        {
            PdfLoadCompeted?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Gets or sets the name of the PDF file.
        /// </summary>
        /// <value>The name of the PDF file.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string PdfFileName
        {
            get
            {
                if (_openFileDialog == null)
                {
                    _openFileDialog = new System.Windows.Forms.OpenFileDialog();
                }
                return _openFileDialog.FileName;
            }
            set
            {
                if (_openFileDialog == null)
                {
                    _openFileDialog = new System.Windows.Forms.OpenFileDialog();
                }
                _openFileDialog.FileName = value;
            }
        }

        /// <summary>
        /// Gets or sets the PDF initial directory.
        /// </summary>
        /// <value>The PDF initial directory.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string PdfInitialDirectory { get; set; }

        /// <summary>
        /// Handles the Click event of the tsbPrev control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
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

        /// <summary>
        /// Handles the Click event of the tsbPrintAs control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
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
                            PdfDocument.ExportJpgProgress += PdfDocument_ExportJpgProgress;
                            PdfDocument.ExportJpgFinished += PdfDocument_ExportJpgFinished;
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
                            //PdfDocument.ExportEPS(saveFileDialog1.FileName, 1, PdfDocument.PageCount);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                PdfDocument.ExportJpgProgress -= PdfDocument_ExportJpgProgress;
                PdfDocument.ExportJpgFinished -= PdfDocument_ExportJpgFinished;
                MessageBox.Show(ex.ToString());
            }
        }

        /// <summary>
        /// Handles the Click event of the tsbVectorAntialias control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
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

        /// <summary>
        /// Handles the Click event of the tsbZoomIn control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void tsbZoomIn_Click(object sender, EventArgs e)
        {
            try
            {
                using (var sb = new StatusBusy(this, UIStrings.StatusLoadingPage))
                {
                    if (PdfDocument != null)
                    {
                        PdfDocument.ZoomIn();
                        PdfDocument.RenderFinished -= PdfDocument_RenderFinished;
                        PdfDocument.RenderFinished += PdfDocument_RenderFinished;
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

        /// <summary>
        /// Handles the Click event of the tsbZoomOut control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void tsbZoomOut_Click(object sender, EventArgs e)
        {
            try
            {
                using (var sb = new StatusBusy(this, UIStrings.StatusLoadingPage))
                {
                    if (PdfDocument != null)
                    {
                        PdfDocument.ZoomOut();
                        PdfDocument.RenderFinished -= PdfDocument_RenderFinished;
                        PdfDocument.RenderFinished += PdfDocument_RenderFinished;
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

        /// <summary>
        /// Handles the Click event of the tsImagesSave control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void tsImagesSave_Click(object sender, EventArgs e)
        {
        }

        /// <summary>
        /// Handles the Click event of the tsImagesUpdate control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void tsImagesUpdate_Click(object sender, EventArgs e)
        {
            if (!PdfOK())
            {
                return;
            }

            if (PdfDocument != null /*&& !PdfDocument.IsBusy*/
            )
            {
                pdfImagesThumbView1.LoadImageList(PdfDocument, PdfDocument.CurrentPage);
            }

            /*else if (PdfDocument != null && PdfDocument.IsBusy)
            {
                MessageBox.Show("The document is busy in a background thread, try again in a moment", "PDFLibNet", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }*/
        }

        /// <summary>
        /// Handles the KeyDown event of the txtPage control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="KeyEventArgs"/> instance containing the event data.</param>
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

        /// <summary>
        /// Updates the parameters UI.
        /// </summary>
        private void UpdateParamsUI()
        {
            UpdateParamsUI(true);
        }

        /// <summary>
        /// Updates the parameters UI.
        /// </summary>
        /// <param name="enabled">if set to <c>true</c> [enabled].</param>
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
        /// <param name="page">The page.</param>
        /// <returns>System.String.</returns>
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

        /// <summary>
        /// Convert a PDF document to text for each page.
        /// </summary>
        /// <returns>System.String[].</returns>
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
        /// <value>The page text.</value>
        public string PageText
        {
            get => txtTextView.Text;
            private set => txtTextView.Text = value;
        }

        /// <summary>
        /// Gets the tab pages.
        /// </summary>
        /// <value>
        /// The tab pages.
        /// </value>
        public TabControl.TabPageCollection TabPages
        {
            get
            {
                return tabView.TabPages;
            }
        }

        /// <summary>
        /// Class loadPagesParam.
        /// </summary>
        private class loadPagesParam
        {
            /// <summary>
            /// The list view
            /// </summary>
            public ListView listView;
            /// <summary>
            /// The PDF document
            /// </summary>
            public IPdfWrapper pdfDoc;

            /// <summary>
            /// Initializes a new instance of the <see cref="loadPagesParam"/> class.
            /// </summary>
            /// <param name="pdf">The PDF.</param>
            /// <param name="lv">The lv.</param>
            public loadPagesParam(IPdfWrapper pdf, ListView lv)
            {
                pdfDoc = pdf;
                listView = lv;
            }
        }

        #region Mouse Scrolling/Navigation Private Fields

        /// <summary>
        /// The empty rectangle
        /// </summary>
        private Rectangle _emptyRectangle = new Rectangle(-1, -1, 0, 0);
        /// <summary>
        /// The cursor status
        /// </summary>
        private readonly CursorStatus _cursorStatus = CursorStatus.Move;
        /// <summary>
        /// The point start
        /// </summary>
        private Point _pointStart = Point.Empty;
        /// <summary>
        /// The point current
        /// </summary>
        private Point _pointCurrent = Point.Empty;

        /// <summary>
        /// The b mouse captured start
        /// </summary>
        private Point _bMouseCapturedStart = Point.Empty;
        /// <summary>
        /// The b mouse captured
        /// </summary>
        private bool _bMouseCaptured;

        #endregion

        #region Mouse Scrolling

        /// <summary>
        /// Gets the cursor status.
        /// </summary>
        /// <param name="e">The <see cref="MouseEventArgs"/> instance containing the event data.</param>
        /// <returns>CursorStatus.</returns>
        private CursorStatus GetCursorStatus(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Middle)
            {
                return CursorStatus.Move;
            }

            return _cursorStatus;
        }

        /// <summary>
        /// Gets a value indicating whether this instance is active.
        /// </summary>
        /// <value><c>true</c> if this instance is active; otherwise, <c>false</c>.</value>
        private bool IsActive => GetForegroundWindow() == Handle.ToInt32();

        /// <summary>
        /// Mouses the in page.
        /// </summary>
        /// <param name="p">The p.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        private bool MouseInPage(Point p)
        {
            if (IsActive)
            {
                return pageViewControl1.MouseInPage(p);
            }

            return false;
        }

        /// <summary>
        /// Handles the MouseMove event of the HookManager control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="MouseEventArgs"/> instance containing the event data.</param>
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
                        else if (UpdateFormCursor(pos))
                        {
                            // Over a form field: the cursor is set.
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

        /// <summary>
        /// Searches the link.
        /// </summary>
        /// <param name="location">The location.</param>
        /// <returns>IPageLink.</returns>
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

        /// <summary>
        /// Handles the MouseUp event of the HookManager control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="MouseEventArgs"/> instance containing the event data.</param>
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

        /// <summary>
        /// Handles the MouseDown event of the HookManager control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="MouseEventArgs"/> instance containing the event data.</param>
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
                        case PdfViewerLibrary.Enums.LinkActionKind.ActionGoTo:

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
                        case PdfViewerLibrary.Enums.LinkActionKind.ActionUri:
                            var uri = PageLinkUriHelper.GetInstance(link.Action.Item);
                            if (MessageBox.Show("Ejecutar aplicaci�n externa?" + Environment.NewLine + uri.Url, Text,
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

        /// <summary>
        /// Fills the tree.
        /// </summary>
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

        /// <summary>
        /// Handles the NodeMouseClick event of the tvwOutline control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="TreeNodeMouseClickEventArgs"/> instance containing the event data.</param>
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
                        case Enums.LinkActionKind.ActionGoTo:
                        case Enums.LinkActionKind.ActionGoToR:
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
                        case Enums.LinkActionKind.ActionLaunch:
                            break;
                        case Enums.LinkActionKind.ActionMovie:
                            break;
                        case Enums.LinkActionKind.ActionUri:
                            break;
                    }

                    PdfDocument.RenderPage(pageViewControl1.Handle);
                    Render(null, null);
                    tabView.SelectedIndex = 0;
                }
            }
        }

        /// <summary>
        /// Handles the BeforeExpand event of the tvwOutline control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="TreeViewCancelEventArgs"/> instance containing the event data.</param>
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

        /// <summary>
        /// Searches the call back.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The e.</param>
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
                        e.WholeDoc,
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

        /// <summary>
        /// Focuses the search result.
        /// </summary>
        /// <param name="res">The resource.</param>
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

        /// <summary>
        /// Handles the Click event of the tsbSearch control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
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

        /// <summary>
        /// The empty point
        /// </summary>
        private readonly Point EmptyPoint = new Point(-1, -1);
        /// <summary>
        /// The last point
        /// </summary>
        private Point _lastPoint = new Point(-1, -1);
        /// <summary>
        /// The text
        /// </summary>
        private string _text;
        /// <summary>
        /// The open file dialog
        /// </summary>
        private System.Windows.Forms.OpenFileDialog _openFileDialog;
        /// <summary>
        /// The page separator
        /// </summary>
        private string _pageSeparator = ((char)0x0b).ToString();
        /// <summary>
        /// The milliseconds timeout
        /// </summary>
        private int _millisecondsTimeout = ArgumentGetter.Instance.IntegerFromArguments["MillisecondsTimeout", 10000];

        private string _pdfFullPath;

        /// <summary>
        /// Draws the rubber frame.
        /// </summary>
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

        /// <summary>
        /// Releases the rubber frame.
        /// </summary>
        private void ReleaseRubberFrame()
        {
            if (!_lastPoint.Equals(EmptyPoint))
            {
                DrawRubberFrame(_pointStart, _lastPoint);
            }

            _lastPoint = EmptyPoint;
        }

        /// <summary>
        /// Draws the rubber frame.
        /// </summary>
        /// <param name="p1">The p1.</param>
        /// <param name="p2">The p2.</param>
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

        /// <summary>
        /// Saves to text click.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void SaveToTextClick(object sender, EventArgs e)
        {
            SavePdfAsTextGraphically();
        }

        /// <summary>
        /// Saves the PDF as text graphically.
        /// </summary>
        public void SavePdfAsTextGraphically()
        {
            var saveFileDialog = new System.Windows.Forms.SaveFileDialog();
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
        /// <returns>System.String.</returns>
        public string SavePdfAsText()
        {
            string fileName = null;
            return SavePdfAsText(ref fileName);
        }

        /// <summary>
        /// Saves the PDF as text.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <returns>System.String.</returns>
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

        /// <summary>
        /// Gets or sets the coordinates of the upper-left corner of the control relative to the upper-left corner of its container.
        /// </summary>
        /// <value>The location.</value>
        [Browsable(false), EditorBrowsable(EditorBrowsableState.Never)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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

        /// <summary>
        /// Gets or sets the name of the control.
        /// </summary>
        /// <value>The name.</value>
        [Browsable(false), EditorBrowsable(EditorBrowsableState.Never)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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
        /// <value>The page separator.</value>
        [Browsable(false), EditorBrowsable(EditorBrowsableState.Never)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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

        /// <summary>
        /// Initializes the save file.
        /// </summary>
        /// <param name="initialDirectory">The initial directory.</param>
        /// <param name="name">The name.</param>
        private void InitializeSaveFile(out string initialDirectory, out string name)
        {
            var formattableString = string.IsNullOrEmpty(PdfFileName)
                ? $"{PdfDocument?.Title}.txt"
                : Path.ChangeExtension(PdfFileName, ".txt");
            initialDirectory = SaveTextInitialDirectory;
            name = Path.GetFileName(formattableString);
        }

        /// <summary>
        /// Gets or sets the save text initial directory.
        /// </summary>
        /// <value>The save text initial directory.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string SaveTextInitialDirectory { get; set; }

        private void toolStripButtonSaveImages_Click(object sender, EventArgs e)
        {
            folderBrowserDialog.SelectedPath = Path.GetDirectoryName(PdfFullPath);
            if (folderBrowserDialog.ShowDialog() == DialogResult.OK)
            {
                Clipboard.SetText(string.Join("\n", PdfToImageHelper.Instance.ConvertPdfToFiles(PdfFullPath, folderBrowserDialog.SelectedPath)));
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string FileName { get; set; }

        public void ClosePdf()
        {
            _formFileName = null;
            if (this.PdfDocument != null)
            {
                this.UnwatchForm();
                this.PdfDocument.Dispose();
                this.PdfDocument = null;
                if (this.PdfClosed != null)
                {
                    this.PdfClosed(this, new FileNameEventArgs(this.FileName));
                }
            }
            this.pageViewControl1.Invalidate();
            this.FileName = null;
            UpdateFormSaveState();
        }

        private void PreparePdfLoad()
        {
            this.PdfDocument = new PdfWrapperCreator().GetPdfWrapper();
            this.PdfDocument.RenderNotifyFinished += this.PdfDocument_RenderNotifyFinished;
            this.PdfDocument.PdfLoadCompeted += this.PdfDocument_PDFLoadCompeted;
            this.PdfDocument.PdfLoadBegin += this.PdfDocument_PDFLoadBegin;
            this.WatchForm();
            int tickCount = Environment.TickCount;
        }

        /// <summary>Opens a file. With <see cref="PromptToSaveOnLoad" /> set, the user is asked about unsaved form changes
        /// first; if the user cancels, nothing happens.</summary>
        /// <param name="fileName">The file name.</param>
        public void OpenPdf(string fileName)
        {
            if (!ConfirmLoad())
            {
                return;
            }

            this.ClosePdf();
            this.PreparePdfLoad();
            _formFileName = Path.GetFullPath(fileName);
            try
            {
                using (StatusBusy statusBusy = new StatusBusy(this, UIStrings.PdfViewerControl_OpenPdf_Loading_File))
                {
                    if (this.LoadFile(fileName, this.PdfDocument))
                    {
                        this.PostLoad();
                    }
                }
            }
            finally
            {
                UpdateFormSaveState();
            }
            if (this.PdfOpened != null)
            {
                this.PdfOpened(this, new FileNameEventArgs(fileName));
            }
        }

        /// <summary>Opens a stream. With <see cref="PromptToSaveOnLoad" /> set, the user is asked about unsaved form changes
        /// first; if the user cancels, nothing happens.</summary>
        /// <param name="fileStream">The stream.</param>
        /// <param name="fileName">The name reported in <see cref="PdfOpened" />.</param>
        public void OpenPdf(Stream fileStream, string fileName)
        {
            if (!ConfirmLoad())
            {
                return;
            }

            this.ClosePdf();
            this.PreparePdfLoad();
            try
            {
                using (StatusBusy statusBusy = new StatusBusy(this, UIStrings.PdfViewerControl_OpenPdf_Loading_File))
                {
                    if (this.LoadFile(fileStream, this.PdfDocument))
                    {
                        this.PostLoad();
                    }
                }
            }
            finally
            {
                UpdateFormSaveState();
            }
            if (this.PdfOpened != null)
            {
                this.PdfOpened(this, new FileNameEventArgs(fileName));
            }
        }

        private void PostLoad()
        {
            this.Text = string.Format("{1} - {0}", this.PdfDocument.Author, this.PdfDocument.Title);
            this.FillTree();
            this.PdfDocument.CurrentPage = 1;
            this.UpdateText(1);
            this.PdfDocument.FitToWidth(this.pageViewControl1.Handle);
            this.PdfDocument.RenderPage(this.pageViewControl1.Handle);
            this.Render(this,EventArgs.Empty);
            var item = this.PdfDocument.Pages[1];
            this.listView2.TileSize = new Size(134, (int)(128 * item.Height / item.Width) + 10);
            this.listView2.BeginUpdate();
            this.listView2.Clear();
            for (int i = 0; i < this.PdfDocument.PageCount; i++)
            {
                int num = i + 1;
                this.listView2.Items.Add(num.ToString());
            }
            this.listView2.EndUpdate();
        }

        /// <summary>
        /// Raises the <see cref="E:PdfOpened" /> event.
        /// </summary>
        /// <param name="e">The <see cref="FileNameEventArgs"/> instance containing the event data.</param>
        protected virtual void OnPdfOpened(FileNameEventArgs e)
        {
            PdfOpened?.Invoke(this, e);
        }

        /// <summary>
        /// Raises the <see cref="E:PdfClosed" /> event.
        /// </summary>
        /// <param name="e">The <see cref="FileNameEventArgs"/> instance containing the event data.</param>
        protected virtual void OnPdfClosed(FileNameEventArgs e)
        {
            PdfClosed?.Invoke(this, e);
        }
    }
}