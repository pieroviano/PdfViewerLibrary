using System;
using System.IO;
using System.Windows.Forms;
using PdfViewerLibrary.Forms;

namespace LoadStream
{
    public partial class MainForm : PdfViewer
    {
        private FileStream _fileStream;

        public MainForm()
        {
            InitializeComponent();
        }

        private void exitToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }

        private void openStreamToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (openFileDialog.ShowDialog() == DialogResult.OK)
            {
                _fileStream = File.OpenRead(openFileDialog.FileName);
                Instance.LoadStream(_fileStream);
            }
        }
    }
}
