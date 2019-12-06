Imports System.Drawing

Namespace PdfViewerLibrary.Wrapping.x86
    ''' <summary>
    '''     PageLink class
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IPageLink" />
    Public Class PageLink
        Implements IPageLink

        Private ReadOnly _item As PDFLibNet32.PageLink

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PageLink" /> class.
        ''' </summary>
        ''' <param name="item">The item.</param>
        Public Sub New(item As PDFLibNet32.PageLink)
            _item = item
        End Sub

        ''' <summary>
        '''     Gets the bounds.
        ''' </summary>
        ''' <value>
        '''     The bounds.
        ''' </value>
        Public ReadOnly Property Bounds As Rectangle Implements IPageLink.Bounds
            Get
                Return _item.Bounds
            End Get
        End Property

        ''' <summary>
        '''     Gets the action.
        ''' </summary>
        ''' <value>
        '''     The action.
        ''' </value>
        Public ReadOnly Property Action As IPageLinkAction Implements IPageLink.Action
            Get
                Return New PageLinkAction(_item.Action)
            End Get
        End Property
    End Class
End Namespace