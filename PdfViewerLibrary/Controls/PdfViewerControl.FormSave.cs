using System;
using System.ComponentModel;
using System.IO;
using System.Windows.Forms;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.Resources;

namespace PdfViewerLibrary.Controls
{
    // Saving a document with a form: the Save and Save As buttons, the unsaved-changes prompts and FormModifiedChanged.
    public partial class PdfViewerControl
    {
        private PdfFormSaveInteraction _formSaveInteraction;
        private string _formFileName;
        private bool _formModified;
        private System.Windows.Forms.Form _closingHookForm;

        /// <summary>
        /// Occurs when <see cref="IPdfForm.IsModified" /> of the loaded document changes: after a field changed, after
        /// a reset, after a save and after a document was loaded or closed. It is raised on the UI thread.
        /// </summary>
        public event EventHandler FormModifiedChanged;

        /// <summary>
        /// Gets a value indicating whether the loaded document has form changes that were not saved.
        /// </summary>
        /// <value><c>true</c> if there are unsaved form changes; otherwise, <c>false</c>.</value>
        [Browsable(false)]
        public bool IsFormModified
        {
            get { return Form.IsModified; }
        }

        /// <summary>
        /// Gets or sets the object that asks the user the questions of saving (save the changes?, which file, which
        /// options, the report of an error). Assign a derived <see cref="PdfFormSaveInteraction" /> to answer them
        /// from code, so that no modal box is shown. Setting <c>null</c> restores the default dialogs.
        /// </summary>
        /// <value>The interaction.</value>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public PdfFormSaveInteraction FormSaveInteraction
        {
            get { return _formSaveInteraction ?? (_formSaveInteraction = new PdfFormSaveInteraction()); }
            set { _formSaveInteraction = value; }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the user is asked (save, discard or cancel) before the form that
        /// hosts the control closes with unsaved form changes. The default is <c>true</c>.
        /// </summary>
        /// <value><c>true</c> to ask before closing; otherwise, <c>false</c>.</value>
        [DefaultValue(true)]
        public bool PromptToSaveOnClose { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether a load that the host asks for with code asks about unsaved form
        /// changes first: <c>LoadPdf(ref bool, string)</c> with a file name, <c>LoadPdf(string, bool, ref bool)</c>,
        /// <c>LoadStream</c>, <c>OpenPdf(string)</c> and <c>OpenPdf(Stream, string)</c>. If the user cancels, nothing is
        /// loaded (the result is <c>false</c> where there is one). The default is <c>false</c>: a load requested by
        /// code replaces the document silently, as it always did. A load that the user starts with the Open button
        /// (or with <c>LoadPdf</c> without a file name, which shows the open dialog) always asks.
        /// </summary>
        /// <value><c>true</c> to ask before every load; otherwise, <c>false</c>.</value>
        [DefaultValue(false)]
        public bool PromptToSaveOnLoad { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the Save and Save As buttons are visible.
        /// </summary>
        /// <value><c>true</c> if the buttons are visible; otherwise, <c>false</c>.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool FormSaveVisible
        {
            get { return tsbSave.Visible; }
            set
            {
                tsbSave.Visible = value;
                tsbSaveAs.Visible = value;
            }
        }

        /// <summary>
        /// Saves the form changes over the file that the document was loaded from. A document that was loaded from a
        /// stream has no file: it is saved like <see cref="SaveFormAs(string, PdfFormSaveOptions)" /> after asking the
        /// file and the options through <see cref="FormSaveInteraction" />. This is the Save button's action: a failure
        /// (for example a read-only file) is reported through <see cref="FormSaveInteraction" /> and the document and
        /// its changes are kept.
        /// </summary>
        /// <returns><c>true</c> if the document was saved; <c>false</c> if there is no document, the user cancelled or
        /// saving failed.</returns>
        public bool SaveForm()
        {
            if (PdfDocument == null)
            {
                return false;
            }

            return string.IsNullOrEmpty(_formFileName)
                ? SaveFormAsInteractive()
                : SaveFormAsCore(_formFileName, null, true);
        }

        /// <summary>
        /// Saves the document, with its form changes, to <paramref name="fileName" /> without asking anything. On
        /// success the control's current file becomes <paramref name="fileName" />. This method has no user interface:
        /// a failure (an <see cref="IOException" />, an <see cref="UnauthorizedAccessException" /> or an engine error)
        /// shows no message and returns <c>false</c>; the exception is available in <see cref="LastFormSaveError" />.
        /// The document and its changes are kept.
        /// </summary>
        /// <param name="fileName">The file to write.</param>
        /// <param name="options">The save options, for example flattening; <c>null</c> for the defaults.</param>
        /// <returns><c>true</c> if the document was saved; <c>false</c> if there is no document or saving failed.</returns>
        /// <exception cref="ArgumentException"><paramref name="fileName" /> is <c>null</c> or empty.</exception>
        public bool SaveFormAs(string fileName, PdfFormSaveOptions options)
        {
            return SaveFormAsCore(fileName, options, false);
        }

        /// <summary>
        /// Gets the exception of the last failed <see cref="SaveForm" /> or <see cref="SaveFormAs(string, PdfFormSaveOptions)" />,
        /// or <c>null</c> when the last save succeeded (or none was tried).
        /// </summary>
        /// <value>The last save error.</value>
        [Browsable(false)]
        public Exception LastFormSaveError { get; private set; }

        // report: whether a failure is shown through FormSaveInteraction (the interactive paths) or only recorded.
        private bool SaveFormAsCore(string fileName, PdfFormSaveOptions options, bool report)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                throw new ArgumentException("A file name is required.", nameof(fileName));
            }

            LastFormSaveError = null;
            var document = PdfDocument as IPdfFormDocument;
            if (document == null)
            {
                return false;
            }

            string full;
            try
            {
                full = Path.GetFullPath(fileName);
                document.Form.Save(full, options ?? new PdfFormSaveOptions());
            }
            catch (Exception ex)
            {
                LastFormSaveError = ex;
                if (report)
                {
                    FormSaveInteraction.ShowError(this, fileName, ex);
                }

                return false;
            }

            _formFileName = full;
            PdfFullPath = full;
            PdfFileName = full;
            PdfInitialDirectory = Path.GetDirectoryName(full);

            // The saved bytes were loaded again: show them, and the flattened fields in particular.
            if (IsHandleCreated)
            {
                RefreshAfterFormChange();
            }

            UpdateFormSaveState();
            return true;
        }

        // Save As: the file dialog first, then the options (only for a document that has a form), so that cancelling
        // the more common file choice never shows the second dialog.
        private bool SaveFormAsInteractive()
        {
            if (PdfDocument == null)
            {
                return false;
            }

            var suggested = string.IsNullOrEmpty(_formFileName) ? PdfFileName : _formFileName;
            var directory = string.IsNullOrEmpty(_formFileName) ? PdfInitialDirectory : Path.GetDirectoryName(_formFileName);
            var fileName = FormSaveInteraction.ChooseFileName(this, directory,
                string.IsNullOrEmpty(suggested) ? null : Path.GetFileName(suggested));
            if (string.IsNullOrEmpty(fileName))
            {
                return false;
            }

            var options = new PdfFormSaveOptions();
            if (Form.HasForm)
            {
                options = FormSaveInteraction.ChooseOptions(this);
                if (options == null)
                {
                    return false;
                }
            }

            return SaveFormAsCore(fileName, options, true);
        }

        // Set while a load that already asked the question runs, so the nested loads do not ask again.
        private bool _loadConfirmed;

        private bool ConfirmLoad()
        {
            return _loadConfirmed || !PromptToSaveOnLoad || ConfirmUnsavedFormChanges();
        }

        // Asks what to do with unsaved changes. Returns false when the operation must be aborted.
        private bool ConfirmUnsavedFormChanges()
        {
            if (!Form.IsModified)
            {
                return true;
            }

            switch (FormSaveInteraction.ConfirmUnsavedChanges(this))
            {
                case DialogResult.Yes:
                    return SaveForm();
                case DialogResult.No:
                    return true;
                default:
                    return false;
            }
        }

        private void InitializeFormSave()
        {
            tsbSave.Text = UIStrings.FormSaveToolTip;
            tsbSave.ToolTipText = UIStrings.FormSaveToolTip;
            tsbSaveAs.Text = UIStrings.FormSaveAsToolTip;
            tsbSaveAs.ToolTipText = UIStrings.FormSaveAsToolTip;
        }

        private void tsbSave_Click(object sender, EventArgs e)
        {
            SaveForm();
        }

        private void tsbSaveAs_Click(object sender, EventArgs e)
        {
            SaveFormAsInteractive();
        }

        // Enables the buttons and raises FormModifiedChanged when IsModified flipped since the last call.
        private void UpdateFormSaveState()
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired && IsHandleCreated)
            {
                try
                {
                    BeginInvoke(new Action(UpdateFormSaveState));
                }
                catch (InvalidOperationException)
                {
                    // The handle went away meanwhile.
                }

                return;
            }

            var form = Form;
            var modified = form.IsModified;
            tsbSave.Enabled = form.HasForm && modified;
            tsbSaveAs.Enabled = PdfDocument != null;
            tsbHighlightFields.Visible = form.HasForm;
            if (modified != _formModified)
            {
                _formModified = modified;
                FormModifiedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void FormSave_FieldChanged(object sender, PdfFormFieldChangedArgs e)
        {
            UpdateFormSaveState();
        }

        // A save or a reset through the form API changed IsModified.
        private void FormSave_StateChanged(object sender, EventArgs e)
        {
            UpdateFormSaveState();
        }

        private void DisposeFormSave()
        {
            if (_closingHookForm != null)
            {
                _closingHookForm.FormClosing -= HostForm_FormClosing;
                _closingHookForm = null;
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            HookClosingForm();
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            HookClosingForm();
        }

        private void HookClosingForm()
        {
            var form = FindForm();
            if (form == _closingHookForm)
            {
                return;
            }

            if (_closingHookForm != null)
            {
                _closingHookForm.FormClosing -= HostForm_FormClosing;
            }

            _closingHookForm = form;
            if (form != null)
            {
                form.FormClosing += HostForm_FormClosing;
            }
        }

        private void HostForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.Cancel || !PromptToSaveOnClose || e.CloseReason == CloseReason.WindowsShutDown)
            {
                return;
            }

            if (!ConfirmUnsavedFormChanges())
            {
                e.Cancel = true;
            }
        }
    }
}
