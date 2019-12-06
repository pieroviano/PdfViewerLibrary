Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO

Namespace PdfViewerLibrary.Wrapping.x86
    ''' <summary>
    '''     PdfPage class
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IPdfPage" />
    Public Class PdfPage
        Implements IPdfPage

        Private ReadOnly _item As PDFPage

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PdfPage" /> class.
        ''' </summary>
        ''' <param name="item">The item.</param>
        Public Sub New(item As PDFPage)
            _item = item
            AddHandler _item.RenderThumbnailFinished, AddressOf _item_RenderThumbnailFinished
        End Sub

        ''' <summary>
        '''     Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
        ''' </summary>
        Public Sub Dispose() Implements IDisposable.Dispose
            _item.Dispose()
        End Sub

        ''' <summary>
        '''     Gets the text.
        ''' </summary>
        ''' <value>
        '''     The text.
        ''' </value>
        Public ReadOnly Property Text As String Implements IPdfPage.Text
            Get
                Return _item.Text
            End Get
        End Property

        ''' <summary>
        '''     Gets the text stream.
        ''' </summary>
        ''' <value>
        '''     The text stream.
        ''' </value>
        Public ReadOnly Property TextStream As StreamWriter Implements IPdfPage.TextStream
            Get
                Return _item.TextStream
            End Get
        End Property

        ''' <summary>
        '''     Gets the height.
        ''' </summary>
        ''' <value>
        '''     The height.
        ''' </value>
        Public ReadOnly Property Height As Double Implements IPdfPage.Height
            Get
                Return _item.Height
            End Get
        End Property

        ''' <summary>
        '''     Gets the width.
        ''' </summary>
        ''' <value>
        '''     The width.
        ''' </value>
        Public ReadOnly Property Width As Double Implements IPdfPage.Width
            Get
                Return _item.Width
            End Get
        End Property

        ''' <summary>
        '''     Gets the rotation.
        ''' </summary>
        ''' <value>
        '''     The rotation.
        ''' </value>
        Public ReadOnly Property Rotation As Integer Implements IPdfPage.Rotation
            Get
                Return _item.Rotation
            End Get
        End Property

        ''' <summary>
        '''     Gets the name of the isoa.
        ''' </summary>
        ''' <value>
        '''     The name of the isoa.
        ''' </value>
        Public ReadOnly Property IsoaName As String Implements IPdfPage.IsoaName
            Get
                Return _item.ISOAName
            End Get
        End Property


        ''' <summary>
        '''     Gets the word list.
        ''' </summary>
        ''' <value>
        '''     The word list.
        ''' </value>
        Public ReadOnly Property WordList As IEnumerable(Of IPdfTextWord) Implements IPdfPage.WordList
            Get
                Dim itemWordList = _item.WordList
                Dim pdfTextWords As List(Of IPdfTextWord) = Nothing
                If itemWordList IsNot Nothing Then
                    pdfTextWords = New List(Of IPdfTextWord)()
                    For Each pdfTextWord In itemWordList
                        pdfTextWords.Add(New PdfTextWord(pdfTextWord))
                    Next pdfTextWord
                End If

                Return pdfTextWords
            End Get
        End Property

        ''' <summary>
        '''     Gets the images count.
        ''' </summary>
        ''' <value>
        '''     The images count.
        ''' </value>
        Public ReadOnly Property ImagesCount As Integer Implements IPdfPage.ImagesCount
            Get
                Return _item.ImagesCount
            End Get
        End Property

        ''' <summary>
        '''     Occurs when [render thumbnail finished].
        ''' </summary>
        Public Event RenderThumbnailFinished As EventHandler(Of RenderNotifyFinishedArgs) _
            Implements IPdfPage.RenderThumbnailFinished

        ''' <summary>
        '''     Extracts the text.
        ''' </summary>
        ''' <param name="rect">The rect.</param>
        ''' <returns></returns>
        Public Function ExtractText(rect As Rectangle) As String Implements IPdfPage.ExtractText
            Return _item.ExtractText(rect)
        End Function

        ''' <summary>
        '''     Gets the bitmap.
        ''' </summary>
        ''' <param name="dpi">The dpi.</param>
        ''' <returns></returns>
        Public Function GetBitmap(dpi As Double) As Bitmap Implements IPdfPage.GetBitmap
            Return _item.GetBitmap(dpi)
        End Function

        ''' <summary>
        '''     Gets the bitmap.
        ''' </summary>
        ''' <param name="dpi">The dpi.</param>
        ''' <param name="antialias">if set to <c>true</c> [antialias].</param>
        ''' <returns></returns>
        Public Function GetBitmap(dpi As Double, antialias As Boolean) As Bitmap Implements IPdfPage.GetBitmap
            Return _item.GetBitmap(dpi, antialias)
        End Function

        ''' <summary>
        '''     Gets the bitmap.
        ''' </summary>
        ''' <param name="width">The width.</param>
        ''' <param name="height">The height.</param>
        ''' <returns></returns>
        Public Function GetBitmap(width As Integer, height As Integer) As Bitmap Implements IPdfPage.GetBitmap
            Return _item.GetBitmap(width, height)
        End Function

        ''' <summary>
        '''     Gets the bitmap.
        ''' </summary>
        ''' <param name="width">The width.</param>
        ''' <param name="height">The height.</param>
        ''' <param name="antialias">if set to <c>true</c> [antialias].</param>
        ''' <returns></returns>
        Public Function GetBitmap(width As Integer, height As Integer, antialias As Boolean) As Bitmap _
            Implements IPdfPage.GetBitmap
            Return _item.GetBitmap(width, height, antialias)
        End Function

        ''' <summary>
        '''     Gets the image.
        ''' </summary>
        ''' <param name="index">The index.</param>
        ''' <returns></returns>
        Public Function GetImage(index As Integer) As Image Implements IPdfPage.GetImage
            Return _item.GetImage(index)
        End Function

        ''' <summary>
        '''     Determines whether the specified x has text.
        ''' </summary>
        ''' <param name="x">The x.</param>
        ''' <param name="y">The y.</param>
        ''' <returns>
        '''     <c>true</c> if the specified x has text; otherwise, <c>false</c>.
        ''' </returns>
        Public Function HasText(x As Integer, y As Integer) As Boolean Implements IPdfPage.HasText
            Return _item.HasText(x, y)
        End Function

        ''' <summary>
        '''     Loads the thumbnail.
        ''' </summary>
        ''' <param name="width">The width.</param>
        ''' <param name="height">The height.</param>
        ''' <returns></returns>
        Public Function LoadThumbnail(width As Integer, height As Integer) As Bitmap Implements IPdfPage.LoadThumbnail
            Return _item.LoadThumbnail(width, height)
        End Function

        ''' <summary>
        '''     Items the render thumbnail finished.
        ''' </summary>
        ''' <param name="page">The page.</param>
        ''' <param name="bSuccesss">if set to <c>true</c> [b successs].</param>
        Private Sub _item_RenderThumbnailFinished(page As Integer, bSuccesss As Boolean)
            RenderThumbnailFinishedEvent?.Invoke(Me, New RenderNotifyFinishedArgs(page, bSuccesss))
        End Sub
    End Class
End Namespace