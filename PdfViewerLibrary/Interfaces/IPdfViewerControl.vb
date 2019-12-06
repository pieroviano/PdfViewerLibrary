Imports System
Imports System.IO
Imports System.Reflection

Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     IPdfViewerControl interface
    ''' </summary>
    Public Interface IPdfViewerControl
        Inherits IDisposable

        ''' <summary>
        '''     Occurs when PDF load is competed.
        ''' </summary>
        Event PdfLoadCompeted As EventHandler

        ''' <summary>
        '''     Gets or sets the entry assembly.
        ''' </summary>
        ''' <value>
        '''     The entry assembly.
        ''' </value>
        Property EntryAssembly As Assembly

        ''' <summary>
        '''     Gets or sets the full name of the Pdf file.
        ''' </summary>
        ''' <value>
        '''     The full name of the Pdf file.
        ''' </value>
        Property PdfFullPath As String

        ''' <summary>
        '''     Gets or sets the hinstance.
        ''' </summary>
        ''' <value>
        '''     The hinstance.
        ''' </value>
        Property Hinstance As IntPtr

        ''' <summary>
        '''     Gets the page text.
        ''' </summary>
        ''' <value>
        '''     The page text.
        ''' </value>
        ReadOnly Property PageText As String

        ''' <summary>
        '''     Occurs when [load].
        ''' </summary>
        Event Load As EventHandler

        ''' <summary>
        '''     Loads the PDF.
        ''' </summary>
        Function LoadPdf(ByRef result As Boolean) As String

        ''' <summary>
        '''     Updates the text.
        ''' </summary>
        ''' <param name="page"></param>
        ''' <returns></returns>
        Function UpdateText(page As Integer) As String

        ''' <summary>
        '''     Loads the PDF.
        ''' </summary>
        ''' <param name="pdfFileName">Name of the PDF file.</param>
        ''' <param name="render"></param>
        Sub LoadPdf(pdfFileName As String, render As Boolean, ByRef result As Boolean)

        ''' <summary>
        '''     Convert a PDF document to text for each page.
        ''' </summary>
        ''' <returns></returns>
        Function PdfToText() As String()

        ''' <summary>
        '''     Gets or sets the name of the PDF file.
        ''' </summary>
        ''' <value>
        '''     The name of the PDF file.
        ''' </value>
        Property PdfFileName As String

        ''' <summary>
        '''     Gets or sets the page separator.
        ''' </summary>
        ''' <value>
        '''     The page separator.
        ''' </value>
        Property PageSeparator As String

        ''' <summary>
        '''     Saves the PDF as text.
        ''' </summary>
        Function SavePdfAsText() As String

        ''' <summary>
        '''     Saves the PDF as text.
        ''' </summary>
        ''' <param name="fileName">Name of the file.</param>
        Function SavePdfAsText(ByRef fileName As String) As String

        ''' <summary>
        '''     Gets the PDF document.
        ''' </summary>
        ''' <value>
        '''     The PDF document.
        ''' </value>
        ReadOnly Property PdfDocument As IPdfWrapper

        ''' <summary>
        '''     Gets or sets the PDF initial directory.
        ''' </summary>
        ''' <value>
        '''     The PDF initial directory.
        ''' </value>
        Property PdfInitialDirectory As String

        ''' <summary>
        '''     Gets or sets the current tab.
        ''' </summary>
        ''' <value>
        '''     The current tab.
        ''' </value>
        Property CurrentTab As Integer

        ''' <summary>
        '''     Gets or sets the height.
        ''' </summary>
        ''' <value>
        '''     The height.
        ''' </value>
        Property Height As Integer

        ''' <summary>
        '''     Gets or sets the width.
        ''' </summary>
        ''' <value>
        '''     The width.
        ''' </value>
        Property Width As Integer

        ''' <summary>
        '''     Gets or sets the text.
        ''' </summary>
        ''' <value>
        '''     The text.
        ''' </value>
        Property Text As String

        Property SaveTextInitialDirectory As String

        ''' <summary>
        '''     Closes this instance.
        ''' </summary>
        Sub Close()

        ''' <summary>
        '''     Loads the stream.
        ''' </summary>
        ''' <param name="fileStream">The file stream.</param>
        ''' <returns></returns>
        Function LoadStream(fileStream As Stream) As Boolean

        ''' <summary>
        '''     Shows the stream.
        ''' </summary>
        ''' <param name="fileStream">The file stream.</param>
        ''' <returns></returns>
        Function ShowStream(fileStream As Stream) As Boolean
    End Interface
End Namespace