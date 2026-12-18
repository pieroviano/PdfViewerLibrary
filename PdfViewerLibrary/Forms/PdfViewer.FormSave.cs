using System;

namespace PdfViewerLibrary.Forms
{
    // The dirty marker of the title. The unsaved-changes prompt before closing is done by PdfViewerControl.
    public partial class PdfViewer
    {
        /// <summary>
        /// The marker appended to the title while the form has unsaved changes.
        /// </summary>
        public const string DirtyMarker = "*";

        private void Instance_FormModifiedChanged(object sender, EventArgs e)
        {
            var title = Text ?? string.Empty;
            var marked = title.EndsWith(DirtyMarker, StringComparison.Ordinal);
            var modified = Instance.IsFormModified;
            if (modified && !marked)
            {
                Text = title + DirtyMarker;
            }
            else if (!modified && marked)
            {
                Text = title.Substring(0, title.Length - DirtyMarker.Length);
            }
        }
    }
}
