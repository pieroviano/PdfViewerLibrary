Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     IPageLinkGoTo interface
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkAction" />
    Public Interface IPageLinkGoTo
        Inherits IPageLinkAction

        ''' <summary>
        '''     Gets the name of the destination.
        ''' </summary>
        ''' <value>
        '''     The name of the destination.
        ''' </value>
        ReadOnly Property DestinationName As String

        ''' <summary>
        '''     Gets the destination.
        ''' </summary>
        ''' <value>
        '''     The destination.
        ''' </value>
        ReadOnly Property Destination As ILinkDest
    End Interface
End Namespace