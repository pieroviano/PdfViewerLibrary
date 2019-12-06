Imports System
Imports System.Drawing
Imports System.Drawing.Imaging
Imports System.Runtime.InteropServices

Namespace PdfViewerLibrary.Utility
    ''' <summary>
    '''     PrintingUtils class
    ''' </summary>
    Public Class PrintingUtils
        ''' <summary>
        '''     Colors to grey.
        ''' </summary>
        ''' <param name="c">The c.</param>
        ''' <returns></returns>
        Public Shared Function ColorToGrey(c As Color) As Color
            Dim lum = CInt(Math.Truncate(c.R*0.3 + c.G*0.59 + c.B*0.11))
            Return Color.FromArgb(lum, lum, lum)
        End Function

        ''' <summary>
        ''' </summary>
        ''' <param name="Bitmap"></param>
        ''' <returns></returns>
        Public Shared Function GrayScale(Bitmap As Bitmap) As Bitmap
'INSTANT VB NOTE: The variable bitmap was renamed since Visual Basic will not allow local variables with the same name as parameters or other local variables:
            Dim bitmap_Renamed = DirectCast(Drawing.Bitmap.Clone(), Bitmap)

            Dim color As Color

            For i = 0 To bitmap_Renamed.Width - 1
                For j = 0 To bitmap_Renamed.Height - 1
                    color = bitmap_Renamed.GetPixel(i, j)
                    color = ColorToGrey(color)
                    Drawing.Bitmap.SetPixel(i, j, color)
                Next j
            Next i

            Return Bitmap
        End Function

        ''' <summary>
        '''     Images to raw.
        ''' </summary>
        ''' <param name="bmBitmap">The bm bitmap.</param>
        ''' <returns></returns>
        Public Shared Function ImageToRaw(bmBitmap As Bitmap) As String
            Dim raw As BitmapData = Nothing 'used to get  attributes of the image
            Dim rawImage() As Byte = Nothing 'the image as a byte[]

            Try
                If bmBitmap.PixelFormat <> PixelFormat.Format1bppIndexed Then
                    bmBitmap = MonoChrome(bmBitmap, False)
                End If

                ''Freeze the image in memory
                raw = bmBitmap.LockBits(New Rectangle(0, 0, bmBitmap.Width, bmBitmap.Height), ImageLockMode.ReadOnly,
                                        PixelFormat.Format1bppIndexed)
                Dim size = raw.Height*raw.Stride
                rawImage = New Byte(size - 1) {}

                'Copy the image into the byte()
                Marshal.Copy(raw.Scan0, rawImage, 0, size)
                Return HexEncoding.ToString(rawImage)
            Finally
                If raw IsNot Nothing Then
                    bmBitmap.UnlockBits(raw)
                End If
            End Try
        End Function

        ''' <summary>
        '''     Mono chrome.
        ''' </summary>
        ''' <param name="imgSource">The img source.</param>
        ''' <param name="inverted">if set to <c>true</c> [inverted].</param>
        ''' <returns></returns>
        Public Shared Function MonoChrome(imgSource As Bitmap, inverted As Boolean) As Bitmap
            Dim rect = New Rectangle(0, 0, imgSource.Width, imgSource.Height)
            Dim imgDest = New Bitmap(imgSource.Width, imgSource.Height, PixelFormat.Format1bppIndexed)
            Dim bmdo = imgSource.LockBits(rect, ImageLockMode.ReadOnly, imgSource.PixelFormat)
            Dim bmdd = imgDest.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format1bppIndexed)

            For y = 0 To imgDest.Height - 1
                For x = 0 To imgDest.Width - 1
                    Dim index = y*bmdo.Stride + x*BitsPerPixel(imgSource)/8
                    Dim color = Drawing.Color.FromArgb(Marshal.ReadByte(bmdo.Scan0, index + 2),
                                                       Marshal.ReadByte(bmdo.Scan0, index + 1),
                                                       Marshal.ReadByte(bmdo.Scan0, index))
                    If _
                        Not inverted AndAlso color.GetBrightness() > 0.55F OrElse
                        inverted AndAlso inverted AndAlso color.GetBrightness() < 0.55F Then
                        SetIndexedPixel(x, y, bmdd, True)
                    End If
                Next x
            Next y

            imgDest.UnlockBits(bmdd)
            imgSource.UnlockBits(bmdo)
            Return imgDest
        End Function

        ''' <summary>
        '''     Obtener una imagen desde la informacion RAW en formato hexadecimal
        ''' </summary>
        ''' <param name="hexRaw">RAW en hexadecimal</param>
        ''' <param name="pixelFormat">Profundidad en bits</param>
        ''' <param name="size">Tama�o de la imagen (ancho x alto)</param>
        ''' <returns>Imagen creada</returns>
        Public Shared Function RawToImage(hexRaw As String, pixelFormat As PixelFormat, size As Size) As Bitmap
            Dim bmp As Bitmap = Nothing
            Dim bd As BitmapData = Nothing
            Try
                Dim discarded = 0
                Dim raw = HexEncoding.GetBytes(hexRaw, discarded)
                bmp = New Bitmap(size.Width, size.Height, pixelFormat)
                bd = bmp.LockBits(New Rectangle(Point.Empty, size), ImageLockMode.WriteOnly, pixelFormat)
                Marshal.Copy(raw, 0, bd.Scan0, raw.Length)
                Return bmp
            Finally
                If bd IsNot Nothing Then
                    bmp.UnlockBits(bd)
                End If
            End Try
        End Function

        ''' <summary>
        '''     Cambiar tama�o de imagen, utiliza metodos nativos de GDI+
        ''' </summary>
        ''' <param name="bitmap"></param>
        ''' <param name="newSize"></param>
        ''' <returns></returns>
        Public Shared Function ResizeBitmap(bitmap As Bitmap, newSize As SizeF) As Bitmap
            Dim result = New Bitmap(CInt(newSize.Width), CInt(newSize.Height))
            Using g = Graphics.FromImage(result)
                g.DrawImage(bitmap, 0, 0, newSize.Width, newSize.Height)
            End Using

            Return result
        End Function

        ''' <summary>
        '''     Bitses the per pixel.
        ''' </summary>
        ''' <param name="img">The img.</param>
        ''' <returns></returns>
        ''' <exception cref="System.Exception">Resources.UIStrings.ErrorUnsoportedPixelFormat</exception>
        Private Shared Function BitsPerPixel(img As Bitmap) As Integer
            Select Case img.PixelFormat
                Case PixelFormat.Format8bppIndexed
                    Return 8
                Case PixelFormat.Format32bppRgb, PixelFormat.Format32bppArgb
                    Return 32
                Case PixelFormat.Format16bppArgb1555, PixelFormat.Format16bppGrayScale, PixelFormat.Format16bppRgb555,
                    PixelFormat.Format16bppRgb565
                    Return 16
                Case PixelFormat.Format48bppRgb
                    Return 48
                Case PixelFormat.Format4bppIndexed
                    Return 4
                Case PixelFormat.Format1bppIndexed
                    Return 1
                Case PixelFormat.Format24bppRgb
                    Return 24
                Case Else
                    Throw New Exception("Resources.UIStrings.ErrorUnsoportedPixelFormat")
            End Select
        End Function

        ''' <summary>
        '''     Sets the indexed pixel.
        ''' </summary>
        ''' <param name="x">The x.</param>
        ''' <param name="y">The y.</param>
        ''' <param name="bmd">The BMD.</param>
        ''' <param name="pixel">if set to <c>true</c> [pixel].</param>
        Private Shared Sub SetIndexedPixel(x As Integer, y As Integer, bmd As BitmapData, pixel As Boolean)
            Dim index = y*bmd.Stride + (x >> 3)
            Dim p = Marshal.ReadByte(bmd.Scan0, index)
            Dim mask = CByte(&H80 >> (x And &H7))
            If pixel Then
                p = CByte(p Or mask)
            Else
                p = CByte(p And CByte(mask Xor &HFF))
            End If

            Marshal.WriteByte(bmd.Scan0, index, p)
        End Sub
    End Class
End Namespace