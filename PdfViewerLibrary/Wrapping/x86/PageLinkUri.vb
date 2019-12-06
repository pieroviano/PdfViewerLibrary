

Namespace PdfViewerLibrary.Wrapping.x86
    ''' <summary>
    '''     PageLinkUri class
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Wrapping.x86.PageLinkAction" />
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkUri" />
    Public Class PageLinkUri
        Inherits PageLinkAction
        Implements IPageLinkUri

        Private ReadOnly _item As PageLinkURI

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PageLinkUri" /> class.
        ''' </summary>
        ''' <param name="item">The item.</param>
        Public Sub New(item As Object)
            MyBase.New(TryCast(item, PDFLibNet32.PageLinkAction))
            _item = DirectCast(item, PageLinkURI)
        End Sub

        ''' <summary>
        '''     Gets the URL.
        ''' </summary>
        ''' <value>
        '''     The URL.
        ''' </value>
        Public ReadOnly Property Url As String Implements IPageLinkUri.Url
            Get
                Return _item.URL
            End Get
        End Property
    End Class
End Namespace