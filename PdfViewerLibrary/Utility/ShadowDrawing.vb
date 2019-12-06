Imports System.Drawing
Imports System.Drawing.Drawing2D

Namespace PdfViewerLibrary.Utility
    ''' <summary>
    '''     ShadowDrawing class
    ''' </summary>
    Public Class ShadowDrawing
        Private Shared ReadOnly shadowSize As Integer = 5
        Private Shared ReadOnly shadowMargin As Integer = 2

        ' static for good performance 
        Private Shared ReadOnly ShadowDownRight As Image = New Bitmap(My.Resources.tshadowdownright)
        Private Shared ReadOnly ShadowDownLeft As Image = New Bitmap(My.Resources.tshadowdownleft)
        Private Shared ReadOnly ShadowDown As Image = New Bitmap(My.Resources.tshadowdown)
        Private Shared ReadOnly ShadowRight As Image = New Bitmap(My.Resources.tshadowright)
        Private Shared ReadOnly ShadowTopRight As Image = New Bitmap(My.Resources.tshadowtopright)

        ''' <summary>
        '''     Draws the border bottom.
        ''' </summary>
        ''' <param name="g">The g.</param>
        ''' <param name="p">The p.</param>
        Public Shared Sub DrawBorderBottom(g As Graphics, p As Point)
        End Sub

        ''' <summary>
        '''     Draws the border down right.
        ''' </summary>
        ''' <param name="g">The g.</param>
        ''' <param name="p">The p.</param>
        Public Shared Sub DrawBorderDownRight(g As Graphics, p As Point)
        End Sub

        ''' <summary>
        '''     Draws the border left.
        ''' </summary>
        ''' <param name="g">The g.</param>
        ''' <param name="p">The p.</param>
        Public Shared Sub DrawBorderLeft(g As Graphics, p As Point)
        End Sub

        ''' <summary>
        '''     Draws the border right.
        ''' </summary>
        ''' <param name="g">The g.</param>
        ''' <param name="p">The p.</param>
        Public Shared Sub DrawBorderRight(g As Graphics, p As Point)
        End Sub

        ''' <summary>
        '''     Draws the border top right.
        ''' </summary>
        ''' <param name="g">The g.</param>
        ''' <param name="p">The p.</param>
        Public Shared Sub DrawBorderTopRight(g As Graphics, p As Point)
        End Sub

        ''' <summary>
        '''     Draws the shadow.
        ''' </summary>
        ''' <param name="g">The g.</param>
        ''' <param name="r">The r.</param>
        Public Shared Sub DrawShadow(g As Graphics, r As Rectangle)
            r.Offset(shadowSize, shadowSize)
            Dim shadowRightBrush = New TextureBrush(ShadowRight, WrapMode.Tile)
            Dim shadowDownBrush = New TextureBrush(ShadowDown, WrapMode.Tile)

            ' Translate (move) the brushes so the top or left of the image matches the top or left of the
            ' area where it's drawed. If you don't understand why this is necessary, comment it out. 
            ' Hint: The tiling would start at 0,0 of the control, so the shadows will be offset a little.
            'shadowDownBrush.TranslateTransform(0, r.Height - shadowSize);
            'shadowRightBrush.TranslateTransform(r.Width - shadowSize, 0);
            shadowDownBrush.TranslateTransform(0, r.Height + r.Y - shadowSize)
            shadowRightBrush.TranslateTransform(r.Width + r.X - shadowSize, 0)

            ' Define the rectangles that will be filled with the brush.
            ' (where the shadow is drawn)

            Dim shadowDownRectangle = New Rectangle(r.X + shadowSize + shadowMargin, r.Y + r.Height - shadowSize,
                                                    r.Width - (2*shadowSize + shadowMargin), shadowSize)


            Dim shadowRightRectangle = New Rectangle(r.Width - shadowSize + r.X, shadowSize + shadowMargin + r.Y,
                                                     shadowSize, r.Height - (shadowSize*2 + shadowMargin))

            ' And draw the shadow on the right and at the bottom.
            g.FillRectangle(shadowDownBrush, shadowDownRectangle)
            g.FillRectangle(shadowRightBrush, shadowRightRectangle)

            ' Now for the corners, draw the 3 5x5 pixel images.
            g.DrawImage(ShadowTopRight,
                        New Rectangle(r.Width - shadowSize + r.X, shadowMargin + r.Y, shadowSize, shadowSize))
            g.DrawImage(ShadowDownRight,
                        New Rectangle(r.Width - shadowSize + r.X, r.Height - shadowSize + r.Y, shadowSize, shadowSize))
            g.DrawImage(ShadowDownLeft,
                        New Rectangle(shadowMargin + r.X, r.Height - shadowSize + r.Y, shadowSize, shadowSize))


            ' Memory efficiency
            shadowDownBrush.Dispose()
            shadowRightBrush.Dispose()

            shadowDownBrush = Nothing
            shadowRightBrush = Nothing
        End Sub
    End Class
End Namespace