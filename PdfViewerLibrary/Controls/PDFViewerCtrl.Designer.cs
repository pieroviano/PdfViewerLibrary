// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-07-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 12-07-2019
// ***********************************************************************
// <copyright file="PDFViewerCtrl.Designer.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Controls
{
    /// <summary>
    /// Class PdfViewerCtrl.
    /// Implements the <see cref="PdfViewerLibrary.Controls.PageViewer" />
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Controls.PageViewer" />
    partial class PdfViewerCtrl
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
            if (disposing)
            {
                components?.Dispose();
                // Nothing to release when no file was loaded; the stream keeps the file locked until closed.
                _pdfDoc?.Dispose();
                _pdfDoc = null;
                _fs?.Dispose();
                _fs = null;
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.SuspendLayout();
            // 
            // PDFViewer
            // 
            this.Name = "PDFViewer";
            this.Size = new System.Drawing.Size(506, 383);
            this.ResumeLayout(false);

        }

        #endregion
    }
}
