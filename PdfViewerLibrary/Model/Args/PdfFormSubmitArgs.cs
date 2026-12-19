// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-18-2026
//
// Last Modified By : Piero Viano
// Last Modified On : 12-18-2026
// ***********************************************************************
// <copyright file="PdfFormSubmitArgs.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2026
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Args
{
    /// <summary>
    /// The data of <see cref="IPdfForm.SubmitRequested" />: a SubmitForm action of a push button was activated.
    /// The library sends nothing: the host application decides what to do with the request.
    /// </summary>
    /// <seealso cref="System.EventArgs" />
    public class PdfFormSubmitArgs : EventArgs
    {
        private const int GetMethodFlag = 1 << 3;
        private const int XfdfFlag = 1 << 5;
        private const int SubmitPdfFlag = 1 << 8;

        /// <summary>
        /// Initializes a new instance of the <see cref="PdfFormSubmitArgs" /> class.
        /// </summary>
        /// <param name="url">The target URL of the action.</param>
        /// <param name="flags">The raw flags of the action.</param>
        /// <param name="fieldValues">The values to submit, by full field name.</param>
        public PdfFormSubmitArgs(string url, int flags, IDictionary<string, IList<string>> fieldValues)
        {
            Url = url;
            Flags = flags;
            FieldValues = fieldValues ?? new Dictionary<string, IList<string>>();
            Fields = new Dictionary<string, string>();
            foreach (var pair in FieldValues)
            {
                Fields[pair.Key] = pair.Value.Count > 0 ? pair.Value[0] : string.Empty;
            }
        }

        /// <summary>
        /// Gets the target URL of the action (a string or the URL of a file specification), or <c>null</c> when it has none.
        /// </summary>
        /// <value>The URL.</value>
        public string Url { get; private set; }

        /// <summary>
        /// Gets the raw <c>/Flags</c> of the SubmitForm action (PDF 32000-1, table 237).
        /// </summary>
        /// <value>The flags.</value>
        public int Flags { get; private set; }

        /// <summary>
        /// Gets a value indicating whether the action asks for the HTTP GET method (otherwise POST).
        /// </summary>
        /// <value><c>true</c> for GET; otherwise, <c>false</c>.</value>
        public bool UseGetMethod
        {
            get { return (Flags & GetMethodFlag) != 0; }
        }

        /// <summary>
        /// Gets a value indicating whether the action asks for the values as XFDF.
        /// </summary>
        /// <value><c>true</c> for XFDF; otherwise, <c>false</c>.</value>
        public bool AsXfdf
        {
            get { return (Flags & XfdfFlag) != 0; }
        }

        /// <summary>
        /// Gets a value indicating whether the action asks for the whole document as PDF.
        /// </summary>
        /// <value><c>true</c> for PDF; otherwise, <c>false</c>.</value>
        public bool AsPdf
        {
            get { return (Flags & SubmitPdfFlag) != 0; }
        }

        /// <summary>
        /// Gets the values to submit, by full field name, one value per field. The Include/Exclude choice of the action, the
        /// <see cref="Enums.PdfFormFieldFlags.NoExport" /> flag, push buttons, signatures and (unless the action asks for
        /// them) fields without a value are already applied. A multiple selection list box has its first selected value here:
        /// see <see cref="FieldValues" />.
        /// </summary>
        /// <value>The fields.</value>
        public IDictionary<string, string> Fields { get; private set; }

        /// <summary>
        /// Gets the same fields as <see cref="Fields" /> with all their values (more than one only for a multiple selection
        /// list box).
        /// </summary>
        /// <value>The field values.</value>
        public IDictionary<string, IList<string>> FieldValues { get; private set; }
    }
}
