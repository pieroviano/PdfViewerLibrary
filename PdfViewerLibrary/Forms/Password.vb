Imports System
Imports System.Windows.Forms

Namespace PdfViewerLibrary.Forms
    ''' <summary>
    '''     Password class
    ''' </summary>
    ''' <seealso cref="System.Windows.Forms.Form" />
    Partial Public Class Password
        Inherits Form

        ''' <summary>
        '''     Initializes a new instance of the <see cref="Password" /> class.
        ''' </summary>
        Public Sub New()
            InitializeComponent()
        End Sub

        ''' <summary>
        '''     Gets the user password.
        ''' </summary>
        ''' <value>
        '''     The user password.
        ''' </value>
        Public ReadOnly Property UserPassword As String
            Get
                Return txtUserPwd.Text
            End Get
        End Property

        ''' <summary>
        '''     Gets the owner password.
        ''' </summary>
        ''' <value>
        '''     The owner password.
        ''' </value>
        Public ReadOnly Property OwnerPassword As String
            Get
                Return txtOwnPwd.Text
            End Get
        End Property

        Private Sub cmdAccept_Click(sender As Object, e As EventArgs) Handles cmdAccept.Click
            DialogResult = DialogResult.OK
            Close()
        End Sub
    End Class
End Namespace