Namespace PdfViewerLibrary.Forms
	Partial Public Class Search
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
			Dim resources As New System.ComponentModel.ComponentResourceManager(GetType(Search))
			Me.txtSearch = New System.Windows.Forms.TextBox()
			Me.label1 = New System.Windows.Forms.Label()
			Me.btnSearch = New System.Windows.Forms.Button()
			Me.btnSearchNext = New System.Windows.Forms.Button()
			Me.btnCancelSearch = New System.Windows.Forms.Button()
			Me.chkWholeWord = New System.Windows.Forms.CheckBox()
			Me.chkSearchUp = New System.Windows.Forms.CheckBox()
			Me.chkFullSearch = New System.Windows.Forms.CheckBox()
			Me.chkMatchCase = New System.Windows.Forms.CheckBox()
			Me.SuspendLayout()
			' 
			' txtSearch
			' 
			resources.ApplyResources(Me.txtSearch, "txtSearch")
			Me.txtSearch.Name = "txtSearch"
			' 
			' label1
			' 
			resources.ApplyResources(Me.label1, "label1")
			Me.label1.Name = "label1"
			' 
			' btnSearch
			' 
			resources.ApplyResources(Me.btnSearch, "btnSearch")
			Me.btnSearch.Name = "btnSearch"
			Me.btnSearch.UseVisualStyleBackColor = True
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.btnSearch.Click += new System.EventHandler(this.btnSearch_Click);
			' 
			' btnSearchNext
			' 
			resources.ApplyResources(Me.btnSearchNext, "btnSearchNext")
			Me.btnSearchNext.Name = "btnSearchNext"
			Me.btnSearchNext.UseVisualStyleBackColor = True
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.btnSearchNext.Click += new System.EventHandler(this.btnSearchNext_Click);
			' 
			' btnCancelSearch
			' 
			Me.btnCancelSearch.DialogResult = System.Windows.Forms.DialogResult.Cancel
			Me.btnCancelSearch.Image = My.Resources.cancel_16
			resources.ApplyResources(Me.btnCancelSearch, "btnCancelSearch")
			Me.btnCancelSearch.Name = "btnCancelSearch"
			Me.btnCancelSearch.UseVisualStyleBackColor = True
			' 
			' chkWholeWord
			' 
			resources.ApplyResources(Me.chkWholeWord, "chkWholeWord")
			Me.chkWholeWord.Name = "chkWholeWord"
			Me.chkWholeWord.UseVisualStyleBackColor = True
			' 
			' chkSearchUp
			' 
			resources.ApplyResources(Me.chkSearchUp, "chkSearchUp")
			Me.chkSearchUp.Name = "chkSearchUp"
			Me.chkSearchUp.UseVisualStyleBackColor = True
			' 
			' chkFullSearch
			' 
			resources.ApplyResources(Me.chkFullSearch, "chkFullSearch")
			Me.chkFullSearch.Checked = True
			Me.chkFullSearch.CheckState = System.Windows.Forms.CheckState.Checked
			Me.chkFullSearch.Name = "chkFullSearch"
			Me.chkFullSearch.UseVisualStyleBackColor = True
			' 
			' chkMatchCase
			' 
			resources.ApplyResources(Me.chkMatchCase, "chkMatchCase")
			Me.chkMatchCase.Name = "chkMatchCase"
			Me.chkMatchCase.UseVisualStyleBackColor = True
			' 
			' frmSearch
			' 
			resources.ApplyResources(Me, "$this")
			Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
			Me.CancelButton = Me.btnCancelSearch
			Me.Controls.Add(Me.chkFullSearch)
			Me.Controls.Add(Me.chkSearchUp)
			Me.Controls.Add(Me.chkMatchCase)
			Me.Controls.Add(Me.chkWholeWord)
			Me.Controls.Add(Me.btnCancelSearch)
			Me.Controls.Add(Me.btnSearchNext)
			Me.Controls.Add(Me.btnSearch)
			Me.Controls.Add(Me.label1)
			Me.Controls.Add(Me.txtSearch)
			Me.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog
			Me.MaximizeBox = False
			Me.MinimizeBox = False
			Me.Name = "frmSearch"
			Me.ResumeLayout(False)
			Me.PerformLayout()

		End Sub

		#End Region

		Private txtSearch As System.Windows.Forms.TextBox
		Private label1 As System.Windows.Forms.Label
		Private WithEvents btnSearch As System.Windows.Forms.Button
		Private WithEvents btnSearchNext As System.Windows.Forms.Button
		Private btnCancelSearch As System.Windows.Forms.Button
		Private chkWholeWord As System.Windows.Forms.CheckBox
		Private chkSearchUp As System.Windows.Forms.CheckBox
		Private chkFullSearch As System.Windows.Forms.CheckBox
		Private chkMatchCase As System.Windows.Forms.CheckBox
	End Class
End Namespace