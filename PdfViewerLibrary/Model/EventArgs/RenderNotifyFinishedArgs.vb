Namespace PdfViewerLibrary.Model.EventArgs
    ''' <summary>
    '''     RenderNotifyFinishedArgs class
    ''' </summary>
    Public Class RenderNotifyFinishedArgs
        Inherits System.EventArgs

        ''' <summary>
        '''     RenderNotifyFinishedHandler delegate
        ''' </summary>
        ''' <param name="page">The page.</param>
        ''' <param name="success">if set to <c>true</c> success.</param>
        Public Sub New(page As Integer, success As Boolean)
            Me.Page = page
            Me.Success = success
        End Sub

        ''' <summary>
        '''     Gets a value indicating whether this <see cref="RenderNotifyFinishedArgs" /> is success.
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if success; otherwise, <c>false</c>.
        ''' </value>
        Public ReadOnly Property Success As Boolean

        ''' <summary>
        '''     Gets the page.
        ''' </summary>
        ''' <value>
        '''     The page.
        ''' </value>
        Public ReadOnly Property Page As Integer
    End Class
End Namespace