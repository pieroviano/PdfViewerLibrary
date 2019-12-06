Imports System.Drawing

Namespace PdfViewerLibrary.Wrapping.x86
    ''' <summary>
    '''     PdfTextWord class
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IPdfTextWord" />
    Public Class PdfTextWord
        Implements IPdfTextWord

        Private ReadOnly _item As PDFTextWord

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PdfTextWord" /> class.
        ''' </summary>
        ''' <param name="item">The item.</param>
        Public Sub New(item As PDFTextWord)
            _item = item
        End Sub

        ''' <summary>
        '''     Gets the word.
        ''' </summary>
        ''' <value>
        '''     The word.
        ''' </value>
        Public ReadOnly Property Word As String Implements IPdfTextWord.Word
            Get
                Return _item.Word
            End Get
        End Property

        ''' <summary>
        '''     Gets the color of the fore.
        ''' </summary>
        ''' <value>
        '''     The color of the fore.
        ''' </value>
        Public ReadOnly Property ForeColor As Color Implements IPdfTextWord.ForeColor
            Get
                Return _item.ForeColor
            End Get
        End Property

        ''' <summary>
        '''     Gets the bounds.
        ''' </summary>
        ''' <value>
        '''     The bounds.
        ''' </value>
        Public ReadOnly Property Bounds As Rectangle Implements IPdfTextWord.Bounds
            Get
                Return _item.Bounds
            End Get
        End Property

        ''' <summary>
        '''     Gets the size of the font.
        ''' </summary>
        ''' <value>
        '''     The size of the font.
        ''' </value>
        Public ReadOnly Property FontSize As Double Implements IPdfTextWord.FontSize
            Get
                Return _item.FontSize
            End Get
        End Property

        ''' <summary>
        '''     Gets the name of the font.
        ''' </summary>
        ''' <value>
        '''     The name of the font.
        ''' </value>
        Public ReadOnly Property FontName As String Implements IPdfTextWord.FontName
            Get
                Return _item.FontName
            End Get
        End Property

        ''' <summary>
        '''     Gets the length.
        ''' </summary>
        ''' <value>
        '''     The length.
        ''' </value>
        Public ReadOnly Property Length As Integer Implements IPdfTextWord.Length
            Get
                Return _item.Length
            End Get
        End Property
    End Class
End Namespace