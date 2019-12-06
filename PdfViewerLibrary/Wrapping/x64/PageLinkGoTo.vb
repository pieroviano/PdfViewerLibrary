

Namespace PdfViewerLibrary.Wrapping.x64
    ''' <summary>
    '''     PageLinkGoTo class
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Wrapping.x64.PageLinkAction" />
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkGoTo" />
    Public Class PageLinkGoTo
        Inherits PageLinkAction
        Implements IPageLinkGoTo

        Private ReadOnly _item As PDFLibNet64.PageLinkGoTo

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PageLinkGoTo" /> class.
        ''' </summary>
        ''' <param name="item">The item.</param>
        Public Sub New(item As Object)
            MyBase.New(TryCast(item, PDFLibNet64.PageLinkAction))
            _item = DirectCast(item, PDFLibNet64.PageLinkGoTo)
        End Sub

        ''' <summary>
        '''     Gets the name of the destination.
        ''' </summary>
        ''' <value>
        '''     The name of the destination.
        ''' </value>
        Public ReadOnly Property DestinationName As String Implements IPageLinkGoTo.DestinationName
            Get
                Return _item.DestinationName
            End Get
        End Property

        ''' <summary>
        '''     Gets the destination.
        ''' </summary>
        ''' <value>
        '''     The destination.
        ''' </value>
        Public ReadOnly Property Destination As ILinkDest Implements IPageLinkGoTo.Destination
            Get
                Return New LinkDest(_item.Destination)
            End Get
        End Property
    End Class
End Namespace