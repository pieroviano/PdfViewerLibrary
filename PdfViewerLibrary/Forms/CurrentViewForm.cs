// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="CurrentViewForm.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace PdfViewerLibrary.Forms
{
    /// <summary>
    /// CurrentViewForm class
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    public partial class CurrentViewForm : Form
    {
        /// <summary>
        /// The bitmap
        /// </summary>
        private Bitmap _bitmap;
        /// <summary>
        /// The current view
        /// </summary>
        private Rectangle _currentView;
        /// <summary>
        /// The scale
        /// </summary>
        private float _scale;
        /// <summary>
        /// The yes no
        /// </summary>
        private bool _yesNo;

        /// <summary>
        /// Initializes a new instance of the <see cref="CurrentViewForm" /> class.
        /// </summary>
        public CurrentViewForm()
        {
            InitializeComponent();
            Factor = (float) pictureBox.Width / pictureBox.Height;
            _scale = 0;
        }

        /// <summary>
        /// Gets or sets the form scale.
        /// </summary>
        /// <value>The form scale.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float FormScale
        {
            get => _scale;
            set
            {
                var tranFactor = value / _scale;
                pictureBox.Width = (int) (_scale * tranFactor);
                pictureBox.Height = (int) (_scale * tranFactor);
                Width = pictureBox.Width + 30;
                Height = pictureBox.Height + 30;
                _scale = value;
            }
        }

        /// <summary>
        /// Sets the size of the form.
        /// </summary>
        /// <value>The size of the form.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Size FormSize
        {
            set
            {
                if (Math.Abs(_scale) < 0.0)
                {
                    _scale = 1f;
                }

                pictureBox.Width = (int) (value.Width * _scale);
                pictureBox.Height = (int) (value.Height * _scale);
                Factor = (float) value.Width / value.Height;

                _yesNo = true;
                Width = pictureBox.Width + pictureBox.Left * 3;
                Height = pictureBox.Height + pictureBox.Top * 6;
                _yesNo = false;
            }
        }

        /// <summary>
        /// Gets or sets the factor.
        /// </summary>
        /// <value>The factor.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float Factor { get; set; }

        /// <summary>
        /// Gets or sets the current view.
        /// </summary>
        /// <value>The current view.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Rectangle CurrentView
        {
            get => _currentView;
            set
            {
                _currentView = value;
                _bitmap = new Bitmap(pictureBox.Width, pictureBox.Height);
                using (var g = Graphics.FromImage(_bitmap))
                {
                    g.Clear(Color.White);
                    var escaledView = new Rectangle((int) (_currentView.X * _scale), (int) (_currentView.Y * _scale),
                        (int) (_currentView.Width * _scale), (int) (_currentView.Height * _scale));
                    g.DrawRectangle(Pens.Blue, Rectangle.Round(escaledView));
                }

                pictureBox.Image = _bitmap;
                pictureBox.Refresh();
            }
        }

        /// <summary>
        /// Handles the Load event of the frmCurrentView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void frmCurrentView_Load(object sender, EventArgs e)
        {
        }

        /// <summary>
        /// Handles the Resize event of the frmCurrentView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void frmCurrentView_Resize(object sender, EventArgs e)
        {
            if (!_yesNo)
            {
                var newWidth = Width - 2 * pictureBox.Left;
                var realWidth = (int) (pictureBox.Width / _scale);
                _scale = (float) newWidth / realWidth;
                pictureBox.Width = newWidth;
                pictureBox.Height = (int) (pictureBox.Width / Factor);
                _yesNo = true;
                Width = pictureBox.Width + pictureBox.Left * 3;
                Height = pictureBox.Height + pictureBox.Top * 6;
                _yesNo = false;
            }
        }
    }
}