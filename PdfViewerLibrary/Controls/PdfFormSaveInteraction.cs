using System;
using System.IO;
using System.Windows.Forms;
using PdfViewerLibrary.Forms;
using PdfViewerLibrary.Resources;

namespace PdfViewerLibrary.Controls
{
    /// <summary>
    /// The questions that <see cref="PdfViewerControl" /> asks the user while it saves a form: whether to save the
    /// unsaved changes, where to save and with which options, and the report of a failure. The default implementation
    /// shows standard dialogs. Set <see cref="PdfViewerControl.FormSaveInteraction" /> to a derived class to answer
    /// them from code, for example in tests or in a host with its own dialogs.
    /// </summary>
    public class PdfFormSaveInteraction
    {
        /// <summary>
        /// Asks what to do with unsaved form changes before the document is closed or replaced.
        /// </summary>
        /// <param name="owner">The window that owns the question.</param>
        /// <returns><see cref="DialogResult.Yes" /> to save, <see cref="DialogResult.No" /> to discard the changes,
        /// anything else to cancel the operation.</returns>
        public virtual DialogResult ConfirmUnsavedChanges(IWin32Window owner)
        {
            return MessageBox.Show(owner, UIStrings.FormUnsavedChangesPrompt, UIStrings.FormUnsavedChangesCaption,
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
        }

        /// <summary>
        /// Asks the file to save to.
        /// </summary>
        /// <param name="owner">The window that owns the dialog.</param>
        /// <param name="initialDirectory">The directory to start in; may be <c>null</c>.</param>
        /// <param name="suggestedFileName">The suggested file name; may be <c>null</c>.</param>
        /// <returns>The full file name, or <c>null</c> if the user cancelled.</returns>
        public virtual string ChooseFileName(IWin32Window owner, string initialDirectory, string suggestedFileName)
        {
            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = UIStrings.FormSaveAsTitle;
                dialog.Filter = Properties.Resources.PdfFilter;
                dialog.DefaultExt = "pdf";
                dialog.OverwritePrompt = true;
                if (!string.IsNullOrEmpty(initialDirectory) && Directory.Exists(initialDirectory))
                {
                    dialog.InitialDirectory = initialDirectory;
                }

                dialog.FileName = suggestedFileName ?? string.Empty;
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileName : null;
            }
        }

        /// <summary>
        /// Asks the save options (flatten or not), after <see cref="ChooseFileName" />.
        /// </summary>
        /// <param name="owner">The window that owns the dialog.</param>
        /// <returns>The options, or <c>null</c> if the user cancelled.</returns>
        public virtual PdfFormSaveOptions ChooseOptions(IWin32Window owner)
        {
            using (var dialog = new FormSaveOptionsDialog())
            {
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.GetOptions() : null;
            }
        }

        /// <summary>
        /// Reports that saving failed. The document and its changes are kept.
        /// </summary>
        /// <param name="owner">The window that owns the message.</param>
        /// <param name="fileName">The file that could not be written.</param>
        /// <param name="error">The failure.</param>
        public virtual void ShowError(IWin32Window owner, string fileName, Exception error)
        {
            MessageBox.Show(owner, string.Format(UIStrings.FormSaveErrorMessage, error.Message),
                UIStrings.FormSaveErrorCaption, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
