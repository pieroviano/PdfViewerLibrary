Imports System.Collections.Generic

Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     IOutlineItem interface
    ''' </summary>
    Public Interface IOutlineItem
        ''' <summary>
        '''     Gets the title.
        ''' </summary>
        ''' <value>
        '''     The title.
        ''' </value>
        ReadOnly Property Title As String

        ''' <summary>
        '''     Gets the children.
        ''' </summary>
        ''' <value>
        '''     The children.
        ''' </value>
        ReadOnly Property Children As IList(Of IOutlineItem)

        ''' <summary>
        '''     Gets the kids count.
        ''' </summary>
        ''' <value>
        '''     The kids count.
        ''' </value>
        ReadOnly Property KidsCount As Integer

        ''' <summary>
        '''     Gets the destination.
        ''' </summary>
        ''' <value>
        '''     The destination.
        ''' </value>
        ReadOnly Property Destination As ILinkDest

        ''' <summary>
        '''     Does the action.
        ''' </summary>
        ''' <returns></returns>
        Function DoAction() As Integer

        ''' <summary>
        '''     Gets the kind.
        ''' </summary>
        ''' <returns></returns>
        Function GetKind() As LinkActionKind
    End Interface
End Namespace