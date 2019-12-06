Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging

Namespace PdfViewerLibrary.Utility
    ''' <summary>
    '''     GdiUtils class
    ''' </summary>
    Public Class GdiUtils
        ''' <summary>
        '''     Crops the specified img photo.
        ''' </summary>
        ''' <param name="imgPhoto">The img photo.</param>
        ''' <param name="width">The width.</param>
        ''' <param name="height">The height.</param>
        ''' <param name="anchor">The anchor.</param>
        ''' <returns></returns>
        Public Shared Function Crop(imgPhoto As Image, width As Integer, height As Integer, anchor As AnchorPosition) _
            As Image
            Dim sourceWidth = imgPhoto.Width
            Dim sourceHeight = imgPhoto.Height
            Dim sourceX = 0
            Dim sourceY = 0
            Dim destX = 0
            Dim destY = 0

            Dim nPercent As Single = 0
            Dim nPercentW As Single = 0
            Dim nPercentH As Single = 0

            nPercentW = width/CSng(sourceWidth)
            nPercentH = height/CSng(sourceHeight)

            If nPercentH < nPercentW Then
                nPercent = nPercentW
                Select Case anchor
                    Case AnchorPosition.Top
                        destY = 0
                    Case AnchorPosition.Bottom
                        destY = CInt(Math.Truncate(height - sourceHeight*nPercent))
                    Case Else
                        destY = CInt(Math.Truncate((height - sourceHeight*nPercent)/2))
                End Select
            Else
                nPercent = nPercentH
                Select Case anchor
                    Case AnchorPosition.Left
                        destX = 0
                    Case AnchorPosition.Right
                        destX = CInt(Math.Truncate(width - sourceWidth*nPercent))
                    Case Else
                        destX = CInt(Math.Truncate((width - sourceWidth*nPercent)/2))
                End Select
            End If

            Dim destWidth = CInt(Math.Truncate(sourceWidth*nPercent))
            Dim destHeight = CInt(Math.Truncate(sourceHeight*nPercent))

            Dim bmPhoto = New Bitmap(width, height, PixelFormat.Format24bppRgb)
            bmPhoto.SetResolution(imgPhoto.HorizontalResolution, imgPhoto.VerticalResolution)

            Dim grPhoto = Graphics.FromImage(bmPhoto)
            grPhoto.InterpolationMode = InterpolationMode.HighQualityBicubic

            grPhoto.DrawImage(imgPhoto, New Rectangle(destX, destY, destWidth, destHeight),
                              New Rectangle(sourceX, sourceY, sourceWidth, sourceHeight), GraphicsUnit.Pixel)

            grPhoto.Dispose()
            Return bmPhoto
        End Function
    End Class
End Namespace