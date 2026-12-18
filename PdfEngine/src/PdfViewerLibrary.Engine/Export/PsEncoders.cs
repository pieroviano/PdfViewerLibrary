// Port of: the encoder interface (EncoderIface) that core/fxge/win32/cfx_psrenderer.cpp calls, with original encoders
// for it: ASCII85 (fxcodec A85Encode), RunLength and Flate (zlib) encoders and a JPEG encoder (System.Drawing, or the managed encoder when ENGINE_NO_GDI is defined).
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Left out: the CCITT fax encoder (pFaxEncodeFunc): without one, 1 bpp images are written uncompressed.
using System;
#if !ENGINE_NO_GDI
using System.Drawing;
using System.Drawing.Imaging;
#endif
using System.IO;
using System.IO.Compression;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Export
{
    /// <summary>The compressors the PostScript renderer uses (PDFium <c>EncoderIface</c>); a null member is not available.</summary>
    public sealed class PsEncoderInterface
    {
        /// <summary>ASCII85 text of the data (<c>pA85EncodeFunc</c>). An empty result writes the data as is.</summary>
        public Func<byte[], byte[]> A85Encode;

        /// <summary>CCITT G4 data of a 1 bpp bitmap (<c>pFaxEncodeFunc</c>).</summary>
        public Func<DibBase, byte[]> FaxEncode;

        /// <summary>zlib data (<c>pFlateEncodeFunc</c>); an empty result means the data did not compress.</summary>
        public Func<byte[], byte[]> FlateEncode;

        /// <summary>JPEG data of a 24 bpp bitmap, or null on failure (<c>pJpegEncodeFunc</c>).</summary>
        public Func<DibBase, byte[]> JpegEncode;

        /// <summary>PackBits style run length data (<c>pRunLengthEncodeFunc</c>).</summary>
        public Func<byte[], byte[]> RunLengthEncode;

        /// <summary>The encoders of this library: ASCII85, Flate, RunLength and JPEG (quality 90); no fax encoder.</summary>
        public static PsEncoderInterface CreateDefault()
        {
            return new PsEncoderInterface
            {
                A85Encode = PsEncoders.Ascii85Encode,
                FlateEncode = PsEncoders.ZlibEncode,
                RunLengthEncode = PsEncoders.RunLengthEncode,
                JpegEncode = bitmap => PsEncoders.JpegEncode(bitmap, 90L),
            };
        }
    }

    /// <summary>Original encoders of the byte filters of PostScript level 2 and 3.</summary>
    public static class PsEncoders
    {
        private const int A85LineLength = 75;

        /// <summary>ASCII85 with the <c>z</c> shortcut for zero groups and the <c>~&gt;</c> terminator, 75 characters a line.</summary>
        public static byte[] Ascii85Encode(byte[] src)
        {
            if (src == null || src.Length == 0) return new byte[0];
            MemoryStream output = new MemoryStream(src.Length / 4 * 5 + 16);
            int column = 0;
            byte[] group = new byte[5];
            int i = 0;
            for (; i + 4 <= src.Length; i += 4)
            {
                uint v = ((uint)src[i] << 24) | ((uint)src[i + 1] << 16) | ((uint)src[i + 2] << 8) | src[i + 3];
                if (v == 0)
                {
                    column = Put(output, (byte)'z', column);
                    continue;
                }
                for (int k = 4; k >= 0; k--)
                {
                    group[k] = (byte)(v % 85 + '!');
                    v /= 85;
                }
                for (int k = 0; k < 5; k++) column = Put(output, group[k], column);
            }
            int rest = src.Length - i;
            if (rest > 0)
            {
                uint v = 0;
                for (int k = 0; k < 4; k++) v = (v << 8) | (k < rest ? src[i + k] : (uint)0);
                for (int k = 4; k >= 0; k--)
                {
                    group[k] = (byte)(v % 85 + '!');
                    v /= 85;
                }
                for (int k = 0; k < rest + 1; k++) column = Put(output, group[k], column);
            }
            Put(output, (byte)'~', column);
            output.WriteByte((byte)'>');
            return output.ToArray();
        }

        private static int Put(Stream output, byte b, int column)
        {
            if (column == A85LineLength)
            {
                output.WriteByte((byte)'\n');
                column = 0;
            }
            output.WriteByte(b);
            return column + 1;
        }

        /// <summary>RunLengthDecode data: literal runs of up to 128 bytes, repeat runs of 2 to 128, 128 as end marker.</summary>
        public static byte[] RunLengthEncode(byte[] src)
        {
            if (src == null || src.Length == 0) return new byte[0];
            MemoryStream output = new MemoryStream(src.Length + src.Length / 128 + 2);
            int i = 0;
            int n = src.Length;
            while (i < n)
            {
                int run = 1;
                while (i + run < n && run < 128 && src[i + run] == src[i]) run++;
                if (run >= 2)
                {
                    output.WriteByte((byte)(257 - run));
                    output.WriteByte(src[i]);
                    i += run;
                    continue;
                }
                int start = i;
                int count = 1;
                i++;
                while (i < n && count < 128)
                {
                    if (i + 1 < n && src[i] == src[i + 1]) break;
                    count++;
                    i++;
                }
                output.WriteByte((byte)(count - 1));
                output.Write(src, start, count);
            }
            output.WriteByte(128);
            return output.ToArray();
        }

        /// <summary>zlib (RFC 1950) data: the 78 9C header, a deflate stream and the Adler-32 of the data.</summary>
        public static byte[] ZlibEncode(byte[] src)
        {
            if (src == null || src.Length == 0) return new byte[0];
            MemoryStream output = new MemoryStream(src.Length / 2 + 16);
            output.WriteByte(0x78);
            output.WriteByte(0x9C);
            using (DeflateStream deflate = new DeflateStream(output, CompressionMode.Compress, true))
            {
                deflate.Write(src, 0, src.Length);
            }
            uint adler = Adler32(src);
            output.WriteByte((byte)(adler >> 24));
            output.WriteByte((byte)(adler >> 16));
            output.WriteByte((byte)(adler >> 8));
            output.WriteByte((byte)adler);
            return output.ToArray();
        }

        /// <summary>The Adler-32 checksum of the data.</summary>
        public static uint Adler32(byte[] data)
        {
            uint a = 1, b = 0;
            int i = 0;
            while (i < data.Length)
            {
                int end = Math.Min(data.Length, i + 5552);
                for (; i < end; i++)
                {
                    a += data[i];
                    b += a;
                }
                a %= 65521;
                b %= 65521;
            }
            return (b << 16) | a;
        }

        /// <summary>JPEG data of a 24 bpp bitmap (quality 0 to 100), or null when the bitmap is not 24 bpp or encoding fails.</summary>
        public static byte[] JpegEncode(DibBase bitmap, long quality)
        {
            if (bitmap == null || bitmap.Bpp != 24 || bitmap.Width <= 0 || bitmap.Height <= 0) return null;
#if ENGINE_NO_GDI
            try
            {
                int rowBytes = bitmap.Width * 3;
                byte[] packed = new byte[rowBytes * bitmap.Height];
                for (int y = 0; y < bitmap.Height; y++)
                {
                    int offset;
                    byte[] scan = bitmap.GetScanline(y, out offset);
                    Buffer.BlockCopy(scan, offset, packed, y * rowBytes, rowBytes);
                }
                // The 24 bpp scanlines are blue, green, red.
                return JpegEncoder.Encode(packed, bitmap.Width, bitmap.Height, rowBytes, 3, true, (int)Math.Max(1L, Math.Min(100L, quality)));
            }
            catch (Exception)
            {
                return null;
            }
#else
            try
            {
                using (Bitmap bmp = new Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format24bppRgb))
                {
                    BitmapData data = bmp.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.WriteOnly,
                        PixelFormat.Format24bppRgb);
                    try
                    {
                        int rowBytes = bitmap.Width * 3;
                        byte[] row = new byte[rowBytes];
                        for (int y = 0; y < bitmap.Height; y++)
                        {
                            int offset;
                            byte[] scan = bitmap.GetScanline(y, out offset);
                            Buffer.BlockCopy(scan, offset, row, 0, rowBytes);
                            System.Runtime.InteropServices.Marshal.Copy(row, 0,
                                new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), rowBytes);
                        }
                    }
                    finally
                    {
                        bmp.UnlockBits(data);
                    }
                    ImageCodecInfo codec = null;
                    foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders())
                    {
                        if (c.FormatID == ImageFormat.Jpeg.Guid) codec = c;
                    }
                    if (codec == null) return null;
                    using (EncoderParameters parameters = new EncoderParameters(1))
                    using (MemoryStream output = new MemoryStream())
                    {
                        parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                        bmp.Save(output, codec, parameters);
                        return output.ToArray();
                    }
                }
            }
            catch (Exception)
            {
                return null;
            }
#endif
        }
    }
}
