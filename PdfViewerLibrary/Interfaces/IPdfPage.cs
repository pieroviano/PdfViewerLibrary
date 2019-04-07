using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using PdfViewerLibrary.Delegates;

namespace PdfViewerLibrary.Interfaces
{
    public interface IPdfPage : IDisposable
    {
        string Text { get; }

        StreamWriter TextStream { get; }

        double Height { get; }

        double Width { get; }

        int Rotation { get; }

        string IsoaName { get; }

        IEnumerable<IPdfTextWord> WordList { get; }

        int ImagesCount { get; }

        event RenderNotifyFinishedHandler RenderThumbnailFinished;

        string ExtractText(Rectangle rect);

        Bitmap GetBitmap(double dpi);

        Bitmap GetBitmap(double dpi, bool antialias);

        Bitmap GetBitmap(int width, int height);

        Bitmap GetBitmap(int width, int height, bool antialias);

        Image GetImage(int index);

        bool HasText(int x, int y);

        Bitmap LoadThumbnail(int width, int height);
    }
}