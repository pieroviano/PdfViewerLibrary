Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     IExportHtmlParams interface
    ''' </summary>
    Public Interface IExportHtmlParams
        ''' <summary>
        '''     Gets or sets the image extension.
        ''' </summary>
        ''' <value>
        '''     The image extension.
        ''' </value>
        Property ImageExtension As String

        ''' <summary>
        '''     Gets or sets the name of the encode.
        ''' </summary>
        ''' <value>
        '''     The name of the encode.
        ''' </value>
        Property EncodeName As String

        ''' <summary>
        '''     Gets or sets a value indicating whether [output hidden text].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [output hidden text]; otherwise, <c>false</c>.
        ''' </value>
        Property OutputHiddenText As Boolean

        ''' <summary>
        '''     Gets or sets a value indicating whether [ignore images].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [ignore images]; otherwise, <c>false</c>.
        ''' </value>
        Property IgnoreImages As Boolean

        ''' <summary>
        '''     Gets or sets a value indicating whether [HTML links].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [HTML links]; otherwise, <c>false</c>.
        ''' </value>
        Property HtmlLinks As Boolean

        ''' <summary>
        '''     Gets or sets a value indicating whether [complex mode].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [complex mode]; otherwise, <c>false</c>.
        ''' </value>
        Property ComplexMode As Boolean

        ''' <summary>
        '''     Gets or sets a value indicating whether [no frames].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [no frames]; otherwise, <c>false</c>.
        ''' </value>
        Property NoFrames As Boolean

        ''' <summary>
        '''     Gets or sets the zoom.
        ''' </summary>
        ''' <value>
        '''     The zoom.
        ''' </value>
        Property Zoom As Double

        ''' <summary>
        '''     Gets or sets the JPEG quality.
        ''' </summary>
        ''' <value>
        '''     The JPEG quality.
        ''' </value>
        Property JpegQuality As Integer
    End Interface
End Namespace