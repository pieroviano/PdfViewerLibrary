// Original code for PdfViewerLibrary.Engine, the C# PDF engine: a managed PNG encoder (PNG specification, ISO/IEC 15948),
// 8 bit gray, RGB and RGBA, with an adaptive row filter and zlib data from DeflateStream. It needs no System.Drawing.
using System;
using System.IO;
using System.IO.Compression;

namespace PdfViewerLibrary.Engine.Export
{
    /// <summary>Writes PNG files from raw pixels.</summary>
    public static class PngEncoder
    {
        private static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        private const int ChunkSize = 256 * 1024;
        private static uint[] _crcTable;

        /// <summary>
        /// PNG data of the pixels. Gray8 is written as gray, Rgb24 (red, green, blue) as RGB, Bgra32 as RGBA. The output is the
        /// same for the same input on the same runtime.
        /// </summary>
        public static byte[] Encode(byte[] pixels, int width, int height, int stride, RawImageFormat format)
        {
            if (pixels == null) throw new ArgumentNullException("pixels");
            if (width <= 0) throw new ArgumentOutOfRangeException("width");
            if (height <= 0) throw new ArgumentOutOfRangeException("height");
            int bpp = RawImageData.BytesPerPixel(format);
            if (stride < width * bpp) throw new ArgumentOutOfRangeException("stride");
            if (pixels.Length < (long)(height - 1) * stride + (long)width * bpp) throw new ArgumentException("The buffer is too small.", "pixels");

            if ((long)width * bpp > int.MaxValue / 2 || ((long)width * bpp + 1) * height > int.MaxValue) throw new ArgumentOutOfRangeException("width", "The image is too large.");
            int rowBytes = width * bpp;
            byte colorType = format == RawImageFormat.Gray8 ? (byte)0 : format == RawImageFormat.Rgb24 ? (byte)2 : (byte)6;
            byte[] prev = new byte[rowBytes];
            byte[] cur = new byte[rowBytes];
            byte[][] candidates = new byte[5][];
            for (int i = 0; i < 5; i++) candidates[i] = new byte[rowBytes];
            MemoryStream output = new MemoryStream(rowBytes * height / 4 + 128);
            output.Write(Signature, 0, Signature.Length);
            byte[] ihdr = new byte[13];
            WriteBigEndian(ihdr, 0, (uint)width);
            WriteBigEndian(ihdr, 4, (uint)height);
            ihdr[8] = 8;
            ihdr[9] = colorType;
            WriteChunk(output, "IHDR", ihdr, ihdr.Length);

            // The filtered rows go straight into the compressor: only one row is kept, not the whole filtered image.
            MemoryStream zlib = new MemoryStream(rowBytes * height / 4 + 16);
            zlib.WriteByte(0x78);
            zlib.WriteByte(0x9C);
            // DeflateStream output depends on how the input is chunked (zlib-ng on net9 and later), so the rows are collected
            // in a large buffer: the bytes then match a single write of the whole filtered image.
            byte[] chunk = new byte[ChunkSize];
            byte[] line = new byte[rowBytes + 1];
            int filled = 0;
            Adler adler = new Adler();
            using (DeflateStream deflate = new DeflateStream(zlib, CompressionMode.Compress, true))
            {
            for (int y = 0; y < height; y++)
            {
                int src = y * stride;
                if (format == RawImageFormat.Bgra32)
                {
                    for (int x = 0; x < rowBytes; x += 4)
                    {
                        cur[x] = pixels[src + x + 2];
                        cur[x + 1] = pixels[src + x + 1];
                        cur[x + 2] = pixels[src + x];
                        cur[x + 3] = pixels[src + x + 3];
                    }
                }
                else
                {
                    Buffer.BlockCopy(pixels, src, cur, 0, rowBytes);
                }
                int best = 0;
                long bestScore = long.MaxValue;
                for (int f = 0; f < 5; f++)
                {
                    FilterRow(f, cur, prev, candidates[f], bpp);
                    long score = 0;
                    byte[] c = candidates[f];
                    for (int i = 0; i < rowBytes; i++) score += c[i] < 128 ? c[i] : 256 - c[i];
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = f;
                    }
                }
                line[0] = (byte)best;
                Buffer.BlockCopy(candidates[best], 0, line, 1, rowBytes);
                int offset = 0;
                while (offset < line.Length)
                {
                    int n = Math.Min(chunk.Length - filled, line.Length - offset);
                    Buffer.BlockCopy(line, offset, chunk, filled, n);
                    filled += n;
                    offset += n;
                    if (filled == chunk.Length)
                    {
                        deflate.Write(chunk, 0, filled);
                        adler.Update(chunk, filled);
                        filled = 0;
                    }
                }
                byte[] swap = prev;
                prev = cur;
                cur = swap;
            }
                if (filled > 0)
                {
                    deflate.Write(chunk, 0, filled);
                    adler.Update(chunk, filled);
                }
            }

            uint sum = adler.Value;
            zlib.WriteByte((byte)(sum >> 24));
            zlib.WriteByte((byte)(sum >> 16));
            zlib.WriteByte((byte)(sum >> 8));
            zlib.WriteByte((byte)sum);
            byte[] idat = zlib.ToArray();
            WriteChunk(output, "IDAT", idat, idat.Length);
            WriteChunk(output, "IEND", new byte[0], 0);
            return output.ToArray();
        }

        /// <summary>PNG data of a 32 bpp BGRA buffer (the layout of <c>DibBitmap</c> Bgra), as RGBA.</summary>
        public static byte[] EncodeBgra(byte[] bgra, int width, int height, int stride)
        {
            return Encode(bgra, width, height, stride, RawImageFormat.Bgra32);
        }

        private static void FilterRow(int filter, byte[] cur, byte[] prev, byte[] output, int bpp)
        {
            for (int i = 0; i < cur.Length; i++)
            {
                int a = i >= bpp ? cur[i - bpp] : 0;
                int b = prev[i];
                int c = i >= bpp ? prev[i - bpp] : 0;
                int predictor;
                switch (filter)
                {
                    case 1: predictor = a; break;
                    case 2: predictor = b; break;
                    case 3: predictor = (a + b) >> 1; break;
                    case 4: predictor = Paeth(a, b, c); break;
                    default: predictor = 0; break;
                }
                output[i] = (byte)(cur[i] - predictor);
            }
        }

        private static int Paeth(int a, int b, int c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            if (pa <= pb && pa <= pc) return a;
            return pb <= pc ? b : c;
        }

        private struct Adler
        {
            private uint _a, _b;
            private int _pending;
            private bool _started;

            public void Update(byte[] data, int count)
            {
                if (!_started)
                {
                    _a = 1;
                    _started = true;
                }
                for (int i = 0; i < count; i++)
                {
                    _a += data[i];
                    _b += _a;
                    if (++_pending == 5552)
                    {
                        _a %= 65521;
                        _b %= 65521;
                        _pending = 0;
                    }
                }
            }

            public uint Value
            {
                get { return (((_b % 65521) << 16) | ((_started ? _a : 1) % 65521)); }
            }
        }

        private static void WriteChunk(Stream output, string type, byte[] data, int length)
        {
            byte[] header = new byte[8];
            WriteBigEndian(header, 0, (uint)length);
            for (int i = 0; i < 4; i++) header[4 + i] = (byte)type[i];
            output.Write(header, 0, 8);
            output.Write(data, 0, length);
            uint crc = 0xFFFFFFFFu;
            crc = UpdateCrc(crc, header, 4, 4);
            crc = UpdateCrc(crc, data, 0, length);
            byte[] tail = new byte[4];
            WriteBigEndian(tail, 0, crc ^ 0xFFFFFFFFu);
            output.Write(tail, 0, 4);
        }

        /// <summary>The CRC-32 (ISO 3309, as the PNG specification defines it) of the data.</summary>
        public static uint Crc32(byte[] data)
        {
            return UpdateCrc(0xFFFFFFFFu, data, 0, data.Length) ^ 0xFFFFFFFFu;
        }

        private static uint UpdateCrc(uint crc, byte[] data, int offset, int count)
        {
            uint[] table = _crcTable;
            if (table == null)
            {
                table = new uint[256];
                for (uint n = 0; n < 256; n++)
                {
                    uint c = n;
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                    table[n] = c;
                }
                _crcTable = table;
            }
            for (int i = 0; i < count; i++) crc = table[(crc ^ data[offset + i]) & 0xFF] ^ (crc >> 8);
            return crc;
        }

        private static void WriteBigEndian(byte[] buffer, int offset, uint value)
        {
            buffer[offset] = (byte)(value >> 24);
            buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8);
            buffer[offset + 3] = (byte)value;
        }
    }
}
