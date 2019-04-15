using System;
using System.Windows.Forms;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Model.EventArgs;
using PdfViewerLibrary.Resources;

namespace PdfViewerLibrary.Forms
{
    /// <summary>
    ///     ExportJpg class
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    public partial class ExportJpg : Form
    {
        private readonly IPdfWrapper _doc;

        private bool _bCancel;

        /// <summary>
        ///     Initializes a new instance of the <see cref="ExportJpg" /> class.
        /// </summary>
        /// <param name="doc">The document.</param>
        /// <param name="fileName">Name of the file.</param>
        public ExportJpg(IPdfWrapper doc, string fileName)
        {
            InitializeComponent();
            txtFileName.Text = fileName;
            _doc = doc;
            udTopage.Maximum = _doc.PageCount;
            udFromPage.Maximum = _doc.PageCount - 1;
            udTopage.Value = _doc.PageCount;
        }

        private void _doc_ExportJpgFinished(object sender, EventArgs e)
        {
            Invoke(new EventHandler(Finished));
        }

        private void _doc_ExportJpgProgress(object sende, ExportJpgProgressArgs e)
        {
            e.ReturnValue= (bool)Invoke(new EventHandler<ExportJpgProgressArgs>(UpdateProgress),this,  e);
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            if (btnExport.Enabled)
            {
                Close();
            }
            else
            {
                _bCancel = true;
                btnCancel.Enabled = false;
                _doc.CancelJpgExport();
            }
        }

        private void btnExport_Click(object sender, EventArgs e)
        {
            if (btnExport.Enabled)
            {
                if (_doc.IsJpgBusy)
                {
                    if (MessageBox.Show(UIStrings.InformationCurrentExportCancelled, Text, MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question) == DialogResult.No)
                    {
                        return;
                    }
                }

                btnExport.Enabled = false;
                cmdChoseFile.Enabled = false;
                _doc.ExportJpgProgress += _doc_ExportJpgProgress;
                _doc.ExportJpgFinished += _doc_ExportJpgFinished;
                var filename = txtFileName.Text;
                if (!filename.Contains("%d"))
                {
                    filename = filename.Replace(".jpg", "-page%d.jpg");
                }

                if (optPrintAll.Checked)
                {
                    _doc.ExportJpg(filename, 1, _doc.PageCount, Convert.ToDouble(udResolution.Value),
                        (int) udQuality.Value);
                }
                else if (optFromPage.Checked)
                {
                    _doc.ExportJpg(filename, (int) udFromPage.Value, (int) udTopage.Value,
                        Convert.ToDouble(udResolution.Value), (int) udQuality.Value);
                }
                else
                {
                    _doc.ExportJpg(filename, _doc.CurrentPage, _doc.CurrentPage, Convert.ToDouble(udResolution.Value),
                        (int) udQuality.Value, -1);
                }
            }
        }

        private void cmdChoseFile_Click(object sender, EventArgs e)
        {
            if (dlgSave.ShowDialog() == DialogResult.OK)
            {
                txtFileName.Text = dlgSave.FileName;
                btnExport.Enabled = true;
            }
        }

        private void Finished(object sender, EventArgs e)
        {
            if (!_bCancel)
            {
                MessageBox.Show(UIStrings.MsgExportFinished, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                Close();
            }

            btnExport.Enabled = true;
            btnCancel.Enabled = true;
            cmdChoseFile.Enabled = true;

            _doc.ExportJpgProgress -= _doc_ExportJpgProgress;
            _doc.ExportJpgFinished -= _doc_ExportJpgFinished;
        }

        private void frmExportJpg_FormClosing(object sender, FormClosingEventArgs e)
        {
            _doc.ExportJpgProgress -= _doc_ExportJpgProgress;
            _doc.ExportJpgFinished -= _doc_ExportJpgFinished;
        }

        private void optFromPage_CheckedChanged(object sender, EventArgs e)
        {
            udFromPage.Enabled = optFromPage.Checked;
            udTopage.Enabled = optFromPage.Checked;
        }

        private void optPrintAll_CheckedChanged(object sender, EventArgs e)
        {
            udFromPage.Enabled = optFromPage.Checked;
            udTopage.Enabled = optFromPage.Checked;
        }

        private void UpdateProgress(object sender, ExportJpgProgressArgs e)
        {
            pgBar.Maximum = e.PageCount;
            pgBar.Value = e.CurrentPage;
            e.ReturnValue= true;
        }
    }
}