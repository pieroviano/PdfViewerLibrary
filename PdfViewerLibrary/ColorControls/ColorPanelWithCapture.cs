// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="ColorPanelWithCapture.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.ComponentModel;
using System.Windows.Forms;

namespace PdfViewerLibrary.ColorControls
{
    /// <summary>
    /// This internal class adds mouse capture to the ColorPanel
    /// so we can close the containing modal dialog 'ColorPanelForm'
    /// appropriately.
    /// Implements the <see cref="PdfViewerLibrary.ColorControls.ColorPanel" />
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.ColorControls.ColorPanel" />
    internal class ColorPanelWithCapture : ColorPanel
    {
        /// <summary>
        /// The components
        /// </summary>
        private readonly IContainer components = null;
        /// <summary>
        /// The parent width
        /// </summary>
        private int _parentWidth = 300;

        /// <summary>
        /// Initializes a new instance of the <see cref="ColorPanelWithCapture"/> class.
        /// </summary>
        /// <remarks>The default constructor initializes all fields to their default values.</remarks>
        public ColorPanelWithCapture()
        {
            // This call is required by the Windows Form Designer.
            InitializeComponent();

            // TODO: Add any initialization after the InitializeComponent call
        }

        /// <summary>
        /// Sets the width of the parent.
        /// </summary>
        /// <value>The width of the parent.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal int ParentWidth
        {
            set
            {
                _parentWidth = value;
                AutoSizePanel();
            }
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
        /// Override the base class preferred width to be that of the
        /// our parent ColorPicker control.
        /// </summary>
        /// <returns>System.Int32.</returns>
        protected override int GetPreferredWidth()
        {
            return _parentWidth;
        }

        /// <summary>
        /// Called when [close panel].
        /// </summary>
        protected virtual void OnClosePanel()
        {
            if (null != PanelClosing)
            {
                PanelClosing(this, new System.EventArgs());
            }
        }

        /// <summary>
        /// Overrides OnGotFocus in order to grab Mouse Capture.
        /// </summary>
        /// <param name="e">An <see cref="T:System.EventArgs" /> that contains the event data.</param>
        protected override void OnGotFocus(System.EventArgs e)
        {
            base.OnGotFocus(e);

            Capture = true;
        }

        /// <summary>
        /// Overrides OnKeyDown so that a color may be selected using the keyboard.<br></br><br></br>
        /// Use the keys - Left, Right, Up, Down and Enter.
        /// </summary>
        /// <param name="e">A <see cref="T:System.Windows.Forms.KeyEventArgs" /> that contains the event data.</param>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (e.KeyCode == Keys.Escape)
            {
                OnClosePanel();
            }
        }

        /// <summary>
        /// Raises the <see cref="E:System.Windows.Forms.Control.MouseDown" /> event.
        /// </summary>
        /// <param name="e">A <see cref="T:System.Windows.Forms.MouseEventArgs" /> that contains the event data.</param>
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (Capture)
            {
                if (!ClientRectangle.Contains(e.X, e.Y))
                {
                    OnClosePanel();
                }
            }
        }

        /// <summary>
        /// Raises the <see cref="E:System.Windows.Forms.Control.MouseUp" /> event.
        /// </summary>
        /// <param name="e">A <see cref="T:System.Windows.Forms.MouseEventArgs" /> that contains the event data.</param>
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            // For some reason OnMouseUp outside of the client area
            // cancels mouse capture, so we need to take it again
            Capture = true;
        }

        /// <summary>
        /// Occurs when [panel closing].
        /// </summary>
        [Browsable(true)]
        [Category("ColorPanel")]
        internal event EventHandler PanelClosing;

        #region Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            // 
            // ColorPanelWithCapture
            // 
            this.Name = "ColorPanelWithCapture";
        }

        #endregion
    }
}