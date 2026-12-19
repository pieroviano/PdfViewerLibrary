// Zlib (RFC 1950) container over System.IO.Compression.DeflateStream, standing in for the browser CompressionStream
// ("deflate") that pdf.js src/core/writer.js uses (commit 79cabe36, Apache-2.0).
using System.IO;
using System.IO.Compression;

namespace PdfViewerLibrary.Engine.Writing
{
    internal static class ZlibCompressor
    {
        public static byte[] Compress(byte[] data)
        {
            using (var ms = new MemoryStream(data.Length / 2 + 16))
            {
                ms.WriteByte(0x78);
                ms.WriteByte(0x9c);
                using (var deflate = new DeflateStream(ms, CompressionMode.Compress, true))
                {
                    deflate.Write(data, 0, data.Length);
                }
                uint adler = Adler32(data);
                ms.WriteByte((byte)(adler >> 24));
                ms.WriteByte((byte)(adler >> 16));
                ms.WriteByte((byte)(adler >> 8));
                ms.WriteByte((byte)adler);
                return ms.ToArray();
            }
        }

        internal static uint Adler32(byte[] data)
        {
            const uint Mod = 65521;
            uint a = 1, b = 0;
            int i = 0;
            while (i < data.Length)
            {
                int n = System.Math.Min(5552, data.Length - i);
                for (int end = i + n; i < end; i++)
                {
                    a += data[i];
                    b += a;
                }
                a %= Mod;
                b %= Mod;
            }
            return (b << 16) | a;
        }
    }
}
