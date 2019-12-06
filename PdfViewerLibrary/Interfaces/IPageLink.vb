Imports System.Drawing

Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     IPageLink interface
    ''' </summary>
    Public Interface IPageLink
        ''' <summary>
        '''     Gets the bounds.
        ''' </summary>
        ''' <value>
        '''     The bounds.
        ''' </value>
        ReadOnly Property Bounds As Rectangle

        ''' <summary>
        '''     Gets the action.
        ''' </summary>
        ''' <value>
        '''     The action.
        ''' </value>
        ReadOnly Property Action As IPageLinkAction
    End Interface
End Namespace