// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-18-2026
//
// Last Modified By : Piero Viano
// Last Modified On : 12-18-2026
// ***********************************************************************
// <copyright file="IPdfForm.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2026
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Args;

namespace PdfViewerLibrary
{
    /// <summary>
    /// The interactive form (AcroForm) of a PDF document: fields, values, reset, actions and saving.
    /// Changes are kept in memory until <see cref="Save(string, PdfFormSaveOptions)" />. JavaScript (calculation, format and
    /// validation scripts) is not run: values are stored exactly as given. All members are thread safe.
    /// </summary>
    public interface IPdfForm
    {
        /// <summary>
        /// Gets a value indicating whether the document has an interactive form with fields.
        /// </summary>
        /// <value><c>true</c> if the document has a form; otherwise, <c>false</c>.</value>
        bool HasForm { get; }

        /// <summary>
        /// Gets a value indicating whether a value was changed since the document was loaded or last saved.
        /// </summary>
        /// <remarks>It compares the values with those of the loaded (or last saved) document, field by field: setting a
        /// field back to its saved value, or a <see cref="Reset()" /> that ends on the saved values, leaves it <c>false</c>.
        /// A reset sets the fields to their default values, which differ from the saved ones when the field has no
        /// default or a different one.</remarks>
        /// <value><c>true</c> if the form has unsaved changes; otherwise, <c>false</c>.</value>
        bool IsModified { get; }

        /// <summary>
        /// Gets a value indicating whether the document also has XFA form data. Only the AcroForm is used.
        /// </summary>
        /// <value><c>true</c> if XFA data is present; otherwise, <c>false</c>.</value>
        bool HasXfa { get; }

        /// <summary>
        /// Gets the terminal fields, in document order. The list is a copy.
        /// </summary>
        /// <value>The fields.</value>
        IList<IPdfFormField> Fields { get; }

        /// <summary>
        /// Gets the first field with the given fully qualified name.
        /// </summary>
        /// <param name="fullName">The full name of the field (the partial names of the field and its parents joined by ".").</param>
        /// <returns>The field, or <c>null</c> when there is none.</returns>
        IPdfFormField GetField(string fullName);

        /// <summary>
        /// Gets the widgets (the places where fields are drawn) of a page, in the order of the page's /Annots array (the page's /Tabs tab order is not applied yet; Phase 6).
        /// </summary>
        /// <param name="page">The page number, 1-based.</param>
        /// <returns>The widgets; empty for a page without widgets or an invalid page number.</returns>
        IList<IPdfFormWidget> GetWidgets(int page);

        /// <summary>
        /// Resets every field to its default value (<c>/DV</c>), like a ResetForm action without fields.
        /// Read-only fields are reset too, as PDF 32000-1 12.7.5.3 and pdf.js do (the read-only flag only blocks user edits);
        /// nothing changes when the document permissions forbid form filling.
        /// </summary>
        void Reset();

        /// <summary>
        /// Resets some fields to their default value, like a ResetForm action with fields.
        /// </summary>
        /// <param name="fullNames">The full names of the fields; a name also selects the fields below it ("a" selects "a.b").
        /// Unknown names are ignored.</param>
        /// <param name="exclude"><c>true</c> to reset every field except the listed ones.</param>
        /// <exception cref="ArgumentNullException"><paramref name="fullNames" /> is <c>null</c>.</exception>
        void Reset(IEnumerable<string> fullNames, bool exclude);

        /// <summary>
        /// Carries out the action of a push button widget. A ResetForm action resets the fields (raising
        /// <see cref="FieldChanged" />); a SubmitForm action raises <see cref="SubmitRequested" /> with the values to submit
        /// and sends nothing. Other widgets and other actions are ignored. The viewer calls this when the user clicks a push
        /// button.
        /// </summary>
        /// <param name="widget">The widget of this form.</param>
        /// <returns><c>true</c> when an action was carried out; otherwise, <c>false</c>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="widget" /> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException"><paramref name="widget" /> does not belong to this form.</exception>
        bool ActivateWidget(IPdfFormWidget widget);

        /// <summary>
        /// Saves the document with the form changes to a file, as an incremental update: the original bytes are kept and the
        /// changes are appended; an encrypted document stays encrypted with its own key. The file can be the one that is
        /// loaded. Afterwards the document is reloaded from the saved bytes (the current page is kept), so later changes
        /// and saves build on the new revision and <see cref="IsModified" /> is <c>false</c>.
        /// The output is written before the reload: if the reload fails, the exception is thrown although the target was written.
        /// </summary>
        /// <param name="fileName">The target file; written through a temporary file, so a failure leaves it untouched.</param>
        /// <param name="options">The options, or <c>null</c> for the defaults.</param>
        /// <exception cref="InvalidOperationException">No document is loaded.</exception>
        /// <exception cref="NotSupportedException">Flattening was requested and is not available.</exception>
        void Save(string fileName, PdfFormSaveOptions options);

        /// <summary>
        /// Saves the document with the form changes to a stream (see <see cref="Save(string, PdfFormSaveOptions)" />).
        /// The stream is not closed.
        /// </summary>
        /// <param name="stream">The writable target stream.</param>
        /// <param name="options">The options, or <c>null</c> for the defaults.</param>
        /// <exception cref="ArgumentNullException"><paramref name="stream" /> is <c>null</c>.</exception>
        /// <exception cref="InvalidOperationException">No document is loaded.</exception>
        /// <exception cref="NotSupportedException">Flattening was requested and is not available.</exception>
        void Save(Stream stream, PdfFormSaveOptions options);

        /// <summary>
        /// Occurs after a field got another value, through the API or a reset. It is raised on the calling thread, outside the
        /// internal locks, once per changed field.
        /// </summary>
        event EventHandler<PdfFormFieldChangedArgs> FieldChanged;

        /// <summary>
        /// Occurs when a SubmitForm action is activated (<see cref="ActivateWidget" />). The library makes no HTTP request.
        /// </summary>
        event EventHandler<PdfFormSubmitArgs> SubmitRequested;
    }
}
