// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Philip Lee (pl@pjl.nildram.co.uk)
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="ColorPanelForm.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************

using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PdfViewerLibrary.ColorControls.Model;

namespace PdfViewerLibrary.ColorControls
{
    /// <summary>
    /// ColorPanelForm is used to host an instance of ColorPanel.
    /// <br></br>
    /// This enable the ColorPanel control to be dropped down by the
    /// ColorPicker.
    /// <br></br><br></br>
    /// Implements the <see cref="System.Windows.Forms.Form" />
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    internal class ColorPanelForm : Form
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private readonly Container components = null;

        /// <summary>
        /// The color panel
        /// </summary>
        private ColorPanelWithCapture _colorPanel;

        /// <summary>
        /// Initializes a new instance of the <see cref="ColorPanelForm"/> class.
        /// </summary>
        public ColorPanelForm()
        {
            //
            // Required for Windows Form Designer support
            //
            InitializeComponent();
        }

        // Forward properties to contained panel
        /// <summary>
        /// Gets or sets the panel border style.
        /// </summary>
        /// <value>The panel border style.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public BorderStyle PanelBorderStyle
        {
            get => _colorPanel.BorderStyle;
            set => _colorPanel.BorderStyle = value;
        }

        /// <summary>
        /// Gets or sets the color.
        /// </summary>
        /// <value>The color.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color Color
        {
            get => _colorPanel.Color;
            set => _colorPanel.Color = value;
        }

        /// <summary>
        /// Gets or sets the color set.
        /// </summary>
        /// <value>The color set.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ColorSet ColorSet
        {
            get => _colorPanel.ColorSet;
            set => _colorPanel.ColorSet = value;
        }

        /// <summary>
        /// Gets or sets the size of the color well.
        /// </summary>
        /// <value>The size of the color well.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Size ColorWellSize
        {
            get => _colorPanel.ColorWellSize;
            set => _colorPanel.ColorWellSize = value;
        }

        /// <summary>
        /// Gets or sets the color sort order.
        /// </summary>
        /// <value>The color sort order.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ColorSortOrder ColorSortOrder
        {
            get => _colorPanel.ColorSortOrder;
            set => _colorPanel.ColorSortOrder = value;
        }

        /// <summary>
        /// Gets or sets the columns.
        /// </summary>
        /// <value>The columns.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Columns
        {
            get => _colorPanel.Columns;
            set => _colorPanel.Columns = value;
        }

        /// <summary>
        /// Gets or sets the custom colors.
        /// </summary>
        /// <value>The custom colors.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color[] CustomColors
        {
            get => _colorPanel.CustomColors;
            set => _colorPanel.CustomColors = value;
        }

        /// <summary>
        /// This is so ColorPicker can inform the ColorPanelForm/ColorPanel of the desired
        /// width of the control.
        /// </summary>
        /// <value>The width of the parent.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal int ParentWidth
        {
            set => _colorPanel.ParentWidth = value;
        }

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing"><see langword="true" /> to release both managed and unmanaged resources; <see langword="false" /> to release only unmanaged resources.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (components != null)
                {
                    components.Dispose();
                }
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// Raises the <see cref="E:System.Windows.Forms.Form.Deactivate" /> event.
        /// </summary>
        /// <param name="e">The <see cref="T:System.EventArgs" /> that contains the event data.</param>
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);

            if (DialogResult != DialogResult.OK)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        /// <summary>
        /// Handles the ColorChanged event of the colorPanel control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="ColorChangedEventArgs"/> instance containing the event data.</param>
        private void colorPanel_ColorChanged(object sender, ColorChangedEventArgs e)
        {
            DialogResult = DialogResult.OK;
        }

        /// <summary>
        /// Handles the PanelClosing event of the colorPanel control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void colorPanel_PanelClosing(object sender, System.EventArgs e)
        {
            if (DialogResult != DialogResult.OK)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        /// <summary>
        /// Handles the Resize event of the colorPanel control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void colorPanel_Resize(object sender, System.EventArgs e)
        {
            // make the form the same size as the panel
            _colorPanel.Top = 0;
            _colorPanel.Left = 0;

            Width = _colorPanel.Width;
            Height = _colorPanel.Height;
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this._colorPanel = new ColorPanelWithCapture();
            this.SuspendLayout();
            // 
            // colorPanel
            // 
            this._colorPanel.BackColor = System.Drawing.SystemColors.Control;
            this._colorPanel.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this._colorPanel.Color = System.Drawing.Color.Red;
            this._colorPanel.ColorSet = ColorSet.Web;
            this._colorPanel.ColorSortOrder = ColorSortOrder.Brightness;
            this._colorPanel.ColorWellSize = new System.Drawing.Size(16, 16);
            this._colorPanel.Columns = 0;
            this._colorPanel.CustomColors = new System.Drawing.Color[]
            {
                System.Drawing.Color.White
            };
            this._colorPanel.Name = "_colorPanel";
            this._colorPanel.Size = new System.Drawing.Size(292, 132);
            this._colorPanel.TabIndex = 0;
            this._colorPanel.ColorChanged += new EventHandler<ColorChangedEventArgs>(this.colorPanel_ColorChanged);
            this._colorPanel.PanelClosing += new EventHandler(this.colorPanel_PanelClosing);
            this._colorPanel.Resize += new System.EventHandler(this.colorPanel_Resize);
            // 
            // ColorPanelForm
            // 
            this.AutoScaleBaseSize = new System.Drawing.Size(5, 13);
            this.ClientSize = new System.Drawing.Size(360, 176);
            this.ControlBox = false;
            this.Controls.AddRange(new System.Windows.Forms.Control[]
            {
                this._colorPanel
            });
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
            this.Name = "ColorPanelForm";
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
            this.Text = "ColorPanelForm";
            this.ResumeLayout(false);
        }

        #endregion
    }
}