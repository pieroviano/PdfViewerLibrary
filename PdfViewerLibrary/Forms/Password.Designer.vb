Namespace PdfViewerLibrary.Forms
	Partial Public Class Password
		''' <summary>
		''' Required designer variable.
		''' </summary>
		Private components As System.ComponentModel.IContainer = Nothing

		''' <summary>
		''' Clean up any resources being used.
		''' </summary>
		''' <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
		Protected Overrides Sub Dispose(ByVal disposing As Boolean)
			If disposing AndAlso (components IsNot Nothing) Then
				components.Dispose()
			End If
			MyBase.Dispose(disposing)
		End Sub

		#Region "Windows Form Designer generated code"

		''' <summary>
		''' Required method for Designer support - do not modify
		''' the contents of this method with the code editor.
		''' </summary>
		Private Sub InitializeComponent()
			Dim resources As New System.ComponentModel.ComponentResourceManager(GetType(Password))
			Me.txtUserPwd = New System.Windows.Forms.TextBox()
			Me.txtOwnPwd = New System.Windows.Forms.TextBox()
			Me.label1 = New System.Windows.Forms.Label()
			Me.label2 = New System.Windows.Forms.Label()
			Me.cmdAccept = New System.Windows.Forms.Button()
			Me.cmCancel = New System.Windows.Forms.Button()
			Me.SuspendLayout()
			' 
			' txtUserPwd
			' 
			resources.ApplyResources(Me.txtUserPwd, "txtUserPwd")
			Me.txtUserPwd.Name = "txtUserPwd"
			' 
			' txtOwnPwd
			' 
			resources.ApplyResources(Me.txtOwnPwd, "txtOwnPwd")
			Me.txtOwnPwd.Name = "txtOwnPwd"
			' 
			' label1
			' 
			resources.ApplyResources(Me.label1, "label1")
			Me.label1.Name = "label1"
			' 
			' label2
			' 
			resources.ApplyResources(Me.label2, "label2")
			Me.label2.Name = "label2"
			' 
			' cmdAccept
			' 
			resources.ApplyResources(Me.cmdAccept, "cmdAccept")
			Me.cmdAccept.Image = My.Resources.button_ok
			Me.cmdAccept.Name = "cmdAccept"
			Me.cmdAccept.UseVisualStyleBackColor = True
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.cmdAccept.Click += new System.EventHandler(this.cmdAccept_Click);
			' 
			' cmCancel
			' 
			resources.ApplyResources(Me.cmCancel, "cmCancel")
			Me.cmCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel
			Me.cmCancel.Image = My.Resources.cancel_16
			Me.cmCancel.Name = "cmCancel"
			Me.cmCancel.UseVisualStyleBackColor = True
			' 
			' frmPassword
			' 
			Me.AcceptButton = Me.cmdAccept
			resources.ApplyResources(Me, "$this")
			Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
			Me.CancelButton = Me.cmCancel
			Me.ControlBox = False
			Me.Controls.Add(Me.cmCancel)
			Me.Controls.Add(Me.cmdAccept)
			Me.Controls.Add(Me.label2)
			Me.Controls.Add(Me.label1)
			Me.Controls.Add(Me.txtOwnPwd)
			Me.Controls.Add(Me.txtUserPwd)
			Me.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog
			Me.Name = "frmPassword"
			Me.ResumeLayout(False)
			Me.PerformLayout()

		End Sub

		#End Region

		Private txtUserPwd As System.Windows.Forms.TextBox
		Private txtOwnPwd As System.Windows.Forms.TextBox
		Private label1 As System.Windows.Forms.Label
		Private label2 As System.Windows.Forms.Label
		Private WithEvents cmdAccept As System.Windows.Forms.Button
		Private cmCancel As System.Windows.Forms.Button
	End Class
End Namespace