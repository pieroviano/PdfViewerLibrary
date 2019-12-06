Imports System
Imports System.Drawing
Imports System.IO
Imports System.Security

Namespace PdfViewerLibrary.Controls
    ''' <summary>
    '''     PdfViewerCtrl class
    ''' </summary>
    ''' <seealso cref="PageViewer" />
    Partial Public Class PdfViewerCtrl
        Inherits PageViewer

        Private _fs As FileStream
        Private _ownerPassword As String = String.Empty
        Private _pdfDoc As IPdfWrapper
        Private _userPassword As String = String.Empty

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PdfViewerCtrl" /> class.
        ''' </summary>
        Public Sub New()
            InitializeComponent()
        End Sub

        ''' <summary>
        '''     Path to to the xpdfrc file
        ''' </summary>
        Public Property ConfigFile As String = "xpdfrc"

        ''' <summary>
        '''     Enable/disable Antialias
        ''' </summary>
        Public Property Antialias As Boolean
            Get
                Return PdfParamHelper.GetInstance().AntiAlias
            End Get
            Set
                PdfParamHelper.GetInstance().AntiAlias = value
                _pdfDoc.RenderPage(Handle, True)
                Invalidate()
            End Set
        End Property

        ''' <summary>
        '''     Enable/Disable vect orantialias
        ''' </summary>
        Public Property VectorAntialias As Boolean
            Get
                Return PdfParamHelper.GetInstance().VectorAntiAlias
            End Get
            Set
                PdfParamHelper.GetInstance().VectorAntiAlias = value
                _pdfDoc.RenderPage(Handle, True)
                Invalidate()
            End Set
        End Property

        ''' <summary>
        '''     Page count
        ''' </summary>
        Public ReadOnly Property PageCount As Integer
            Get
                CheckStatus()
                Return _pdfDoc.PageCount
            End Get
        End Property

        ''' <summary>
        '''     Owner password
        ''' </summary>
        Public WriteOnly Property OwnerPassword As String
            Set
                CheckStatus()
                _ownerPassword = value
            End Set
        End Property

        ''' <summary>
        '''     User password
        ''' </summary>
        Public WriteOnly Property UserPassword As String
            Set
                CheckStatus()
                _userPassword = value
            End Set
        End Property

        ''' <summary>
        '''     Occurs when [file loaded].
        ''' </summary>
        Public Event FileLoaded As EventHandler

        ''' <summary>
        '''     Occurs when [file rendered].
        ''' </summary>
        Public Event FileRendered As EventHandler

        ''' <summary>
        '''     Go to page number
        ''' </summary>
        ''' <param name="page">Absolute page number</param>
        Public Sub GotoPage(page As Integer)
            CheckStatus()
            _pdfDoc.CurrentPage = page
            _pdfDoc.RenderPage(Handle)
            Invalidate()
        End Sub

        ''' <summary>
        '''     Load PDF from stream
        ''' </summary>
        ''' <param name="stream">System Stream</param>
        Public Sub LoadPdf(stream As Stream)
        End Sub

        ''' <summary>
        '''     Load PDF from file
        ''' </summary>
        ''' <param name="sFile">File path</param>
        Public Sub LoadPdf(sFile As String)
            If _pdfDoc IsNot Nothing Then
                _pdfDoc.Dispose()
                _pdfDoc = Nothing
            End If

            _pdfDoc = (New PdfWrapperCreator()).GetPdfWrapper()
            AddHandler _pdfDoc.RenderNotifyFinished, AddressOf _pdfDoc_RenderNotifyFinished
            AddHandler _pdfDoc.PdfLoadCompeted, AddressOf _pdfDoc_PDFLoadCompeted
            AddHandler _pdfDoc.PdfLoadBegin, AddressOf _pdfDoc_PDFLoadBegin

            If LoadFile(sFile, _pdfDoc) Then
                FileLoadedEvent?.Invoke(Me, New EventArgs())

                _pdfDoc.CurrentPage = 1
                _pdfDoc.FitToWidth(Handle)
                _pdfDoc.RenderPage(Handle)

                PageSize = New Size(_pdfDoc.PageWidth, _pdfDoc.PageHeight)

                FileRenderedEvent?.Invoke(Me, New EventArgs())
            End If
        End Sub

        ''' <summary>
        '''     Go to next page
        ''' </summary>
        Public Shadows Sub NextPage()
            CheckStatus()
            _pdfDoc.NextPage()
            _pdfDoc.RenderPage(Handle)
            Invalidate()
        End Sub

        ''' <summary>
        '''     Go to previous page
        ''' </summary>
        Public Shadows Sub PreviousPage()
            CheckStatus()
            _pdfDoc.PreviousPage()
            _pdfDoc.RenderPage(Handle)
            Invalidate()
        End Sub

        ''' <summary>
        '''     Scroll page to position y
        ''' </summary>
        ''' <param name="y">Y position</param>
        Public Sub ScrolltoTop(y As Integer)
            Dim dr = ScrollPosition
            If _pdfDoc.PageHeight > Height Then
                dr.Y = y
            End If

            ScrollPosition = dr
        End Sub

        ''' <summary>
        '''     Auto ZoomIN
        ''' </summary>
        Public Overrides Sub ZoomIn()
            CheckStatus()
            _pdfDoc.ZoomOut()
            _pdfDoc.RenderPage(Handle)
            Invalidate()
        End Sub

        ''' <summary>
        '''     Auto ZoomOut
        ''' </summary>
        Public Overrides Sub ZoomOut()
            CheckStatus()
            _pdfDoc.ZoomIn()
            _pdfDoc.RenderPage(Handle)
            Invalidate()
        End Sub

        Private Sub _pdfDoc_PDFLoadBegin(sender As Object, e As EventArgs)
        End Sub

        Private Sub _pdfDoc_PDFLoadCompeted(sender As Object, e As EventArgs)
        End Sub

        Private Sub _pdfDoc_RenderNotifyFinished(sender As Object, e As RenderNotifyFinishedArgs)
        End Sub

        Private Sub CheckStatus()
            If _pdfDoc Is Nothing Then
                Throw New NullReferenceException("No file open")
            End If
        End Sub

        Private Function LoadFile(filename As String, pdfDoc As IPdfWrapper) As Boolean
            Try
                If _fs IsNot Nothing Then
                    _fs.Close()
                    _fs = Nothing
                End If

                _fs = New FileStream(filename, FileMode.Open)
                Return pdfDoc.LoadPdf(_fs)
            Catch e1 As SecurityException
                If Not _userPassword.Equals(String.Empty) Then
                    pdfDoc.UserPassword = _userPassword
                End If

                If Not _ownerPassword.Equals(String.Empty) Then
                    pdfDoc.OwnerPassword = _ownerPassword
                End If

                Return LoadFile(filename, pdfDoc)
            End Try
        End Function
    End Class
End Namespace