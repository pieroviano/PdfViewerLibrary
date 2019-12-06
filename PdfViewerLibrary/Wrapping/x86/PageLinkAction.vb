

Namespace PdfViewerLibrary.Wrapping.x86
    ''' <summary>
    '''     PageLinkAction class
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkAction" />
    Public Class PageLinkAction
        Implements IPageLinkAction

        Private _item As PDFLibNet32.PageLinkAction

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PageLinkAction" /> class.
        ''' </summary>
        ''' <param name="item">The item.</param>
        Public Sub New(item As PDFLibNet32.PageLinkAction)
            _item = item
        End Sub

        ''' <summary>
        '''     Gets or sets the item.
        ''' </summary>
        ''' <value>
        '''     The item.
        ''' </value>
        Public Property Item As Object Implements IPageLinkAction.Item
            Get
                Return _item
            End Get
            Set
                _item = TryCast(value, PDFLibNet32.PageLinkAction)
            End Set
        End Property

        ''' <summary>
        '''     Gets the kind.
        ''' </summary>
        ''' <value>
        '''     The kind.
        ''' </value>
        Public ReadOnly Property Kind As LinkActionKind Implements IPageLinkAction.Kind
            Get
                Return CType(CInt(Math.Truncate(_item.Kind)), LinkActionKind)
            End Get
        End Property
    End Class
End Namespace