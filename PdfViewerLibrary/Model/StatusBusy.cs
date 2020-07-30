// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 01-02-2020
// ***********************************************************************
// <copyright file="StatusBusy.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Windows.Forms;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Forms;

namespace PdfViewerLibrary.Model
{
    /// <summary>
    /// Class StatusBusy.
    /// Implements the <see cref="System.IDisposable" />
    /// </summary>
    /// <seealso cref="System.IDisposable" />
    internal class StatusBusy : IDisposable
    {
        /// <summary>
        /// The old cursor
        /// </summary>
        private readonly Cursor _oldCursor;
        /// <summary>
        /// The old status
        /// </summary>
        private readonly string _oldStatus;

        /// <summary>
        /// The disposed value
        /// </summary>
        private bool _disposedValue;
        /// <summary>
        /// The PDF control
        /// </summary>
        private PdfViewerControl _pdfControl;


        /// <summary>
        /// Initializes a new instance of the <see cref="StatusBusy"/> class.
        /// </summary>
        /// <param name="pdfControl">The PDF control.</param>
        /// <param name="statusText">The status text.</param>
        public StatusBusy(PdfViewerControl pdfControl, string statusText)
        {
            _pdfControl = pdfControl;
            _oldStatus = _pdfControl.StatusLabel.Text;
            _oldCursor = _pdfControl.Cursor;

            _pdfControl.StatusLabel.Text = statusText;
            _pdfControl.Cursor = Cursors.WaitCursor;
            Application.DoEvents();
        }

        /// <summary>
        /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Releases unmanaged and - optionally - managed resources.
        /// </summary>
        /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
        protected void Dispose(bool disposing)
        {
            if (!_disposedValue)
            {
                if (disposing)
                {
                    _pdfControl.StatusLabel.Text = _oldStatus;
                    _pdfControl.Cursor = _oldCursor;
                }
            }

            _disposedValue = true;
        }
    }
}