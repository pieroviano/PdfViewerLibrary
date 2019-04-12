using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace PdfViewerLibrary.Model
{
    /// <summary>
    ///     GdiUtils class
    /// </summary>
    public class GdiUtils
    {
        /// <summary>
        ///     Crops the specified img photo.
        /// </summary>
        /// <param name="imgPhoto">The img photo.</param>
        /// <param name="Width">The width.</param>
        /// <param name="Height">The height.</param>
        /// <param name="Anchor">The anchor.</param>
        /// <returns></returns>
        public static Image Crop(Image imgPhoto, int Width, int Height, AnchorPosition Anchor)
        {
            var sourceWidth = imgPhoto.Width;
            var sourceHeight = imgPhoto.Height;
            var sourceX = 0;
            var sourceY = 0;
            var destX = 0;
            var destY = 0;

            float nPercent = 0;
            float nPercentW = 0;
            float nPercentH = 0;

            nPercentW = Width / (float) sourceWidth;
            nPercentH = Height / (float) sourceHeight;

            if (nPercentH < nPercentW)
            {
                nPercent = nPercentW;
                switch (Anchor)
                {
                    case AnchorPosition.Top:
                        destY = 0;
                        break;
                    case AnchorPosition.Bottom:
                        destY = (int)
                            (Height - sourceHeight * nPercent);
                        break;
                    default:
                        destY = (int)
                            ((Height - sourceHeight * nPercent) / 2);
                        break;
                }
            }
            else
            {
                nPercent = nPercentH;
                switch (Anchor)
                {
                    case AnchorPosition.Left:
                        destX = 0;
                        break;
                    case AnchorPosition.Right:
                        destX = (int)
                            (Width - sourceWidth * nPercent);
                        break;
                    default:
                        destX = (int)
                            ((Width - sourceWidth * nPercent) / 2);
                        break;
                }
            }

            var destWidth = (int) (sourceWidth * nPercent);
            var destHeight = (int) (sourceHeight * nPercent);

            var bmPhoto = new Bitmap(Width,
                Height, PixelFormat.Format24bppRgb);
            bmPhoto.SetResolution(imgPhoto.HorizontalResolution,
                imgPhoto.VerticalResolution);

            var grPhoto = Graphics.FromImage(bmPhoto);
            grPhoto.InterpolationMode =
                InterpolationMode.HighQualityBicubic;

            grPhoto.DrawImage(imgPhoto,
                new Rectangle(destX, destY, destWidth, destHeight),
                new Rectangle(sourceX, sourceY, sourceWidth, sourceHeight),
                GraphicsUnit.Pixel);

            grPhoto.Dispose();
            return bmPhoto;
        }
    }
}