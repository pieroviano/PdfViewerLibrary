Imports System
Imports System.Windows.Forms

Namespace PdfViewerLibrary.Forms
    ''' <summary>
    '''     ExportJpg class
    ''' </summary>
    ''' <seealso cref="System.Windows.Forms.Form" />
    Partial Public Class ExportJpg
        Inherits Form

        Private ReadOnly _doc As IPdfWrapper

        Private _bCancel As Boolean

        ''' <summary>
        '''     Initializes a new instance of the <see cref="ExportJpg" /> class.
        ''' </summary>
        ''' <param name="doc">The document.</param>
        ''' <param name="fileName">Name of the file.</param>
        Public Sub New(doc As IPdfWrapper, fileName As String)
            InitializeComponent()
            txtFileName.Text = fileName
            _doc = doc
            udTopage.Maximum = _doc.PageCount
            udFromPage.Maximum = _doc.PageCount - 1
            udTopage.Value = _doc.PageCount
        End Sub

        Private Sub _doc_ExportJpgFinished(sender As Object, e As EventArgs)
            Invoke(New EventHandler(AddressOf Finished))
        End Sub

        Private Sub _doc_ExportJpgProgress(sende As Object, e As ExportJpgProgressArgs)
            e.ReturnValue = CBool(Invoke(New EventHandler(Of ExportJpgProgressArgs)(AddressOf UpdateProgress), Me, e))
        End Sub

        Private Sub btnCancel_Click(sender As Object, e As EventArgs) Handles btnCancel.Click
            If btnExport.Enabled Then
                Close()
            Else
                _bCancel = True
                btnCancel.Enabled = False
                _doc.CancelJpgExport()
            End If
        End Sub

        Private Sub btnExport_Click(sender As Object, e As EventArgs) Handles btnExport.Click
            If btnExport.Enabled Then
                If _doc.IsJpgBusy Then
                    If _
                        MessageBox.Show(UIStrings.InformationCurrentExportCancelled, Text, MessageBoxButtons.YesNo,
                                        MessageBoxIcon.Question) = DialogResult.No Then
                        Return
                    End If
                End If

                btnExport.Enabled = False
                cmdChoseFile.Enabled = False
                AddHandler _doc.ExportJpgProgress, AddressOf _doc_ExportJpgProgress
                AddHandler _doc.ExportJpgFinished, AddressOf _doc_ExportJpgFinished
                Dim filename = txtFileName.Text
                If Not filename.Contains("%d") Then
                    filename = filename.Replace(".jpg", "-page%d.jpg")
                End If

                If optPrintAll.Checked Then
                    _doc.ExportJpg(filename, 1, _doc.PageCount, Convert.ToDouble(udResolution.Value),
                                   CInt(Math.Truncate(udQuality.Value)))
                ElseIf optFromPage.Checked Then
                    _doc.ExportJpg(filename, CInt(Math.Truncate(udFromPage.Value)), CInt(Math.Truncate(udTopage.Value)),
                                   Convert.ToDouble(udResolution.Value), CInt(Math.Truncate(udQuality.Value)))
                Else
                    _doc.ExportJpg(filename, _doc.CurrentPage, _doc.CurrentPage, Convert.ToDouble(udResolution.Value),
                                   CInt(Math.Truncate(udQuality.Value)), - 1)
                End If
            End If
        End Sub

        Private Sub cmdChoseFile_Click(sender As Object, e As EventArgs) Handles cmdChoseFile.Click
            If dlgSave.ShowDialog() = DialogResult.OK Then
                txtFileName.Text = dlgSave.FileName
                btnExport.Enabled = True
            End If
        End Sub

        Private Sub Finished(sender As Object, e As EventArgs)
            If Not _bCancel Then
                MessageBox.Show(UIStrings.MsgExportFinished, Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Else
                Close()
            End If

            btnExport.Enabled = True
            btnCancel.Enabled = True
            cmdChoseFile.Enabled = True

            RemoveHandler _doc.ExportJpgProgress, AddressOf _doc_ExportJpgProgress
            RemoveHandler _doc.ExportJpgFinished, AddressOf _doc_ExportJpgFinished
        End Sub

        Private Sub frmExportJpg_FormClosing(sender As Object, e As FormClosingEventArgs) Handles Me.FormClosing
            RemoveHandler _doc.ExportJpgProgress, AddressOf _doc_ExportJpgProgress
            RemoveHandler _doc.ExportJpgFinished, AddressOf _doc_ExportJpgFinished
        End Sub

        Private Sub optFromPage_CheckedChanged(sender As Object, e As EventArgs) Handles optFromPage.CheckedChanged
            udFromPage.Enabled = optFromPage.Checked
            udTopage.Enabled = optFromPage.Checked
        End Sub

        Private Sub optPrintAll_CheckedChanged(sender As Object, e As EventArgs) Handles optPrintAll.CheckedChanged
            udFromPage.Enabled = optFromPage.Checked
            udTopage.Enabled = optFromPage.Checked
        End Sub

        Private Sub UpdateProgress(sender As Object, e As ExportJpgProgressArgs)
            pgBar.Maximum = e.PageCount
            pgBar.Value = e.CurrentPage
            e.ReturnValue = True
        End Sub
    End Class
End Namespace