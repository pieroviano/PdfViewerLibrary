Namespace PdfViewerLibrary.Model.EventArgs
    ''' <summary>
    '''     ExportJpgProgressArgs class
    ''' </summary>
    ''' <seealso cref="System.EventArgs" />
    Public Class ExportJpgProgressArgs
        Inherits ReturnValueArgs(Of Boolean)

        ''' <summary>
        '''     Initializes a new instance of the <see cref="ExportJpgProgressArgs" /> class.
        ''' </summary>
        ''' <param name="pageCount">The page count.</param>
        ''' <param name="currentPage">The current page.</param>
        Public Sub New(pageCount As Integer, currentPage As Integer)
            Me.PageCount = pageCount
            Me.CurrentPage = currentPage
        End Sub

        ''' <summary>
        '''     Gets or sets the current page.
        ''' </summary>
        ''' <value>
        '''     The current page.
        ''' </value>
        Public Property CurrentPage As Integer

        ''' <summary>
        '''     Gets or sets the page count.
        ''' </summary>
        ''' <value>
        '''     The page count.
        ''' </value>
        Public Property PageCount As Integer
    End Class
End Namespace