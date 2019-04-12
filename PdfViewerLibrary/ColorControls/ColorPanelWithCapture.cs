using System;
using System.ComponentModel;
using System.Windows.Forms;
using PdfViewerLibrary.ColorControls.Model;

namespace PdfViewerLibrary.ColorControls
{
    /// <summary>
    ///     This internal class adds mouse capture to the ColorPanel
    ///     so we can close the containing modal dialog 'ColorPanelForm'
    ///     appropriately.
    /// </summary>
    internal class ColorPanelWithCapture : ColorPanel
    {
        private readonly IContainer components = null;
        private int _parentWidth = 300;

        public ColorPanelWithCapture()
        {
            // This call is required by the Windows Form Designer.
            InitializeComponent();

            // TODO: Add any initialization after the InitializeComponent call
        }

        internal int ParentWidth
        {
            set
            {
                _parentWidth = value;
                AutoSizePanel();
            }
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

        /// <summary>
        ///     Override the base class preferred width to be that of the
        ///     our parent ColorPicker control.
        /// </summary>
        /// <returns></returns>
        protected override int GetPreferredWidth()
        {
            return _parentWidth;
        }

        protected virtual void OnClosePanel()
        {
            if (null != PanelClosing)
            {
                PanelClosing(this, new EventArgs());
            }
        }

        /// <summary>
        ///     Overrides OnGotFocus in order to grab Mouse Capture.
        /// </summary>
        /// <param name="e"></param>
        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);

            Capture = true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (e.KeyCode == Keys.Escape)
            {
                OnClosePanel();
            }
        }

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

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            // For some reason OnMouseUp outside of the client area
            // cancels mouse capture, so we need to take it again
            Capture = true;
        }

        [Browsable(true)]
        [Category("ColorPanel")]
        internal event ColorPanelClosingEventHandler PanelClosing;

        #region Designer generated code

        /// <summary>
        ///     Required method for Designer support - do not modify
        ///     the contents of this method with the code editor.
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