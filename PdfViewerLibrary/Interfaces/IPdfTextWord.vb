Imports System.Drawing

Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     IPdfTextWord interface
    ''' </summary>
    Public Interface IPdfTextWord
        ''' <summary>
        '''     Gets the word.
        ''' </summary>
        ''' <value>
        '''     The word.
        ''' </value>
        ReadOnly Property Word As String

        ''' <summary>
        '''     Gets the color of the fore.
        ''' </summary>
        ''' <value>
        '''     The color of the fore.
        ''' </value>
        ReadOnly Property ForeColor As Color

        ''' <summary>
        '''     Gets the bounds.
        ''' </summary>
        ''' <value>
        '''     The bounds.
        ''' </value>
        ReadOnly Property Bounds As Rectangle

        ''' <summary>
        '''     Gets the size of the font.
        ''' </summary>
        ''' <value>
        '''     The size of the font.
        ''' </value>
        ReadOnly Property FontSize As Double

        ''' <summary>
        '''     Gets the name of the font.
        ''' </summary>
        ''' <value>
        '''     The name of the font.
        ''' </value>
        ReadOnly Property FontName As String

        ''' <summary>
        '''     Gets the length.
        ''' </summary>
        ''' <value>
        '''     The length.
        ''' </value>
        ReadOnly Property Length As Integer
    End Interface
End Namespace