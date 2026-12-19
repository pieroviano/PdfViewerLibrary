// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-18-2026
//
// Last Modified By : Piero Viano
// Last Modified On : 12-18-2026
// ***********************************************************************
// <copyright file="IPdfFormDocument.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2026
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary
{
    /// <summary>
    /// A PDF document that exposes its interactive form. Implemented by the managed wrapper; <see cref="IPdfWrapper" />
    /// is left unchanged so that existing implementations stay compatible. Use
    /// <c>(wrapper as IPdfFormDocument)?.Form</c>, or <c>PdfViewerControl.Form</c>.
    /// </summary>
    public interface IPdfFormDocument
    {
        /// <summary>
        /// Gets the form of the loaded document. Never <c>null</c>: without a document, or for a document without
        /// interactive form, <see cref="IPdfForm.HasForm" /> is <c>false</c> and the lists are empty. The same object stays
        /// valid when the document is saved (it is reloaded) or another one is loaded.
        /// </summary>
        /// <value>The form.</value>
        IPdfForm Form { get; }
    }
}
