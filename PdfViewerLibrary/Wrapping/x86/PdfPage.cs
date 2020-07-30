// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="PdfPage.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Model.EventArgs;
using PDFLibNet32;

namespace PdfViewerLibrary.Wrapping.x86
{
    /// <summary>
    /// PdfPage class
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPdfPage" />
    public class PdfPage : IPdfPage
    {
        /// <summary>
        /// The item
        /// </summary>
        private readonly PDFPage _item;

        /// <summary>
        /// Initializes a new instance of the <see cref="PdfPage" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PdfPage(PDFPage item)
        {
            _item = item;
            _item.RenderThumbnailFinished += _item_RenderThumbnailFinished;
        }

        /// <summary>
        /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose()
        {
            _item.Dispose();
        }

        /// <summary>
        /// Gets the text.
        /// </summary>
        /// <value>The text.</value>
        public string Text => _item.Text;

        /// <summary>
        /// Gets the text stream.
        /// </summary>
        /// <value>The text stream.</value>
        public StreamWriter TextStream => _item.TextStream;

        /// <summary>
        /// Gets the height.
        /// </summary>
        /// <value>The height.</value>
        public double Height => _item.Height;

        /// <summary>
        /// Gets the width.
        /// </summary>
        /// <value>The width.</value>
        public double Width => _item.Width;

        /// <summary>
        /// Gets the rotation.
        /// </summary>
        /// <value>The rotation.</value>
        public int Rotation => _item.Rotation;

        /// <summary>
        /// Gets the name of the isoa.
        /// </summary>
        /// <value>The name of the isoa.</value>
        public string IsoaName => _item.ISOAName;


        /// <summary>
        /// Gets the word list.
        /// </summary>
        /// <value>The word list.</value>
        public IEnumerable<IPdfTextWord> WordList
        {
            get
            {
                var itemWordList = _item.WordList;
                List<IPdfTextWord> pdfTextWords = null;
                if (itemWordList != null)
                {
                    pdfTextWords = new List<IPdfTextWord>();
                    foreach (var pdfTextWord in itemWordList)
                    {
                        pdfTextWords.Add(new PdfTextWord(pdfTextWord));
                    }
                }

                return pdfTextWords;
            }
        }

        /// <summary>
        /// Gets the images count.
        /// </summary>
        /// <value>The images count.</value>
        public int ImagesCount => _item.ImagesCount;

        /// <summary>
        /// Occurs when [render thumbnail finished].
        /// </summary>
        public event EventHandler<RenderNotifyFinishedArgs> RenderThumbnailFinished;

        /// <summary>
        /// Extracts the text.
        /// </summary>
        /// <param name="rect">The rect.</param>
        /// <returns>System.String.</returns>
        public string ExtractText(Rectangle rect)
        {
            return _item.ExtractText(rect);
        }

        /// <summary>
        /// Gets the bitmap.
        /// </summary>
        /// <param name="dpi">The dpi.</param>
        /// <returns>Bitmap.</returns>
        public Bitmap GetBitmap(double dpi)
        {
            return _item.GetBitmap(dpi);
        }

        /// <summary>
        /// Gets the bitmap.
        /// </summary>
        /// <param name="dpi">The dpi.</param>
        /// <param name="antialias">if set to <c>true</c> [antialias].</param>
        /// <returns>Bitmap.</returns>
        public Bitmap GetBitmap(double dpi, bool antialias)
        {
            return _item.GetBitmap(dpi, antialias);
        }

        /// <summary>
        /// Gets the bitmap.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        /// <returns>Bitmap.</returns>
        public Bitmap GetBitmap(int width, int height)
        {
            return _item.GetBitmap(width, height);
        }

        /// <summary>
        /// Gets the bitmap.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        /// <param name="antialias">if set to <c>true</c> [antialias].</param>
        /// <returns>Bitmap.</returns>
        public Bitmap GetBitmap(int width, int height, bool antialias)
        {
            return _item.GetBitmap(width, height, antialias);
        }

        /// <summary>
        /// Gets the image.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <returns>Image.</returns>
        public Image GetImage(int index)
        {
            return _item.GetImage(index);
        }

        /// <summary>
        /// Determines whether the specified x has text.
        /// </summary>
        /// <param name="x">The x.</param>
        /// <param name="y">The y.</param>
        /// <returns><c>true</c> if the specified x has text; otherwise, <c>false</c>.</returns>
        public bool HasText(int x, int y)
        {
            return _item.HasText(x, y);
        }

        /// <summary>
        /// Loads the thumbnail.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        /// <returns>Bitmap.</returns>
        public Bitmap LoadThumbnail(int width, int height)
        {
            return _item.LoadThumbnail(width, height);
        }

        /// <summary>
        /// Items the render thumbnail finished.
        /// </summary>
        /// <param name="page">The page.</param>
        /// <param name="bSuccesss">if set to <c>true</c> [b successs].</param>
        private void _item_RenderThumbnailFinished(int page, bool bSuccesss)
        {
            RenderThumbnailFinished?.Invoke(this, new RenderNotifyFinishedArgs(page, bSuccesss));
        }
    }
}