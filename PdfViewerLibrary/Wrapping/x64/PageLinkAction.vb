

Namespace PdfViewerLibrary.Wrapping.x64
    ''' <summary>
    '''     PageLinkAction class
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkAction" />
    Public Class PageLinkAction
        Implements IPageLinkAction

        Private _item As PDFLibNet64.PageLinkAction

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PageLinkAction" /> class.
        ''' </summary>
        ''' <param name="item">The item.</param>
        Public Sub New(item As PDFLibNet64.PageLinkAction)
            Me.Item = item
        End Sub

        ''' <summary>
        '''     Gets the kind.
        ''' </summary>
        ''' <value>
        '''     The kind.
        ''' </value>
        Public ReadOnly Property Kind As LinkActionKind Implements IPageLinkAction.Kind
            Get
                Return CType(CInt(_item.Kind), LinkActionKind)
            End Get
        End Property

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
                _item = TryCast(value, PDFLibNet64.PageLinkAction)
            End Set
        End Property
    End Class
End Namespace