Imports System
Imports PdfViewerLibrary.Controls
Imports PdfViewerLibrary.Model.Enums
Imports PdfViewerLibrary.Model.EventArgs

Namespace PdfViewerLibrary.Controls
	Partial Public Class PdfViewerControl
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
			Dim resources As New System.ComponentModel.ComponentResourceManager(GetType(PdfViewerControl))
			Me.splitContainer1 = New System.Windows.Forms.SplitContainer()
			Me.tabView = New System.Windows.Forms.TabControl()
			Me.tpvPDF = New System.Windows.Forms.TabPage()
			Me.pageViewControl1 = New PdfViewerLibrary.Controls.PageViewer()
			Me.tpvText = New System.Windows.Forms.TabPage()
			Me.txtTextView = New System.Windows.Forms.TextBox()
			Me.tpvImages = New System.Windows.Forms.TabPage()
			Me.tsImages = New System.Windows.Forms.ToolStrip()
			Me.tsImagesUpdate = New System.Windows.Forms.ToolStripButton()
			Me.tsImagesSave = New System.Windows.Forms.ToolStripButton()
			Me.pdfImagesThumbView1 = New PdfViewerLibrary.Controls.PdfImagesThumbView()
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
			Me.printDialog = New System.Windows.Forms.PrintDialog()
			Me.printDocument = New System.Drawing.Printing.PrintDocument()
			Me.saveFileDialog = New System.Windows.Forms.SaveFileDialog()
			Me.ttpLink = New System.Windows.Forms.ToolTip(Me.components)
			Me.statusStrip = New System.Windows.Forms.StatusStrip()
			Me.StatusLabel = New System.Windows.Forms.ToolStripStatusLabel()
			Me.bgLoadPages = New System.ComponentModel.BackgroundWorker()
			Me.tabPage2 = New System.Windows.Forms.TabPage()
			Me.listView2 = New System.Windows.Forms.ListView()
			Me.tabPage1 = New System.Windows.Forms.TabPage()
			Me.tvwOutline = New System.Windows.Forms.TreeView()
			Me.tabControl1 = New System.Windows.Forms.TabControl()
			CType(Me.splitContainer1, System.ComponentModel.ISupportInitialize).BeginInit()
			Me.splitContainer1.Panel1.SuspendLayout()
			Me.splitContainer1.Panel2.SuspendLayout()
			Me.splitContainer1.SuspendLayout()
			Me.tabView.SuspendLayout()
			Me.tpvPDF.SuspendLayout()
			Me.tpvText.SuspendLayout()
			Me.tpvImages.SuspendLayout()
			Me.tsImages.SuspendLayout()
			Me.tpWordList.SuspendLayout()
			Me.toolStrip1.SuspendLayout()
			Me.statusStrip.SuspendLayout()
			Me.tabPage2.SuspendLayout()
			Me.tabPage1.SuspendLayout()
			Me.tabControl1.SuspendLayout()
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
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.tabView.Selected += new System.Windows.Forms.TabControlEventHandler(this.tabView_Selected);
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
			Me.pageViewControl1.PaintMethod = PdfViewerLibrary.Model.Enums.DoubleBufferMethod.BuiltInOptimizedDoubleBuffer
			Me.pageViewControl1.ScrollPosition = New System.Drawing.Point(-10, -10)
			Me.ttpLink.SetToolTip(Me.pageViewControl1, resources.GetString("pageViewControl1.ToolTip"))
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.pageViewControl1.NextPage += new System.EventHandler<PdfViewerLibrary.Model.EventArgs.ReturnValueArgs<bool>>(this.doubleBufferControl1_NextPage);
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.pageViewControl1.PreviousPage += new System.EventHandler<PdfViewerLibrary.Model.EventArgs.ReturnValueArgs<bool>>(this.doubleBufferControl1_PreviousPage);
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.pageViewControl1.PaintControl += new System.EventHandler<PdfViewerLibrary.Model.EventArgs.PaintArgs>(this.doubleBufferControl1_PaintControl);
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
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.tsImagesUpdate.Click += new System.EventHandler(this.tsImagesUpdate_Click);
			' 
			' tsImagesSave
			' 
			resources.ApplyResources(Me.tsImagesSave, "tsImagesSave")
			Me.tsImagesSave.Image = My.Resources.Save
			Me.tsImagesSave.Name = "tsImagesSave"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.tsImagesSave.Click += new System.EventHandler(this.tsImagesSave_Click);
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
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.listView1.SelectedIndexChanged += new System.EventHandler(this.listView1_SelectedIndexChanged);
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
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.tsbOpen.Click += new System.EventHandler(this.tsbOpen_Click);
			' 
			' SaveToText
			' 
			resources.ApplyResources(Me.SaveToText, "SaveToText")
			Me.SaveToText.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.SaveToText.Image = My.Resources.files_export
			Me.SaveToText.Name = "SaveToText"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.SaveToText.Click += new System.EventHandler(this.SaveToTextClick);
			' 
			' tsbPrintAs
			' 
			resources.ApplyResources(Me.tsbPrintAs, "tsbPrintAs")
			Me.tsbPrintAs.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.tsbPrintAs.Image = My.Resources.PrintBrmUi_102_6_16x16x32
			Me.tsbPrintAs.Name = "tsbPrintAs"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.tsbPrintAs.Click += new System.EventHandler(this.tsbPrintAs_Click);
			' 
			' tsbPrev
			' 
			resources.ApplyResources(Me.tsbPrev, "tsbPrev")
			Me.tsbPrev.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.tsbPrev.Image = My.Resources.netshell_21611_1_16x16x32
			Me.tsbPrev.Name = "tsbPrev"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.tsbPrev.Click += new System.EventHandler(this.tsbPrev_Click);
			' 
			' txtPage
			' 
			resources.ApplyResources(Me.txtPage, "txtPage")
			Me.txtPage.Name = "txtPage"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.txtPage.KeyDown += new System.Windows.Forms.KeyEventHandler(this.txtPage_KeyDown);
			' 
			' tsbNext
			' 
			resources.ApplyResources(Me.tsbNext, "tsbNext")
			Me.tsbNext.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.tsbNext.Image = My.Resources.netshell_1611_1_16x16x32
			Me.tsbNext.Name = "tsbNext"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.tsbNext.Click += new System.EventHandler(this.tsbNext_Click);
			' 
			' tsbSearch
			' 
			resources.ApplyResources(Me.tsbSearch, "tsbSearch")
			Me.tsbSearch.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.tsbSearch.Image = My.Resources.SearchFolder_323_3_16x16x32
			Me.tsbSearch.Name = "tsbSearch"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.tsbSearch.Click += new System.EventHandler(this.tsbSearch_Click);
			' 
			' tsbPrint
			' 
			resources.ApplyResources(Me.tsbPrint, "tsbPrint")
			Me.tsbPrint.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.tsbPrint.Image = My.Resources.FeedbackTool_109_12_16x16x32
			Me.tsbPrint.Name = "tsbPrint"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.tsbPrint.Click += new System.EventHandler(this.toolStripButton1_Click);
			' 
			' toolStripButton3
			' 
			resources.ApplyResources(Me.toolStripButton3, "toolStripButton3")
			Me.toolStripButton3.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.toolStripButton3.Name = "toolStripButton3"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.toolStripButton3.Click += new System.EventHandler(this.toolStripButton3_Click_1);
			' 
			' toolStripButton1
			' 
			resources.ApplyResources(Me.toolStripButton1, "toolStripButton1")
			Me.toolStripButton1.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.toolStripButton1.Image = My.Resources.ZoomIn
			Me.toolStripButton1.Name = "toolStripButton1"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.toolStripButton1.Click += new System.EventHandler(this.tsbZoomIn_Click);
			' 
			' toolStripButton2
			' 
			resources.ApplyResources(Me.toolStripButton2, "toolStripButton2")
			Me.toolStripButton2.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.toolStripButton2.Image = My.Resources.ZoomOut
			Me.toolStripButton2.Name = "toolStripButton2"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.toolStripButton2.Click += new System.EventHandler(this.tsbZoomOut_Click);
			' 
			' tsbAntialias
			' 
			resources.ApplyResources(Me.tsbAntialias, "tsbAntialias")
			Me.tsbAntialias.Checked = True
			Me.tsbAntialias.CheckOnClick = True
			Me.tsbAntialias.CheckState = System.Windows.Forms.CheckState.Checked
			Me.tsbAntialias.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text
			Me.tsbAntialias.Name = "tsbAntialias"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.tsbAntialias.Click += new System.EventHandler(this.tsbAntialias_Click);
			' 
			' tsbVectorAntialias
			' 
			resources.ApplyResources(Me.tsbVectorAntialias, "tsbVectorAntialias")
			Me.tsbVectorAntialias.CheckOnClick = True
			Me.tsbVectorAntialias.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text
			Me.tsbVectorAntialias.Name = "tsbVectorAntialias"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.tsbVectorAntialias.Click += new System.EventHandler(this.tsbVectorAntialias_Click);
			' 
			' toolStripButton4
			' 
			resources.ApplyResources(Me.toolStripButton4, "toolStripButton4")
			Me.toolStripButton4.Name = "toolStripButton4"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.toolStripButton4.Click += new System.EventHandler(this.toolStripButton4_Click);
			' 
			' toolStripButton5
			' 
			resources.ApplyResources(Me.toolStripButton5, "toolStripButton5")
			Me.toolStripButton5.Name = "toolStripButton5"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.toolStripButton5.Click += new System.EventHandler(this.toolStripButton5_Click);
			' 
			' tsbAbout
			' 
			resources.ApplyResources(Me.tsbAbout, "tsbAbout")
			Me.tsbAbout.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image
			Me.tsbAbout.Image = My.Resources.psr_206_4_16x16x32
			Me.tsbAbout.Name = "tsbAbout"
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.tsbAbout.Click += new System.EventHandler(this.tsbAbout_Click);
			' 
			' printDialog
			' 
			Me.printDialog.UseEXDialog = True
			' 
			' saveFileDialog
			' 
			resources.ApplyResources(Me.saveFileDialog, "saveFileDialog")
			' 
			' statusStrip
			' 
			resources.ApplyResources(Me.statusStrip, "statusStrip")
			Me.statusStrip.Items.AddRange(New System.Windows.Forms.ToolStripItem() { Me.StatusLabel})
			Me.statusStrip.Name = "statusStrip"
			Me.ttpLink.SetToolTip(Me.statusStrip, resources.GetString("statusStrip.ToolTip"))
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
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this.listView2.DrawItem += new System.Windows.Forms.DrawListViewItemEventHandler(this.listView2_DrawItem);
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
			' tabControl1
			' 
			resources.ApplyResources(Me.tabControl1, "tabControl1")
			Me.tabControl1.Controls.Add(Me.tabPage1)
			Me.tabControl1.Controls.Add(Me.tabPage2)
			Me.tabControl1.Name = "tabControl1"
			Me.tabControl1.SelectedIndex = 0
			Me.ttpLink.SetToolTip(Me.tabControl1, resources.GetString("tabControl1.ToolTip"))
			' 
			' PdfViewerControl
			' 
			resources.ApplyResources(Me, "$this")
			Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
			Me.Controls.Add(Me.splitContainer1)
			Me.Controls.Add(Me.toolStrip1)
			Me.Controls.Add(Me.statusStrip)
			Me.DoubleBuffered = True
			Me.Name = "PdfViewerControl"
			Me.ttpLink.SetToolTip(Me, resources.GetString("$this.ToolTip"))
			Me.splitContainer1.Panel1.ResumeLayout(False)
			Me.splitContainer1.Panel2.ResumeLayout(False)
			CType(Me.splitContainer1, System.ComponentModel.ISupportInitialize).EndInit()
			Me.splitContainer1.ResumeLayout(False)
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
			Me.statusStrip.ResumeLayout(False)
			Me.statusStrip.PerformLayout()
			Me.tabPage2.ResumeLayout(False)
			Me.tabPage1.ResumeLayout(False)
			Me.tabControl1.ResumeLayout(False)
			Me.ResumeLayout(False)
			Me.PerformLayout()

		End Sub

		#End Region
		Private toolStrip1 As System.Windows.Forms.ToolStrip
		Private WithEvents tsbOpen As System.Windows.Forms.ToolStripButton
		Private WithEvents tsbPrev As System.Windows.Forms.ToolStripButton
		Private WithEvents txtPage As System.Windows.Forms.ToolStripTextBox
		Private WithEvents tsbNext As System.Windows.Forms.ToolStripButton
		Private WithEvents tsbSearch As System.Windows.Forms.ToolStripButton
		Private WithEvents tsbAbout As System.Windows.Forms.ToolStripButton
		Private WithEvents tsbPrint As System.Windows.Forms.ToolStripButton
		Private printDialog As System.Windows.Forms.PrintDialog
		Private printDocument As System.Drawing.Printing.PrintDocument
		Private saveFileDialog As System.Windows.Forms.SaveFileDialog
		Private WithEvents toolStripButton1 As System.Windows.Forms.ToolStripButton
		Private WithEvents toolStripButton2 As System.Windows.Forms.ToolStripButton
		Private ttpLink As System.Windows.Forms.ToolTip
		Private WithEvents tsbPrintAs As System.Windows.Forms.ToolStripButton
		Private splitContainer1 As System.Windows.Forms.SplitContainer
		Private WithEvents tsbAntialias As System.Windows.Forms.ToolStripButton
		Private WithEvents tsbVectorAntialias As System.Windows.Forms.ToolStripButton
		Private statusStrip As System.Windows.Forms.StatusStrip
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
		Private bgLoadPages As System.ComponentModel.BackgroundWorker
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
		Private tabControl1 As System.Windows.Forms.TabControl
		Private tabPage1 As System.Windows.Forms.TabPage
		Private tvwOutline As System.Windows.Forms.TreeView
		Private tabPage2 As System.Windows.Forms.TabPage
		Private WithEvents listView2 As System.Windows.Forms.ListView
	End Class
End Namespace

