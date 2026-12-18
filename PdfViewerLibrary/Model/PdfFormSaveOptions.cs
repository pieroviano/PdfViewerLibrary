// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-18-2026
//
// Last Modified By : Piero Viano
// Last Modified On : 12-18-2026
// ***********************************************************************
// <copyright file="PdfFormSaveOptions.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2026
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary
{
    /// <summary>
    /// The options of <see cref="IPdfForm.Save(string, PdfFormSaveOptions)" />.
    /// </summary>
    public class PdfFormSaveOptions
    {
        /// <summary>
        /// Gets or sets a value indicating whether the field appearances are burned into the page content and the form
        /// is removed. The default is <c>false</c>: the fields stay editable.
        /// </summary>
        /// <value><c>true</c> to flatten the form; otherwise, <c>false</c>.</value>
        public bool Flatten { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether, when <see cref="Flatten" /> is set, the signature fields are
        /// flattened too. The default is <c>false</c>: they keep their field and signature. Without
        /// <see cref="Flatten" /> the value is ignored.
        /// </summary>
        /// <value><c>true</c> to flatten the signature fields; otherwise, <c>false</c>.</value>
        public bool IncludeSignatures { get; set; }
    }
}
