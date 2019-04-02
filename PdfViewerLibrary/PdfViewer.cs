using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace PDFViewer
{
    public partial class PdfViewer : UserControl
    {
        private frmPDFViewer _frmPdfViewer;

        public PdfViewer()
        {
            InitializeComponent();
            _frmPdfViewer = new frmPDFViewer();
            _frmPdfViewer.TopLevel = false;
            _frmPdfViewer.Dock = DockStyle.Fill;
            _frmPdfViewer.FormBorderStyle = FormBorderStyle.None;
            Controls.Add(_frmPdfViewer);
        }

        public void SaveAsText(string fileName)
        {
            _frmPdfViewer.SaveAsText(fileName);
        }

        public int CurrentTab
        {
            get { return _frmPdfViewer.CurrentTab; }
            set { _frmPdfViewer.CurrentTab = value; }
        }


    }
}
