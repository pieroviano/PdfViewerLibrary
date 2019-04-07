using System;
using System.Drawing;
using System.Windows.Forms;

namespace PdfViewerLibrary
{
    public partial class CurrentViewForm : Form
    {
        private Bitmap _bitmap;
        private Rectangle _currentView;
        private float _scale;
        private bool _yesNo;

        public CurrentViewForm()
        {
            InitializeComponent();
            Factor = (float) pictureBox.Width / pictureBox.Height;
            _scale = 0;
        }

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

        public Size FormSize
        {
            set
            {
                if (_scale == 0)
                {
                    _scale = 1f;
                }

                pictureBox.Width = (int) (value.Width * _scale);
                pictureBox.Height = (int) (value.Height * _scale);
                Factor = value.Width / value.Height;

                _yesNo = true;
                Width = pictureBox.Width + pictureBox.Left * 3;
                Height = pictureBox.Height + pictureBox.Top * 6;
                _yesNo = false;
            }
        }

        public float Factor { get; set; }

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

        private void frmCurrentView_Load(object sender, EventArgs e)
        {
        }

        private void frmCurrentView_Resize(object sender, EventArgs e)
        {
            if (!_yesNo)
            {
                var newWidth = Width - 2 * pictureBox.Left;
                var realWidth = (int) (pictureBox.Width / _scale);
                _scale = newWidth / realWidth;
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