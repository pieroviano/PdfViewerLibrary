Namespace PdfViewerLibrary.Model.EventArgs
    ''' <summary>
    '''     PageChangedArgs class
    ''' </summary>
    Public Class PageChangedArgs
        Inherits System.EventArgs

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PageChangedArgs" /> class.
        ''' </summary>
        ''' <param name="lastPage">The last page.</param>
        ''' <param name="newPage">The new page.</param>
        Private Sub New(lastPage As Integer, newPage As Integer)
            Me.LastPage = lastPage
            Me.NewPage = newPage
        End Sub

        ''' <summary>
        '''     Creates new page.
        ''' </summary>
        ''' <value>
        '''     The new page.
        ''' </value>
        Public ReadOnly Property NewPage As Integer

        ''' <summary>
        '''     Gets the last page.
        ''' </summary>
        ''' <value>
        '''     The last page.
        ''' </value>
        Public ReadOnly Property LastPage As Integer
    End Class
End Namespace