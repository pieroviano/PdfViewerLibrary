// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="PDFImagesThumbView.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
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
    /// PdfImagesThumbView class
    /// </summary>
    /// <seealso cref="System.Windows.Forms.ListView" />
    public partial class PdfImagesThumbView : ListView
    {
        /// <summary>
        /// The large images
        /// </summary>
        private readonly ImageList _largeImages;

        /// <summary>
        /// Initializes a new instance of the <see cref="PdfImagesThumbView" /> class.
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
        /// Loads the image list.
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

        /// <summary>
        /// Adds the images.
        /// </summary>
        /// <param name="st">The st.</param>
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

        /// <summary>
        /// Handles the DoWork event of the bg control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="DoWorkEventArgs"/> instance containing the event data.</param>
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

        /// <summary>
        /// Handles the ProgressChanged event of the bg control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="ProgressChangedEventArgs"/> instance containing the event data.</param>
        private void bg_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
        }

        /// <summary>
        /// Handles the RunWorkerCompleted event of the bg control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="RunWorkerCompletedEventArgs"/> instance containing the event data.</param>
        private void bg_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
        }

        /// <summary>
        /// Class procData.
        /// </summary>
        private class procData
        {
            /// <summary>
            /// The image list
            /// </summary>
            public readonly ImageList imageList;
            /// <summary>
            /// The list view
            /// </summary>
            public readonly ListView listView;
            /// <summary>
            /// The page number
            /// </summary>
            public readonly int pageNumber;
            /// <summary>
            /// The PDF document
            /// </summary>
            public readonly IPdfWrapper pdfDoc;

            /// <summary>
            /// Initializes a new instance of the <see cref="procData"/> class.
            /// </summary>
            /// <param name="lv">The lv.</param>
            /// <param name="iml">The iml.</param>
            /// <param name="doc">The document.</param>
            /// <param name="page">The page.</param>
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