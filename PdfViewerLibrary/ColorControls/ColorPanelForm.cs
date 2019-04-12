// ColourPanelForm.cs : implementation file
//
// Part of ColorPicker controls.
//
// Author      : Philip Lee (pl@pjl.nildram.co.uk)
// Date        : 14 October 2001
//
// Copyright © PJL Consultants Ltd. 2001, All Rights Reserved                      
//
// This code may be used in compiled form in any way you desire. This
// file may be redistributed unmodified by any means PROVIDING it is 
// not sold for profit without the authors written consent, and 
// providing that this notice and the authors name is included. If 
// the source code in this file is used in any commercial application 
// then a simple email would be nice.
//
// This file is provided "as is" with no expressed or implied warranty.
// The author accepts no liability for any damage, in any form, caused
// by this code. Use it at your own risk and as with all code expect bugs!
// It's been tested but I'm not perfect.
// 
// Please use and enjoy. Please let me know of any bugs/mods/improvements 
// that you have found/implemented and I will fix/incorporate them into this
// file.

using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PdfViewerLibrary.ColorControls.Model;

namespace PdfViewerLibrary.ColorControls
{
    /// <summary>
    ///     ColorPanelForm is used to host an instance of ColorPanel.
    ///     <br></br>
    ///     This enable the ColorPanel control to be dropped down by the
    ///     ColorPicker.
    ///     <br></br><br></br>
    /// </summary>
    internal class ColorPanelForm : Form
    {
        /// <summary>
        ///     Required designer variable.
        /// </summary>
        private readonly Container components = null;

        private ColorPanelWithCapture _colorPanel;

        public ColorPanelForm()
        {
            //
            // Required for Windows Form Designer support
            //
            InitializeComponent();
        }

        // Forward properties to contained panel
        public BorderStyle PanelBorderStyle
        {
            get => _colorPanel.BorderStyle;
            set => _colorPanel.BorderStyle = value;
        }

        public Color Color
        {
            get => _colorPanel.Color;
            set => _colorPanel.Color = value;
        }

        public ColorSet ColorSet
        {
            get => _colorPanel.ColorSet;
            set => _colorPanel.ColorSet = value;
        }

        public Size ColorWellSize
        {
            get => _colorPanel.ColorWellSize;
            set => _colorPanel.ColorWellSize = value;
        }

        public ColorSortOrder ColorSortOrder
        {
            get => _colorPanel.ColorSortOrder;
            set => _colorPanel.ColorSortOrder = value;
        }

        public int Columns
        {
            get => _colorPanel.Columns;
            set => _colorPanel.Columns = value;
        }

        public Color[] CustomColors
        {
            get => _colorPanel.CustomColors;
            set => _colorPanel.CustomColors = value;
        }

        /// <summary>
        ///     This is so ColorPicker can inform the ColorPanelForm/ColorPanel of the desired
        ///     width of the control.
        /// </summary>
        internal int ParentWidth
        {
            set => _colorPanel.ParentWidth = value;
        }

        /// <summary>
        ///     Clean up any resources being used.
        /// </summary>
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

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);

            if (DialogResult != DialogResult.OK)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void colorPanel_ColorChanged(object sender, ColorChangedEventArgs e)
        {
            DialogResult = DialogResult.OK;
        }

        private void colorPanel_PanelClosing(object sender, EventArgs e)
        {
            if (DialogResult != DialogResult.OK)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void colorPanel_Resize(object sender, EventArgs e)
        {
            // make the form the same size as the panel
            _colorPanel.Top = 0;
            _colorPanel.Left = 0;

            Width = _colorPanel.Width;
            Height = _colorPanel.Height;
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///     Required method for Designer support - do not modify
        ///     the contents of this method with the code editor.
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
            this._colorPanel.ColorChanged += new ColorChangedEventHandler(this.colorPanel_ColorChanged);
            this._colorPanel.PanelClosing += new ColorPanelClosingEventHandler(this.colorPanel_PanelClosing);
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