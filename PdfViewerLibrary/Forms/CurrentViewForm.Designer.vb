Namespace PdfViewerLibrary.Forms
	Partial Public Class CurrentViewForm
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
			Me.pictureBox = New System.Windows.Forms.PictureBox()
			CType(Me.pictureBox, System.ComponentModel.ISupportInitialize).BeginInit()
			Me.SuspendLayout()
			' 
			' pictureBox
			' 
			Me.pictureBox.BackColor = System.Drawing.Color.White
			Me.pictureBox.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle
			Me.pictureBox.Location = New System.Drawing.Point(22, 12)
			Me.pictureBox.Name = "pictureBox"
			Me.pictureBox.Size = New System.Drawing.Size(164, 214)
			Me.pictureBox.TabIndex = 0
			Me.pictureBox.TabStop = False
			' 
			' frmCurrentView
			' 
			Me.AutoScaleDimensions = New System.Drawing.SizeF(6F, 13F)
			Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
			Me.ClientSize = New System.Drawing.Size(209, 243)
			Me.Controls.Add(Me.pictureBox)
			Me.Name = "frmCurrentView"
			Me.Text = "frmCurrentView"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.Load += new System.EventHandler(this.frmCurrentView_Load);
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.Resize += new System.EventHandler(this.frmCurrentView_Resize);
			CType(Me.pictureBox, System.ComponentModel.ISupportInitialize).EndInit()
			Me.ResumeLayout(False)

		End Sub

		#End Region

		Private pictureBox As System.Windows.Forms.PictureBox
	End Class
End Namespace