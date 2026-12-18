// Original code for PdfViewerLibrary.Engine, the C# PDF engine: a managed baseline JPEG encoder written from ITU-T T.81
// (sequential DCT, Huffman coding, 8 bit samples) with the standard tables of Annex K. The quantization tables are scaled by
// the quality (1 to 100) with the usual libjpeg formula. Colour images are written as YCbCr 4:2:0, gray images with a single
// component. It needs no System.Drawing.
using System;
using System.IO;

namespace PdfViewerLibrary.Engine.Export
{
    /// <summary>Writes baseline JPEG files from raw pixels.</summary>
    public static class JpegEncoder
    {
        private static readonly byte[] LumaBase =
        {
            16, 11, 10, 16, 24, 40, 51, 61, 12, 12, 14, 19, 26, 58, 60, 55,
            14, 13, 16, 24, 40, 57, 69, 56, 14, 17, 22, 29, 51, 87, 80, 62,
            18, 22, 37, 56, 68, 109, 103, 77, 24, 35, 55, 64, 81, 104, 113, 92,
            49, 64, 78, 87, 103, 121, 120, 101, 72, 92, 95, 98, 112, 100, 103, 99,
        };

        private static readonly byte[] ChromaBase =
        {
            17, 18, 24, 47, 99, 99, 99, 99, 18, 21, 26, 66, 99, 99, 99, 99,
            24, 26, 56, 99, 99, 99, 99, 99, 47, 66, 99, 99, 99, 99, 99, 99,
            99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
            99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
        };

        private static readonly byte[] ZigZag =
        {
            0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5,
            12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
            35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51,
            58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
        };

        private static readonly byte[] LumaDcBits = { 0, 1, 5, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0 };
        private static readonly byte[] ChromaDcBits = { 0, 3, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0 };
        private static readonly byte[] DcValues = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 };
        private static readonly byte[] LumaAcBits = { 0, 2, 1, 3, 3, 2, 4, 3, 5, 5, 4, 4, 0, 0, 1, 0x7D };
        private static readonly byte[] LumaAcValues =
        {
            0x01, 0x02, 0x03, 0x00, 0x04, 0x11, 0x05, 0x12, 0x21, 0x31, 0x41, 0x06, 0x13, 0x51, 0x61, 0x07,
            0x22, 0x71, 0x14, 0x32, 0x81, 0x91, 0xA1, 0x08, 0x23, 0x42, 0xB1, 0xC1, 0x15, 0x52, 0xD1, 0xF0,
            0x24, 0x33, 0x62, 0x72, 0x82, 0x09, 0x0A, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x25, 0x26, 0x27, 0x28,
            0x29, 0x2A, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3A, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48, 0x49,
            0x4A, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x5A, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68, 0x69,
            0x6A, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7A, 0x83, 0x84, 0x85, 0x86, 0x87, 0x88, 0x89,
            0x8A, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9A, 0xA2, 0xA3, 0xA4, 0xA5, 0xA6, 0xA7,
            0xA8, 0xA9, 0xAA, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9, 0xBA, 0xC2, 0xC3, 0xC4, 0xC5,
            0xC6, 0xC7, 0xC8, 0xC9, 0xCA, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0xDA, 0xE1, 0xE2,
            0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0xEA, 0xF1, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8,
            0xF9, 0xFA,
        };

        private static readonly byte[] ChromaAcBits = { 0, 2, 1, 2, 4, 4, 3, 4, 7, 5, 4, 4, 0, 1, 2, 0x77 };
        private static readonly byte[] ChromaAcValues =
        {
            0x00, 0x01, 0x02, 0x03, 0x11, 0x04, 0x05, 0x21, 0x31, 0x06, 0x12, 0x41, 0x51, 0x07, 0x61, 0x71,
            0x13, 0x22, 0x32, 0x81, 0x08, 0x14, 0x42, 0x91, 0xA1, 0xB1, 0xC1, 0x09, 0x23, 0x33, 0x52, 0xF0,
            0x15, 0x62, 0x72, 0xD1, 0x0A, 0x16, 0x24, 0x34, 0xE1, 0x25, 0xF1, 0x17, 0x18, 0x19, 0x1A, 0x26,
            0x27, 0x28, 0x29, 0x2A, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3A, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48,
            0x49, 0x4A, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x5A, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68,
            0x69, 0x6A, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7A, 0x82, 0x83, 0x84, 0x85, 0x86, 0x87,
            0x88, 0x89, 0x8A, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9A, 0xA2, 0xA3, 0xA4, 0xA5,
            0xA6, 0xA7, 0xA8, 0xA9, 0xAA, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9, 0xBA, 0xC2, 0xC3,
            0xC4, 0xC5, 0xC6, 0xC7, 0xC8, 0xC9, 0xCA, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0xDA,
            0xE2, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0xEA, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8,
            0xF9, 0xFA,
        };

        // Cosine basis scaled for the orthonormal 8x8 DCT: C[u, x] = c(u) / 2 * cos((2x + 1) u pi / 16).
        private static readonly double[,] Basis = CreateBasis();

        private sealed class HuffmanCodes
        {
            public readonly ushort[] Code = new ushort[256];
            public readonly byte[] Size = new byte[256];

            public HuffmanCodes(byte[] bits, byte[] values)
            {
                int code = 0, k = 0;
                for (int length = 1; length <= 16; length++)
                {
                    for (int i = 0; i < bits[length - 1]; i++)
                    {
                        Code[values[k]] = (ushort)code;
                        Size[values[k]] = (byte)length;
                        code++;
                        k++;
                    }
                    code <<= 1;
                }
            }
        }

        private static readonly HuffmanCodes LumaDc = new HuffmanCodes(LumaDcBits, DcValues);
        private static readonly HuffmanCodes ChromaDc = new HuffmanCodes(ChromaDcBits, DcValues);
        private static readonly HuffmanCodes LumaAc = new HuffmanCodes(LumaAcBits, LumaAcValues);
        private static readonly HuffmanCodes ChromaAc = new HuffmanCodes(ChromaAcBits, ChromaAcValues);

        private sealed class BitWriter
        {
            private readonly MemoryStream _out;
            private uint _buffer;
            private int _count;

            public BitWriter(MemoryStream output)
            {
                _out = output;
            }

            public void Write(int code, int size)
            {
                if (size == 0) return;
                _buffer = (_buffer << size) | ((uint)code & ((1u << size) - 1));
                _count += size;
                while (_count >= 8)
                {
                    byte b = (byte)(_buffer >> (_count - 8));
                    _out.WriteByte(b);
                    if (b == 0xFF) _out.WriteByte(0);
                    _count -= 8;
                }
                _buffer &= (1u << _count) - 1;
            }

            public void Flush()
            {
                if (_count > 0) Write(0x7F, 8 - _count);
            }
        }

        /// <summary>
        /// Baseline JPEG data of the pixels. <paramref name="bytesPerPixel"/> is 1 (gray), 3 (red, green, blue; blue, green, red
        /// when <paramref name="bgr"/>) or 4 (as 3, the fourth byte is ignored). Quality 1 to 100 (others are clamped).
        /// </summary>
        public static byte[] Encode(byte[] pixels, int width, int height, int stride, int bytesPerPixel, bool bgr, int quality)
        {
            if (pixels == null) throw new ArgumentNullException("pixels");
            if (width <= 0 || width > 65535) throw new ArgumentOutOfRangeException("width");
            if (height <= 0 || height > 65535) throw new ArgumentOutOfRangeException("height");
            if (bytesPerPixel != 1 && bytesPerPixel != 3 && bytesPerPixel != 4) throw new ArgumentOutOfRangeException("bytesPerPixel");
            if (stride < width * bytesPerPixel) throw new ArgumentOutOfRangeException("stride");
            if (pixels.Length < (long)(height - 1) * stride + (long)width * bytesPerPixel) throw new ArgumentException("The buffer is too small.", "pixels");
            quality = Math.Max(1, Math.Min(100, quality));
            bool color = bytesPerPixel != 1;

            int[] lumaQ = ScaleTable(LumaBase, quality);
            int[] chromaQ = ScaleTable(ChromaBase, quality);

            MemoryStream output = new MemoryStream((int)Math.Min(int.MaxValue / 2, (long)width * height / 4 + 1024));
            WriteMarker(output, 0xD8);
            WriteJfif(output);
            WriteQuantTable(output, 0, lumaQ);
            if (color) WriteQuantTable(output, 1, chromaQ);
            WriteFrameHeader(output, width, height, color);
            WriteHuffmanTable(output, 0x00, LumaDcBits, DcValues);
            WriteHuffmanTable(output, 0x10, LumaAcBits, LumaAcValues);
            if (color)
            {
                WriteHuffmanTable(output, 0x01, ChromaDcBits, DcValues);
                WriteHuffmanTable(output, 0x11, ChromaAcBits, ChromaAcValues);
            }
            WriteScanHeader(output, color);

            BitWriter bits = new BitWriter(output);
            double[] block = new double[64];
            int[] quantized = new int[64];
            if (!color)
            {
                int pred = 0;
                for (int by = 0; by < height; by += 8)
                {
                    for (int bx = 0; bx < width; bx += 8)
                    {
                        for (int y = 0; y < 8; y++)
                        {
                            int sy = Math.Min(by + y, height - 1);
                            for (int x = 0; x < 8; x++)
                            {
                                int sx = Math.Min(bx + x, width - 1);
                                block[y * 8 + x] = pixels[sy * stride + sx] - 128;
                            }
                        }
                        EncodeBlock(bits, block, quantized, lumaQ, LumaDc, LumaAc, ref pred);
                    }
                }
            }
            else
            {
                int mcuW = (width + 15) / 16, mcuH = (height + 15) / 16;
                int pw = mcuW * 16, ph = mcuH * 16;
                // One MCU row at a time: full resolution planes of a 16 row band (edge samples replicated).
                double[] yPlane = new double[pw * 16], cbPlane = new double[pw * 16], crPlane = new double[pw * 16];
                int predY = 0, predCb = 0, predCr = 0;
                for (int my = 0; my < mcuH; my++)
                {
                    for (int y = 0; y < 16; y++)
                    {
                        int sy = Math.Min(my * 16 + y, height - 1);
                        for (int x = 0; x < pw; x++)
                        {
                            int s = sy * stride + Math.Min(x, width - 1) * bytesPerPixel;
                            double r, g, b;
                            if (bgr)
                            {
                                b = pixels[s];
                                g = pixels[s + 1];
                                r = pixels[s + 2];
                            }
                            else
                            {
                                r = pixels[s];
                                g = pixels[s + 1];
                                b = pixels[s + 2];
                            }
                            int i = y * pw + x;
                            yPlane[i] = 0.299 * r + 0.587 * g + 0.114 * b - 128;
                            cbPlane[i] = -0.168736 * r - 0.331264 * g + 0.5 * b;
                            crPlane[i] = 0.5 * r - 0.418688 * g - 0.081312 * b;
                        }
                    }
                    for (int mx = 0; mx < mcuW; mx++)
                    {
                        for (int q = 0; q < 4; q++)
                        {
                            int ox = mx * 16 + (q & 1) * 8, oy = (q >> 1) * 8;
                            for (int y = 0; y < 8; y++)
                            {
                                for (int x = 0; x < 8; x++) block[y * 8 + x] = yPlane[(oy + y) * pw + ox + x];
                            }
                            EncodeBlock(bits, block, quantized, lumaQ, LumaDc, LumaAc, ref predY);
                        }
                        for (int c = 0; c < 2; c++)
                        {
                            double[] plane = c == 0 ? cbPlane : crPlane;
                            for (int y = 0; y < 8; y++)
                            {
                                for (int x = 0; x < 8; x++)
                                {
                                    int i = (y * 2) * pw + mx * 16 + x * 2;
                                    block[y * 8 + x] = (plane[i] + plane[i + 1] + plane[i + pw] + plane[i + pw + 1]) * 0.25;
                                }
                            }
                            if (c == 0) EncodeBlock(bits, block, quantized, chromaQ, ChromaDc, ChromaAc, ref predCb);
                            else EncodeBlock(bits, block, quantized, chromaQ, ChromaDc, ChromaAc, ref predCr);
                        }
                    }
                }
            }
            bits.Flush();
            WriteMarker(output, 0xD9);
            return output.ToArray();
        }

        [ThreadStatic]
        private static double[] _tmp;

        private static double[,] CreateBasis()
        {
            double[,] m = new double[8, 8];
            for (int u = 0; u < 8; u++)
            {
                double c = u == 0 ? Math.Sqrt(0.125) : 0.5;
                for (int x = 0; x < 8; x++) m[u, x] = c * Math.Cos((2 * x + 1) * u * Math.PI / 16.0);
            }
            return m;
        }

        private static int[] ScaleTable(byte[] baseTable, int quality)
        {
            int scale = quality < 50 ? 5000 / quality : 200 - quality * 2;
            int[] result = new int[64];
            for (int i = 0; i < 64; i++)
            {
                int v = (baseTable[i] * scale + 50) / 100;
                result[i] = Math.Max(1, Math.Min(255, v));
            }
            return result;
        }

        private static void EncodeBlock(BitWriter bits, double[] block, int[] quantized, int[] quant, HuffmanCodes dc, HuffmanCodes ac,
            ref int pred)
        {
            // Separable forward DCT: rows, then columns.
            double[] tmp = _tmp ?? (_tmp = new double[64]);
            for (int y = 0; y < 8; y++)
            {
                for (int u = 0; u < 8; u++)
                {
                    double sum = 0;
                    for (int x = 0; x < 8; x++) sum += block[y * 8 + x] * Basis[u, x];
                    tmp[y * 8 + u] = sum;
                }
            }
            for (int u = 0; u < 8; u++)
            {
                for (int v = 0; v < 8; v++)
                {
                    double sum = 0;
                    for (int y = 0; y < 8; y++) sum += tmp[y * 8 + u] * Basis[v, y];
                    int index = v * 8 + u;
                    double q = sum / quant[index];
                    quantized[index] = (int)(q < 0 ? Math.Ceiling(q - 0.5) : Math.Floor(q + 0.5));
                }
            }

            int diff = quantized[0] - pred;
            pred = quantized[0];
            int size = BitLength(diff);
            bits.Write(dc.Code[size], dc.Size[size]);
            if (size > 0) bits.Write(diff < 0 ? diff - 1 : diff, size);

            int run = 0;
            for (int k = 1; k < 64; k++)
            {
                int value = quantized[ZigZag[k]];
                if (value == 0)
                {
                    run++;
                    continue;
                }
                while (run > 15)
                {
                    bits.Write(ac.Code[0xF0], ac.Size[0xF0]);
                    run -= 16;
                }
                int s = BitLength(value);
                int symbol = (run << 4) | s;
                bits.Write(ac.Code[symbol], ac.Size[symbol]);
                bits.Write(value < 0 ? value - 1 : value, s);
                run = 0;
            }
            if (run > 0) bits.Write(ac.Code[0x00], ac.Size[0x00]);
        }

        private static int BitLength(int value)
        {
            int v = Math.Abs(value);
            int n = 0;
            while (v != 0)
            {
                n++;
                v >>= 1;
            }
            return n;
        }

        private static void WriteMarker(Stream s, int marker)
        {
            s.WriteByte(0xFF);
            s.WriteByte((byte)marker);
        }

        private static void WriteWord(Stream s, int value)
        {
            s.WriteByte((byte)(value >> 8));
            s.WriteByte((byte)value);
        }

        private static void WriteJfif(Stream s)
        {
            WriteMarker(s, 0xE0);
            WriteWord(s, 16);
            s.Write(new byte[] { 0x4A, 0x46, 0x49, 0x46, 0 }, 0, 5);
            s.Write(new byte[] { 1, 1, 0 }, 0, 3);
            WriteWord(s, 1);
            WriteWord(s, 1);
            s.WriteByte(0);
            s.WriteByte(0);
        }

        private static void WriteQuantTable(Stream s, int id, int[] table)
        {
            WriteMarker(s, 0xDB);
            WriteWord(s, 67);
            s.WriteByte((byte)id);
            for (int i = 0; i < 64; i++) s.WriteByte((byte)table[ZigZag[i]]);
        }

        private static void WriteFrameHeader(Stream s, int width, int height, bool color)
        {
            WriteMarker(s, 0xC0);
            WriteWord(s, color ? 17 : 11);
            s.WriteByte(8);
            WriteWord(s, height);
            WriteWord(s, width);
            s.WriteByte((byte)(color ? 3 : 1));
            s.WriteByte(1);
            s.WriteByte((byte)(color ? 0x22 : 0x11));
            s.WriteByte(0);
            if (color)
            {
                s.WriteByte(2);
                s.WriteByte(0x11);
                s.WriteByte(1);
                s.WriteByte(3);
                s.WriteByte(0x11);
                s.WriteByte(1);
            }
        }

        private static void WriteHuffmanTable(Stream s, int tableClassAndId, byte[] bits, byte[] values)
        {
            WriteMarker(s, 0xC4);
            WriteWord(s, 3 + 16 + values.Length);
            s.WriteByte((byte)tableClassAndId);
            s.Write(bits, 0, 16);
            s.Write(values, 0, values.Length);
        }

        private static void WriteScanHeader(Stream s, bool color)
        {
            WriteMarker(s, 0xDA);
            WriteWord(s, color ? 12 : 8);
            s.WriteByte((byte)(color ? 3 : 1));
            s.WriteByte(1);
            s.WriteByte(0x00);
            if (color)
            {
                s.WriteByte(2);
                s.WriteByte(0x11);
                s.WriteByte(3);
                s.WriteByte(0x11);
            }
            s.WriteByte(0);
            s.WriteByte(63);
            s.WriteByte(0);
        }
    }
}
