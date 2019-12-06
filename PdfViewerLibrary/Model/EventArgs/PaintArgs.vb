Imports System.Drawing

Namespace PdfViewerLibrary.Model.EventArgs
    Public Class PaintArgs
        Inherits System.EventArgs

        ''' <summary>
        '''     PaintControlHandler delegate
        ''' </summary>
        ''' <param name="view">The view.</param>
        ''' <param name="location">The location.</param>
        ''' <param name="g">The g.</param>
        Public Sub New(view As Rectangle, location As Point, g As Graphics)
            Me.View = view
            Me.Location = location
            Me.G = g
        End Sub

        ''' <summary>
        '''     Gets the g.
        ''' </summary>
        ''' <value>
        '''     The g.
        ''' </value>
        Public ReadOnly Property G As Graphics

        ''' <summary>
        '''     Gets the location.
        ''' </summary>
        ''' <value>
        '''     The location.
        ''' </value>
        Public ReadOnly Property Location As Point

        ''' <summary>
        '''     Gets the view.
        ''' </summary>
        ''' <value>
        '''     The view.
        ''' </value>
        Public ReadOnly Property View As Rectangle
    End Class
End Namespace