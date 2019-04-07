using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Model;

namespace PdfViewerLibrary
{
    public partial class PdfImagesThumbView : ListView
    {
        private readonly ImageList _largeImages;

        public PdfImagesThumbView()
        {
            InitializeComponent();
            _largeImages = new ImageList();
            _largeImages.ImageSize = new Size(64, 64);
            _largeImages.ColorDepth = ColorDepth.Depth24Bit;
            LargeImageList = _largeImages;
            View = View.LargeIcon;
        }

        public void LoadImageList(IPdfWrapper pdfDoc, int pageNumber)
        {
            //while (pdfDoc.IsBusy) System.Threading.Thread.Sleep(50);
            var bg = new BackgroundWorker();
            bg.DoWork += bg_DoWork;
            bg.ProgressChanged += bg_ProgressChanged;
            bg.RunWorkerCompleted += bg_RunWorkerCompleted;

            //bg.RunWorkerAsync(new procData(this,_largeImages, pdfDoc,pageNumber));
            AddImages(new procData(this, _largeImages, pdfDoc, pageNumber));
        }

        private void bg_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
        }

        private void bg_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
        }

        private void bg_DoWork(object sender, DoWorkEventArgs e)
        {
            var st = e.Argument as procData;
            //while (st.pdfDoc.IsBusy) System.Threading.Thread.Sleep(50);
            var imgCount = st.pdfDoc.Pages[st.pageNumber].ImagesCount;
            st.imageList.Images.Clear();
            st.listView.Items.Clear();
            for (var i = 0; i < imgCount; ++i)
            {
                var img = st.pdfDoc.Pages[st.pageNumber].GetImage(i);
                var thumb = Utils.Crop(img, st.imageList.ImageSize.Width, st.imageList.ImageSize.Height,
                    Utils.AnchorPosition.Center);
                st.imageList.Images.Add(thumb);
                st.listView.Items.Add("Img" + i, i);
            }
        }

        private void AddImages(procData st)
        {
            //while (st.pdfDoc.IsBusy) System.Threading.Thread.Sleep(50);
            var imgCount = st.pdfDoc.Pages[st.pageNumber].ImagesCount;
            st.imageList.Images.Clear();
            st.listView.Items.Clear();
            for (var i = 0; i < imgCount; ++i)
            {
                var img = st.pdfDoc.Pages[st.pageNumber].GetImage(i);
                if (img != null)
                {
                    var thumb = Utils.Crop(img, st.imageList.ImageSize.Width, st.imageList.ImageSize.Height,
                        Utils.AnchorPosition.Center);
                    st.imageList.Images.Add(thumb);
                    st.listView.Items.Add("Img" + i, i);
                }
            }
        }

        private class procData
        {
            public readonly ImageList imageList;
            public readonly ListView listView;
            public readonly int pageNumber;
            public readonly IPdfWrapper pdfDoc;

            public procData(ListView lv, ImageList iml, IPdfWrapper doc, int page)
            {
                pdfDoc = doc;
                pageNumber = page;
                listView = lv;
                imageList = iml;
            }
        }
    }
}