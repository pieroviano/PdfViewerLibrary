using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PdfViewerLibrary.Resources;

namespace PdfViewerLibrary.Forms
{
    /// <summary>
    /// Asks how a PDF with a form is saved: as it is, or flattened (the field values become fixed page content).
    /// Shown by Save As because a <see cref="SaveFileDialog" /> cannot host a check box on every platform. It is built
    /// in code from standard controls; its texts come from the localized UI strings.
    /// </summary>
    public class FormSaveOptionsDialog : Form
    {
        private readonly CheckBox _flatten;
        private readonly CheckBox _includeSignatures;
        private readonly Button _ok;
        private readonly Button _cancel;

        /// <summary>
        /// Initializes a new instance of the <see cref="FormSaveOptionsDialog" /> class: nothing is flattened and the
        /// signature fields are kept.
        /// </summary>
        public FormSaveOptionsDialog()
        {
            Text = UIStrings.FormSaveOptionsTitle;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            AutoScaleDimensions = new SizeF(6F, 13F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(440, 130);

            _flatten = new CheckBox
            {
                Name = "chkFlatten",
                Text = UIStrings.FormSaveOptionsFlatten,
                Location = new Point(12, 12),
                Size = new Size(416, 36),
                TabIndex = 0
            };
            _flatten.CheckedChanged += (s, e) => UpdateEnabledState();

            _includeSignatures = new CheckBox
            {
                Name = "chkIncludeSignatures",
                Text = UIStrings.FormSaveOptionsIncludeSignatures,
                Location = new Point(32, 54),
                Size = new Size(396, 24),
                TabIndex = 1
            };

            _ok = new Button
            {
                Name = "cmdOk",
                Text = UIStrings.FormSaveOptionsOk,
                DialogResult = DialogResult.OK,
                Location = new Point(260, 94),
                Size = new Size(80, 26),
                TabIndex = 2
            };

            _cancel = new Button
            {
                Name = "cmdCancel",
                Text = UIStrings.FormSaveOptionsCancel,
                DialogResult = DialogResult.Cancel,
                Location = new Point(348, 94),
                Size = new Size(80, 26),
                TabIndex = 3
            };

            Controls.AddRange(new Control[] { _flatten, _includeSignatures, _ok, _cancel });
            AcceptButton = _ok;
            CancelButton = _cancel;
            UpdateEnabledState();
        }

        /// <summary>
        /// Gets or sets a value indicating whether the form fields are flattened.
        /// </summary>
        /// <value><c>true</c> to flatten the form; otherwise, <c>false</c>. The default is <c>false</c>.</value>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Flatten
        {
            get { return _flatten.Checked; }
            set
            {
                // The GTK layer raises CheckedChanged only while the check box is visible.
                _flatten.Checked = value;
                UpdateEnabledState();
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the signature fields are flattened too. The choice is available
        /// only while <see cref="Flatten" /> is set.
        /// </summary>
        /// <value><c>true</c> to flatten the signature fields; otherwise, <c>false</c>. The default is <c>false</c>.</value>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IncludeSignatures
        {
            get { return _includeSignatures.Checked; }
            set { _includeSignatures.Checked = value; }
        }

        /// <summary>
        /// Builds the save options that the dialog describes. <see cref="PdfFormSaveOptions.IncludeSignatures" /> is set
        /// only together with <see cref="PdfFormSaveOptions.Flatten" />.
        /// </summary>
        /// <returns>The options.</returns>
        public PdfFormSaveOptions GetOptions()
        {
            return new PdfFormSaveOptions { Flatten = Flatten, IncludeSignatures = Flatten && IncludeSignatures };
        }

        private void UpdateEnabledState()
        {
            _includeSignatures.Enabled = _flatten.Checked;
        }
    }
}
