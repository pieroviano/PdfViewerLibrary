

Namespace PdfViewerLibrary.Wrapping.x64
    ''' <summary>
    '''     PdfParam class
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IPdfParam" />
    Public Class PdfParam
        Implements IPdfParam

        ''' <summary>
        '''     Gets or sets the error file.
        ''' </summary>
        ''' <value>
        '''     The error file.
        ''' </value>
        Public Overridable Property ErrorFile As String Implements IPdfParam.ErrorFile
            Get
                Return xPDFParams.ErrorFile
            End Get
            Set
                xPDFParams.ErrorFile = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets a value indicating whether [error quiet].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [error quiet]; otherwise, <c>false</c>.
        ''' </value>
        Public Overridable Property ErrorQuiet As Boolean Implements IPdfParam.ErrorQuiet
            Get
                Return xPDFParams.ErrorQuiet
            End Get
            Set
                xPDFParams.ErrorQuiet = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets a value indicating whether [vector anti alias].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [vector anti alias]; otherwise, <c>false</c>.
        ''' </value>
        Public Overridable Property VectorAntiAlias As Boolean Implements IPdfParam.VectorAntiAlias
            Get
                Return xPDFParams.VectorAntialias
            End Get
            Set
                xPDFParams.VectorAntialias = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets a value indicating whether [anti alias].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [anti alias]; otherwise, <c>false</c>.
        ''' </value>
        Public Overridable Property AntiAlias As Boolean Implements IPdfParam.AntiAlias
            Get
                Return xPDFParams.Antialias
            End Get
            Set
                xPDFParams.Antialias = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the name of the file.
        ''' </summary>
        ''' <value>
        '''     The name of the file.
        ''' </value>
        Public Overridable Property FileName As String Implements IPdfParam.FileName
            Get
                Return xPDFParams.FileName
            End Get
            Set
                xPDFParams.FileName = value
            End Set
        End Property
    End Class
End Namespace