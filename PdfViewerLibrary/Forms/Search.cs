// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="Search.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Windows.Forms;
using PdfViewerLibrary.Model.EventArgs;

namespace PdfViewerLibrary.Forms
{
    /// <summary>
    /// Search class
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    public partial class Search : Form
    {
        /// <summary>
        /// The callback
        /// </summary>
        private readonly EventHandler<SearchArgs> _callback;
        /// <summary>
        /// From begin
        /// </summary>
        private bool _fromBegin = true;

        /// <summary>
        /// Initializes a new instance of the <see cref="Search" /> class.
        /// </summary>
        /// <param name="callback">The callback.</param>
        public Search(EventHandler<SearchArgs> callback)
        {
            InitializeComponent();
            _callback = callback;
            Load += frmSearch_Load;
            FormClosing += frmSearch_FormClosing;
        }

        /// <summary>
        /// Handles the KeyUp event of the HookManager control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="KeyEventArgs" /> instance containing the event data.</param>
        public void HookManager_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Return)
            {
                btnSearch.PerformClick();
            }
            else if (e.KeyCode == Keys.F3)
            {
                btnSearchNext.PerformClick();
            }
        }

        /// <summary>
        /// Handles the Click event of the btnSearch control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void btnSearch_Click(object sender, EventArgs e)
        {
            _callback?.Invoke(sender, new SearchArgs(
                txtSearch.Text,
                true, //Search from begin
                chkMatchCase.Checked, //Match upper/lower
                chkFullSearch.Checked, //Full document
                false, //Find Next
                chkSearchUp.Checked, //Backward
                chkWholeWord.Checked //Match whole word
            ));
        }

        /// <summary>
        /// Handles the Click event of the btnSearchNext control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void btnSearchNext_Click(object sender, EventArgs e)
        {
            var res = 0;
            if (_callback != null)
            {
                var searchArgs = new SearchArgs(
                    txtSearch.Text,
                    _fromBegin,
                    chkMatchCase.Checked, //Match upper/lower
                    chkFullSearch.Checked, //Full document
                    true, //Find Next
                    chkSearchUp.Checked, //backward
                    chkWholeWord.Checked //Match whole word
                );
                _callback.Invoke(sender, searchArgs);
                res = searchArgs.ReturnValue;
            }

            _fromBegin = false;
            if (res == 0)
            {
                if (MessageBox.Show(@"No result found. Do you want to start from beginning?", Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    _fromBegin = true;
                    btnSearch.PerformClick();
                }
            }
        }

        /// <summary>
        /// Handles the FormClosing event of the frmSearch control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="FormClosingEventArgs"/> instance containing the event data.</param>
        private void frmSearch_FormClosing(object sender, FormClosingEventArgs e)
        {
            //   Gma.UserActivityMonitor.HookManager.KeyUp -= new KeyEventHandler(HookManager_KeyUp);
        }

        /// <summary>
        /// Handles the Load event of the frmSearch control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void frmSearch_Load(object sender, EventArgs e)
        {
            // Gma.UserActivityMonitor.HookManager.KeyUp += new KeyEventHandler(HookManager_KeyUp);
        }
    }
}