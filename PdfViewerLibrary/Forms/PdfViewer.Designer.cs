// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-07-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 12-07-2019
// ***********************************************************************
// <copyright file="PdfViewer.Designer.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Forms
{
    /// <summary>
    /// Class PdfViewer.
    /// Implements the <see cref="WindowsFormsLibrary.Forms.HiddenForm" />
    /// Implements the <see cref="PdfViewerLibrary.Interfaces.IPdfViewer" />
    /// </summary>
    /// <seealso cref="WindowsFormsLibrary.Forms.HiddenForm" />
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPdfViewer" />
    partial class PdfViewer
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            Instance?.Dispose();
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(PdfViewer));
            this.SuspendLayout();
            // 
            // PdfViewer
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(800, 450);
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.Name = "PdfViewer";
            this.Text = "PdfViewer";
            this.ResumeLayout(false);

        }

        #endregion
    }
}