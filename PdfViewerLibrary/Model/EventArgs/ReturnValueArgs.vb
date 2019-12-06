Namespace PdfViewerLibrary.Model.EventArgs
    Public Class ReturnValueArgs (Of T)
        Inherits System.EventArgs

        ''' <summary>
        '''     Gets or sets a value indicating whether [return value].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [return value]; otherwise, <c>false</c>.
        ''' </value>
        Public Property ReturnValue As T
    End Class
End Namespace