// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-08-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 12-08-2019
// ***********************************************************************
// <copyright file="IPdfViewer.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Windows.Forms;
using PdfViewerLibrary.UserActivityMonitor;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// IPdfViewer interface
    /// Implements the <see cref="PdfViewerLibrary.Interfaces.IPdfViewerControl" />
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPdfViewerControl" />
    public interface IPdfViewer : IPdfViewerControl
    {
        /// <summary>
        /// Occurs when handle is available.
        /// </summary>
        event System.EventHandler HandleAvailable;

        /// <summary>
        /// Shows the dialog.
        /// </summary>
        /// <returns>DialogResult.</returns>
        DialogResult ShowDialog();

        /// <summary>
        /// Gets or sets the start position.
        /// </summary>
        /// <value>The start position.</value>
        FormStartPosition StartPosition { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether [top most].
        /// </summary>
        /// <value><c>true</c> if [top most]; otherwise, <c>false</c>.</value>
        bool TopMost { get; set; }

    }
}