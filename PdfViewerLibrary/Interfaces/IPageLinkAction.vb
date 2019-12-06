

Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     IPageLinkAction interface
    ''' </summary>
    Public Interface IPageLinkAction
        ''' <summary>
        '''     Gets or sets the item.
        ''' </summary>
        ''' <value>
        '''     The item.
        ''' </value>
        Property Item As Object

        ''' <summary>
        '''     Gets the kind.
        ''' </summary>
        ''' <value>
        '''     The kind.
        ''' </value>
        ReadOnly Property Kind As LinkActionKind
    End Interface
End Namespace