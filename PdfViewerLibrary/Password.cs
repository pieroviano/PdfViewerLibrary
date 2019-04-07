using System;
using System.Windows.Forms;

namespace PdfViewerLibrary
{
    public partial class Password : Form
    {
        public Password()
        {
            InitializeComponent();
        }

        public string UserPassword => txtUserPwd.Text;

        public string OwnerPassword => txtOwnPwd.Text;

        private void cmdAccept_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}