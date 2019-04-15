using System;
using System.Windows.Forms;

namespace PdfViewerLibrary.Forms
{
    /// <summary>
    ///     Password class
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    public partial class Password : Form
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="Password" /> class.
        /// </summary>
        public Password()
        {
            InitializeComponent();
        }

        /// <summary>
        ///     Gets the user password.
        /// </summary>
        /// <value>
        ///     The user password.
        /// </value>
        public string UserPassword => txtUserPwd.Text;

        /// <summary>
        ///     Gets the owner password.
        /// </summary>
        /// <value>
        ///     The owner password.
        /// </value>
        public string OwnerPassword => txtOwnPwd.Text;

        private void cmdAccept_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}