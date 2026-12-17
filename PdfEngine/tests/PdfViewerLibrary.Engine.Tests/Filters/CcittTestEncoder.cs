// Test-side CCITT encoder (T.4 1D/2D and T.6), built from the decoder's code tables, so tests can synthesize
// encoded rows whose decoded bits are known.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Filters;

namespace PdfViewerLibrary.Engine.Tests.Filters
{
    internal sealed class BitWriter
    {
        private readonly List<byte> _bytes = new List<byte>();
        private int _cur;
        private int _n;

        public int BitCount { get { return _bytes.Count * 8 + _n; } }

        public void Write(string bits)
        {
            foreach (char ch in bits)
            {
                _cur = (_cur << 1) | (ch == '1' ? 1 : 0);
                if (++_n == 8)
                {
                    _bytes.Add((byte)_cur);
                    _cur = 0;
                    _n = 0;
                }
            }
        }

        public void AlignByte()
        {
            while (_n != 0) Write("0");
        }

        public byte[] ToArray()
        {
            var copy = new List<byte>(_bytes);
            if (_n != 0) copy.Add((byte)(_cur << (8 - _n)));
            return copy.ToArray();
        }
    }

    internal static class CcittTestEncoder
    {
        public const string Eol = "000000000001";

        private static readonly Dictionary<int, string> White = Derive(12, true);
        private static readonly Dictionary<int, string> Black = Derive(13, false);

        // Recovers every code word from the decoder's lookup tables the same way the decoder indexes them.
        private static Dictionary<int, string> Derive(int width, bool white)
        {
            var map = new Dictionary<int, string>();
            for (int code = 0; code < (1 << width); code++)
            {
                int[] table;
                int index;
                if (white)
                {
                    table = (code >> 5) == 0 ? CcittTables.White1 : CcittTables.White2;
                    index = (code >> 5) == 0 ? code : code >> 3;
                }
                else if ((code >> 7) == 0) { table = CcittTables.Black1; index = code; }
                else if ((code >> 9) == 0) { table = CcittTables.Black2; index = (code >> 1) - 64; }
                else { table = CcittTables.Black3; index = code >> 7; }
                int len = table[index * 2];
                int value = table[index * 2 + 1];
                if (len <= 0 || value < 0) continue;
                if (map.ContainsKey(value)) continue;
                map[value] = Convert.ToString(code >> (width - len), 2).PadLeft(len, '0');
            }
            return map;
        }

        public static string RunCode(int length, bool black)
        {
            var map = black ? Black : White;
            var sb = new System.Text.StringBuilder();
            while (length >= 2560)
            {
                sb.Append(map[2560]);
                length -= 2560;
            }
            if (length >= 64)
            {
                int makeup = length / 64 * 64;
                sb.Append(map[makeup]);
                length -= makeup;
            }
            sb.Append(map[length]);
            return sb.ToString();
        }

        /// <summary>One 1D row (no EOL): alternating white/black runs, starting with white.</summary>
        public static string Row1D(bool[] row)
        {
            var sb = new System.Text.StringBuilder();
            int pos = 0;
            bool black = false;
            while (pos < row.Length)
            {
                int end = pos;
                while (end < row.Length && row[end] == black) end++;
                sb.Append(RunCode(end - pos, black));
                pos = end;
                black = !black;
            }
            return sb.ToString();
        }

        private static bool Pix(bool[] row, int i) { return i >= 0 && i < row.Length && row[i]; }

        /// <summary>One 2D row against <paramref name="reference"/> (T.6 coding scheme, no EOL).</summary>
        public static string Row2D(bool[] row, bool[] reference)
        {
            int cols = row.Length;
            var sb = new System.Text.StringBuilder();
            int a0 = -1;
            bool color = false;
            while (a0 < cols)
            {
                int a1 = cols;
                for (int i = a0 + 1; i < cols; i++) { if (row[i] != color) { a1 = i; break; } }

                int b1 = cols;
                for (int i = a0 + 1; i < cols; i++)
                {
                    if (reference[i] != color && Pix(reference, i - 1) == color) { b1 = i; break; }
                }
                int b2 = cols;
                for (int i = b1 + 1; i < cols; i++) { if (reference[i] != reference[i - 1]) { b2 = i; break; } }

                if (b2 < a1)
                {
                    sb.Append("0001");
                    a0 = b2;
                }
                else if (Math.Abs(a1 - b1) <= 3)
                {
                    switch (a1 - b1)
                    {
                        case 0: sb.Append("1"); break;
                        case 1: sb.Append("011"); break;
                        case 2: sb.Append("000011"); break;
                        case 3: sb.Append("0000011"); break;
                        case -1: sb.Append("010"); break;
                        case -2: sb.Append("000010"); break;
                        default: sb.Append("0000010"); break;
                    }
                    a0 = a1;
                    color = !color;
                }
                else
                {
                    int a2 = cols;
                    for (int i = a1 + 1; i < cols; i++) { if (row[i] == color) { a2 = i; break; } }
                    sb.Append("001");
                    sb.Append(RunCode(a1 - Math.Max(a0, 0), color));
                    sb.Append(RunCode(a2 - a1, !color));
                    a0 = a2;
                }
            }
            return sb.ToString();
        }

        /// <summary>Packed 1-bit image as the decoder emits it with BlackIs1 = false (white = 1, padding = 0).</summary>
        public static byte[] Pack(bool[][] rows, int cols, bool blackIs1 = false)
        {
            int bpr = (cols + 7) / 8;
            var data = new byte[rows.Length * bpr];
            for (int r = 0; r < rows.Length; r++)
            {
                for (int x = 0; x < cols; x++)
                {
                    if (!rows[r][x]) data[r * bpr + (x >> 3)] |= (byte)(0x80 >> (x & 7));
                }
            }
            if (blackIs1)
            {
                for (int i = 0; i < data.Length; i++) data[i] ^= 0xff;
            }
            return data;
        }

        public static bool[] AllWhite(int cols) { return new bool[cols]; }
    }
}
