using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PdfViewerLibrary.Resources;

namespace PdfViewerLibrary.Controls
{
    public partial class PdfViewerControl
    {
        private FormFillController _formFill;
        private bool _formFillingEnabled = true;
        private bool _highlightFormFields = true;

        /// <summary>
        /// Gets or sets a value indicating whether the user can fill in the form fields of the displayed page: click a
        /// text, combo box or list box to edit it, click check boxes and radio buttons and push buttons, and move between
        /// the fields with Tab and Shift+Tab. The default is <c>true</c>. The values are applied through <see cref="Form" />,
        /// so a document without a form, or a read-only field, is not affected.
        /// </summary>
        /// <value><c>true</c> if form filling is enabled; otherwise, <c>false</c>.</value>
        [Category("Behavior")]
        [DefaultValue(true)]
        public bool FormFillingEnabled
        {
            get => _formFillingEnabled;
            set
            {
                if (_formFillingEnabled != value)
                {
                    _formFillingEnabled = value;
                    _formFill?.SettingsChanged();
                }
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the fillable form fields of the current page are marked with a
        /// translucent overlay. The default is <c>true</c>. The toolbar's fields button, shown while the document has a
        /// form, switches it.
        /// </summary>
        /// <value><c>true</c> to highlight the form fields; otherwise, <c>false</c>.</value>
        [Category("Appearance")]
        [DefaultValue(true)]
        public bool HighlightFormFields
        {
            get => _highlightFormFields;
            set
            {
                if (_highlightFormFields != value)
                {
                    _highlightFormFields = value;
                    tsbHighlightFields.Checked = value;
                    _formFill?.SettingsChanged();
                }
            }
        }

        /// <summary>The toolbar button that switches <see cref="HighlightFormFields" />; for tests.</summary>
        internal ToolStripButton HighlightFieldsButton => tsbHighlightFields;

        private void InitializeFormFilling()
        {
            tsbHighlightFields.Text = UIStrings.FormHighlightFieldsButton;
            tsbHighlightFields.ToolTipText = UIStrings.FormHighlightFieldsToolTip;
        }

        private void tsbHighlightFields_Click(object sender, EventArgs e)
        {
            HighlightFormFields = tsbHighlightFields.Checked;
        }

        /// <summary>The form filling of this control, created with its handle; for tests.</summary>
        internal FormFillController FormFill => _formFill ?? (_formFill = new FormFillController(this, pageViewControl1, NavigateToPageForForm));

        /// <inheritdoc />
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Creates the form filling, which listens to the page viewer.
            var unused = FormFill;
            // Follows the form that hosts the control, to ask about unsaved changes when it closes.
            HookClosingForm();
        }

        // Shows another page, as the page buttons do.
        private void NavigateToPageForForm(int page)
        {
            PdfDocument.CurrentPage = page;
            UpdateText(PdfDocument.CurrentPage);
            PdfDocument.RenderPage(pageViewControl1.Handle);
            Render(null, null);
        }

        // Sets the cursor over a form widget; returns whether the pointer is on one that does something.
        private bool UpdateFormCursor(Point pagePosition)
        {
            return _formFill != null && _formFill.UpdateCursor(pagePosition);
        }
    }
}
