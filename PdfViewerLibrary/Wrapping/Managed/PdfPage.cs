using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using PdfViewerLibrary.Args;

namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>
    /// A page of the managed engine. Size, rotation and paper name are available; text, images and
    /// rendering are not supported yet.
    /// </summary>
    public class PdfPage : IPdfPage
    {
        private const string NotSupported = "Not yet supported by the managed engine";

        // 1 point = 1/72 inch = 254/72 tenths of a millimetre.
        private const double TenthsOfMillimetrePerPoint = 254.0 / 72.0;

        private readonly ManagedDocument _document;
        private readonly int _pageNumber;
        private PdfViewerLibrary.Engine.Document.Page _page;

        internal PdfPage(ManagedDocument document, int pageNumber)
        {
            _document = document;
            _pageNumber = pageNumber;
        }

        /// <summary>Raised when a thumbnail has been rendered; never raised yet.</summary>
        public event EventHandler<RenderNotifyFinishedArgs> RenderThumbnailFinished
        {
            add { }
            remove { }
        }

        // A page that cannot be read (broken page tree) reports the engine's default letter size and no rotation.
        private const double FallbackWidthPoints = 612;
        private const double FallbackHeightPoints = 792;

        internal double WidthPoints => Guard(page => page.View[2] - page.View[0], FallbackWidthPoints);

        internal double HeightPoints => Guard(page => page.View[3] - page.View[1], FallbackHeightPoints);

        /// <summary>Width in tenths of a millimetre; the page rotation is not applied.</summary>
        public double Width => WidthPoints * TenthsOfMillimetrePerPoint;

        /// <summary>Height in tenths of a millimetre; the page rotation is not applied.</summary>
        public double Height => HeightPoints * TenthsOfMillimetrePerPoint;

        public int Rotation => Guard(page => page.Rotate, 0);

        public string IsoaName => PaperSizes.GetName(WidthPoints, HeightPoints);

        public string Text => throw new NotSupportedException(NotSupported);

        public StreamWriter TextStream => throw new NotSupportedException(NotSupported);

        public IEnumerable<IPdfTextWord> WordList => throw new NotSupportedException(NotSupported);

        public int ImagesCount => throw new NotSupportedException(NotSupported);

        public string ExtractText(Rectangle rect)
        {
            throw new NotSupportedException(NotSupported);
        }

        public Bitmap GetBitmap(double dpi)
        {
            throw new NotSupportedException(NotSupported);
        }

        public Bitmap GetBitmap(double dpi, bool antialias)
        {
            throw new NotSupportedException(NotSupported);
        }

        public Bitmap GetBitmap(int width, int height)
        {
            throw new NotSupportedException(NotSupported);
        }

        public Bitmap GetBitmap(int width, int height, bool antialias)
        {
            throw new NotSupportedException(NotSupported);
        }

        public Image GetImage(int index)
        {
            throw new NotSupportedException(NotSupported);
        }

        public bool HasText(int x, int y)
        {
            throw new NotSupportedException(NotSupported);
        }

        public Bitmap LoadThumbnail(int width, int height)
        {
            throw new NotSupportedException(NotSupported);
        }

        public void Dispose()
        {
        }

        private T Guard<T>(Func<PdfViewerLibrary.Engine.Document.Page, T> read, T fallback)
        {
            try
            {
                return read(Page);
            }
            catch (Exception ex) when (ManagedDocument.IsRecoverable(ex))
            {
                return fallback;
            }
        }

        private PdfViewerLibrary.Engine.Document.Page Page =>
            _page ?? (_page = _document.Catalog.GetPage(_pageNumber - 1));
    }
}
