// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-18-2026
//
// Last Modified By : Piero Viano
// Last Modified On : 12-18-2026
// ***********************************************************************
// <copyright file="PdfFormFieldChangedArgs.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2026
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Args
{
    /// <summary>
    /// The data of <see cref="IPdfForm.FieldChanged" />: a field got another value.
    /// </summary>
    /// <seealso cref="System.EventArgs" />
    public class PdfFormFieldChangedArgs : EventArgs
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PdfFormFieldChangedArgs" /> class.
        /// </summary>
        /// <param name="field">The field that changed.</param>
        /// <param name="oldValues">The values before the change.</param>
        /// <param name="newValues">The values after the change.</param>
        public PdfFormFieldChangedArgs(IPdfFormField field, IList<string> oldValues, IList<string> newValues)
        {
            Field = field;
            OldValues = oldValues ?? new List<string>();
            NewValues = newValues ?? new List<string>();
        }

        /// <summary>
        /// Gets the field that changed.
        /// </summary>
        /// <value>The field.</value>
        public IPdfFormField Field { get; private set; }

        /// <summary>
        /// Gets the value before the change (see <see cref="IPdfFormField.Value" />).
        /// </summary>
        /// <value>The old value; for a multiple selection list box the first selected value.</value>
        public string OldValue
        {
            get { return OldValues.Count > 0 ? OldValues[0] : string.Empty; }
        }

        /// <summary>
        /// Gets the value after the change (see <see cref="IPdfFormField.Value" />).
        /// </summary>
        /// <value>The new value; for a multiple selection list box the first selected value.</value>
        public string NewValue
        {
            get { return NewValues.Count > 0 ? NewValues[0] : string.Empty; }
        }

        /// <summary>
        /// Gets all the values before the change (more than one only for a multiple selection list box).
        /// </summary>
        /// <value>The old values.</value>
        public IList<string> OldValues { get; private set; }

        /// <summary>
        /// Gets all the values after the change (more than one only for a multiple selection list box).
        /// </summary>
        /// <value>The new values.</value>
        public IList<string> NewValues { get; private set; }
    }
}
