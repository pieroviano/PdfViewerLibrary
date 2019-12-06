Imports System.Drawing

Namespace PdfViewerLibrary.Model.EventArgs
    ''' <summary>
    '''     PageZoomArgs class
    ''' </summary>
    Public Class PageZoomArgs
        Inherits System.EventArgs

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PageZoomArgs" /> class.
        ''' </summary>
        ''' <param name="lastSize">The last size.</param>
        ''' <param name="newSize">The new size.</param>
        Private Sub New(lastSize As Size, newSize As Size)
            Me.LastSize = lastSize
            Me.NewSize = newSize
        End Sub

        ''' <summary>
        '''     Gets or sets the new size.
        ''' </summary>
        ''' <value>
        '''     The new size.
        ''' </value>
        Public Property NewSize As Size

        ''' <summary>
        '''     Gets or sets the last size.
        ''' </summary>
        ''' <value>
        '''     The last size.
        ''' </value>
        Public Property LastSize As Size
    End Class
End Namespace