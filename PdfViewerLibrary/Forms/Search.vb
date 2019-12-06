Imports System
Imports System.Windows.Forms

Namespace PdfViewerLibrary.Forms
    ''' <summary>
    '''     Search class
    ''' </summary>
    ''' <seealso cref="System.Windows.Forms.Form" />
    Partial Public Class Search
        Inherits Form

        Private ReadOnly _callback As EventHandler(Of SearchArgs)
        Private _fromBegin As Boolean = True

        ''' <summary>
        '''     Initializes a new instance of the <see cref="Search" /> class.
        ''' </summary>
        ''' <param name="callback">The callback.</param>
        Public Sub New(callback As EventHandler(Of SearchArgs))
            InitializeComponent()
            _callback = callback
            AddHandler Load, AddressOf frmSearch_Load
            AddHandler FormClosing, AddressOf frmSearch_FormClosing
        End Sub

        ''' <summary>
        '''     Handles the KeyUp event of the HookManager control.
        ''' </summary>
        ''' <param name="sender">The source of the event.</param>
        ''' <param name="e">The <see cref="KeyEventArgs" /> instance containing the event data.</param>
        Public Sub HookManager_KeyUp(sender As Object, e As KeyEventArgs)
            If e.KeyCode = Keys.Return Then
                btnSearch.PerformClick()
            ElseIf e.KeyCode = Keys.F3 Then
                btnSearchNext.PerformClick()
            End If
        End Sub

        Private Sub btnSearch_Click(sender As Object, e As EventArgs) Handles btnSearch.Click
            _callback?.Invoke(sender,
                              New SearchArgs(txtSearch.Text, True, chkMatchCase.Checked, chkFullSearch.Checked, False,
                                             chkSearchUp.Checked, chkWholeWord.Checked))
        End Sub

        Private Sub btnSearchNext_Click(sender As Object, e As EventArgs) Handles btnSearchNext.Click
            Dim res = 0
            If _callback IsNot Nothing Then
                Dim searchArgs = New SearchArgs(txtSearch.Text, _fromBegin, chkMatchCase.Checked, chkFullSearch.Checked,
                                                True, chkSearchUp.Checked, chkWholeWord.Checked)
                _callback.Invoke(sender, searchArgs)
                res = searchArgs.ReturnValue
            End If

            _fromBegin = False
            If res = 0 Then
                If _
                    MessageBox.Show("No result found. Do you want to start from beginning?", Text,
                                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.Yes Then
                    _fromBegin = True
                    btnSearch.PerformClick()
                End If
            End If
        End Sub

        Private Sub frmSearch_FormClosing(sender As Object, e As FormClosingEventArgs)
            '   Gma.UserActivityMonitor.HookManager.KeyUp -= new KeyEventHandler(HookManager_KeyUp);
        End Sub

        Private Sub frmSearch_Load(sender As Object, e As EventArgs)
            ' Gma.UserActivityMonitor.HookManager.KeyUp += new KeyEventHandler(HookManager_KeyUp);
        End Sub
    End Class
End Namespace