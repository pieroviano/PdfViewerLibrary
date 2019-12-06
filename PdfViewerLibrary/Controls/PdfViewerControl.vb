Imports System
Imports System.Configuration
Imports System.Diagnostics
Imports System.Drawing
Imports System.IO
Imports System.Reflection
Imports System.Runtime.InteropServices
Imports System.Security
Imports System.Threading
Imports System.Windows.Forms
Imports CoreLibrary.Logging
Imports CoreLibrary.StringManipulation
Imports Microsoft.Win32
Imports PdfViewerLibrary.Forms
Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Model
Imports PdfViewerLibrary.Model.Enums
Imports PdfViewerLibrary.Model.EventArgs
Imports PdfViewerLibrary.Resources
Imports PdfViewerLibrary.UserActivityMonitor
Imports PdfViewerLibrary.Utility

Namespace PdfViewerLibrary.Controls
    ''' <summary>
    '''     PdfViewer class
    ''' </summary>
    ''' <seealso cref="System.Windows.Forms.Form" />
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IPdfViewer" />
    Partial Public Class PdfViewerControl
        Inherits UserControl
        Implements IPdfViewerControl

        Private Event IPdfViewerControl_Load As System.EventHandler Implements IPdfViewerControl.Load

        Private Property IPdfViewerControl_Height As Int32 Implements IPdfViewerControl.Height
            Get
                Return MyBase.Height
            End Get
            Set
                MyBase.Height = value
            End Set
        End Property

        Private Property IPdfViewerControl_Width As Int32 Implements IPdfViewerControl.Width
            Get
                Return MyBase.Width
            End Get
            Set
                MyBase.Width = value
            End Set
        End Property

        Private Shared ReadOnly autoEvent As New AutoResetEvent(False)
        Private Shared tryLoadPdfOK As Boolean

        ''' <summary>
        '''     The instance
        ''' </summary>
        Public Shared Instance As PdfViewerControl

        ''' <summary>
        '''     Gets or sets the hinstance.
        ''' </summary>
        ''' <value>
        '''     The hinstance.
        ''' </value>
        Public Property Hinstance As IntPtr Implements IPdfViewerControl.Hinstance
            Get
                Return HookManager.Hinstance
            End Get
            Set
                HookManager.Hinstance = value
            End Set
        End Property

        Private _fs As FileStream

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PdfViewer" /> class.
        ''' </summary>
        Public Sub New()
            InitializeComponent()

            'Update path to xpdfrc
            If ConfigurationManager.AppSettings.Get("xpdfrc") = "xpdfrc" Then
                ' Open App.Config of executable
                Dim config = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None)
                ' Add an Application Setting.
                config.AppSettings.Settings.Remove("xpdfrc")
                config.AppSettings.Settings.Add("xpdfrc", AppDomain.CurrentDomain.BaseDirectory & "xpdfrc")
                ' Save the configuration file.
                config.Save(ConfigurationSaveMode.Modified)
                ' Force a reload of a changed section.
                ConfigurationManager.RefreshSection("appSettings")
            End If

            pageViewControl1.PageSize = New Size(pageViewControl1.Width,
                                                 CInt(Math.Truncate(pageViewControl1.Width*11/8.5)))
            pageViewControl1.Visible = True
            Instance = Me

            StatusLabel.Text = UIStrings.StatusReady
        End Sub

        ''' <summary>
        '''     Raises the <see cref="E:System.Windows.Forms.UserControl.Load" /> event.
        ''' </summary>
        ''' <param name="e">An <see cref="T:System.EventArgs" /> that contains the event data.</param>
        Protected Overrides Sub OnLoad(e As EventArgs)
            MyBase.OnLoad(e)
            If ParentForm IsNot Nothing Then
                AddHandler ParentForm.FormClosed, AddressOf frmPDFViewer_FormClosed
            End If

            tsbAntialias.Visible = False
            tsbVectorAntialias.Visible = False
        End Sub

        ''' <summary>
        '''     Gets the PDF document.
        ''' </summary>
        ''' <value>
        '''     The PDF document.
        ''' </value>
        Private privatePdfDocument As IPdfWrapper

        Public Property PdfDocument As IPdfWrapper Implements IPdfViewerControl.PdfDocument
            Get
                Return privatePdfDocument
            End Get
            Private Set
                privatePdfDocument = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the current tab.
        ''' </summary>
        ''' <value>
        '''     The current tab.
        ''' </value>
        Public Property CurrentTab As Integer Implements IPdfViewerControl.CurrentTab
            Get
                Return tabView.SelectedIndex
            End Get
            Set
                tabView.SelectedIndex = value
            End Set
        End Property

        Public Sub Close() Implements IPdfViewerControl.Close
            ParentForm.Close()
        End Sub

        ''' <summary>
        '''     Loads the stream.
        ''' </summary>
        ''' <param name="fileStream">The file stream.</param>
        ''' <returns></returns>
        Public Function LoadStream(fileStream As Stream) As Boolean Implements IPdfViewerControl.LoadStream
            If PdfDocument IsNot Nothing Then
                PdfDocument?.Dispose()
                PdfDocument = Nothing
            End If

            'if (_pdfDoc == null)
            '{
            PdfDocument = (New PdfWrapperCreator()).GetPdfWrapper()
            AddHandler PdfDocument.RenderNotifyFinished, AddressOf _pdfDoc_RenderNotifyFinished
            AddHandler PdfDocument.PdfLoadCompeted, AddressOf _pdfDoc_PDFLoadCompeted
            AddHandler PdfDocument.PdfLoadBegin, AddressOf _pdfDoc_PDFLoadBegin

            Try
                If _fs IsNot Nothing Then
                    _fs.Close()
                    _fs = Nothing
                End If

                'fs = new System.IO.FileStream(filename, System.IO.FileMode.Open);                
                'return pdfDoc.LoadPDF(fs);                
                Dim bRet = PdfDocument.LoadPdf(fileStream)
                Return bRet
            Catch ex As SecurityException
                Dim frm = New Password()
                If frm.ShowDialog() = DialogResult.OK Then
                    If Not frm.UserPassword.Equals(String.Empty) Then
                        PdfDocument.UserPassword = frm.UserPassword
                    End If

                    If Not frm.OwnerPassword.Equals(String.Empty) Then
                        PdfDocument.OwnerPassword = frm.OwnerPassword
                    End If

                    Dim bRet = PdfDocument.LoadPdf(fileStream)
                    Return bRet
                End If

                Throw ex
            End Try
        End Function

        ''' <summary>
        '''     Shows the stream.
        ''' </summary>
        ''' <param name="fileStream">The file stream.</param>
        ''' <returns></returns>
        Public Function ShowStream(fileStream As Stream) As Boolean Implements IPdfViewerControl.ShowStream
            If LoadStream(fileStream) Then
                Text = String.Format(UIStrings.StatusFormCaption, PdfDocument.Author, PdfDocument.Title)
                FillTree()
                PdfDocument.CurrentPage = 1
                UpdateText(PdfDocument.CurrentPage)

                PdfDocument.FitToWidth(pageViewControl1.Handle)
                PdfDocument.RenderPage(pageViewControl1.Handle)

                Render(Nothing, Nothing)

                Dim pg = PdfDocument.Pages(1)
                listView2.TileSize = New Size(134, CInt(128*pg.Height\pg.Width) + 10)
                listView2.BeginUpdate()
                listView2.Clear()
                For i = 0 To PdfDocument.PageCount - 1
                    listView2.Items.Add((i + 1).ToString())
                Next i

                listView2.EndUpdate()
                Return True
            End If

            Return False
        End Function

        ''' <summary>
        '''     Gets or sets the text associated with this control.
        ''' </summary>
        Public Overrides Property Text As String Implements IPdfViewerControl.Text
            Get
                Return MyBase.Text
            End Get
            Set
                If _text Is Nothing Then
                    _text = value
                End If

                MyBase.Text = value
            End Set
        End Property

        ''' <summary>
        '''     Saves as text.
        ''' </summary>
        ''' <param name="fileName">Name of the file.</param>
        Public Sub SaveAsText(fileName As String)
            If fileName Is Nothing Then
                Dim directory As String
                InitializeSaveFile(directory, fileName)
                fileName = Path.Combine(directory, fileName)
                If Not Directory.Exists(directory) Then
                    Directory.CreateDirectory(directory)
                End If
            End If
            PdfDocument?.ExportText(fileName, 1, PdfDocument.PageCount, True, True)
        End Sub

        Private Sub _pdfDoc_ExportJpgFinished(sender As Object, e As EventArgs)
            RemoveHandler PdfDocument.ExportJpgProgress, AddressOf _pdfDoc_ExportJpgProgress
            RemoveHandler PdfDocument.ExportJpgFinished, AddressOf _pdfDoc_ExportJpgFinished
            StatusLabel.Text = UIStrings.StatusReady
        End Sub

        Private Sub _pdfDoc_ExportJpgProgress(sender As Object, e As ExportJpgProgressArgs)
            StatusLabel.Text = String.Format(UIStrings.StatusExportingPage, e.CurrentPage, e.PageCount)
            e.ReturnValue = True
        End Sub

        Private Sub _pdfDoc_PDFLoadBegin(sender As Object, e As EventArgs)
            UpdateParamsUI(False)

            RemoveHandler tvwOutline.BeforeExpand, AddressOf tvwOutline_BeforeExpand
            RemoveHandler tvwOutline.NodeMouseClick, AddressOf tvwOutline_NodeMouseClick
            RemoveHandler Resize, AddressOf frmPDFViewer_Resize
            RemoveHandler ParentForm.FormClosing, AddressOf frmPDFViewer_FormClosing

            RemoveHandler HookManager.MouseDown, AddressOf HookManager_MouseDown
            RemoveHandler HookManager.MouseUp, AddressOf HookManager_MouseUp
            RemoveHandler HookManager.MouseMove, AddressOf HookManager_MouseMove
        End Sub

        Public Property EntryAssembly As System.Reflection.Assembly Implements IPdfViewerControl.EntryAssembly
            Get
                Return HookManager.EntryAssembly
            End Get
            Set
                HookManager.EntryAssembly = value
            End Set
        End Property

        Private Sub _pdfDoc_PDFLoadCompeted(sender As Object, e As EventArgs)
            AddHandler tvwOutline.BeforeExpand, AddressOf tvwOutline_BeforeExpand
            AddHandler tvwOutline.NodeMouseClick, AddressOf tvwOutline_NodeMouseClick
            AddHandler Resize, AddressOf frmPDFViewer_Resize
            AddHandler ParentForm.FormClosing, AddressOf frmPDFViewer_FormClosing

            AddHandler HookManager.MouseDown, AddressOf HookManager_MouseDown
            AddHandler HookManager.MouseUp, AddressOf HookManager_MouseUp
            AddHandler HookManager.MouseMove, AddressOf HookManager_MouseMove

            UpdateParamsUI()
        End Sub

        Private Sub _pdfDoc_RenderFinished(sender As Object, e As EventArgs)
            Try
                Invoke(New EventHandler(AddressOf Render))
            Catch e1 As Exception
            End Try
        End Sub

        Private Sub _pdfDoc_RenderNotifyFinished(sender As Object, e As RenderNotifyFinishedArgs)
            Invoke(New EventHandler(Of RenderNotifyFinishedArgs)(AddressOf RenderNotifyFinished), Me, e)
        End Sub

        Private Sub doubleBufferControl1_NextPage(sender As Object, e As ReturnValueArgs(Of Boolean)) _
            Handles pageViewControl1.NextPage
            'try
            If True Then
                Using sb = New StatusBusy(UIStrings.StatusLoadingPage)
                    If PdfDocument.CurrentPage < PdfDocument.PageCount Then
                        UpdateText(PdfDocument.CurrentPage)
                        PdfDocument.NextPage()
                        PdfDocument.RenderPage(pageViewControl1.Handle)
                        Render(Nothing, Nothing)
                        e.ReturnValue = True
                    End If
                End Using
            End If
'              catch (Exception ex)
'              {
'                  MessageBox.Show(ex.ToString());
'              }
            e.ReturnValue = False
        End Sub

        Private Sub doubleBufferControl1_PaintControl(sender As Object, e As PaintArgs) _
            Handles pageViewControl1.PaintControl
            If PdfDocument IsNot Nothing Then
                Dim sF = New Size(e.View.Right, e.View.Bottom)
                Dim r = New Rectangle(e.Location, sF)
                PdfDocument.ClientBounds = r
                PdfDocument.CurrentX = e.View.X
                PdfDocument.CurrentY = e.View.Y
                PdfDocument.DrawPageHdc(e.G.GetHdc())
                e.G.ReleaseHdc()

'                
'                Size sF = new Size(view.Right, view.Bottom);
'                Rectangle r = new Rectangle(location, sF);
'
'                _pdfDoc.SliceBox = new Rectangle(Convert.ToInt32(view.X * _pdfDoc.Zoom / 72), Convert.ToInt32(view.Y * _pdfDoc.Zoom / 72), view.Width, view.Height);
'                _pdfDoc.RenderPage(pageViewControl1.Handle, true);
'
'                _pdfDoc.ClientBounds = r;
'                _pdfDoc.CurrentX = 0;
'                _pdfDoc.CurrentY = 0;
'
'                _pdfDoc.DrawPageHDC(g.GetHdc());
'                g.ReleaseHdc();
'                
'                if (_pdfDoc.RenderDPI >= g.DpiX)
'                {
'                    foreach (PageLink pl in _pdfDoc.GetLinks(_pdfDoc.CurrentPage))
'                    {
'                        //Convert coordinates
'                        Point p1 = Point.Ceiling(_pdfDoc.PointUserToDev(new PointF(pl.Bounds.Left, pl.Bounds.Top)));
'                        Point p2 = Point.Ceiling(_pdfDoc.PointUserToDev(new PointF(pl.Bounds.Right, pl.Bounds.Bottom)));
'                        Rectangle linkLoc = new Rectangle(p1.X, p1.Y, p2.X - p1.X, p1.Y - p2.Y);
'                        //Translate
'                        linkLoc.Offset(-view.X, -view.Y);
'                        linkLoc.Offset(r.X, r.Y);
'                        linkLoc.Offset(0, p2.Y - p1.Y);
'                        //Draw Rectangle
'                        g.DrawRectangle(Pens.Blue, linkLoc);
'                    }
'                }
'                
            End If
        End Sub

        Private Sub doubleBufferControl1_PreviousPage(sender As Object,
                                                      e As PdfViewerLibrary.Model.EventArgs.ReturnValueArgs(Of Boolean)) _
            Handles pageViewControl1.PreviousPage
            ' try
            If True Then
                Using sb = New StatusBusy(UIStrings.StatusLoadingPage)
                    If PdfDocument.CurrentPage > 1 Then
                        PdfDocument.PreviousPage()
                        UpdateText(PdfDocument.CurrentPage)
                        PdfDocument.RenderPage(pageViewControl1.Handle)
                        Render(Nothing, Nothing)
                        e.ReturnValue = True
                    End If
                End Using
            End If
'             catch (Exception ex)
'             {
'                 MessageBox.Show(ex.ToString());
'             }
            e.ReturnValue = False
        End Sub

        Private Sub FitHeight()
            If PdfDocument IsNot Nothing AndAlso PdfDocument.CurrentPage > 0 Then
                Using p = New PictureBox()
                    p.Width = pageViewControl1.ClientSize.Height
                    PdfDocument.FitToHeight(p.Handle)
                End Using

                RemoveHandler PdfDocument.RenderFinished, AddressOf _pdfDoc_RenderFinished
                AddHandler PdfDocument.RenderFinished, AddressOf _pdfDoc_RenderFinished
                PdfDocument.RenderPageThread(pageViewControl1.Handle, False)
            End If
        End Sub

        Private Sub FitWidth()
            If PdfDocument IsNot Nothing AndAlso PdfDocument.CurrentPage > 0 Then
                Using p = New PictureBox()
                    p.Width = pageViewControl1.ClientSize.Width
                    PdfDocument.FitToWidth(p.Handle)
                End Using

                RemoveHandler PdfDocument.RenderFinished, AddressOf _pdfDoc_RenderFinished
                AddHandler PdfDocument.RenderFinished, AddressOf _pdfDoc_RenderFinished

                PdfDocument.RenderPageThread(pageViewControl1.Handle, True)
            End If
        End Sub

        Private Sub frmPDFViewer_FormClosed(sender As Object, e As FormClosedEventArgs)
            If PdfDocument IsNot Nothing Then
                PdfDocument?.Dispose()
                PdfDocument = Nothing
            End If

            GC.Collect()
        End Sub

        Private Sub frmPDFViewer_FormClosing(sender As Object, e As FormClosingEventArgs)
            Try
                RemoveHandler HookManager.MouseDown, AddressOf HookManager_MouseDown
                RemoveHandler HookManager.MouseUp, AddressOf HookManager_MouseUp
                RemoveHandler HookManager.MouseMove, AddressOf HookManager_MouseMove
            Catch exception As Exception
                LoggerFactory.Instance.GetLogger().Error(exception.Message)
            End Try
        End Sub

        Private Sub frmPDFViewer_Resize(sender As Object, e As EventArgs)
            If PdfDocument IsNot Nothing Then
                Using sb = New StatusBusy(UIStrings.StatusResizing)
                    FitWidth()
                    Render(Nothing, Nothing)
                End Using
            End If
        End Sub

        Private Shared Function GetDefaultBrowserPath() As String
            Dim key = "htmlfile\shell\open\command"
            Dim registryKey = Registry.ClassesRoot.OpenSubKey(key, False)
            ' get default browser path
            Return DirectCast(registryKey.GetValue(Nothing, Nothing), String).Split(""""c)(1)
        End Function

        ''' <summary>
        '''     Gets the foreground window.
        ''' </summary>
        ''' <returns></returns>
        <DllImport("user32.dll")>
        Private Shared Function GetForegroundWindow() As Integer
        End Function

        Private Sub listView1_SelectedIndexChanged(sender As Object, e As EventArgs) _
            Handles listView1.SelectedIndexChanged
        End Sub


        Private Sub listView2_DrawItem(sender As Object, e As DrawListViewItemEventArgs) Handles listView2.DrawItem
            If PdfDocument IsNot Nothing Then
'INSTANT VB NOTE: The variable bounds was renamed since Visual Basic does not handle local variables named the same as class members well:
                Dim bounds_Renamed = e.Bounds
                bounds_Renamed.Offset(- 1, - 5)

                Dim shadowRect = New Rectangle(bounds_Renamed.Location, bounds_Renamed.Size)
                Dim pageRect = New Rectangle(bounds_Renamed.Location, bounds_Renamed.Size)

                Dim pgNum = e.ItemIndex + 1
                Dim pg As IPdfPage = Nothing
                If Not PdfDocument.Pages.TryGetValue(pgNum, pg) Then
                    Return
                End If

                RemoveHandler pg.RenderThumbnailFinished, AddressOf pg_RenderThumbnailFinished
                AddHandler pg.RenderThumbnailFinished, AddressOf pg_RenderThumbnailFinished

                shadowRect.Offset(3, 3)
                shadowRect.Inflate(- 6, - 10)
                pageRect.Inflate(- 6, - 10)

                e.Graphics.FillRectangle(Brushes.LightGray, shadowRect)

                Dim bmp = pg.LoadThumbnail(128, CInt(128*pg.Height\pg.Width))
                If bmp IsNot Nothing Then
                    e.Graphics.DrawImageUnscaledAndClipped(bmp, pageRect)
                End If

                e.Graphics.DrawRectangle(Pens.LightGray, pageRect)

                Dim stringFormat = New StringFormat()
                stringFormat.Alignment = StringAlignment.Center
                stringFormat.LineAlignment = StringAlignment.Center

                e.Graphics.DrawString(e.Item.Text, listView2.Font, Brushes.Black,
                                      New RectangleF(e.Bounds.X, e.Bounds.Y + e.Bounds.Height - 10, e.Bounds.Width, 10),
                                      stringFormat)

                e.DrawFocusRectangle()
            End If
        End Sub

        Private Function LoadFile(filename As String, pdfDoc As IPdfWrapper) As Boolean
            Try
                If _fs IsNot Nothing Then
                    _fs.Close()
                    _fs = Nothing
                End If

                'fs = new System.IO.FileStream(filename, System.IO.FileMode.Open);                
                'return pdfDoc.LoadPDF(fs);                
                Dim bRet = pdfDoc.LoadPdf(filename)
                Return bRet
            Catch e1 As SecurityException
                Dim frm = New Password()
                If frm.ShowDialog() = DialogResult.OK Then
                    If Not frm.UserPassword.Equals(String.Empty) Then
                        pdfDoc.UserPassword = frm.UserPassword
                    End If

                    If Not frm.OwnerPassword.Equals(String.Empty) Then
                        pdfDoc.OwnerPassword = frm.OwnerPassword
                    End If

                    Return LoadFile(filename, pdfDoc)
                End If

                MessageBox.Show(UIStrings.ErrorFileEncrypted, Text)
                Return False
            End Try
        End Function

        Private Function PdfOK() As Boolean
            If PdfDocument IsNot Nothing AndAlso PdfDocument.PageCount > 0 Then
                Return True
            End If

            Return False
        End Function

        Private Sub pg_RenderThumbnailFinished(sender As Object, e As RenderNotifyFinishedArgs)
            Invoke(New EventHandler(Of RenderNotifyFinishedArgs)(AddressOf pg_RenderThumbnailFinishedInvoke), Me, e)
        End Sub

        Private Sub pg_RenderThumbnailFinishedInvoke(sender As Object, e As RenderNotifyFinishedArgs)
            If Not e.Success Then
                listView2.Invalidate()
            End If

            listView2.Invalidate(listView2.Items(e.Page - 1).Bounds)
            'PDFPage pg = _pdfDoc.Pages[page];
            'Bitmap bmp = pg.LoadThumbnail(imageList1.ImageSize.Width, (int)(imageList1.ImageSize.Width * pg.Height / pg.Width));
        End Sub

        Private Sub Render(sender As Object, e As EventArgs)
            pageViewControl1.PageSize = New Size(PdfDocument.PageWidth, PdfDocument.PageHeight)
            txtPage.Text = String.Format("{0}/{1}", PdfDocument.CurrentPage, PdfDocument.PageCount)
            pageViewControl1.Refresh()
        End Sub

        Private Sub RenderNotifyFinished(sender As Object, e As RenderNotifyFinishedArgs)
            If tabView.SelectedTab.Equals(tpvText) AndAlso Not PdfDocument.IsBusy Then
                UpdateText(PdfDocument.CurrentPage)
            End If
        End Sub

        Private Sub ScrolltoTop(y As Integer)
            Dim dr = pageViewControl1.ScrollPosition
            If PdfDocument.PageHeight > pageViewControl1.Height Then
                dr.Y = y
            End If

            pageViewControl1.ScrollPosition = dr
        End Sub

        Private Sub tabView_Selected(sender As Object, e As TabControlEventArgs) Handles tabView.Selected
            If PdfOK() Then
                UpdateText(PdfDocument.CurrentPage)
            End If
        End Sub

        Private Sub toolStripButton1_Click(sender As Object, e As EventArgs) Handles tsbPrint.Click
            If Not PdfOK() Then
                Return
            End If

            Try
                Dim fileName = Path.GetTempPath() & Guid.NewGuid() & ".ps"

                If printDialog.ShowDialog() = DialogResult.OK Then
                    Using sb = New StatusBusy(UIStrings.StatusPrinting)
                        If printDialog.PrinterSettings.PrintToFile Then
                            saveFileDialog.Filter = "PostScript File (*.ps)|*.ps"
                            If saveFileDialog.ShowDialog() = DialogResult.OK Then
                                PdfDocument.PrintToFile(saveFileDialog.FileName, 1, PdfDocument.PageCount)
                            End If
                        Else
                            PdfDocument.PrintToFile(fileName, 1, PdfDocument.PageCount)
                            RawPrinterHelper.SendFileToPrinter(printDialog.PrinterSettings.PrinterName, fileName)
                        End If
                    End Using
                End If
            Catch ex As Exception
                MessageBox.Show(ex.Message)
            End Try
        End Sub

        Private Sub toolStripButton3_Click(sender As Object, e As EventArgs)
'            PDFPage pg = _pdfDoc.Pages[_pdfDoc.CurrentPage];
'            Bitmap bmp = pg.GetBitmap(96,false);
'            bmp.Save("C:\\bmp.png", System.Drawing.Imaging.ImageFormat.Png); 
        End Sub

        Private Sub toolStripButton3_Click_1(sender As Object, e As EventArgs) Handles toolStripButton3.Click
            FitWidth()
        End Sub

        Private Sub toolStripButton4_Click(sender As Object, e As EventArgs) Handles toolStripButton4.Click
            If Not PdfOK() Then
                Return
            End If

            Dim page = PdfDocument.Pages(PdfDocument.CurrentPage)
            Dim list = page.WordList
            listView1.Items.Clear()
            listView1.SuspendLayout()

            Dim i = 0
            For Each w In list
                i += 1
                listView1.Items.Add(
                    New ListViewItem(
                        {i.ToString(), w.Word, w.FontName, w.FontSize.ToString(), w.ForeColor.ToString(),
                         w.Bounds.ToString()}))
            Next w

            listView1.ResumeLayout()
        End Sub

        Private Sub toolStripButton5_Click(sender As Object, e As EventArgs) Handles toolStripButton5.Click
            listView2.Items.Clear()
            If PdfDocument IsNot Nothing Then
                PdfDocument?.Dispose()
                PdfDocument = Nothing
            End If

            Close()
        End Sub

        Private Sub tsbAbout_Click(sender As Object, e As EventArgs) Handles tsbAbout.Click
            Dim frm = New About()
            frm.ShowDialog()
        End Sub

        Private Sub tsbAntialias_Click(sender As Object, e As EventArgs) Handles tsbAntialias.Click
            PdfParamHelper.GetInstance().AntiAlias = Not PdfParamHelper.GetInstance().AntiAlias
            tsbAntialias.Checked = PdfParamHelper.GetInstance().AntiAlias
            If Not PdfOK() Then
                Return
            End If

            Using sb = New StatusBusy(UIStrings.StatusLoadingPage)
                If PdfDocument IsNot Nothing Then
                    PdfDocument.RenderPage(pageViewControl1.Handle, True)
                    Render(Nothing, Nothing)
                    pageViewControl1.Invalidate()
                End If
            End Using
        End Sub

        Private Sub tsbNext_Click(sender As Object, e As EventArgs) Handles tsbNext.Click
            If Not PdfOK() Then
                Return
            End If

            Using sb = New StatusBusy(UIStrings.StatusLoadingPage)
                If PdfDocument IsNot Nothing Then
                    PdfDocument.NextPage()
                    UpdateText(PdfDocument.CurrentPage)
                    PdfDocument.RenderPage(pageViewControl1.Handle)
                    Render(Nothing, Nothing)
                End If
            End Using
        End Sub

        Private Sub tsbOpen_Click(sender As Object, e As EventArgs) Handles tsbOpen.Click
            Dim result = False
            LoadPdf(result)
        End Sub

        Public Shared Sub TryLoadPdf(pdfFileName As String, autoEvent As AutoResetEvent)
            Try
                Dim control As New Control()

                Dim pdfDoc As IPdfWrapper = (New PdfWrapperCreator()).GetPdfWrapper()
                pdfDoc.LoadPdf(pdfFileName)
                pdfDoc.RenderPage(control.Handle)
                tryLoadPdfOK = True
                autoEvent.Set()
            Catch ex As Exception
            End Try
        End Sub

        Public Function LoadPdf(ByRef result As Boolean) As String Implements IPdfViewerControl.LoadPdf
            Try
                _openFileDialog = New OpenFileDialog With {
                    .InitialDirectory = PdfInitialDirectory,
                    .Filter = My.Resources.PdfFilter
                    }
                If _openFileDialog.ShowDialog() = DialogResult.OK Then
                    tryLoadPdfOK = False
                    autoEvent.Reset()

                    Dim tryOpenPdfThread As New Thread(Sub() TryLoadPdf(PdfFileName, autoEvent))
                    tryOpenPdfThread.Start()

                    autoEvent.WaitOne(2000)

                    If tryLoadPdfOK Then
                        result = True
                        LoadPdf(PdfFileName, True, result)
                    Else
                        result = False
                        tryOpenPdfThread.Abort()
                    End If
                End If
            Catch ex As IOException
                MessageBox.Show(ex.Message, My.Resources.PdfViewer_tsbOpen_Click_IOException)
            Catch ex As SecurityException
                MessageBox.Show(ex.Message, My.Resources.PdfViewer_tsbOpen_Click_SecurityException)
            Catch ex As InvalidDataException
                MessageBox.Show(ex.Message, My.Resources.PdfViewer_tsbOpen_Click_InvalidDataException)
            End Try

            Return PdfFileName
        End Function

        Public Sub LoadPdf(pdfFileName As String, render As Boolean, ByRef result As Boolean) _
            Implements IPdfViewerControl.LoadPdf
            tryLoadPdfOK = False
            autoEvent.Reset()

            Dim tryOpenPdfThread As New Thread(Sub() TryLoadPdf(pdfFileName, autoEvent))
            tryOpenPdfThread.Start()

            autoEvent.WaitOne(2000)

            If Not tryLoadPdfOK Then
                tryOpenPdfThread.Abort()
                result = False
                Return
            End If

            result = True

            PdfFullPath = pdfFileName
            Me.PdfFileName = Path.GetFileName(pdfFileName)
            PdfInitialDirectory = Path.GetDirectoryName(pdfFileName)
            If PdfDocument IsNot Nothing Then
                PdfDocument?.Dispose()
                PdfDocument = Nothing
            End If

            PdfDocument = (New PdfWrapperCreator()).GetPdfWrapper()
            AddHandler PdfDocument.RenderNotifyFinished, AddressOf _pdfDoc_RenderNotifyFinished
            AddHandler PdfDocument.PdfLoadCompeted, AddressOf _pdfDoc_PDFLoadCompeted
            AddHandler PdfDocument.PdfLoadBegin, AddressOf _pdfDoc_PDFLoadBegin
            AddHandler PdfDocument.PdfLoadCompeted, AddressOf PdfDocument_PdfLoadCompeted
            Dim ts = Environment.TickCount
            Using sb = New StatusBusy(UIStrings.StatusLoadingFile)
                If LoadFile(pdfFileName, PdfDocument) AndAlso render Then
                    Text =
                        String.Format(
                            If(String.IsNullOrEmpty(_text), UIStrings.StatusFormCaption, _text & ": {0} - {1}"),
                            PdfDocument.Author, PdfDocument.Title).Replace(":  -", ":")
                    FillTree()
                    PdfDocument.CurrentPage = 1
                    UpdateText(PdfDocument.CurrentPage)

                    PdfDocument.FitToWidth(pageViewControl1.Handle)
                    PdfDocument.RenderPage(pageViewControl1.Handle)

                    Me.Render(Nothing, Nothing)

                    Dim pg = PdfDocument.Pages(1)
                    listView2.TileSize = New Size(134, CInt(128*pg.Height\pg.Width) + 10)
                    listView2.BeginUpdate()
                    listView2.Clear()
                    For i = 0 To PdfDocument.PageCount - 1
                        listView2.Items.Add((i + 1).ToString())
                    Next i

                    listView2.EndUpdate()
                End If
            End Using

            SaveToText.Enabled = True
        End Sub

        Public Property PdfFullPath As String Implements IPdfViewerControl.PdfFullPath

        Public Event PdfLoadCompeted As EventHandler Implements IPdfViewerControl.PdfLoadCompeted

        Private Sub PdfDocument_PdfLoadCompeted(sender As Object, e As EventArgs)
            PdfLoadCompetedEvent?.Invoke(Me, EventArgs.Empty)
        End Sub

        Public Property PdfFileName As String Implements IPdfViewerControl.PdfFileName
            Get
                If _openFileDialog Is Nothing Then
                    _openFileDialog = New OpenFileDialog()
                End If
                Return _openFileDialog.FileName
            End Get
            Set
                If _openFileDialog Is Nothing Then
                    _openFileDialog = New OpenFileDialog()
                End If
                _openFileDialog.FileName = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the PDF initial directory.
        ''' </summary>
        ''' <value>
        '''     The PDF initial directory.
        ''' </value>
        Public Property PdfInitialDirectory As String Implements IPdfViewerControl.PdfInitialDirectory

        Private Sub tsbPrev_Click(sender As Object, e As EventArgs) Handles tsbPrev.Click
            If Not PdfOK() Then
                Return
            End If

            Using sb = New StatusBusy(UIStrings.StatusLoadingPage)
                If PdfDocument IsNot Nothing AndAlso Not IsDisposed Then
                    PdfDocument.PreviousPage()
                    UpdateText(PdfDocument.CurrentPage)
                    PdfDocument.RenderPage(pageViewControl1.Handle)
                    Render(Nothing, Nothing)
                End If
            End Using
        End Sub

        Private Sub tsbPrintAs_Click(sender As Object, e As EventArgs) Handles tsbPrintAs.Click
            If Not PdfOK() Then
                Return
            End If

            Try
                saveFileDialog.Filter =
                    "PostScript file (*.ps)|*.ps|Plain text (*.txt)|*.txt|HTML Markup(*.html)|*.html|Jpg Image (*.jpg)|*.jpg|SWF Movie Flash (*.swf)|*.swf"
                If saveFileDialog.ShowDialog() = DialogResult.OK Then
                    Using sb = New StatusBusy(UIStrings.StatusExporting)
                        If saveFileDialog.FileName.EndsWith(".ps") Then
                            PdfDocument.PrintToFile(saveFileDialog.FileName, 1, PdfDocument.PageCount)
                        ElseIf saveFileDialog.FileName.EndsWith(".jpg") Then
                            AddHandler PdfDocument.ExportJpgProgress, AddressOf _pdfDoc_ExportJpgProgress
                            AddHandler PdfDocument.ExportJpgFinished, AddressOf _pdfDoc_ExportJpgFinished
                            Dim frm = New ExportJpg(PdfDocument, saveFileDialog.FileName)
                            frm.Show()
                        ElseIf saveFileDialog.FileName.EndsWith(".txt") Then
                            SaveAsText(saveFileDialog.FileName)
                        ElseIf saveFileDialog.FileName.EndsWith(".html") Then
                            Dim exportHtmlParams = ExportHtmlParamsHelper.GetInstance()
                            exportHtmlParams.ImageExtension = "png"
                            exportHtmlParams.JpegQuality = 60
                            PdfDocument.ExportHtml(saveFileDialog.FileName, 1, PdfDocument.PageCount, exportHtmlParams)
                        ElseIf saveFileDialog.FileName.EndsWith(".eps") Then
                            '_pdfDoc.ExportEPS(saveFileDialog1.FileName, 1, _pdfDoc.PageCount);
                        End If
                    End Using
                End If
            Catch ex As Exception
                RemoveHandler PdfDocument.ExportJpgProgress, AddressOf _pdfDoc_ExportJpgProgress
                RemoveHandler PdfDocument.ExportJpgFinished, AddressOf _pdfDoc_ExportJpgFinished
                MessageBox.Show(ex.ToString())
            End Try
        End Sub

        Private Sub tsbVectorAntialias_Click(sender As Object, e As EventArgs) Handles tsbVectorAntialias.Click
            PdfParamHelper.GetInstance().VectorAntiAlias = Not PdfParamHelper.GetInstance().VectorAntiAlias
            tsbVectorAntialias.Checked = PdfParamHelper.GetInstance().VectorAntiAlias
            If Not PdfOK() Then
                Return
            End If

            Using sb = New StatusBusy(UIStrings.StatusLoadingPage)
                If PdfDocument IsNot Nothing Then
                    PdfDocument.RenderPage(pageViewControl1.Handle, True)
                    Render(Nothing, Nothing)
                    pageViewControl1.Invalidate()
                End If
            End Using
        End Sub

        Private Sub tsbZoomIn_Click(sender As Object, e As EventArgs) Handles toolStripButton1.Click
            Try
                Using sb = New StatusBusy(UIStrings.StatusLoadingPage)
                    If PdfDocument IsNot Nothing Then
                        PdfDocument.ZoomIn()
                        RemoveHandler PdfDocument.RenderFinished, AddressOf _pdfDoc_RenderFinished
                        AddHandler PdfDocument.RenderFinished, AddressOf _pdfDoc_RenderFinished
                        PdfDocument.RenderPageThread(pageViewControl1.Handle, False)
                        Render(Nothing, Nothing)
                    End If
                End Using
            Catch e1 As Exception
            End Try
        End Sub

        Private Sub tsbZoomOut_Click(sender As Object, e As EventArgs) Handles toolStripButton2.Click
            Try
                Using sb = New StatusBusy(UIStrings.StatusLoadingPage)
                    If PdfDocument IsNot Nothing Then
                        PdfDocument.ZoomOut()
                        RemoveHandler PdfDocument.RenderFinished, AddressOf _pdfDoc_RenderFinished
                        AddHandler PdfDocument.RenderFinished, AddressOf _pdfDoc_RenderFinished
                        PdfDocument.RenderPageThread(pageViewControl1.Handle, False)
                        Render(Nothing, Nothing)
                    End If
                End Using
            Catch e1 As Exception
            End Try
        End Sub

        Private Sub tsImagesSave_Click(sender As Object, e As EventArgs) Handles tsImagesSave.Click
        End Sub

        Private Sub tsImagesUpdate_Click(sender As Object, e As EventArgs) Handles tsImagesUpdate.Click
            If Not PdfOK() Then
                Return
            End If

            If PdfDocument IsNot Nothing Then
                pdfImagesThumbView1.LoadImageList(PdfDocument, PdfDocument.CurrentPage)
            End If

'            else if (_pdfDoc != null && _pdfDoc.IsBusy)
'            {
'                MessageBox.Show("The document is busy in a background thread, try again in a moment", "PDFLibNet", MessageBoxButtons.OK, MessageBoxIcon.Information);
'            }
        End Sub

        Private Sub txtPage_KeyDown(sender As Object, e As KeyEventArgs) Handles txtPage.KeyDown
            Try
                Using sb = New StatusBusy(UIStrings.StatusLoadingPage)
                    If PdfDocument IsNot Nothing AndAlso e.KeyCode = Keys.Return Then
                        Dim page = - 1
                        If Integer.TryParse(txtPage.Text, page) Then
                            If page > 0 AndAlso page <= PdfDocument.PageCount Then
                                PdfDocument.CurrentPage = page
                                UpdateText(PdfDocument.CurrentPage)
                                PdfDocument.RenderPage(pageViewControl1.Handle)
                                Render(Nothing, Nothing)
                            Else
                                page = - 1
                            End If
                        End If
                    End If
                End Using
            Catch ex As Exception
                MessageBox.Show(ex.Message, "Error")
            End Try
        End Sub

        Private Sub UpdateParamsUI()
            UpdateParamsUI(True)
        End Sub

        Private Sub UpdateParamsUI(enabled As Boolean)
            tsbAntialias.Enabled = PdfDocument IsNot Nothing AndAlso enabled
            tsbVectorAntialias.Enabled = PdfDocument IsNot Nothing AndAlso enabled

            tsbAntialias.Checked = PdfParamHelper.GetInstance().AntiAlias
            tsbVectorAntialias.Checked = PdfParamHelper.GetInstance().VectorAntiAlias
        End Sub

        ''' <summary>
        '''     Updates the text.
        ''' </summary>
        ''' <param name="page"></param>
        ''' <returns></returns>
        Public Function UpdateText(page As Integer) As String Implements IPdfViewerControl.UpdateText
            'Extract Text from Current Page
            If tabView.SelectedTab.Equals(tpvText) AndAlso PdfDocument IsNot Nothing AndAlso Not PdfDocument.IsBusy Then
                txtTextView.Font = New Font(FontFamily.GenericMonospace, CSng(8.25))
                txtTextView.WordWrap = False
                PageText = PdfDocument.Pages(page).Text?.ReplaceTabsWithSpaces().ReplaceDiacritics()
            End If

            Return PageText
        End Function

        Public Function PdfToText() As String() Implements IPdfViewerControl.PdfToText
            If PdfDocument.Pages.Count > 0 Then
                Dim strings = New String(PdfDocument.Pages.Count - 1) {}
                For i = 1 To PdfDocument.Pages.Count
                    strings(i - 1) = PdfDocument.Pages(i).Text?.ReplaceTabsWithSpaces().ReplaceDiacritics()
                Next i
                Return strings
            End If

            Return New String() {}
        End Function

        ''' <summary>
        '''     Gets the page text.
        ''' </summary>
        ''' <value>
        '''     The page text.
        ''' </value>
        Public Property PageText As String Implements IPdfViewerControl.PageText
            Get
                Return txtTextView.Text
            End Get
            Private Set
                txtTextView.Text = value
            End Set
        End Property

        Private Class loadPagesParam
            Public listView As ListView
            Public pdfDoc As IPdfWrapper

            Public Sub New(pdf As IPdfWrapper, lv As ListView)
                pdfDoc = pdf
                listView = lv
            End Sub
        End Class

#Region "Mouse Scrolling/Navigation Private Fields"

        Private _emptyRectangle As New Rectangle(- 1, - 1, 0, 0)
        Private ReadOnly _cursorStatus As CursorStatus = CursorStatus.Move
        Private _pointStart As Point = Point.Empty
        Private _pointCurrent As Point = Point.Empty

        Private _bMouseCapturedStart As Point = Point.Empty
        Private _bMouseCaptured As Boolean

#End Region

#Region "Mouse Scrolling"

        Private Function GetCursorStatus(e As MouseEventArgs) As CursorStatus
            If e.Button = MouseButtons.Middle Then
                Return CursorStatus.Move
            End If

            Return _cursorStatus
        End Function

        Private ReadOnly Property IsActive As Boolean
            Get
                Return GetForegroundWindow() = Handle.ToInt32()
            End Get
        End Property

        Private Function MouseInPage(p As Point) As Boolean
            If IsActive Then
                Return pageViewControl1.MouseInPage(p)
            End If

            Return False
        End Function

        Private Sub HookManager_MouseMove(sender As Object, e As MouseEventArgs)
            Dim pos = pageViewControl1.PointToClient(e.Location)
            If PdfDocument IsNot Nothing Then
                If MouseInPage(pos) AndAlso _bMouseCaptured Then
                    'Handled by the control
                ElseIf MouseInPage(pos) Then
                    'Check if we have the pointer on a link
                    If GetCursorStatus(e) = CursorStatus.Move Then
                        Dim link = SearchLink(e.Location)
                        If link IsNot Nothing Then
                            pageViewControl1.Cursor = Cursors.Hand
                        Else
                            pos = pageViewControl1.PointUserToPage(pos)
                            If _
                                Not PdfDocument.IsBusy AndAlso PdfDocument.Pages.Count > 0 AndAlso
                                PdfDocument.Pages(PdfDocument.CurrentPage).HasText(pos.X, pos.Y) Then
                                pageViewControl1.Cursor = Cursors.IBeam
                            Else
                                pageViewControl1.Cursor = Cursors.Default
                            End If
                        End If
                    End If
                End If
            End If

            _pointCurrent = e.Location 'Update current Point
        End Sub

        Private Function SearchLink(location As Point) As IPageLink
            If PdfDocument IsNot Nothing Then
                Dim p = pageViewControl1.PointToClient(location)
                Dim links = PdfDocument.GetLinks(PdfDocument.CurrentPage)
                If links IsNot Nothing Then
                    For Each pl In links
                        'Convert coordinates
                        Dim p1 = Point.Ceiling(PdfDocument.PointUserToDev(New PointF(pl.Bounds.Left, pl.Bounds.Top)))
                        Dim p2 = Point.Ceiling(PdfDocument.PointUserToDev(New PointF(pl.Bounds.Right, pl.Bounds.Bottom)))
                        Dim linkLoc = New Rectangle(p1.X, p1.Y, p2.X - p1.X, p1.Y - p2.Y)
                        'Translate
                        linkLoc.Offset(- pageViewControl1.CurrentView.X, - pageViewControl1.CurrentView.Y)
                        linkLoc.Offset(pageViewControl1.PageBounds.X, pageViewControl1.PageBounds.Y)
                        linkLoc.Offset(0, p2.Y - p1.Y)
                        If linkLoc.Contains(p) Then
                            'Link found!
                            Return pl
                        End If
                    Next pl
                End If
            End If

            Return Nothing
        End Function

        Private Sub HookManager_MouseUp(sender As Object, e As MouseEventArgs)
            Dim pos = pageViewControl1.PointToClient(e.Location)
            If PdfDocument IsNot Nothing AndAlso MouseInPage(pos) AndAlso _bMouseCaptured Then
                Select Case GetCursorStatus(e)
                    Case CursorStatus.Move

                    Case CursorStatus.Zoom
                        If Not _pointCurrent.Equals(EmptyPoint) Then
                            If e.Button = MouseButtons.Left AndAlso PdfDocument IsNot Nothing Then
                                PdfDocument.ZoomIn()
                            ElseIf e.Button = MouseButtons.Right AndAlso PdfDocument IsNot Nothing Then
                                PdfDocument.ZoomOut()
                            End If
                        End If

                End Select

                pageViewControl1.Cursor = Cursors.Default
            End If

            ReleaseRubberFrame()
            _bMouseCaptured = False
        End Sub

        Private Sub HookManager_MouseDown(sender As Object, e As MouseEventArgs)
            Dim pos = pageViewControl1.PointToClient(e.Location)
            If PdfDocument IsNot Nothing AndAlso MouseInPage(pos) AndAlso e.Button = MouseButtons.Left Then
                Dim link = SearchLink(e.Location)
                If link IsNot Nothing Then
                    Select Case link.Action.Kind
                        Case LinkActionKind.ActionGoTo

                            Dim plgo = PageLinkGoToHelper.GetInstance(link.Action.Item)
                            If plgo.Destination IsNot Nothing Then
                                PdfDocument.CurrentPage = plgo.Destination.Page
                                Dim loc = PdfDocument.PointUserToDev(New PointF(CSng(plgo.Destination.Left),
                                                                                CSng(plgo.Destination.Top)))
                                If plgo.Destination.ChangeTop Then
                                    ScrolltoTop(CInt(Math.Truncate(loc.Y)))
                                Else
                                    ScrolltoTop(0)
                                End If

                                PdfDocument.RenderPage(pageViewControl1.Handle)
                                Render(Nothing, Nothing)
                            ElseIf plgo.DestinationName IsNot Nothing Then
                            End If

                        Case LinkActionKind.ActionUri
                            Dim uri = PageLinkUriHelper.GetInstance(link.Action.Item)
                            If _
                                MessageBox.Show("Ejecutar aplicaci�n externa?" & Environment.NewLine & uri.Url, Text,
                                                MessageBoxButtons.OKCancel) = DialogResult.OK Then
                                Dim p = New Process()
                                p.StartInfo.FileName = GetDefaultBrowserPath()
                                p.StartInfo.Arguments = uri.Url
                                p.Start()
                            End If

                    End Select
                Else
                    _pointCurrent = e.Location
                    _pointStart = e.Location
                    _bMouseCaptured = True
                End If
            End If
        End Sub

#End Region

#Region "Outline"

        Private Sub FillTree()
            tvwOutline.Nodes.Clear()

            For Each ol In PdfDocument.Outline
                Dim tn = New TreeNode(ol.Title)
                tn.Tag = ol
                If ol.KidsCount > 0 Then
                    tn.Nodes.Add(New TreeNode("dummy"))
                End If

                tvwOutline.Nodes.Add(tn)
            Next ol
        End Sub

        Private Sub tvwOutline_NodeMouseClick(sender As Object, e As TreeNodeMouseClickEventArgs)
            Using sb = New StatusBusy(UIStrings.StatusSearchingBookmark)
                Dim ol = OutlineItemHelper.GetInstance(e.Node.Tag)
                If ol IsNot Nothing Then
                    ol.DoAction()
                    Console.WriteLine(ol.Destination.Page)
                    Select Case ol.GetKind()
                        Case LinkActionKind.ActionGoTo, LinkActionKind.ActionGoToR
                            'Transform the coordinates
                            Dim loc = PdfDocument.PointUserToDev(New PointF(CSng(ol.Destination.Left),
                                                                            CSng(ol.Destination.Top)))
                            If ol.Destination.ChangeTop Then
                                ScrolltoTop(CInt(Math.Truncate(loc.Y)))
                            Else
                                ScrolltoTop(0)
                            End If

                        Case LinkActionKind.ActionLaunch
                        Case LinkActionKind.ActionMovie
                        Case LinkActionKind.ActionUri
                    End Select

                    PdfDocument.RenderPage(pageViewControl1.Handle)
                    Render(Nothing, Nothing)
                    tabView.SelectedIndex = 0
                End If
            End Using
        End Sub

        Private Sub tvwOutline_BeforeExpand(sender As Object, e As TreeViewCancelEventArgs)
            Using sb = New StatusBusy(UIStrings.StatusSearchingBookmark)
                Dim ol = OutlineItemHelper.GetInstance(e.Node.Tag)
                If ol IsNot Nothing Then
                    If e.Node.Nodes.Count > 0 AndAlso e.Node.Nodes(0).Text = "dummy" Then
                        e.Node.Nodes.Clear()
                        For Each col In ol.Children
                            Dim tn = New TreeNode(col.Title)
                            tn.Tag = col
                            If col.KidsCount > 0 Then
                                tn.Nodes.Add(New TreeNode("dummy"))
                            End If

                            e.Node.Nodes.Add(tn)
                        Next col
                    End If
                End If
            End Using
        End Sub

#End Region

#Region "Searching"

        Private Sub SearchCallBack(sender As Object, e As SearchArgs)
            Dim lFound = 0
            If PdfDocument IsNot Nothing Then
                'PDFLibNet.PdfParam.Instance.ErrorQuiet = false;
                'PDFLibNet.PdfParam.Instance.ErrorFile="C:\\errorstd.log";
                PdfDocument.SearchCaseSensitive = e.Exact

                If e.FromBegin Then
                    lFound = PdfDocument.FindFirst(e.Text,
                                                   If _
                                                      (e.WholeDoc, PdfSearchOrder.PdfSearchFromBegin,
                                                       PdfSearchOrder.PdfSearchFromCurrent), e.Up, e.WholeWord)
                ElseIf e.FindNext Then
                    If e.Up Then
                        lFound = PdfDocument.FindPrevious(e.Text)
                    Else
                        lFound = PdfDocument.FindNext(e.Text)
                    End If
                Else
                    lFound = PdfDocument.FindText(e.Text, PdfDocument.CurrentPage,
                                                  If _
                                                     (e.WholeDoc, PdfSearchOrder.PdfSearchFromBegin,
                                                      PdfSearchOrder.PdfSearchFromCurrent), e.Exact, e.Up, True,
                                                  e.WholeWord)
                End If

                If lFound > 0 Then
                    PdfDocument.CurrentPage = PdfDocument.SearchResults(0).Page
                    UpdateText(PdfDocument.CurrentPage)
                    PdfDocument.RenderPage(pageViewControl1.Handle)
                    FocusSearchResult(PdfDocument.SearchResults(0))
                    Render(Nothing, Nothing)
                End If
            End If

            e.ReturnValue = lFound
        End Sub

        Private Sub FocusSearchResult(res As IPdfSearchResult)
            Dim loc = res.Position.Location
            Dim dr = pageViewControl1.ScrollPosition
            If PdfDocument.PageWidth > pageViewControl1.Width Then
                dr.X = CInt(Math.Truncate(loc.X*PdfDocument.RenderDpi/72)) - pageViewControl1.Width
            End If

            If PdfDocument.PageHeight > pageViewControl1.Height Then
                dr.Y = CInt(Math.Truncate(loc.Y*PdfDocument.RenderDpi/72)) - pageViewControl1.Height
            End If

            pageViewControl1.ScrollPosition = dr
        End Sub

        Private Sub tsbSearch_Click(sender As Object, e As EventArgs) Handles tsbSearch.Click
            Try
                If Not PdfOK() Then
                    Return
                End If

                Dim frm = New Search(AddressOf SearchCallBack)
                frm.ShowDialog()
            Catch ex As Exception
                MessageBox.Show(ex.Message)
            End Try
        End Sub

#End Region

#Region "Rubber Frame"

        Private ReadOnly EmptyPoint As New Point(- 1, - 1)
        Private _lastPoint As New Point(- 1, - 1)
        Private _text As String
        Private _openFileDialog As OpenFileDialog
        Private _pageSeparator As String = (ChrW(&Hb)).ToString()

        Private Sub DrawRubberFrame()
            If Not _lastPoint.Equals(EmptyPoint) OrElse _bMouseCaptured AndAlso Not _pointCurrent.Equals(EmptyPoint) _
                Then

                If Not _lastPoint.Equals(EmptyPoint) Then
                    ReleaseRubberFrame()
                End If
            End If

            _lastPoint = _pointCurrent
            DrawRubberFrame(_pointStart, _pointCurrent)
        End Sub

        Private Sub ReleaseRubberFrame()
            If Not _lastPoint.Equals(EmptyPoint) Then
                DrawRubberFrame(_pointStart, _lastPoint)
            End If

            _lastPoint = EmptyPoint
        End Sub

        Private Sub DrawRubberFrame(p1 As Point, p2 As Point)
            Dim rc = New Rectangle()

            ' Convert the points to screen coordinates.
            'p1 = PointToScreen(p1);
            'p2 = PointToScreen(p2);
            ' Normalize the rectangle.
            If p1.X < p2.X Then
                rc.X = p1.X
                rc.Width = p2.X - p1.X
            Else
                rc.X = p2.X
                rc.Width = p1.X - p2.X
            End If

            If p1.Y < p2.Y Then
                rc.Y = p1.Y
                rc.Height = p2.Y - p1.Y
            Else
                rc.Y = p2.Y
                rc.Height = p1.Y - p2.Y
            End If

            ' Draw the reversible frame.
            ControlPaint.DrawReversibleFrame(rc, Color.Gray, FrameStyle.Dashed)
        End Sub

#End Region

        Private Sub SaveToTextClick(sender As Object, e As EventArgs) Handles SaveToText.Click
            SavePdfAsTextGraphically()
        End Sub

        ''' <summary>
        '''     Saves the PDF as text graphically.
        ''' </summary>
        Public Sub SavePdfAsTextGraphically()
            Dim saveFileDialog = New SaveFileDialog()
            Dim initialDirectory As String
            Dim name As String
            InitializeSaveFile(initialDirectory, name)
            saveFileDialog.InitialDirectory = initialDirectory
            saveFileDialog.FileName = name
            If saveFileDialog.ShowDialog() = DialogResult.OK Then
                Dim fileName = saveFileDialog.FileName
                SavePdfAsText(fileName)
            End If
        End Sub

        ''' <summary>
        '''     Saves the PDF as text.
        ''' </summary>
        Public Function SavePdfAsText() As String Implements IPdfViewerControl.SavePdfAsText
            Dim fileName As String = Nothing
            Return SavePdfAsText(fileName)
        End Function

        ''' <summary>
        '''     Saves the PDF as text.
        ''' </summary>
        ''' <param name="fileName">Name of the file.</param>
        Public Function SavePdfAsText(ByRef fileName As String) As String Implements IPdfViewerControl.SavePdfAsText
            If fileName Is Nothing Then
                Dim directory As String
                InitializeSaveFile(directory, fileName)
                fileName = Path.Combine(directory, fileName)
            End If

            tabView.SelectedIndex = 1
            Dim selectedTabControl = tabView.SelectedTab.Controls(0)
            If File.Exists(fileName) Then
                File.Delete(fileName)
            End If

            Dim directoryName = Path.GetDirectoryName(fileName)
            If Not Directory.Exists(directoryName) AndAlso directoryName IsNot Nothing Then
                Directory.CreateDirectory(directoryName)
            End If
            Dim streamWriter = New StreamWriter(File.OpenWrite(fileName))
            Dim format = String.Join(PageSeparator, PdfToText())
            streamWriter.Write(format)
            streamWriter.Close()
            Close()
            Return format
        End Function

        ''' <summary>
        '''     Gets or sets the page separator.
        ''' </summary>
        ''' <value>
        '''     The page separator.
        ''' </value>
        Public Property PageSeparator As String Implements IPdfViewerControl.PageSeparator
            Get
                Return _pageSeparator
            End Get
            Set
                _pageSeparator = value
            End Set
        End Property

        Private Sub InitializeSaveFile(ByRef initialDirectory As String, ByRef name As String)
            Dim formattableString = String.IsNullOrEmpty(PdfFileName)
             ? String.Format("{0}.txt",If(PdfDocument, .Title, TangibleStringInterpolationMarker), Path.ChangeExtension(
PdfFileName, ".txt"))
            initialDirectory = SaveTextInitialDirectory
            name = Path.GetFileName(formattableString)
        End Sub

        Public Property SaveTextInitialDirectory As String Implements IPdfViewerControl.SaveTextInitialDirectory
    End Class
End Namespace