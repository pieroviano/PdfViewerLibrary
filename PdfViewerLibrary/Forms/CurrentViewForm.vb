Imports System
Imports System.Drawing
Imports System.Windows.Forms

Namespace PdfViewerLibrary.Forms
    ''' <summary>
    '''     CurrentViewForm class
    ''' </summary>
    ''' <seealso cref="System.Windows.Forms.Form" />
    Partial Public Class CurrentViewForm
        Inherits Form

        Private _bitmap As Bitmap
        Private _currentView As Rectangle
        Private _scale As Single
        Private _yesNo As Boolean

        ''' <summary>
        '''     Initializes a new instance of the <see cref="CurrentViewForm" /> class.
        ''' </summary>
        Public Sub New()
            InitializeComponent()
            Factor = CSng(pictureBox.Width)/pictureBox.Height
            _scale = 0
        End Sub

        ''' <summary>
        '''     Gets or sets the form scale.
        ''' </summary>
        ''' <value>
        '''     The form scale.
        ''' </value>
        Public Property FormScale As Single
            Get
                Return _scale
            End Get
            Set
                Dim tranFactor = value/_scale
                pictureBox.Width = CInt(Math.Truncate(_scale*tranFactor))
                pictureBox.Height = CInt(Math.Truncate(_scale*tranFactor))
                Width = pictureBox.Width + 30
                Height = pictureBox.Height + 30
                _scale = value
            End Set
        End Property

        ''' <summary>
        '''     Sets the size of the form.
        ''' </summary>
        ''' <value>
        '''     The size of the form.
        ''' </value>
        Public WriteOnly Property FormSize As Size
            Set
                If Math.Abs(_scale) < 0.0 Then
                    _scale = 1F
                End If

                pictureBox.Width = CInt(Math.Truncate(value.Width*_scale))
                pictureBox.Height = CInt(Math.Truncate(value.Height*_scale))
                Factor = CSng(value.Width)/value.Height

                _yesNo = True
                Width = pictureBox.Width + pictureBox.Left*3
                Height = pictureBox.Height + pictureBox.Top*6
                _yesNo = False
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the factor.
        ''' </summary>
        ''' <value>
        '''     The factor.
        ''' </value>
        Public Property Factor As Single

        ''' <summary>
        '''     Gets or sets the current view.
        ''' </summary>
        ''' <value>
        '''     The current view.
        ''' </value>
        Public Property CurrentView As Rectangle
            Get
                Return _currentView
            End Get
            Set
                _currentView = value
                _bitmap = New Bitmap(pictureBox.Width, pictureBox.Height)
                Using g = Graphics.FromImage(_bitmap)
                    g.Clear(Color.White)
                    Dim escaledView = New Rectangle(CInt(Math.Truncate(_currentView.X*_scale)),
                                                    CInt(Math.Truncate(_currentView.Y*_scale)),
                                                    CInt(Math.Truncate(_currentView.Width*_scale)),
                                                    CInt(Math.Truncate(_currentView.Height*_scale)))
                    g.DrawRectangle(Pens.Blue, Rectangle.Round(escaledView))
                End Using

                pictureBox.Image = _bitmap
                pictureBox.Refresh()
            End Set
        End Property

        Private Sub frmCurrentView_Load(sender As Object, e As EventArgs) Handles Me.Load
        End Sub

        Private Sub frmCurrentView_Resize(sender As Object, e As EventArgs) Handles Me.Resize
            If Not _yesNo Then
                Dim newWidth = Width - 2*pictureBox.Left
                Dim realWidth = CInt(Math.Truncate(pictureBox.Width/_scale))
                _scale = CSng(newWidth)/realWidth
                pictureBox.Width = newWidth
                pictureBox.Height = CInt(Math.Truncate(pictureBox.Width/Factor))
                _yesNo = True
                Width = pictureBox.Width + pictureBox.Left*3
                Height = pictureBox.Height + pictureBox.Top*6
                _yesNo = False
            End If
        End Sub
    End Class
End Namespace