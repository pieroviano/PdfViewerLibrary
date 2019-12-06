Namespace PdfViewerLibrary.Forms
	Partial Public Class ExportJpg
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
			Dim resources As New System.ComponentModel.ComponentResourceManager(GetType(ExportJpg))
			Me.label1 = New System.Windows.Forms.Label()
			Me.txtFileName = New System.Windows.Forms.TextBox()
			Me.cmdChoseFile = New System.Windows.Forms.Button()
			Me.groupBox1 = New System.Windows.Forms.GroupBox()
			Me.optPrintCurrent = New System.Windows.Forms.RadioButton()
			Me.udTopage = New System.Windows.Forms.NumericUpDown()
			Me.udFromPage = New System.Windows.Forms.NumericUpDown()
			Me.optFromPage = New System.Windows.Forms.RadioButton()
			Me.optPrintAll = New System.Windows.Forms.RadioButton()
			Me.label7 = New System.Windows.Forms.Label()
			Me.label5 = New System.Windows.Forms.Label()
			Me.udQuality = New System.Windows.Forms.NumericUpDown()
			Me.label4 = New System.Windows.Forms.Label()
			Me.label3 = New System.Windows.Forms.Label()
			Me.udResolution = New System.Windows.Forms.NumericUpDown()
			Me.label2 = New System.Windows.Forms.Label()
			Me.pgBar = New System.Windows.Forms.ProgressBar()
			Me.btnExport = New System.Windows.Forms.Button()
			Me.btnCancel = New System.Windows.Forms.Button()
			Me.dlgSave = New System.Windows.Forms.SaveFileDialog()
			Me.groupBox1.SuspendLayout()
			CType(Me.udTopage, System.ComponentModel.ISupportInitialize).BeginInit()
			CType(Me.udFromPage, System.ComponentModel.ISupportInitialize).BeginInit()
			CType(Me.udQuality, System.ComponentModel.ISupportInitialize).BeginInit()
			CType(Me.udResolution, System.ComponentModel.ISupportInitialize).BeginInit()
			Me.SuspendLayout()
			' 
			' label1
			' 
			Me.label1.AccessibleDescription = Nothing
			Me.label1.AccessibleName = Nothing
			resources.ApplyResources(Me.label1, "label1")
			Me.label1.Font = Nothing
			Me.label1.Name = "label1"
			' 
			' txtFileName
			' 
			Me.txtFileName.AccessibleDescription = Nothing
			Me.txtFileName.AccessibleName = Nothing
			resources.ApplyResources(Me.txtFileName, "txtFileName")
			Me.txtFileName.BackgroundImage = Nothing
			Me.txtFileName.Font = Nothing
			Me.txtFileName.Name = "txtFileName"
			' 
			' cmdChoseFile
			' 
			Me.cmdChoseFile.AccessibleDescription = Nothing
			Me.cmdChoseFile.AccessibleName = Nothing
			resources.ApplyResources(Me.cmdChoseFile, "cmdChoseFile")
			Me.cmdChoseFile.BackgroundImage = Nothing
			Me.cmdChoseFile.Font = Nothing
			Me.cmdChoseFile.Name = "cmdChoseFile"
			Me.cmdChoseFile.UseVisualStyleBackColor = True
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.cmdChoseFile.Click += new System.EventHandler(this.cmdChoseFile_Click);
			' 
			' groupBox1
			' 
			Me.groupBox1.AccessibleDescription = Nothing
			Me.groupBox1.AccessibleName = Nothing
			resources.ApplyResources(Me.groupBox1, "groupBox1")
			Me.groupBox1.BackgroundImage = Nothing
			Me.groupBox1.Controls.Add(Me.optPrintCurrent)
			Me.groupBox1.Controls.Add(Me.udTopage)
			Me.groupBox1.Controls.Add(Me.udFromPage)
			Me.groupBox1.Controls.Add(Me.optFromPage)
			Me.groupBox1.Controls.Add(Me.optPrintAll)
			Me.groupBox1.Controls.Add(Me.label7)
			Me.groupBox1.Controls.Add(Me.label5)
			Me.groupBox1.Controls.Add(Me.udQuality)
			Me.groupBox1.Controls.Add(Me.label4)
			Me.groupBox1.Controls.Add(Me.label3)
			Me.groupBox1.Controls.Add(Me.udResolution)
			Me.groupBox1.Controls.Add(Me.label2)
			Me.groupBox1.Font = Nothing
			Me.groupBox1.Name = "groupBox1"
			Me.groupBox1.TabStop = False
			' 
			' optPrintCurrent
			' 
			Me.optPrintCurrent.AccessibleDescription = Nothing
			Me.optPrintCurrent.AccessibleName = Nothing
			resources.ApplyResources(Me.optPrintCurrent, "optPrintCurrent")
			Me.optPrintCurrent.BackgroundImage = Nothing
			Me.optPrintCurrent.Font = Nothing
			Me.optPrintCurrent.Name = "optPrintCurrent"
			Me.optPrintCurrent.UseVisualStyleBackColor = True
			' 
			' udTopage
			' 
			Me.udTopage.AccessibleDescription = Nothing
			Me.udTopage.AccessibleName = Nothing
			resources.ApplyResources(Me.udTopage, "udTopage")
			Me.udTopage.Font = Nothing
			Me.udTopage.Minimum = New Decimal(New Integer() { 1, 0, 0, 0})
			Me.udTopage.Name = "udTopage"
			Me.udTopage.Value = New Decimal(New Integer() { 1, 0, 0, 0})
			' 
			' udFromPage
			' 
			Me.udFromPage.AccessibleDescription = Nothing
			Me.udFromPage.AccessibleName = Nothing
			resources.ApplyResources(Me.udFromPage, "udFromPage")
			Me.udFromPage.Font = Nothing
			Me.udFromPage.Minimum = New Decimal(New Integer() { 1, 0, 0, 0})
			Me.udFromPage.Name = "udFromPage"
			Me.udFromPage.Value = New Decimal(New Integer() { 1, 0, 0, 0})
			' 
			' optFromPage
			' 
			Me.optFromPage.AccessibleDescription = Nothing
			Me.optFromPage.AccessibleName = Nothing
			resources.ApplyResources(Me.optFromPage, "optFromPage")
			Me.optFromPage.BackgroundImage = Nothing
			Me.optFromPage.Font = Nothing
			Me.optFromPage.Name = "optFromPage"
			Me.optFromPage.UseVisualStyleBackColor = True
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.optFromPage.CheckedChanged += new System.EventHandler(this.optFromPage_CheckedChanged);
			' 
			' optPrintAll
			' 
			Me.optPrintAll.AccessibleDescription = Nothing
			Me.optPrintAll.AccessibleName = Nothing
			resources.ApplyResources(Me.optPrintAll, "optPrintAll")
			Me.optPrintAll.BackgroundImage = Nothing
			Me.optPrintAll.Checked = True
			Me.optPrintAll.Font = Nothing
			Me.optPrintAll.Name = "optPrintAll"
			Me.optPrintAll.TabStop = True
			Me.optPrintAll.UseVisualStyleBackColor = True
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.optPrintAll.CheckedChanged += new System.EventHandler(this.optPrintAll_CheckedChanged);
			' 
			' label7
			' 
			Me.label7.AccessibleDescription = Nothing
			Me.label7.AccessibleName = Nothing
			resources.ApplyResources(Me.label7, "label7")
			Me.label7.Font = Nothing
			Me.label7.Name = "label7"
			' 
			' label5
			' 
			Me.label5.AccessibleDescription = Nothing
			Me.label5.AccessibleName = Nothing
			resources.ApplyResources(Me.label5, "label5")
			Me.label5.Font = Nothing
			Me.label5.Name = "label5"
			' 
			' udQuality
			' 
			Me.udQuality.AccessibleDescription = Nothing
			Me.udQuality.AccessibleName = Nothing
			resources.ApplyResources(Me.udQuality, "udQuality")
			Me.udQuality.Font = Nothing
			Me.udQuality.Minimum = New Decimal(New Integer() { 25, 0, 0, 0})
			Me.udQuality.Name = "udQuality"
			Me.udQuality.Value = New Decimal(New Integer() { 90, 0, 0, 0})
			' 
			' label4
			' 
			Me.label4.AccessibleDescription = Nothing
			Me.label4.AccessibleName = Nothing
			resources.ApplyResources(Me.label4, "label4")
			Me.label4.Font = Nothing
			Me.label4.Name = "label4"
			' 
			' label3
			' 
			Me.label3.AccessibleDescription = Nothing
			Me.label3.AccessibleName = Nothing
			resources.ApplyResources(Me.label3, "label3")
			Me.label3.Font = Nothing
			Me.label3.Name = "label3"
			' 
			' udResolution
			' 
			Me.udResolution.AccessibleDescription = Nothing
			Me.udResolution.AccessibleName = Nothing
			resources.ApplyResources(Me.udResolution, "udResolution")
			Me.udResolution.Font = Nothing
			Me.udResolution.Maximum = New Decimal(New Integer() { 1000, 0, 0, 0})
			Me.udResolution.Minimum = New Decimal(New Integer() { 72, 0, 0, 0})
			Me.udResolution.Name = "udResolution"
			Me.udResolution.Value = New Decimal(New Integer() { 150, 0, 0, 0})
			' 
			' label2
			' 
			Me.label2.AccessibleDescription = Nothing
			Me.label2.AccessibleName = Nothing
			resources.ApplyResources(Me.label2, "label2")
			Me.label2.Font = Nothing
			Me.label2.Name = "label2"
			' 
			' pgBar
			' 
			Me.pgBar.AccessibleDescription = Nothing
			Me.pgBar.AccessibleName = Nothing
			resources.ApplyResources(Me.pgBar, "pgBar")
			Me.pgBar.BackgroundImage = Nothing
			Me.pgBar.Font = Nothing
			Me.pgBar.Name = "pgBar"
			' 
			' btnExport
			' 
			Me.btnExport.AccessibleDescription = Nothing
			Me.btnExport.AccessibleName = Nothing
			resources.ApplyResources(Me.btnExport, "btnExport")
			Me.btnExport.BackgroundImage = Nothing
			Me.btnExport.Font = Nothing
			Me.btnExport.Name = "btnExport"
			Me.btnExport.UseVisualStyleBackColor = True
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.btnExport.Click += new System.EventHandler(this.btnExport_Click);
			' 
			' btnCancel
			' 
			Me.btnCancel.AccessibleDescription = Nothing
			Me.btnCancel.AccessibleName = Nothing
			resources.ApplyResources(Me.btnCancel, "btnCancel")
			Me.btnCancel.BackgroundImage = Nothing
			Me.btnCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel
			Me.btnCancel.Font = Nothing
			Me.btnCancel.Name = "btnCancel"
			Me.btnCancel.UseVisualStyleBackColor = True
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.btnCancel.Click += new System.EventHandler(this.btnCancel_Click);
			' 
			' dlgSave
			' 
			resources.ApplyResources(Me.dlgSave, "dlgSave")
			' 
			' frmExportJpg
			' 
			Me.AcceptButton = Me.btnExport
			Me.AccessibleDescription = Nothing
			Me.AccessibleName = Nothing
			resources.ApplyResources(Me, "$this")
			Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
			Me.BackgroundImage = Nothing
			Me.CancelButton = Me.btnCancel
			Me.Controls.Add(Me.btnCancel)
			Me.Controls.Add(Me.btnExport)
			Me.Controls.Add(Me.pgBar)
			Me.Controls.Add(Me.groupBox1)
			Me.Controls.Add(Me.cmdChoseFile)
			Me.Controls.Add(Me.txtFileName)
			Me.Controls.Add(Me.label1)
			Me.Font = Nothing
			Me.Name = "frmExportJpg"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.frmExportJpg_FormClosing);
			Me.groupBox1.ResumeLayout(False)
			Me.groupBox1.PerformLayout()
			CType(Me.udTopage, System.ComponentModel.ISupportInitialize).EndInit()
			CType(Me.udFromPage, System.ComponentModel.ISupportInitialize).EndInit()
			CType(Me.udQuality, System.ComponentModel.ISupportInitialize).EndInit()
			CType(Me.udResolution, System.ComponentModel.ISupportInitialize).EndInit()
			Me.ResumeLayout(False)
			Me.PerformLayout()

		End Sub

		#End Region

		Private label1 As System.Windows.Forms.Label
		Private txtFileName As System.Windows.Forms.TextBox
		Private WithEvents cmdChoseFile As System.Windows.Forms.Button
		Private groupBox1 As System.Windows.Forms.GroupBox
		Private udTopage As System.Windows.Forms.NumericUpDown
		Private udFromPage As System.Windows.Forms.NumericUpDown
		Private WithEvents optFromPage As System.Windows.Forms.RadioButton
		Private WithEvents optPrintAll As System.Windows.Forms.RadioButton
		Private label7 As System.Windows.Forms.Label
		Private label5 As System.Windows.Forms.Label
		Private udQuality As System.Windows.Forms.NumericUpDown
		Private label4 As System.Windows.Forms.Label
		Private label3 As System.Windows.Forms.Label
		Private udResolution As System.Windows.Forms.NumericUpDown
		Private label2 As System.Windows.Forms.Label
		Private pgBar As System.Windows.Forms.ProgressBar
		Private WithEvents btnExport As System.Windows.Forms.Button
		Private WithEvents btnCancel As System.Windows.Forms.Button
		Private dlgSave As System.Windows.Forms.SaveFileDialog
		Private optPrintCurrent As System.Windows.Forms.RadioButton
	End Class
End Namespace