using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace PDFViewer
{
    public partial class CurrentViewForm : Form
    {
        private float _factor;
        private float _scale;
        
        public CurrentViewForm()
        {
            InitializeComponent();
            Factor = (float)pictureBox.Width / pictureBox.Height;
            _scale = 0;
        }

        public float FormScale
        {
            get
            {
                return _scale;
            }
            set
            {
                float tranFactor = value/_scale;
                pictureBox.Width = (int)(_scale * tranFactor);
                pictureBox.Height = (int)(_scale * tranFactor);
                Width = pictureBox.Width + 30;
                Height = pictureBox.Height + 30;
                _scale = value;
            }
        }
       
        public Size FormSize
        {
            set
            {
                if (_scale == 0)
                    _scale = 1f;

                pictureBox.Width = (int)(value.Width * _scale);
                pictureBox.Height = (int)(value.Height *_scale);
                _factor = value.Width / value.Height;

                bYaEstoy = true;
                Width = pictureBox.Width + pictureBox.Left * 3;
                Height = pictureBox.Height + pictureBox.Top * 6;
                bYaEstoy = false;
            }
        }

        public float Factor
        {
            get
            {
                return _factor;
            }
            set
            {
                _factor = value;

            }
        }
        private Rectangle _currentView;
        private Bitmap _bitmap;
        public Rectangle CurrentView
        {
            get
            {
                return _currentView;
            }
            set
            {
                _currentView = value;
                _bitmap =new Bitmap(pictureBox.Width,pictureBox.Height);
                using (Graphics g = Graphics.FromImage(_bitmap))
                {
                    g.Clear(Color.White);
                    Rectangle escaledView=new Rectangle((int)(_currentView.X * _scale),(int)(_currentView.Y * _scale), (int)(_currentView.Width * _scale),(int)(_currentView.Height * _scale));
                    g.DrawRectangle(Pens.Blue,Rectangle.Round(escaledView));
                }
                pictureBox.Image = _bitmap;
                pictureBox.Refresh();
            }
        }
        private void frmCurrentView_Load(object sender, EventArgs e)
        {

        }
        private bool bYaEstoy = false;
        private void frmCurrentView_Resize(object sender, EventArgs e)
        {
            if (!bYaEstoy)
            {
                int newWidth = Width - 2 * pictureBox.Left;
                int realWidth = (int)(pictureBox.Width / _scale);
                _scale = newWidth / realWidth;
                pictureBox.Width = newWidth;
                pictureBox.Height = (int)(pictureBox.Width / _factor);
                bYaEstoy = true;
                Width = pictureBox.Width + pictureBox.Left * 3;
                Height = pictureBox.Height + pictureBox.Top * 6;
                bYaEstoy=false;
            }
        }
    }

}