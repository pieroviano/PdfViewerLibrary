// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-18-2026
//
// Last Modified By : Piero Viano
// Last Modified On : 12-18-2026
// ***********************************************************************
// <copyright file="IPdfFormField.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2026
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary
{
    /// <summary>
    /// A terminal field of the interactive form. The object stays valid when the document is saved (it is reloaded); after
    /// another document is loaded, or when the field is no longer in the document, its members throw
    /// <see cref="InvalidOperationException" />.
    /// </summary>
    public interface IPdfFormField
    {
        /// <summary>
        /// Gets the fully qualified name: the partial names of the field and its parents joined by ".".
        /// </summary>
        /// <value>The full name.</value>
        string FullName { get; }

        /// <summary>
        /// Gets the partial name (<c>/T</c>) of the field.
        /// </summary>
        /// <value>The partial name.</value>
        string PartialName { get; }

        /// <summary>
        /// Gets the alternate name (<c>/TU</c>), shown to the user as tooltip; empty when there is none.
        /// </summary>
        /// <value>The alternate name.</value>
        string AlternateName { get; }

        /// <summary>
        /// Gets the kind of the field.
        /// </summary>
        /// <value>The kind.</value>
        PdfFormFieldKind Kind { get; }

        /// <summary>
        /// Gets the field flags (<c>/Ff</c>) that <see cref="Kind" /> does not already express.
        /// </summary>
        /// <value>The flags.</value>
        PdfFormFieldFlags Flags { get; }

        /// <summary>
        /// Gets a value indicating whether the value cannot be changed: the <see cref="PdfFormFieldFlags.ReadOnly" /> flag is
        /// set, or the permissions of the encrypted document do not allow filling in forms.
        /// </summary>
        /// <value><c>true</c> if the field is read-only; otherwise, <c>false</c>.</value>
        bool IsReadOnly { get; }

        /// <summary>
        /// Gets or sets the value: the text of a text field; the export value of the selected option of a combo box or list
        /// box ("" when none; for a multiple selection list box the first selected value); the export value of the checked
        /// state of a check box or radio group, or <c>Off</c>. <c>null</c> for push buttons and signature fields.
        /// Setting the same value again changes nothing and raises no event.
        /// </summary>
        /// <value>The value.</value>
        /// <exception cref="ArgumentException">The value has the wrong type for the field, is not an option of a choice field
        /// that is not an editable combo box, is not a state of the button, is <c>null</c>, or is longer than
        /// <see cref="MaxLength" />.</exception>
        /// <exception cref="InvalidOperationException">The field is read-only (<see cref="IsReadOnly" />), has no value
        /// (push button, signature) or is no longer in the document.</exception>
        string Value { get; set; }

        /// <summary>
        /// Gets or sets all the selected values. A snapshot list: empty when nothing is selected, one value for the other
        /// fields with a value, several only for a multiple selection list box (<see cref="PdfFormFieldFlags.MultiSelect" />).
        /// Setting several values on another field throws <see cref="ArgumentException" />; the other rules are those of
        /// <see cref="Value" />.
        /// </summary>
        /// <value>The values.</value>
        IList<string> Values { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether a check box or radio group is checked. For a radio group, <c>true</c>
        /// selects the first button. <c>false</c> for the other kinds; setting them throws <see cref="ArgumentException" />.
        /// </summary>
        /// <value><c>true</c> if checked; otherwise, <c>false</c>.</value>
        bool Checked { get; set; }

        /// <summary>
        /// Gets the default value (<c>/DV</c>) the field has after a reset; "" when there is none.
        /// </summary>
        /// <value>The default value.</value>
        string DefaultValue { get; }

        /// <summary>
        /// Gets the maximum number of characters of a text field; 0 when there is no limit.
        /// </summary>
        /// <value>The maximum length.</value>
        int MaxLength { get; }

        /// <summary>
        /// Gets the options of a combo box or list box; empty for the other kinds. The list is a copy.
        /// </summary>
        /// <value>The options.</value>
        IList<PdfFormOption> Options { get; }

        /// <summary>
        /// Gets the widgets of the field. A radio group has one per button. The list is a copy.
        /// </summary>
        /// <value>The widgets.</value>
        IList<IPdfFormWidget> Widgets { get; }

        /// <summary>
        /// Gets a value indicating whether a signature field has a signature (<c>/V</c> present). The signature is not
        /// verified. <c>false</c> for the other kinds.
        /// </summary>
        /// <value><c>true</c> if the field is signed; otherwise, <c>false</c>.</value>
        bool IsSigned { get; }
    }
}
