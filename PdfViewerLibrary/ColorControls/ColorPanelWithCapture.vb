Imports System
Imports System.ComponentModel
Imports System.Windows.Forms

Namespace PdfViewerLibrary.ColorControls
    ''' <summary>
    '''     This internal class adds mouse capture to the ColorPanel
    '''     so we can close the containing modal dialog 'ColorPanelForm'
    '''     appropriately.
    ''' </summary>
    Friend Class ColorPanelWithCapture
        Inherits ColorPanel

        Private ReadOnly components As IContainer = Nothing
        Private _parentWidth As Integer = 300

        Public Sub New()
            ' This call is required by the Windows Form Designer.
            InitializeComponent()

            ' TODO: Add any initialization after the InitializeComponent call
        End Sub

        Friend WriteOnly Property ParentWidth As Integer
            Set
                _parentWidth = value
                AutoSizePanel()
            End Set
        End Property

        ''' <summary>
        '''     Clean up any resources being used.
        ''' </summary>
        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                If components IsNot Nothing Then
                    components.Dispose()
                End If
            End If

            MyBase.Dispose(disposing)
        End Sub

        ''' <summary>
        '''     Override the base class preferred width to be that of the
        '''     our parent ColorPicker control.
        ''' </summary>
        ''' <returns></returns>
        Protected Overrides Function GetPreferredWidth() As Integer
            Return _parentWidth
        End Function

        Protected Overridable Sub OnClosePanel()
            RaiseEvent PanelClosing(Me, New EventArgs())
        End Sub

        ''' <summary>
        '''     Overrides OnGotFocus in order to grab Mouse Capture.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnGotFocus(e As EventArgs)
            MyBase.OnGotFocus(e)

            Capture = True
        End Sub

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)

            If e.KeyCode = Keys.Escape Then
                OnClosePanel()
            End If
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)

            If Capture Then
                If Not ClientRectangle.Contains(e.X, e.Y) Then
                    OnClosePanel()
                End If
            End If
        End Sub

        Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
            MyBase.OnMouseUp(e)

            ' For some reason OnMouseUp outside of the client area
            ' cancels mouse capture, so we need to take it again
            Capture = True
        End Sub

        <Browsable(True)>
        <Category("ColorPanel")>
        Friend Event PanelClosing As EventHandler

#Region "Designer generated code"

        ''' <summary>
        '''     Required method for Designer support - do not modify
        '''     the contents of this method with the code editor.
        ''' </summary>
        Private Sub InitializeComponent()
            ' 
            ' ColorPanelWithCapture
            ' 
            Me.Name = "ColorPanelWithCapture"
        End Sub

#End Region
    End Class
End Namespace