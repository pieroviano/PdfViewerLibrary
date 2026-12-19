// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-18-2026
//
// Last Modified By : Piero Viano
// Last Modified On : 12-18-2026
// ***********************************************************************
// <copyright file="PdfFormFieldKind.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2026
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Enums
{
    /// <summary>
    /// The kind of an interactive form field (<see cref="IPdfFormField.Kind" />).
    /// </summary>
    public enum PdfFormFieldKind
    {
        /// <summary>
        /// A text field.
        /// </summary>
        Text,

        /// <summary>
        /// A check box. Its value is the export value of the checked state, or <c>Off</c>.
        /// </summary>
        CheckBox,

        /// <summary>
        /// A group of radio buttons (one field, one widget per button). Its value is the export value of the selected
        /// button, or <c>Off</c>.
        /// </summary>
        RadioGroup,

        /// <summary>
        /// A push button. It has no value; it can carry an action (<see cref="IPdfForm.ActivateWidget" />).
        /// </summary>
        PushButton,

        /// <summary>
        /// A combo box (drop-down list, editable or not).
        /// </summary>
        ComboBox,

        /// <summary>
        /// A list box (single or multiple selection).
        /// </summary>
        ListBox,

        /// <summary>
        /// A signature field. It is listed and drawn, never signed or verified by the library.
        /// </summary>
        Signature
    }
}
