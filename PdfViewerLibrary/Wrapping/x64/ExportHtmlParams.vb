

Namespace PdfViewerLibrary.Wrapping.x64
    ''' <summary>
    '''     ExportHtmlParams class
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IExportHtmlParams" />
    Public Class ExportHtmlParams
        Implements IExportHtmlParams

        ''' <summary>
        '''     Initializes a new instance of the <see cref="ExportHtmlParams" /> class.
        ''' </summary>
        Public Sub New()
            Item = New PDFLibNet64.ExportHtmlParams()
        End Sub

        ''' <summary>
        '''     Initializes a new instance of the <see cref="ExportHtmlParams" /> class.
        ''' </summary>
        ''' <param name="item">The item.</param>
        Public Sub New(item As PDFLibNet64.ExportHtmlParams)
            Me.Item = item
        End Sub


        ''' <summary>
        '''     Gets the item.
        ''' </summary>
        ''' <value>
        '''     The item.
        ''' </value>
        Public ReadOnly Property Item As PDFLibNet64.ExportHtmlParams

        ''' <summary>
        '''     Gets or sets the image extension.
        ''' </summary>
        ''' <value>
        '''     The image extension.
        ''' </value>
        Public Property ImageExtension As String Implements IExportHtmlParams.ImageExtension
            Get
                Return Item.ImageExtension
            End Get
            Set
                Item.ImageExtension = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the name of the encode.
        ''' </summary>
        ''' <value>
        '''     The name of the encode.
        ''' </value>
        Public Property EncodeName As String Implements IExportHtmlParams.EncodeName
            Get
                Return Item.EncodeName
            End Get
            Set
                Item.EncodeName = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets a value indicating whether [output hidden text].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [output hidden text]; otherwise, <c>false</c>.
        ''' </value>
        Public Property OutputHiddenText As Boolean Implements IExportHtmlParams.OutputHiddenText
            Get
                Return Item.OutputHiddenText
            End Get
            Set
                Item.OutputHiddenText = value
            End Set
        End Property


        ''' <summary>
        '''     Gets or sets a value indicating whether [ignore images].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [ignore images]; otherwise, <c>false</c>.
        ''' </value>
        Public Property IgnoreImages As Boolean Implements IExportHtmlParams.IgnoreImages
            Get
                Return Item.IgnoreImages
            End Get
            Set
                Item.IgnoreImages = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets a value indicating whether [HTML links].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [HTML links]; otherwise, <c>false</c>.
        ''' </value>
        Public Property HtmlLinks As Boolean Implements IExportHtmlParams.HtmlLinks
            Get
                Return Item.HtmlLinks
            End Get
            Set
                Item.HtmlLinks = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets a value indicating whether [complex mode].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [complex mode]; otherwise, <c>false</c>.
        ''' </value>
        Public Property ComplexMode As Boolean Implements IExportHtmlParams.ComplexMode
            Get
                Return Item.ComplexMode
            End Get
            Set
                Item.ComplexMode = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets a value indicating whether [no frames].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [no frames]; otherwise, <c>false</c>.
        ''' </value>
        Public Property NoFrames As Boolean Implements IExportHtmlParams.NoFrames
            Get
                Return Item.NoFrames
            End Get
            Set
                Item.NoFrames = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the zoom.
        ''' </summary>
        ''' <value>
        '''     The zoom.
        ''' </value>
        Public Property Zoom As Double Implements IExportHtmlParams.Zoom
            Get
                Return Item.Zoom
            End Get
            Set
                Item.Zoom = value
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the JPEG quality.
        ''' </summary>
        ''' <value>
        '''     The JPEG quality.
        ''' </value>
        Public Property JpegQuality As Integer Implements IExportHtmlParams.JpegQuality
            Get
                Return Item.JpegQuality
            End Get
            Set
                Item.JpegQuality = value
            End Set
        End Property
    End Class
End Namespace