using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Model;
using PdfViewerLibrary.Model.Enums;
using PdfViewerLibrary.Utility;

namespace PdfViewerLibrary.Controls
{
    /// <summary>
    ///     PdfImagesThumbView class
    /// </summary>
    /// <seealso cref="System.Windows.Forms.ListView" />
    public partial class PdfImagesThumbView : ListView
    {
        private readonly ImageList _largeImages;

        /// <summary>
        ///     Initializes a new instance of the <see cref="PdfImagesThumbView" /> class.
        /// </summary>
        public PdfImagesThumbView()
        {
            InitializeComponent();
            _largeImages = new ImageList();
            _largeImages.ImageSize = new Size(64, 64);
            _largeImages.ColorDepth = ColorDepth.Depth24Bit;
            LargeImageList = _largeImages;
            View = View.LargeIcon;
        }

        /// <summary>
        ///     Loads the image list.
        /// </summary>
        /// <param name="pdfDoc">The PDF document.</param>
        /// <param name="pageNumber">The page number.</param>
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
                    var thumb = GdiUtils.Crop(img, st.imageList.ImageSize.Width, st.imageList.ImageSize.Height,
                        AnchorPosition.Center);
                    st.imageList.Images.Add(thumb);
                    st.listView.Items.Add("Img" + i, i);
                }
            }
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
                var thumb = GdiUtils.Crop(img, st.imageList.ImageSize.Width, st.imageList.ImageSize.Height,
                    AnchorPosition.Center);
                st.imageList.Images.Add(thumb);
                st.listView.Items.Add("Img" + i, i);
            }
        }

        private void bg_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
        }

        private void bg_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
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