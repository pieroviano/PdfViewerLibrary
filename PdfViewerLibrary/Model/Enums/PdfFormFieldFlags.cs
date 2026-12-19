// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-18-2026
//
// Last Modified By : Piero Viano
// Last Modified On : 12-18-2026
// ***********************************************************************
// <copyright file="PdfFormFieldFlags.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2026
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;

namespace PdfViewerLibrary.Enums
{
    /// <summary>
    /// The field flags (<c>/Ff</c>) of a form field that are not already given by <see cref="PdfFormFieldKind" />,
    /// with their PDF bit values (PDF 32000-1, 12.7.3.1 and the tables of the field types).
    /// Several flags share a bit because they apply to different kinds of fields.
    /// </summary>
    [Flags]
    public enum PdfFormFieldFlags
    {
        /// <summary>
        /// No flag.
        /// </summary>
        None = 0,

        /// <summary>
        /// The user may not change the value (bit 1).
        /// </summary>
        ReadOnly = 1,

        /// <summary>
        /// The field must have a value when the form is submitted (bit 2).
        /// </summary>
        Required = 1 << 1,

        /// <summary>
        /// The field is not exported by a submit action (bit 3).
        /// </summary>
        NoExport = 1 << 2,

        /// <summary>
        /// Text field: the text has several lines (bit 13).
        /// </summary>
        Multiline = 1 << 12,

        /// <summary>
        /// Text field: the text is a password and is not shown (bit 14).
        /// </summary>
        Password = 1 << 13,

        /// <summary>
        /// Radio buttons: exactly one button is always selected (bit 15).
        /// </summary>
        NoToggleToOff = 1 << 14,

        /// <summary>
        /// Combo box: the user can type a value that is not in the list (bit 19).
        /// </summary>
        Edit = 1 << 18,

        /// <summary>
        /// Choice field: the options should be sorted (bit 20).
        /// </summary>
        Sort = 1 << 19,

        /// <summary>
        /// Text field: the value is the path of a file (bit 21).
        /// </summary>
        FileSelect = 1 << 20,

        /// <summary>
        /// List box: several options can be selected (bit 22).
        /// </summary>
        MultiSelect = 1 << 21,

        /// <summary>
        /// Text and editable combo box: the text is not spell checked (bit 23).
        /// </summary>
        DoNotSpellCheck = 1 << 22,

        /// <summary>
        /// Text field: the text does not scroll beyond the field (bit 24).
        /// </summary>
        DoNotScroll = 1 << 23,

        /// <summary>
        /// Text field: the characters are spread in equal cells, up to <see cref="IPdfFormField.MaxLength" /> (bit 25).
        /// </summary>
        Comb = 1 << 24,

        /// <summary>
        /// Text field: the value is rich text (bit 26). Rich text is not supported: the plain value is used.
        /// </summary>
        RichText = 1 << 25,

        /// <summary>
        /// Radio buttons: the buttons with the same export value are selected together (bit 26).
        /// </summary>
        RadiosInUnison = 1 << 25,

        /// <summary>
        /// Choice field: the value is committed as soon as the selection changes (bit 27).
        /// </summary>
        CommitOnSelChange = 1 << 26
    }
}
