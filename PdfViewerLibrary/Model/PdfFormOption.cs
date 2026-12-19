// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-18-2026
//
// Last Modified By : Piero Viano
// Last Modified On : 12-18-2026
// ***********************************************************************
// <copyright file="PdfFormOption.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2026
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary
{
    /// <summary>
    /// An option of a combo box or list box (<see cref="IPdfFormField.Options" />).
    /// </summary>
    public class PdfFormOption
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PdfFormOption" /> class.
        /// </summary>
        /// <param name="exportValue">The value stored in the field when the option is selected.</param>
        /// <param name="displayText">The text shown to the user.</param>
        public PdfFormOption(string exportValue, string displayText)
        {
            ExportValue = exportValue;
            DisplayText = displayText;
        }

        /// <summary>
        /// Gets the value stored in the field when the option is selected.
        /// </summary>
        /// <value>The export value.</value>
        public string ExportValue { get; private set; }

        /// <summary>
        /// Gets the text shown to the user; equal to <see cref="ExportValue" /> when the option has no separate text.
        /// </summary>
        /// <value>The display text.</value>
        public string DisplayText { get; private set; }

        /// <inheritdoc />
        public override string ToString()
        {
            return DisplayText;
        }
    }
}
