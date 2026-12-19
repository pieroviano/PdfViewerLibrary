PdfViewer Library

Copyright: Copyright (c) Piero Viano. All rights reserved.
Company: AutoInform

## PDF engine

Documents are parsed and rendered by a managed C# engine behind the `IPdfWrapper`/`IPdfPage` interfaces; no native code
is needed. The obsolete `Wrapping.x86` and `Wrapping.x64` types of the former native engine have been removed.

## Zoom to a rectangle

The toolbar of `PdfViewerControl` has a "Zoom area" toggle button. While it is checked (`ZoomRectangleMode` is `true`) the
cursor is a cross and dragging the left button on the page draws a frame; on release the page is zoomed so that the framed
area fills the view, and it is scrolled to the middle of the view. The mode then ends by itself (the button is unchecked and
the page can be panned and its form fields used again). Choices:

- A click without a drag, or a frame smaller than 5 pixels, does nothing and keeps the mode.
- Esc, a second click on the button, or `ZoomRectangleMode = false` leaves the mode and cancels a drag in progress.
- The zoom is limited to 600 dpi; links and form fields are not used while the mode is on.
- The frame is an overlay of the page view paint on every build (no XOR drawing), and the selection is raised by the page
  view's own mouse events, so it works the same with the Windows hooks and with the GTK pointer events.

## Forms

AcroForm (interactive PDF form) fields can be read, filled and saved from code, and filled in place in
`PdfViewerControl` and the `PdfViewer` form. The form is available through `IPdfFormDocument.Form` (implemented by the
managed `IPdfWrapper`; `IPdfWrapper` itself is unchanged) and through `PdfViewerControl.Form`, which is never `null`
(`HasForm` is `false` without a form).

### What is supported

- **Field kinds** (`PdfFormFieldKind`): text (single line, multiline, password, comb, `MaxLength`), check box, radio
  group (one field, one widget per button), push button, combo box (also editable), list box (also multiple selection)
  and signature field.
- **Values:** `Value` (text, export value of a choice or of the checked state, or `Off`), `Values` (several selected
  options of a multiple selection list box) and `Checked` (check box, radio group). Setting a value validates it: the
  wrong type, an option that is not in a non-editable choice field, a text longer than `MaxLength` or a `null` throw
  `ArgumentException`; a read-only field (the flag, or an encrypted document that forbids filling in forms) throws
  `InvalidOperationException`, and so does setting a value on a push button or a signature field, which have no value.
  Setting the value a field already has changes nothing.
- **Appearances** of the changed fields are regenerated, also for text the field font cannot encode.
- **Push buttons:** a ResetForm action resets the fields; a SubmitForm action raises `SubmitRequested` with the URL, the
  flags and the values to submit. The library sends nothing: the host decides. Other actions are ignored.
- **Signature fields** are listed and drawn, view only (`IsSigned` tells whether `/V` is present).
- **Reset:** `Reset()` and `Reset(names, exclude)` set the fields to their default value (`/DV`).
- **Save** is an incremental update: the original bytes are kept and the changes appended. It can overwrite the loaded
  file (through a temporary file) or write a new file or stream. An encrypted document stays encrypted with its own key.
  After saving, the document is reloaded from the saved bytes and `IsModified` is `false`.
- **Flatten** (`PdfFormSaveOptions.Flatten`) burns the appearances into the page content and removes the fields.
  Signature fields keep their field and signature unless `IncludeSignatures` is set. Like every save, a flattened save reloads the document from the written file, so afterwards it has no fillable fields (in the viewer the flattened file becomes the current one).

### Reading and filling from code

```csharp
using PdfViewerLibrary;
using PdfViewerLibrary.Args;

IPdfWrapper wrapper = new PdfWrapperCreator().GetPdfWrapper();
if (wrapper.LoadPdf(@"C:\forms\application.pdf"))
{
    IPdfForm form = ((IPdfFormDocument)wrapper).Form;

    // Enumerate the fields
    foreach (IPdfFormField field in form.Fields)
    {
        Console.WriteLine($"{field.FullName} {field.Kind} = '{field.Value}' (read-only: {field.IsReadOnly})");
        foreach (PdfFormOption option in field.Options)           // combo box and list box
        {
            Console.WriteLine($"  {option.ExportValue}: {option.DisplayText}");
        }
    }

    form.FieldChanged += (s, e) =>
        Console.WriteLine($"{e.Field.FullName}: '{e.OldValue}' -> '{e.NewValue}'");
    form.SubmitRequested += (s, e) =>
    {
        // e.Url, e.UseGetMethod, e.AsXfdf, e.AsPdf; e.Fields maps the full name to the value.
        // Nothing was sent: do it here.
    };

    // Set values
    form.GetField("name").Value = "Mario Rossi";
    form.GetField("newsletter").Checked = true;                    // check box
    form.GetField("gender").Value = "F";                           // radio group: export value of a button
    form.GetField("country").Value = "IT";                         // combo box: an export value
    form.GetField("languages").Values = new[] { "en", "it" };      // multiple selection list box

    // Save over the same file, to a new file, or flattened
    form.Save(@"C:\forms\application.pdf", null);
    form.Save(@"C:\forms\filled.pdf", new PdfFormSaveOptions());
    form.Save(@"C:\forms\printable.pdf", new PdfFormSaveOptions { Flatten = true });
}
```

`GetField` returns `null` for an unknown name. `GetWidgets(page)` lists the widgets of a page (1-based) with their
rectangle in PDF user space. `form.ActivateWidget(widget)` carries out the action of a push button, as a click does in
the viewer. The form raises its events on the calling thread, outside its internal locks.

### In the viewer

```csharp
using PdfViewerLibrary;
using PdfViewerLibrary.Controls;
using System.Windows.Forms;

var viewer = new PdfViewerControl();                                // FormFillingEnabled and HighlightFormFields default to true
viewer.PromptToSaveOnClose = true;                                  // default: ask before the host form closes
viewer.PromptToSaveOnLoad = true;                                   // default false: ask before LoadPdf(file) replaces it
viewer.FormModifiedChanged += (s, e) => saveButton.Enabled = viewer.IsFormModified;

bool loaded = false;
viewer.LoadPdf(ref loaded, @"C:\forms\application.pdf");
viewer.Form.SubmitRequested += (s, e) => MessageBox.Show(e.Url);    // read Form again after loading another file

bool saved = viewer.SaveForm();                                     // over the loaded file; asks for a file for a stream
viewer.SaveFormAs(@"C:\forms\flat.pdf", new PdfFormSaveOptions { Flatten = true });
```

- `FormFillingEnabled` switches filling by the user on or off; `HighlightFormFields` marks the fillable fields with a
  translucent blue overlay (default on). While the document has a form, the toolbar shows a "Fields" toggle button that
  switches the highlight. `FormSaveVisible` shows or hides the Save and Save As buttons.
- `SaveForm` and `SaveFormAs` return `false` when there is no document, the user cancels or saving fails; failures and
  questions go through `FormSaveInteraction` (derive from `PdfFormSaveInteraction` to answer them from code instead of
  showing dialogs). `PdfViewer` shows `*` after the title while the form has unsaved changes.
- Keyboard and mouse: click a text, combo box or list box field to open the editor over it; click a check box, radio
  button or push button to toggle or activate it. In the editor, Enter commits (in a multiline field, Ctrl+Enter), Esc
  cancels, and losing focus commits. Tab and Shift+Tab move to the next and previous fillable field (the page's `/Tabs`
  order, across pages); on a focused check box, radio button or push button Space (or Enter) toggles or activates it, and
  Esc drops the focus. Read-only, hidden and signature widgets are skipped.

### Limits

- **No JavaScript:** calculation, format, validation and keystroke scripts do not run; the JavaScript triggers of `/AA` (K, F, V, C and the other JavaScript actions) and `/CO` are
  ignored (a ResetForm/SubmitForm action in a widget's `/A` or `/AA` `/D`, `/U` is carried out), and values are stored exactly as given. Rich text values (`/RV`) are not supported: the plain value is used.
- **No XFA:** an XFA-only document has no AcroForm fields to fill (`HasXfa` is `true`). In a hybrid document the values
  come from the AcroForm, and only the AcroForm is saved.
- **No signing, no signature verification and no form creation:** fields cannot be added or removed (other than by
  flattening).
- **Saving invalidates existing signatures:** the signed bytes stay in the file, but readers report the document as
  "modified after signing". Flattening keeps signature fields unless `IncludeSignatures` is set.
- **Required fields are not enforced:** `PdfFormFieldFlags.Required` is only reported.
- Non-widget annotations (comments, ink, ...) cannot be edited. See `Wrapping/Managed/DIFFERENCES.md` for the finer
  points.
