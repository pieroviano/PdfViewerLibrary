using System.Collections.Generic;
using System.Drawing;
using System.IO;
using PdfViewerLibrary.Interfaces;
using PDFLibNet64;
using RenderNotifyFinishedHandler = PdfViewerLibrary.Delegates.RenderNotifyFinishedHandler;

namespace PdfViewerLibrary.Wrapping.x64
{
    public class PdfPage : IPdfPage
    {
        private readonly PDFPage _item;

        public PdfPage(PDFPage item)
        {
            _item = item;
            _item.RenderThumbnailFinished += _item_RenderThumbnailFinished;
        }

        public void Dispose()
        {
            _item.Dispose();
        }

        public string Text => _item.Text;
        public StreamWriter TextStream => _item.TextStream;
        public double Height => _item.Height;
        public double Width => _item.Width;
        public int Rotation => _item.Rotation;
        public string IsoaName => _item.ISOAName;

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

        public int ImagesCount => _item.ImagesCount;
        public event RenderNotifyFinishedHandler RenderThumbnailFinished;

        public string ExtractText(Rectangle rect)
        {
            return _item.ExtractText(rect);
        }

        public Bitmap GetBitmap(double dpi)
        {
            return _item.GetBitmap(dpi);
        }

        public Bitmap GetBitmap(double dpi, bool antialias)
        {
            return _item.GetBitmap(dpi, antialias);
        }

        public Bitmap GetBitmap(int width, int height)
        {
            return _item.GetBitmap(width, height);
        }

        public Bitmap GetBitmap(int width, int height, bool antialias)
        {
            return _item.GetBitmap(width, height, antialias);
        }

        public Image GetImage(int index)
        {
            return _item.GetImage(index);
        }

        public bool HasText(int x, int y)
        {
            return _item.HasText(x, y);
        }

        public Bitmap LoadThumbnail(int width, int height)
        {
            return _item.LoadThumbnail(width, height);
        }

        private void _item_RenderThumbnailFinished(int page, bool bSuccesss)
        {
            RenderThumbnailFinished?.Invoke(page, bSuccesss);
        }
    }
}