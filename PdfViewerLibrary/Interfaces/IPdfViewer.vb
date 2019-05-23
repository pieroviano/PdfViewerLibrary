Imports System
Imports System.IO
Imports System.Reflection
Imports System.Windows.Forms
Imports PdfViewerLibrary.UserActivityMonitor

Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    ''' IPdfViewer interface
    ''' </summary>
    Public Interface IPdfViewer
        ''' <summary>
        ''' Gets or sets the entry assembly.
        ''' </summary>
        ''' <value>
        ''' The entry assembly.
        ''' </value>
        Property EntryAssembly As Assembly

        ''' <summary>
        ''' Gets or sets the hinstance.
        ''' </summary>
        ''' <value>
        ''' The hinstance.
        ''' </value>
        Property Hinstance As IntPtr

        ''' <summary>
        ''' Occurs when [load].
        ''' </summary>
        Event Load As EventHandler

        ''' <summary>
        ''' Loads the PDF.
        ''' </summary>
        ''' <returns></returns>
        Function LoadPdf(doRender As Boolean) As String

        ''' <summary>
        ''' Loads the PDF.
        ''' </summary>
        ''' <param name="pdfFileName">Name of the PDF file.</param>
        ''' <param name="render">if set to <c>true</c> [render].</param>
        Sub LoadPdf(ByVal pdfFileName As String, ByVal render As Boolean)

        ''' <summary>
        ''' Gets or sets the name of the PDF file.
        ''' </summary>
        ''' <value>
        ''' The name of the PDF file.
        ''' </value>
        Property PdfFileName As String

        ''' <summary>
        ''' Saves the PDF as text.
        ''' </summary>
        Sub SavePdfAsText()

        ''' <summary>
        ''' Gets the PDF document.
        ''' </summary>
        ''' <value>
        ''' The PDF document.
        ''' </value>
        ReadOnly Property PdfDocument As IPdfWrapper

        ''' <summary>
        ''' Gets or sets the PDF initial directory.
        ''' </summary>
        ''' <value>
        ''' The PDF initial directory.
        ''' </value>
        Property PdfInitialDirectory As String

        ''' <summary>
        ''' Gets or sets the current tab.
        ''' </summary>
        ''' <value>
        ''' The current tab.
        ''' </value>
        Property CurrentTab As Integer

        ''' <summary>
        ''' Gets or sets the start position.
        ''' </summary>
        ''' <value>
        ''' The start position.
        ''' </value>
        Property StartPosition As FormStartPosition

        ''' <summary>
        ''' Gets or sets a value indicating whether [top most].
        ''' </summary>
        ''' <value>
        '''   <c>true</c> if [top most]; otherwise, <c>false</c>.
        ''' </value>
        Property TopMost As Boolean

        ''' <summary>
        ''' Gets or sets the height.
        ''' </summary>
        ''' <value>
        ''' The height.
        ''' </value>
        Property Height As Integer

        ''' <summary>
        ''' Gets or sets the width.
        ''' </summary>
        ''' <value>
        ''' The width.
        ''' </value>
        Property Width As Integer

        ''' <summary>
        ''' Gets or sets the text.
        ''' </summary>
        ''' <value>
        ''' The text.
        ''' </value>
        Property Text As String

        ''' <summary>
        ''' Gets or sets the save text initial directory.
        ''' </summary>
        ''' <value>
        ''' The save text initial directory.
        ''' </value>
        Property SaveTextInitialDirectory As String

        ''' <summary>
        ''' Closes this instance.
        ''' </summary>
        Sub Close()

        ''' <summary>
        ''' Loads the stream.
        ''' </summary>
        ''' <param name="fileStream">The file stream.</param>
        ''' <returns></returns>
        Function LoadStream(ByVal fileStream As Stream) As Boolean

        ''' <summary>
        ''' Shows the dialog.
        ''' </summary>
        ''' <returns></returns>
        Function ShowDialog() As DialogResult

        ''' <summary>
        ''' Shows the stream.
        ''' </summary>
        ''' <param name="fileStream">The file stream.</param>
        ''' <returns></returns>
        Function ShowStream(ByVal fileStream As Stream) As Boolean
    End Interface
End Namespace
