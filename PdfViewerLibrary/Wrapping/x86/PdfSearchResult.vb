Imports System.Drawing

Namespace PdfViewerLibrary.Wrapping.x86
    ''' <summary>
    '''     PdfSearchResult class
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IPdfSearchResult" />
    Public Class PdfSearchResult
        Implements IPdfSearchResult

        Private ReadOnly _item As PDFSearchResult

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PdfSearchResult" /> class.
        ''' </summary>
        ''' <param name="item">The item.</param>
        Public Sub New(item As PDFSearchResult)
            _item = item
        End Sub

        ''' <summary>
        '''     Gets the page.
        ''' </summary>
        ''' <value>
        '''     The page.
        ''' </value>
        Public ReadOnly Property Page As Integer Implements IPdfSearchResult.Page
            Get
                Return _item.Page
            End Get
        End Property

        ''' <summary>
        '''     Gets the position.
        ''' </summary>
        ''' <value>
        '''     The position.
        ''' </value>
        Public ReadOnly Property Position As Rectangle Implements IPdfSearchResult.Position
            Get
                Return _item.Position
            End Get
        End Property
    End Class
End Namespace