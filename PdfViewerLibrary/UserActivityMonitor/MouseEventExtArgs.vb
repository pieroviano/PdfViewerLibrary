Imports System.Windows.Forms

Namespace PdfViewerLibrary.UserActivityMonitor
    ''' <summary>
    '''     Provides data for the MouseClickExt and MouseMoveExt events. It also provides a property Handled.
    '''     Set this property to <b>true</b> to prevent further processing of the event in other applications.
    ''' </summary>
    Public Class MouseEventExtArgs
        Inherits MouseEventArgs

        ''' <summary>
        '''     Initializes a new instance of the MouseEventArgs class.
        ''' </summary>
        ''' <param name="buttons">One of the MouseButtons values indicating which mouse button was pressed.</param>
        ''' <param name="clicks">The number of times a mouse button was pressed.</param>
        ''' <param name="x">The x-coordinate of a mouse click, in pixels.</param>
        ''' <param name="y">The y-coordinate of a mouse click, in pixels.</param>
        ''' <param name="delta">A signed count of the number of detents the wheel has rotated.</param>
        Public Sub New(buttons As MouseButtons, clicks As Integer, x As Integer, y As Integer, delta As Integer)
            MyBase.New(buttons, clicks, x, y, delta)
        End Sub

        ''' <summary>
        '''     Initializes a new instance of the MouseEventArgs class.
        ''' </summary>
        ''' <param name="e">An ordinary <see cref="MouseEventArgs" /> argument to be extended.</param>
        Friend Sub New(e As MouseEventArgs)
            MyBase.New(e.Button, e.Clicks, e.X, e.Y, e.Delta)
        End Sub

        ''' <summary>
        '''     Set this property to <b>true</b> inside your event handler to prevent further processing of the event in other
        '''     applications.
        ''' </summary>
        Public Property Handled As Boolean
    End Class
End Namespace