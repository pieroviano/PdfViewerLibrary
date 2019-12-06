Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO

Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     IPdfPage interface
    ''' </summary>
    ''' <seealso cref="System.IDisposable" />
    Public Interface IPdfPage
        Inherits IDisposable

        ''' <summary>
        '''     Gets the text.
        ''' </summary>
        ''' <value>
        '''     The text.
        ''' </value>
        ReadOnly Property Text As String

        ''' <summary>
        '''     Gets the text stream.
        ''' </summary>
        ''' <value>
        '''     The text stream.
        ''' </value>
        ReadOnly Property TextStream As StreamWriter

        ''' <summary>
        '''     Gets the height.
        ''' </summary>
        ''' <value>
        '''     The height.
        ''' </value>
        ReadOnly Property Height As Double

        ''' <summary>
        '''     Gets the width.
        ''' </summary>
        ''' <value>
        '''     The width.
        ''' </value>
        ReadOnly Property Width As Double

        ''' <summary>
        '''     Gets the rotation.
        ''' </summary>
        ''' <value>
        '''     The rotation.
        ''' </value>
        ReadOnly Property Rotation As Integer

        ''' <summary>
        '''     Gets the name of the isoa.
        ''' </summary>
        ''' <value>
        '''     The name of the isoa.
        ''' </value>
        ReadOnly Property IsoaName As String

        ''' <summary>
        '''     Gets the word list.
        ''' </summary>
        ''' <value>
        '''     The word list.
        ''' </value>
        ReadOnly Property WordList As IEnumerable(Of IPdfTextWord)

        ''' <summary>
        '''     Gets the images count.
        ''' </summary>
        ''' <value>
        '''     The images count.
        ''' </value>
        ReadOnly Property ImagesCount As Integer

        ''' <summary>
        '''     Extracts the text.
        ''' </summary>
        ''' <param name="rect">The rect.</param>
        ''' <returns></returns>
        Function ExtractText(rect As Rectangle) As String

        ''' <summary>
        '''     Gets the bitmap.
        ''' </summary>
        ''' <param name="dpi">The dpi.</param>
        ''' <returns></returns>
        Function GetBitmap(dpi As Double) As Bitmap

        ''' <summary>
        '''     Gets the bitmap.
        ''' </summary>
        ''' <param name="dpi">The dpi.</param>
        ''' <param name="antialias">if set to <c>true</c> [antialias].</param>
        ''' <returns></returns>
        Function GetBitmap(dpi As Double, antialias As Boolean) As Bitmap

        ''' <summary>
        '''     Gets the bitmap.
        ''' </summary>
        ''' <param name="width">The width.</param>
        ''' <param name="height">The height.</param>
        ''' <returns></returns>
        Function GetBitmap(width As Integer, height As Integer) As Bitmap

        ''' <summary>
        '''     Gets the bitmap.
        ''' </summary>
        ''' <param name="width">The width.</param>
        ''' <param name="height">The height.</param>
        ''' <param name="antialias">if set to <c>true</c> [antialias].</param>
        ''' <returns></returns>
        Function GetBitmap(width As Integer, height As Integer, antialias As Boolean) As Bitmap

        ''' <summary>
        '''     Gets the image.
        ''' </summary>
        ''' <param name="index">The index.</param>
        ''' <returns></returns>
        Function GetImage(index As Integer) As Image

        ''' <summary>
        '''     Determines whether the specified x has text.
        ''' </summary>
        ''' <param name="x">The x.</param>
        ''' <param name="y">The y.</param>
        ''' <returns>
        '''     <c>true</c> if the specified x has text; otherwise, <c>false</c>.
        ''' </returns>
        Function HasText(x As Integer, y As Integer) As Boolean

        ''' <summary>
        '''     Loads the thumbnail.
        ''' </summary>
        ''' <param name="width">The width.</param>
        ''' <param name="height">The height.</param>
        ''' <returns></returns>
        Function LoadThumbnail(width As Integer, height As Integer) As Bitmap

        ''' <summary>
        '''     Occurs when [render thumbnail finished].
        ''' </summary>
        Event RenderThumbnailFinished As EventHandler(Of RenderNotifyFinishedArgs)
    End Interface
End Namespace