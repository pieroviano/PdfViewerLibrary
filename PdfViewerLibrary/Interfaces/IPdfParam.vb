Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     IPdfParam interface
    ''' </summary>
    Public Interface IPdfParam
        ''' <summary>
        '''     Gets or sets the error file.
        ''' </summary>
        ''' <value>
        '''     The error file.
        ''' </value>
        Property ErrorFile As String

        ''' <summary>
        '''     Gets or sets a value indicating whether [error quiet].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [error quiet]; otherwise, <c>false</c>.
        ''' </value>
        Property ErrorQuiet As Boolean

        ''' <summary>
        '''     Gets or sets a value indicating whether [vector anti alias].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [vector anti alias]; otherwise, <c>false</c>.
        ''' </value>
        Property VectorAntiAlias As Boolean

        ''' <summary>
        '''     Gets or sets a value indicating whether [anti alias].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [anti alias]; otherwise, <c>false</c>.
        ''' </value>
        Property AntiAlias As Boolean

        ''' <summary>
        '''     Gets or sets the name of the file.
        ''' </summary>
        ''' <value>
        '''     The name of the file.
        ''' </value>
        Property FileName As String
    End Interface
End Namespace