using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

/* to be example to the xoring problem 
 * i ve written a simple namespace to referance to standat GDI.
 * But the GDIDraw namespace 
 * doesnt referance to whole methots such as drawing 
 * rectangles or other shapes
 * but can easily be enhanged if necessary */
namespace PdfViewerLibrary.Model
{
    public class Gdi
    {
        private readonly Graphics grp;
        private readonly IntPtr hdc;

        public Gdi(IntPtr ptrHdc)
        {
            grp = null;
            hdc = ptrHdc;
        }

        public Gdi(Graphics g)
        {
            grp = g;
            hdc = grp.GetHdc();
        }

        ~Gdi()
        {
            if (grp != null)
            {
                grp.ReleaseHdc(hdc);
            }
        }

        public void DrawLine(Color color, Point p1, Point p2)
        {
            SetROP2(DrawingMode.R2_XORPEN);
            var gdipen = CreatePEN(PenStyles.PS_SOLID, 2, RGB(color.R, color.G, color.B));
            IntPtr oldpen;
            oldpen = SelectObject(gdipen);
            MoveTo(p1.X, p1.Y);
            LineTo(p2.X, p2.X);
            SelectObject(oldpen);
            DeleteOBJECT(gdipen);
        }

        public IntPtr CreatePEN(
            PenStyles fnPenStyle, // pen style
            int nWidth, // pen width
            int crColor // pen color
        )
        {
            return CreatePen(fnPenStyle, nWidth, crColor);
        }

        public bool DeleteOBJECT(IntPtr hObject)
        {
            return DeleteObject(hObject);
        }

        public IntPtr SelectObject(
            IntPtr hgdiobj // handle to object
        )
        {
            return SelectObject(hdc, hgdiobj);
        }

        public void MoveTo(int X, int Y)
        {
            MoveToEx(hdc, X, Y, 0);
        }

        public void LineTo(int X, int Y)
        {
            LineTo(hdc, X, Y);
        }

        public int SetROP2(DrawingMode fnDrawMode)
        {
            return SetROP2(hdc, fnDrawMode);
        }

        [DllImport(
            "gdi32.dll")]
        public static extern int SetROP2(
            IntPtr hdc, // handle of device context
            DrawingMode fnDrawMode // drawing mode
        );

        [DllImport(
            "gdi32.dll")]
        public static extern bool MoveToEx(
            IntPtr hdc, // handle to device context
            int X, // x-coordinate of new current position
            int Y, // y-coordinate of new current position
            int oldp // pointer to old current position
        );

        [DllImport(
            "gdi32.dll")]
        public static extern bool LineTo(
            IntPtr hdc, // device context handle
            int nXEnd, // x-coordinate of line's ending point
            int nYEnd // y-coordinate of line's ending point
        );

        [DllImport(
            "gdi32.dll")]
        public static extern IntPtr CreatePen(
            PenStyles fnPenStyle, // pen style
            int nWidth, // pen width
            int crColor // pen color
        );

        [DllImport(
            "gdi32.dll")]
        public static extern bool DeleteObject(IntPtr hObject
            // handle to graphic object
        );

        [DllImport(
            "gdi32.dll")]
        public static extern IntPtr SelectObject(
            IntPtr hdc, // handle to device context
            IntPtr hgdiobj // handle to object
        );

        public static int RGB(int R, int G, int B)
        {
            return R | (G << 8) | (B << 16);
        }
    }

    public class Utils
    {
        public enum AnchorPosition
        {
            Top,
            Center,
            Bottom,
            Left,
            Right
        }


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