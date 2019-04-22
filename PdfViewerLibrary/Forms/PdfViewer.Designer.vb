Imports System
Imports PdfViewerLibrary.Controls
Imports PdfViewerLibrary.Model.Enums
Imports PdfViewerLibrary.Model.EventArgs

Namespace PdfViewerLibrary.Forms
	Partial Public Class PdfViewer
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
			Me.components = New System.ComponentModel.Container()
			Dim resources As New System.ComponentModel.ComponentResourceManager(GetType(PdfViewer))
			Me.splitContainer1 = New System.Windows.Forms.SplitContainer()
			Me.tabControl1 = New System.Windows.Forms.TabControl()
			Me.tabPage1 = New System.Windows.Forms.TabPage()
			Me.tvwOutline = New System.Windows.Forms.TreeView()
			Me.tabPage2 = New System.Windows.Forms.TabPage()
			Me.listView2 = New System.Windows.Forms.ListView()
			Me.tabView = New System.Windows.Forms.TabControl()
			Me.tpvPDF = New System.Windows.Forms.TabPage()
			Me.pageViewControl1 = New PageViewer()
			Me.tpvText = New System.Windows.Forms.TabPage()
			Me.txtTextView = New System.Windows.Forms.TextBox()
			Me.tpvImages = New System.Windows.Forms.TabPage()
			Me.tsImages = New System.Windows.Forms.ToolStrip()
			Me.tsImagesUpdate = New System.Windows.Forms.ToolStripButton()
			Me.tsImagesSave = New System.Windows.Forms.ToolStripButton()
			Me.pdfImagesThumbView1 = New PdfImagesThumbView()
			Me.tpWordList = New System.Windows.Forms.TabPage()
			Me.listView1 = New System.Windows.Forms.ListView()
			Me.columnHeader1 = (CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader))
			Me.columnHeader2 = (CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader))
			Me.columnHeader3 = (CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader))
			Me.columnHeader4 = (CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader))
			Me.columnHeader5 = (CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader))
			Me.columnHeader6 = (CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader))
			Me.toolStrip1 = New System.Windows.Forms.ToolStrip()
			Me.tsbOpen = New System.Windows.Forms.ToolStripButton()
			Me.SaveToText = New System.Windows.Forms.ToolStripButton()
			Me.tsbPrintAs = New System.Windows.Forms.ToolStripButton()
			Me.tsbPrev = New System.Windows.Forms.ToolStripButton()
			Me.txtPage = New System.Windows.Forms.ToolStripTextBox()
			Me.tsbNext = New System.Windows.Forms.ToolStripButton()
			Me.tsbSearch = New System.Windows.Forms.ToolStripButton()
			Me.tsbPrint = New System.Windows.Forms.ToolStripButton()
			Me.toolStripButton3 = New System.Windows.Forms.ToolStripButton()
			Me.toolStripButton1 = New System.Windows.Forms.ToolStripButton()
			Me.toolStripButton2 = New System.Windows.Forms.ToolStripButton()
			Me.tsbAntialias = New System.Windows.Forms.ToolStripButton()
			Me.tsbVectorAntialias = New System.Windows.Forms.ToolStripButton()
			Me.toolStripButton4 = New System.Windows.Forms.ToolStripButton()
			Me.toolStripButton5 = New System.Windows.Forms.ToolStripButton()
			Me.tsbAbout = New System.Windows.Forms.ToolStripButton()
			Me.printDialog1 = New System.Windows.Forms.PrintDialog()
			Me.printDocument1 = New System.Drawing.Printing.PrintDocument()
			Me.saveFileDialog1 = New System.Windows.Forms.SaveFileDialog()
			Me.ttpLink = New System.Windows.Forms.ToolTip(Me.components)
			Me.statusStrip1 = New System.Windows.Forms.StatusStrip()
			Me.StatusLabel = New System.Windows.Forms.ToolStripStatusLabel()
			Me.bgLoadPages = New System.ComponentModel.BackgroundWorker()
			CType(Me.splitContainer1, System.ComponentModel.ISupportInitialize).BeginInit()
			Me.splitContainer1.Panel1.SuspendLayout()
			Me.splitContainer1.Panel2.SuspendLayout()
			Me.splitContainer1.SuspendLayout()
			Me.tabControl1.SuspendLayout()
			Me.tabPage1.SuspendLayout()
			Me.tabPage2.SuspendLayout()
			Me.tabView.SuspendLayout()
			Me.tpvPDF.SuspendLayout()
			Me.tpvText.SuspendLayout()
			Me.tpvImages.SuspendLayout()
			Me.tsImages.SuspendLayout()
			Me.tpWordList.SuspendLayout()
			Me.toolStrip1.SuspendLayout()
			Me.statusStrip1.SuspendLayout()
			Me.SuspendLayout()
			' 
			' splitContainer1
			' 
			resources.ApplyResources(Me.splitContainer1, "splitContainer1")
			Me.splitContainer1.Name = "splitContainer1"
			' 
			' splitContainer1.Panel1
			' 
			resources.ApplyResources(Me.splitContainer1.Panel1, "splitContainer1.Panel1")
			Me.splitContainer1.Panel1.Controls.Add(Me.tabControl1)
			Me.ttpLink.SetToolTip(Me.splitContainer1.Panel1, resources.GetString("splitContainer1.Panel1.ToolTip"))
			' 
			' splitContainer1.Panel2
			' 
			resources.ApplyResources(Me.splitContainer1.Panel2, "splitContainer1.Panel2")
			Me.splitContainer1.Panel2.Controls.Add(Me.tabView)
			Me.ttpLink.SetToolTip(Me.splitContainer1.Panel2, resources.GetString("splitContainer1.Panel2.ToolTip"))
			Me.ttpLink.SetToolTip(Me.splitContainer1, resources.GetString("splitContainer1.ToolTip"))
			' 
			' tabControl1
			' 
			resources.ApplyResources(Me.tabControl1, "tabControl1")
			Me.tabControl1.Controls.Add(Me.tabPage1)
			Me.tabControl1.Controls.Add(Me.tabPage2)
			Me.tabControl1.Name = "tabControl1"
			Me.tabControl1.SelectedIndex = 0
			Me.ttpLink.SetToolTip(Me.tabControl1, resources.GetString("tabControl1.ToolTip"))
			' 
			' tabPage1
			' 
			resources.ApplyResources(Me.tabPage1, "tabPage1")
			Me.tabPage1.Controls.Add(Me.tvwOutline)
			Me.tabPage1.Name = "tabPage1"
			Me.ttpLink.SetToolTip(Me.tabPage1, resources.GetString("tabPage1.ToolTip"))
			Me.tabPage1.UseVisualStyleBackColor = True
			' 
			' tvwOutline
			' 
			resources.ApplyResources(Me.tvwOutline, "tvwOutline")
			Me.tvwOutline.Name = "tvwOutline"
			Me.ttpLink.SetToolTip(Me.tvwOutline, resources.GetString("tvwOutline.ToolTip"))
			' 
			' tabPage2
			' 
			resources.ApplyResources(Me.tabPage2, "tabPage2")
			Me.tabPage2.Controls.Add(Me.listView2)
			Me.tabPage2.Name = "tabPage2"
			Me.ttpLink.SetToolTip(Me.tabPage2, resources.GetString("tabPage2.ToolTip"))
			Me.tabPage2.UseVisualStyleBackColor = True
			' 
			' listView2
			' 
			resources.ApplyResources(Me.listView2, "listView2")
			Me.listView2.FullRowSelect = True
			Me.listView2.GridLines = True
			Me.listView2.MultiSelect = False
			Me.listView2.Name = "listView2"
			Me.listView2.OwnerDraw = True
			Me.ttpLink.SetToolTip(Me.listView2, resources.GetString("listView2.ToolTip"))
			Me.listView2.UseCompatibleStateImageBehavior = False
			Me.listView2.View = System.Windows.Forms.View.Tile
            ' 
            ' tabView
            ' 
            resources.ApplyResources(Me.tabView, "tabView")
			Me.tabView.Controls.Add(Me.tpvPDF)
			Me.tabView.Controls.Add(Me.tpvText)
			Me.tabView.Controls.Add(Me.tpvImages)
			Me.tabView.Controls.Add(Me.tpWordList)
			Me.tabView.Name = "tabView"
			Me.tabView.SelectedIndex = 0
			Me.ttpLink.SetToolTip(Me.tabView, resources.GetString("tabView.ToolTip"))
            ' 
            ' tpvPDF
            ' 
            resources.ApplyResources(Me.tpvPDF, "tpvPDF")
			Me.tpvPDF.Controls.Add(Me.pageViewControl1)
			Me.tpvPDF.Name = "tpvPDF"
			Me.ttpLink.SetToolTip(Me.tpvPDF, resources.GetString("tpvPDF.ToolTip"))
			Me.tpvPDF.UseVisualStyleBackColor = True
			' 
			' pageViewControl1
			' 
			resources.ApplyResources(Me.pageViewControl1, "pageViewControl1")
			Me.pageViewControl1.BackColor = System.Drawing.SystemColors.AppWorkspace
			Me.pageViewControl1.BorderColor = System.Drawing.Color.Black
			Me.pageViewControl1.DrawBorder = False
			Me.pageViewControl1.DrawShadow = True
			Me.pageViewControl1.Name = "pageViewControl1"
			Me.pageViewControl1.PageColor = System.Drawing.Color.White
			Me.pageViewControl1.PageSize = New System.Drawing.Size(0, 0)
			Me.pageViewControl1.PaintMethod = DoubleBufferMethod.BuiltInOptimizedDoubleBuffer
			Me.pageViewControl1.ScrollPosition = New System.Drawing.Point(-10, -10)
			Me.ttpLink.SetToolTip(Me.pageViewControl1, resources.GetString("pageViewControl1.ToolTip"))
            ' 
            ' tpvText
            ' 
            resources.ApplyResources(Me.tpvText, "tpvText")
			Me.tpvText.Controls.Add(Me.txtTextView)
			Me.tpvText.Name = "tpvText"
			Me.ttpLink.SetToolTip(Me.tpvText, resources.GetString("tpvText.ToolTip"))
			Me.tpvText.UseVisualStyleBackColor = True
			' 
			' txtTextView
			' 
			resources.ApplyResources(Me.txtTextView, "txtTextView")
			Me.txtTextView.Name = "txtTextView"
			Me.txtTextView.TabStop = False
			Me.ttpLink.SetToolTip(Me.txtTextView, resources.GetString("txtTextView.ToolTip"))
			' 
			' tpvImages
			' 
			resources.ApplyResources(Me.tpvImages, "tpvImages")
			Me.tpvImages.Controls.Add(Me.tsImages)
			Me.tpvImages.Controls.Add(Me.pdfImagesThumbView1)
			Me.tpvImages.Name = "tpvImages"
			Me.ttpLink.SetToolTip(Me.tpvImages, resources.GetString("tpvImages.ToolTip"))
			Me.tpvImages.UseVisualStyleBackColor = True
			' 
			' tsImages
			' 
			resources.ApplyResources(Me.tsImages, "tsImages")
			Me.tsImages.Items.AddRange(New System.Windows.Forms.ToolStripItem() { Me.tsImagesUpdate, Me.tsImagesSave})
			Me.tsImages.Name = "tsImages"
			Me.ttpLink.SetToolTip(Me.tsImages, resources.GetString("tsImages.ToolTip"))
			' 
			' tsImagesUpdate
			' 
			resources.ApplyResources(Me.tsImagesUpdate, "tsImagesUpdate")
			Me.tsImagesUpdate.Image = My.Resources.RefreshDocView
			Me.tsImagesUpdate.Name = "tsImagesUpdate"
            ' 
            ' tsImagesSave
            ' 
            resources.ApplyResources(Me.tsImagesSave, "tsImagesSave")
			Me.tsImagesSave.Image = My.Resources.Save
			Me.tsImagesSave.Name = "tsImagesSave"
            ' 
            ' pdfImagesThumbView1
            ' 
            resources.ApplyResources(Me.pdfImagesThumbView1, "pdfImagesThumbView1")
			Me.pdfImagesThumbView1.Name = "pdfImagesThumbView1"
			Me.ttpLink.SetToolTip(Me.pdfImagesThumbView1, resources.GetString("pdfImagesThumbView1.ToolTip"))
			Me.pdfImagesThumbView1.UseCompatibleStateImageBehavior = False
			' 
			' tpWordList
			' 
			resources.ApplyResources(Me.tpWordList, "tpWordList")
			Me.tpWordList.Controls.Add(Me.listView1)
			Me.tpWordList.Name = "tpWordList"
			Me.ttpLink.SetToolTip(Me.tpWordList, resources.GetString("tpWordList.ToolTip"))
			Me.tpWordList.UseVisualStyleBackColor = True
			' 
			' listView1
			' 
			resources.ApplyResources(Me.listView1, "listView1")
			Me.listView1.Columns.AddRange(New System.Windows.Forms.ColumnHeader() { Me.columnHeader1, Me.columnHeader2, Me.columnHeader3, Me.columnHeader4, Me.columnHeader5, Me.columnHeader6})
			Me.listView1.FullRowSelect = True
			Me.listView1.GridLines = True
			Me.listView1.HeaderStyle = System.Windows.Forms.ColumnHeaderStyle.Nonclickable
			Me.listView1.MultiSelect = False
			Me.listView1.Name = "listView1"
			Me.ttpLink.SetToolTip(Me.listView1, resources.GetString("listView1.ToolTip"))
			Me.listView1.UseCompatibleStateImageBehavior = False
			Me.listView1.View = System.Windows.Forms.View.Details
            ' 
            ' columnHeader1
            ' 
            resources.ApplyResources(Me.columnHeader1, "columnHeader1")
			' 
			' columnHeader2
			' 
			resources.ApplyResources(Me.columnHeader2, "columnHeader2")
			' 
			' columnHeader3
			' 
			resources.ApplyResources(Me.columnHeader3, "columnHeader3")
			' 
			' columnHeader4
			' 
			resources.ApplyResources(Me.columnHeader4, "columnHeader4")
			' 
			' columnHeader5
			' 
			resources.ApplyResources(Me.columnHeader5, "columnHeader5")
			' 
			' columnHeader6
			' 
			resources.ApplyResources(Me.columnHeader6, "columnHeader6")
			' 
			' toolStrip1
			' 
			resources.ApplyResources(Me.toolStrip1, "toolStrip1")
			Me.toolStrip1.Items.AddRange(New System.Windows.Forms.ToolStripItem() { Me.tsbOpen, Me.SaveToText, Me.tsbPrintAs, Me.tsbPrev, Me.txtPage, Me.tsbNext, Me.tsbSearch, Me.tsbPrint, Me.toolStripButton3, Me.toolStripButton1, Me.toolStripButton2, Me.tsbAntialias, Me.tsbVectorAntialias, Me.toolStripButton4, Me.toolStripButton5, Me.tsbAbout})
			Me.toolStrip1.Name = "toolStrip1"
			Me.ttpLink.SetToolTip(Me.toolStrip1, resources.GetString("toolStrip1.ToolTip"))
			' 
			' tsbOpen
			' 
			resources.ApplyResources(Me.tsbOpen, "tsbOpen")
			Me.tsbOpen.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.tsbOpen.Image = My.Resources.dmdskres_373_9_16x16x32
			Me.tsbOpen.Name = "tsbOpen"
            ' 
            ' SaveToText
            ' 
            resources.ApplyResources(Me.SaveToText, "SaveToText")
			Me.SaveToText.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.SaveToText.Image = My.Resources.files_export
			Me.SaveToText.Name = "SaveToText"
			Me.SaveToText.Enabled = False
            ' 
            ' tsbPrintAs
            ' 
            resources.ApplyResources(Me.tsbPrintAs, "tsbPrintAs")
			Me.tsbPrintAs.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.tsbPrintAs.Image = My.Resources.PrintBrmUi_102_6_16x16x32
			Me.tsbPrintAs.Name = "tsbPrintAs"
            ' 
            ' tsbPrev
            ' 
            resources.ApplyResources(Me.tsbPrev, "tsbPrev")
			Me.tsbPrev.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.tsbPrev.Image = My.Resources.netshell_21611_1_16x16x32
			Me.tsbPrev.Name = "tsbPrev"
            ' 
            ' txtPage
            ' 
            resources.ApplyResources(Me.txtPage, "txtPage")
			Me.txtPage.Name = "txtPage"
            ' 
            ' tsbNext
            ' 
            resources.ApplyResources(Me.tsbNext, "tsbNext")
			Me.tsbNext.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.tsbNext.Image = My.Resources.netshell_1611_1_16x16x32
			Me.tsbNext.Name = "tsbNext"
            ' 
            ' tsbSearch
            ' 
            resources.ApplyResources(Me.tsbSearch, "tsbSearch")
			Me.tsbSearch.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.tsbSearch.Image = My.Resources.SearchFolder_323_3_16x16x32
			Me.tsbSearch.Name = "tsbSearch"
            ' 
            ' tsbPrint
            ' 
            resources.ApplyResources(Me.tsbPrint, "tsbPrint")
			Me.tsbPrint.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.tsbPrint.Image = My.Resources.FeedbackTool_109_12_16x16x32
			Me.tsbPrint.Name = "tsbPrint"
            ' 
            ' toolStripButton3
            ' 
            resources.ApplyResources(Me.toolStripButton3, "toolStripButton3")
			Me.toolStripButton3.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.toolStripButton3.Name = "toolStripButton3"
            ' 
            ' toolStripButton1
            ' 
            resources.ApplyResources(Me.toolStripButton1, "toolStripButton1")
			Me.toolStripButton1.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.toolStripButton1.Image = My.Resources.ZoomIn
			Me.toolStripButton1.Name = "toolStripButton1"
            ' 
            ' toolStripButton2
            ' 
            resources.ApplyResources(Me.toolStripButton2, "toolStripButton2")
			Me.toolStripButton2.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.toolStripButton2.Image = My.Resources.ZoomOut
			Me.toolStripButton2.Name = "toolStripButton2"
            ' 
            ' tsbAntialias
            ' 
            resources.ApplyResources(Me.tsbAntialias, "tsbAntialias")
			Me.tsbAntialias.Checked = True
			Me.tsbAntialias.CheckOnClick = True
			Me.tsbAntialias.Visible = False
			Me.tsbAntialias.CheckState = System.Windows.Forms.CheckState.Checked
			Me.tsbAntialias.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text
			Me.tsbAntialias.Name = "tsbAntialias"
            ' 
            ' tsbVectorAntialias
            ' 
            resources.ApplyResources(Me.tsbVectorAntialias, "tsbVectorAntialias")
			Me.tsbVectorAntialias.CheckOnClick = True
			Me.tsbVectorAntialias.Visible = False
			Me.tsbVectorAntialias.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text
			Me.tsbVectorAntialias.Name = "tsbVectorAntialias"
            ' 
            ' toolStripButton4
            ' 
            resources.ApplyResources(Me.toolStripButton4, "toolStripButton4")
			Me.toolStripButton4.Name = "toolStripButton4"
            ' 
            ' toolStripButton5
            ' 
            resources.ApplyResources(Me.toolStripButton5, "toolStripButton5")
			Me.toolStripButton5.Name = "toolStripButton5"
            ' 
            ' tsbAbout
            ' 
            resources.ApplyResources(Me.tsbAbout, "tsbAbout")
			Me.tsbAbout.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.tsbAbout.Image = My.Resources.psr_206_4_16x16x32
			Me.tsbAbout.Name = "tsbAbout"
            ' 
            ' printDialog1
            ' 
            Me.printDialog1.UseEXDialog = True
			' 
			' saveFileDialog1
			' 
			resources.ApplyResources(Me.saveFileDialog1, "saveFileDialog1")
			' 
			' statusStrip1
			' 
			resources.ApplyResources(Me.statusStrip1, "statusStrip1")
			Me.statusStrip1.Items.AddRange(New System.Windows.Forms.ToolStripItem() { Me.StatusLabel})
			Me.statusStrip1.Name = "statusStrip1"
			Me.ttpLink.SetToolTip(Me.statusStrip1, resources.GetString("statusStrip1.ToolTip"))
			' 
			' StatusLabel
			' 
			resources.ApplyResources(Me.StatusLabel, "StatusLabel")
			Me.StatusLabel.Name = "StatusLabel"
			' 
			' bgLoadPages
			' 
			Me.bgLoadPages.WorkerReportsProgress = True
			Me.bgLoadPages.WorkerSupportsCancellation = True
			' 
			' PdfViewer
			' 
			resources.ApplyResources(Me, "$this")
			Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
			Me.Controls.Add(Me.splitContainer1)
			Me.Controls.Add(Me.toolStrip1)
			Me.Controls.Add(Me.statusStrip1)
			Me.DoubleBuffered = True
			Me.Name = "PdfViewer"
			Me.ttpLink.SetToolTip(Me, resources.GetString("$this.ToolTip"))
            Me.splitContainer1.Panel1.ResumeLayout(False)
            Me.splitContainer1.Panel2.ResumeLayout(False)
			CType(Me.splitContainer1, System.ComponentModel.ISupportInitialize).EndInit()
			Me.splitContainer1.ResumeLayout(False)
			Me.tabControl1.ResumeLayout(False)
			Me.tabPage1.ResumeLayout(False)
			Me.tabPage2.ResumeLayout(False)
			Me.tabView.ResumeLayout(False)
			Me.tpvPDF.ResumeLayout(False)
			Me.tpvText.ResumeLayout(False)
			Me.tpvText.PerformLayout()
			Me.tpvImages.ResumeLayout(False)
			Me.tpvImages.PerformLayout()
			Me.tsImages.ResumeLayout(False)
			Me.tsImages.PerformLayout()
			Me.tpWordList.ResumeLayout(False)
			Me.toolStrip1.ResumeLayout(False)
			Me.toolStrip1.PerformLayout()
			Me.statusStrip1.ResumeLayout(False)
			Me.statusStrip1.PerformLayout()
			Me.ResumeLayout(False)
			Me.PerformLayout()

		End Sub

		#End Region

		Private tvwOutline As System.Windows.Forms.TreeView
		Private toolStrip1 As System.Windows.Forms.ToolStrip
		Private WithEvents tsbOpen As System.Windows.Forms.ToolStripButton
		Private WithEvents tsbPrev As System.Windows.Forms.ToolStripButton
		Private WithEvents txtPage As System.Windows.Forms.ToolStripTextBox
		Private WithEvents tsbNext As System.Windows.Forms.ToolStripButton
		Private WithEvents tsbSearch As System.Windows.Forms.ToolStripButton
		Private WithEvents tsbAbout As System.Windows.Forms.ToolStripButton
		Private WithEvents tsbPrint As System.Windows.Forms.ToolStripButton
		Private printDialog1 As System.Windows.Forms.PrintDialog
		Private printDocument1 As System.Drawing.Printing.PrintDocument
		Private saveFileDialog1 As System.Windows.Forms.SaveFileDialog
		Private WithEvents toolStripButton1 As System.Windows.Forms.ToolStripButton
		Private WithEvents toolStripButton2 As System.Windows.Forms.ToolStripButton
		Private ttpLink As System.Windows.Forms.ToolTip
		Private WithEvents tsbPrintAs As System.Windows.Forms.ToolStripButton
		Private splitContainer1 As System.Windows.Forms.SplitContainer
		Private WithEvents tsbAntialias As System.Windows.Forms.ToolStripButton
		Private WithEvents tsbVectorAntialias As System.Windows.Forms.ToolStripButton
		Private statusStrip1 As System.Windows.Forms.StatusStrip
		''' <summary>
		''' The status label
		''' </summary>
		Public StatusLabel As System.Windows.Forms.ToolStripStatusLabel
		Private WithEvents tabView As System.Windows.Forms.TabControl
		Private tpvPDF As System.Windows.Forms.TabPage
		Private WithEvents pageViewControl1 As PageViewer
		Private tpvText As System.Windows.Forms.TabPage
		Private txtTextView As System.Windows.Forms.TextBox
		Private tpvImages As System.Windows.Forms.TabPage
		Private tsImages As System.Windows.Forms.ToolStrip
		Private WithEvents tsImagesUpdate As System.Windows.Forms.ToolStripButton
		Private WithEvents tsImagesSave As System.Windows.Forms.ToolStripButton
		Private pdfImagesThumbView1 As PdfImagesThumbView
		Private tabControl1 As System.Windows.Forms.TabControl
		Private tabPage1 As System.Windows.Forms.TabPage
		Private tabPage2 As System.Windows.Forms.TabPage
		Private bgLoadPages As System.ComponentModel.BackgroundWorker
		Private WithEvents listView2 As System.Windows.Forms.ListView
		Private WithEvents toolStripButton4 As System.Windows.Forms.ToolStripButton
		Private WithEvents toolStripButton5 As System.Windows.Forms.ToolStripButton
		Private tpWordList As System.Windows.Forms.TabPage
		Private WithEvents listView1 As System.Windows.Forms.ListView
		Private columnHeader1 As System.Windows.Forms.ColumnHeader
		Private columnHeader2 As System.Windows.Forms.ColumnHeader
		Private columnHeader3 As System.Windows.Forms.ColumnHeader
		Private columnHeader4 As System.Windows.Forms.ColumnHeader
		Private columnHeader5 As System.Windows.Forms.ColumnHeader
		Private columnHeader6 As System.Windows.Forms.ColumnHeader
		Private WithEvents toolStripButton3 As System.Windows.Forms.ToolStripButton
		Private WithEvents SaveToText As System.Windows.Forms.ToolStripButton
	End Class
End Namespace

