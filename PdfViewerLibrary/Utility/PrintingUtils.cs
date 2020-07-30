// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="PrintingUtils.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    /// PrintingUtils class
    /// </summary>
    public class PrintingUtils
    {
        /// <summary>
        /// Colors to grey.
        /// </summary>
        /// <param name="c">The c.</param>
        /// <returns>Color.</returns>
        public static Color ColorToGrey(Color c)
        {
            var lum = (int) (c.R * 0.3 + c.G * 0.59 + c.B * 0.11);
            return Color.FromArgb(lum, lum, lum);
        }

        /// <summary>
        /// Grays the scale.
        /// </summary>
        /// <param name="Bitmap">The bitmap.</param>
        /// <returns>Bitmap.</returns>
        public static Bitmap GrayScale(Bitmap Bitmap)
        {
            var
                bitmap = (Bitmap) Bitmap.Clone();

            Color color;

            for (var i = 0; i < bitmap.Width; i++)
            for (var j = 0; j < bitmap.Height; j++)
            {
                color = bitmap.GetPixel(i, j);
                color = ColorToGrey(color);
                Bitmap.SetPixel(i, j, color);
            }

            return Bitmap;
        }

        /// <summary>
        /// Images to raw.
        /// </summary>
        /// <param name="bmBitmap">The bm bitmap.</param>
        /// <returns>System.String.</returns>
        public static string ImageToRaw(Bitmap bmBitmap)
        {
            BitmapData raw = null; //used to get  attributes of the image
            byte[] rawImage = null; //the image as a byte[]

            try
            {
                if (bmBitmap.PixelFormat != PixelFormat.Format1bppIndexed)
                {
                    bmBitmap = MonoChrome(bmBitmap, false);
                }

                //'Freeze the image in memory
                raw = bmBitmap.LockBits(new Rectangle(0, 0, bmBitmap.Width, bmBitmap.Height),
                    ImageLockMode.ReadOnly,
                    PixelFormat.Format1bppIndexed);
                var size = raw.Height * raw.Stride;
                rawImage = new byte[size];

                //Copy the image into the byte()
                Marshal.Copy(raw.Scan0, rawImage, 0, size);
                return HexEncoding.ToString(rawImage);
            }
            finally
            {
                if (raw != null)
                {
                    bmBitmap.UnlockBits(raw);
                }
            }
        }

        /// <summary>
        /// Mono chrome.
        /// </summary>
        /// <param name="imgSource">The img source.</param>
        /// <param name="inverted">if set to <c>true</c> [inverted].</param>
        /// <returns>Bitmap.</returns>
        public static Bitmap MonoChrome(Bitmap imgSource, bool inverted)
        {
            var rect = new Rectangle(0, 0, imgSource.Width, imgSource.Height);
            var imgDest = new Bitmap(imgSource.Width, imgSource.Height, PixelFormat.Format1bppIndexed);
            var bmdo = imgSource.LockBits(rect, ImageLockMode.ReadOnly, imgSource.PixelFormat);
            var bmdd = imgDest.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format1bppIndexed);

            for (var y = 0; y < imgDest.Height; y++)
            for (var x = 0; x < imgDest.Width; x++)
            {
                var index = y * bmdo.Stride + x * BitsPerPixel(imgSource) / 8;
                var color = Color.FromArgb(Marshal.ReadByte(bmdo.Scan0, index + 2),
                    Marshal.ReadByte(bmdo.Scan0, index + 1),
                    Marshal.ReadByte(bmdo.Scan0, index));
                if (!inverted && color.GetBrightness() > 0.55f || inverted && inverted && color.GetBrightness() < 0.55f)
                {
                    SetIndexedPixel(x, y, bmdd, true);
                }
            }

            imgDest.UnlockBits(bmdd);
            imgSource.UnlockBits(bmdo);
            return imgDest;
        }

        /// <summary>
        /// Obtener una imagen desde la informacion RAW en formato hexadecimal
        /// </summary>
        /// <param name="hexRaw">RAW en hexadecimal</param>
        /// <param name="pixelFormat">Profundidad en bits</param>
        /// <param name="size">Tamaño de la imagen (ancho x alto)</param>
        /// <returns>Imagen creada</returns>
        public static Bitmap RawToImage(string hexRaw, PixelFormat pixelFormat, Size size)
        {
            Bitmap bmp = null;
            BitmapData bd = null;
            try
            {
                var discarded = 0;
                var raw = HexEncoding.GetBytes(hexRaw, out discarded);
                bmp = new Bitmap(size.Width, size.Height, pixelFormat);
                bd = bmp.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.WriteOnly, pixelFormat);
                Marshal.Copy(raw, 0, bd.Scan0, raw.Length);
                return bmp;
            }
            finally
            {
                if (bd != null)
                {
                    bmp.UnlockBits(bd);
                }
            }
        }

        /// <summary>
        /// Cambiar tamaño de imagen, utiliza metodos nativos de GDI+
        /// </summary>
        /// <param name="bitmap">The bitmap.</param>
        /// <param name="newSize">The new size.</param>
        /// <returns>Bitmap.</returns>
        public static Bitmap ResizeBitmap(Bitmap bitmap, SizeF newSize)
        {
            var result = new Bitmap((int) newSize.Width, (int) newSize.Height);
            using (var g = Graphics.FromImage(result))
            {
                g.DrawImage(bitmap, 0, 0, newSize.Width, newSize.Height);
            }

            return result;
        }

        /// <summary>
        /// Bitses the per pixel.
        /// </summary>
        /// <param name="img">The img.</param>
        /// <returns>System.Int32.</returns>
        /// <exception cref="System.Exception">Resources.UIStrings.ErrorUnsoportedPixelFormat</exception>
        /// <exception cref="Exception">Resources.UIStrings.ErrorUnsoportedPixelFormat</exception>
        private static int BitsPerPixel(Bitmap img)
        {
            switch (img.PixelFormat)
            {
                case PixelFormat.Format8bppIndexed:
                    return 8;
                case PixelFormat.Format32bppRgb:
                case PixelFormat.Format32bppArgb:
                    return 32;
                case PixelFormat.Format16bppArgb1555:
                case PixelFormat.Format16bppGrayScale:
                case PixelFormat.Format16bppRgb555:
                case PixelFormat.Format16bppRgb565:
                    return 16;
                case PixelFormat.Format48bppRgb:
                    return 48;
                case PixelFormat.Format4bppIndexed:
                    return 4;
                case PixelFormat.Format1bppIndexed:
                    return 1;
                case PixelFormat.Format24bppRgb:
                    return 24;
                default:
                    throw new Exception("Resources.UIStrings.ErrorUnsoportedPixelFormat");
            }
        }

        /// <summary>
        /// Sets the indexed pixel.
        /// </summary>
        /// <param name="x">The x.</param>
        /// <param name="y">The y.</param>
        /// <param name="bmd">The BMD.</param>
        /// <param name="pixel">if set to <c>true</c> [pixel].</param>
        private static void SetIndexedPixel(int x, int y, BitmapData bmd, bool pixel)
        {
            var index = y * bmd.Stride + (x >> 3);
            var p = Marshal.ReadByte(bmd.Scan0, index);
            var mask = (byte) (0x80 >> (x & 0x7));
            if (pixel)
            {
                p = (byte) (p | mask);
            }
            else
            {
                p = (byte) (p & (byte) (mask ^ 0xFF));
            }

            Marshal.WriteByte(bmd.Scan0, index, p);
        }
    }
}