Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     IPageLinkUri interface
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkAction" />
    Public Interface IPageLinkUri
        Inherits IPageLinkAction

        ''' <summary>
        '''     Gets the URL.
        ''' </summary>
        ''' <value>
        '''     The URL.
        ''' </value>
        ReadOnly Property Url As String
    End Interface
End Namespace