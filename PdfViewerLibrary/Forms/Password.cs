// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="Password.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Windows.Forms;

namespace PdfViewerLibrary.Forms
{
    /// <summary>
    /// Password class
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    public partial class Password : Form
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="Password" /> class.
        /// </summary>
        public Password()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Gets the user password.
        /// </summary>
        /// <value>The user password.</value>
        public string UserPassword => txtUserPwd.Text;

        /// <summary>
        /// Gets the owner password.
        /// </summary>
        /// <value>The owner password.</value>
        public string OwnerPassword => txtOwnPwd.Text;

        /// <summary>
        /// Handles the Click event of the cmdAccept control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void cmdAccept_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}