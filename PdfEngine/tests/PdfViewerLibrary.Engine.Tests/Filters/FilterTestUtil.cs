using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Tests.Filters
{
    internal static class FilterTestUtil
    {
        public static byte[] Bytes(string latin1)
        {
            return CoreUtils.StringToBytes(latin1);
        }

        public static string Str(byte[] bytes)
        {
            return CoreUtils.BytesToString(bytes);
        }

        /// <summary>Raw deflate data.</summary>
        public static byte[] Deflate(byte[] data, CompressionLevel level = CompressionLevel.Optimal)
        {
            var ms = new MemoryStream();
            using (var ds = new DeflateStream(ms, level, true))
            {
                ds.Write(data, 0, data.Length);
            }
            return ms.ToArray();
        }

        /// <summary>zlib stream: 2-byte header (78 9C) around raw deflate data; the Adler-32 trailer is omitted.</summary>
        public static byte[] Zlib(byte[] data, CompressionLevel level = CompressionLevel.Optimal)
        {
            return WithZlibHeader(Deflate(data, level));
        }

        public static byte[] WithZlibHeader(byte[] deflated)
        {
            var result = new byte[deflated.Length + 2];
            result[0] = 0x78;
            result[1] = 0x9c;
            Array.Copy(deflated, 0, result, 2, deflated.Length);
            return result;
        }

        public static byte[] Inflate(byte[] deflated)
        {
            var output = new MemoryStream();
            using (var ds = new DeflateStream(new MemoryStream(deflated), CompressionMode.Decompress))
            {
                ds.CopyTo(output);
            }
            return output.ToArray();
        }

        /// <summary>Deterministic pseudo-random bytes.</summary>
        public static byte[] Random(int length, int seed, int range = 256)
        {
            var rnd = new Random(seed);
            var data = new byte[length];
            for (int i = 0; i < length; i++) data[i] = (byte)rnd.Next(range);
            return data;
        }

        /// <summary>Compressible text-like data (several repeated phrases with variation).</summary>
        public static byte[] Text(int length, int seed = 1)
        {
            var rnd = new Random(seed);
            string[] words = { "BT ", "/F1 ", "12 ", "Tf ", "(hello) ", "Tj ", "ET\n", "0 0 1 rg ", "q ", "Q\n", "re f\n" };
            var sb = new System.Text.StringBuilder();
            while (sb.Length < length)
            {
                sb.Append(words[rnd.Next(words.Length)]);
                if (rnd.Next(7) == 0) sb.Append(rnd.Next(100000));
            }
            return Bytes(sb.ToString(0, length));
        }

        public static byte[] ReadAll(BaseStream stream)
        {
            return stream.GetBytes();
        }

        /// <summary>Parses "&lt;&lt; dict &gt;&gt; stream" with binary data through <see cref="Parser"/>.</summary>
        public static BaseStream ParseStream(string dictBody, byte[] data, bool withLength = true)
        {
            string text = "<< " + (withLength ? "/Length " + data.Length + " " : string.Empty) + dictBody +
                " >>\nstream\n" + Str(data) + "\nendstream";
            return (BaseStream)new Parser(new Lexer(new StringStream(text)), null, true).GetObj();
        }

        public static Dict MakeDict(params object[] keyValues)
        {
            var d = new Dict();
            for (int i = 0; i < keyValues.Length; i += 2) d.Set((string)keyValues[i], keyValues[i + 1]);
            return d;
        }

        public static string PdfJsDir()
        {
            string dir = Environment.GetEnvironmentVariable("PDFENGINE_PDFJS_DIR");
            if (string.IsNullOrEmpty(dir)) dir = @"C:\CommonLibrary\_PortSources\pdf.js";
            if (!Directory.Exists(Path.Combine(dir, "test", "pdfs")))
            {
                throw new DirectoryNotFoundException("The pdf.js corpus was not found at \"" + dir +
                    "\". Set PDFENGINE_PDFJS_DIR to a pdf.js checkout containing test/pdfs.");
            }
            return dir;
        }

        public static byte[] ReadCorpusFile(string name)
        {
            string path = Path.Combine(PdfJsDir(), "test", "pdfs", name);
            if (!File.Exists(path)) throw new FileNotFoundException("Corpus file missing: " + path);
            return File.ReadAllBytes(path);
        }
    }

    /// <summary>LSB-first bit writer used to hand-assemble deflate blocks.</summary>
    internal sealed class BitWriter
    {
        private readonly List<byte> _bytes = new List<byte>();
        private int _acc;
        private int _n;

        public void Bits(int value, int count)
        {
            for (int i = 0; i < count; i++) Bit((value >> i) & 1);
        }

        /// <summary>Huffman codes are packed most significant bit first.</summary>
        public void Code(int code, int length)
        {
            for (int i = length - 1; i >= 0; i--) Bit((code >> i) & 1);
        }

        private void Bit(int b)
        {
            _acc |= b << _n;
            if (++_n == 8)
            {
                _bytes.Add((byte)_acc);
                _acc = 0;
                _n = 0;
            }
        }

        public void FixedLiteral(int v)
        {
            if (v < 144) Code(0x30 + v, 8);
            else if (v < 256) Code(0x190 + v - 144, 9);
            else if (v < 280) Code(v - 256, 7);
            else Code(0xc0 + v - 280, 8);
        }

        public byte[] ToArray()
        {
            var result = new List<byte>(_bytes);
            if (_n > 0) result.Add((byte)_acc);
            return result.ToArray();
        }
    }
}
