// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-18-2026
//
// Last Modified By : Piero Viano
// Last Modified On : 12-18-2026
// ***********************************************************************
// <copyright file="IPdfFormWidget.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2026
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Drawing;

namespace PdfViewerLibrary
{
    /// <summary>
    /// A widget: one place on a page where a field is drawn.
    /// </summary>
    public interface IPdfFormWidget
    {
        /// <summary>
        /// Gets the field the widget belongs to.
        /// </summary>
        /// <value>The field.</value>
        IPdfFormField Field { get; }

        /// <summary>
        /// Gets the page the widget is on, 1-based like the rest of the library; 0 when the widget is on no page.
        /// </summary>
        /// <value>The page number.</value>
        int Page { get; }

        /// <summary>
        /// Gets the rectangle of the widget in PDF user space of its page: points, origin at the lower left corner
        /// (<c>X</c>, <c>Y</c> are the left and bottom edges), not rotated.
        /// </summary>
        /// <value>The rectangle.</value>
        RectangleF Rectangle { get; }

        /// <summary>
        /// Gets the export value of the state this widget stands for: of a check box the value of its checked state, of a
        /// radio button the value its button selects. <c>null</c> for the other kinds.
        /// </summary>
        /// <value>The export value.</value>
        string ExportValue { get; }

        /// <summary>
        /// Gets a value indicating whether the widget is not shown (annotation flags Hidden or NoView).
        /// </summary>
        /// <value><c>true</c> if hidden; otherwise, <c>false</c>.</value>
        bool IsHidden { get; }
    }
}
