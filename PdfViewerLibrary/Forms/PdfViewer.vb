Imports System
Imports System.IO
Imports System.Reflection
Imports System.Windows.Forms
Imports PdfViewerLibrary.Controls
Imports PdfViewerLibrary.Interfaces

Namespace PdfViewerLibrary.Forms
    Partial Public Class PdfViewer
        Inherits Form
        Implements IPdfViewer

        Private Function IPdfViewer_ShowDialog() As DialogResult Implements IPdfViewer.ShowDialog
            Return MyBase.ShowDialog()
        End Function

        Private Property IPdfViewer_StartPosition As FormStartPosition Implements IPdfViewer.StartPosition
            Get
                Return MyBase.StartPosition
            End Get
            Set
                MyBase.StartPosition = value
            End Set
        End Property

        Private Property IPdfViewer_TopMost As Boolean Implements IPdfViewer.TopMost
            Get
                Return MyBase.TopMost
            End Get
            Set
                MyBase.TopMost = value
            End Set
        End Property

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

        Private Property IPdfViewerControl_Text As String Implements IPdfViewerControl.Text
            Get
                Return MyBase.Text
            End Get
            Set
                MyBase.Text = value
            End Set
        End Property

        Private Sub IPdfViewerControl_Close() Implements IPdfViewerControl.Close
            MyBase.Close()
        End Sub

        ''' <summary>
        '''     The instance
        ''' </summary>
        Public Shared Instance As PdfViewerControl

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PdfViewer" /> class.
        ''' </summary>
        Public Sub New()
            InitializeComponent()
            Instance = New PdfViewerControl()
            Instance.Dock = DockStyle.Fill
            Controls.Add(Instance)
            AddHandler Instance.PdfLoadCompeted, AddressOf Instance_PdfLoadCompeted
        End Sub

        ''' <summary>
        '''     Occurs when PDF load is competed.
        ''' </summary>
        Public Event PdfLoadCompeted As EventHandler _
            Implements IPdfViewer.PdfLoadCompeted, PdfViewerLibrary.Interfaces.IPdfViewerControl.PdfLoadCompeted

        ''' <summary>
        '''     Gets or sets the entry assembly.
        ''' </summary>
        ''' <value>
        '''     The entry assembly.
        ''' </value>
        Public Property EntryAssembly As System.Reflection.Assembly _
            Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.EntryAssembly
            Get
                Return Instance.EntryAssembly
            End Get
            Set
                Instance.EntryAssembly = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the full path of the Pdf file.
        ''' </summary>
        ''' <value>
        '''     The full path of the Pdf file.
        ''' </value>
        Public Property PdfFullPath As String Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.PdfFullPath
            Get
                Return Instance.PdfFullPath
            End Get
            Set
                Instance.PdfFullPath = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the hinstance.
        ''' </summary>
        ''' <value>
        '''     The hinstance.
        ''' </value>
        Public Property Hinstance As IntPtr Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.Hinstance
            Get
                Return Instance.Hinstance
            End Get
            Set
                Instance.Hinstance = value
            End Set
        End Property

        ''' <summary>
        '''     Gets the page text.
        ''' </summary>
        ''' <value>
        '''     The page text.
        ''' </value>
        Public ReadOnly Property PageText As String Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.PageText
            Get
                Return Instance.PageText
            End Get
        End Property

        ''' <summary>
        '''     Loads the PDF.
        ''' </summary>
        ''' <returns></returns>
        Public Function LoadPdf(ByRef result As Boolean) As String _
            Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.LoadPdf
            Return Instance.LoadPdf(result)
        End Function

        ''' <summary>
        '''     Updates the text.
        ''' </summary>
        ''' <param name="page"></param>
        ''' <returns></returns>
        Public Function UpdateText(page As Integer) As String _
            Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.UpdateText
            Return Instance.UpdateText(page)
        End Function

        ''' <summary>
        '''     Loads the PDF.
        ''' </summary>
        ''' <param name="pdfFileName">Name of the PDF file.</param>
        ''' <param name="render"></param>
        Public Sub LoadPdf(pdfFileName As String, render As Boolean, ByRef result As Boolean) _
            Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.LoadPdf
            Instance.LoadPdf(pdfFileName, render, result)
        End Sub

        ''' <summary>
        '''     Convert a PDF document to text for each page.
        ''' </summary>
        ''' <returns></returns>
        Public Function PdfToText() As String() Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.PdfToText
            Return Instance.PdfToText()
        End Function

        ''' <summary>
        '''     Gets or sets the name of the PDF file.
        ''' </summary>
        ''' <value>
        '''     The name of the PDF file.
        ''' </value>
        Public Property PdfFileName As String Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.PdfFileName
            Get
                Return Instance.PdfFileName
            End Get
            Set
                Instance.PdfFileName = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the page separator.
        ''' </summary>
        ''' <value>
        '''     The page separator.
        ''' </value>
        Public Property PageSeparator As String Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.PageSeparator
            Get
                Return Instance.PageSeparator
            End Get
            Set
                Instance.PageSeparator = value
            End Set
        End Property

        ''' <summary>
        '''     Saves the PDF as text.
        ''' </summary>
        ''' <returns></returns>
        Public Function SavePdfAsText() As String Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.SavePdfAsText
            Return Instance.SavePdfAsText()
        End Function

        ''' <summary>
        '''     Saves the PDF as text.
        ''' </summary>
        ''' <param name="fileName">Name of the file.</param>
        ''' <returns></returns>
        ''' <exception cref="NotImplementedException"></exception>
        Public Function SavePdfAsText(ByRef fileName As String) As String _
            Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.SavePdfAsText
            Return Instance.SavePdfAsText(fileName)
        End Function

        ''' <summary>
        '''     Gets the PDF document.
        ''' </summary>
        ''' <value>
        '''     The PDF document.
        ''' </value>
        Public ReadOnly Property PdfDocument As IPdfWrapper _
            Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.PdfDocument
            Get
                Return Instance.PdfDocument
            End Get
        End Property

        ''' <summary>
        '''     Gets or sets the PDF initial directory.
        ''' </summary>
        ''' <value>
        '''     The PDF initial directory.
        ''' </value>
        Public Property PdfInitialDirectory As String _
            Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.PdfInitialDirectory
            Get
                Return Instance.PdfInitialDirectory
            End Get
            Set
                Instance.PageSeparator = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the current tab.
        ''' </summary>
        ''' <value>
        '''     The current tab.
        ''' </value>
        Public Property CurrentTab As Integer Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.CurrentTab
            Get
                Return Instance.CurrentTab
            End Get
            Set
                Instance.CurrentTab = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the save text initial directory.
        ''' </summary>
        ''' <value>
        '''     The save text initial directory.
        ''' </value>
        Public Property SaveTextInitialDirectory As String _
            Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.SaveTextInitialDirectory
            Get
                Return Instance.SaveTextInitialDirectory
            End Get
            Set
                Instance.SaveTextInitialDirectory = value
            End Set
        End Property

        ''' <summary>
        '''     Loads the stream.
        ''' </summary>
        ''' <param name="fileStream">The file stream.</param>
        ''' <returns></returns>
        Public Function LoadStream(fileStream As Stream) As Boolean _
            Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.LoadStream
            Return Instance.LoadStream(fileStream)
        End Function

        ''' <summary>
        '''     Shows the stream.
        ''' </summary>
        ''' <param name="fileStream">The file stream.</param>
        ''' <returns></returns>
        Public Function ShowStream(fileStream As Stream) As Boolean _
            Implements PdfViewerLibrary.Interfaces.IPdfViewerControl.ShowStream
            Return Instance.ShowStream(fileStream)
        End Function

        ''' <summary>
        '''     Handles the PdfLoadCompeted event of the Instance control.
        ''' </summary>
        ''' <param name="sender">The source of the event.</param>
        ''' <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
        Private Sub Instance_PdfLoadCompeted(sender As Object, e As EventArgs)
            PdfLoadCompetedEvent?.Invoke(Me, EventArgs.Empty)
        End Sub
    End Class
End Namespace