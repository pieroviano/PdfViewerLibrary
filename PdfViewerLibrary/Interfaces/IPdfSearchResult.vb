Imports System.Drawing

Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     IPdfSearchResult interface
    ''' </summary>
    Public Interface IPdfSearchResult
        ''' <summary>
        '''     Gets the page.
        ''' </summary>
        ''' <value>
        '''     The page.
        ''' </value>
        ReadOnly Property Page As Integer

        ''' <summary>
        '''     Gets the position.
        ''' </summary>
        ''' <value>
        '''     The position.
        ''' </value>
        ReadOnly Property Position As Rectangle
    End Interface
End Namespace