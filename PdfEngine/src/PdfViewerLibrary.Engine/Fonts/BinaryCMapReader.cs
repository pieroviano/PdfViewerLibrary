// Ported from pdf.js src/core/binary_cmap.js (project pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>Reader of the compressed .bcmap CMap format.</summary>
    public sealed class BinaryCMapReader
    {
        private const int MaxNumSize = 16;
        private const int MaxEncodedNumSize = 19; // ceil(MaxNumSize * 7 / 8)

        private static uint HexToInt(byte[] a, int size)
        {
            uint n = 0;
            for (int i = 0; i <= size; i++)
            {
                n = (n << 8) | a[i];
            }
            return n;
        }

        private static string HexToStr(byte[] a, int size)
        {
            if (size == 1) return new string(new[] { (char)a[0], (char)a[1] });
            if (size == 3) return new string(new[] { (char)a[0], (char)a[1], (char)a[2], (char)a[3] });
            var chars = new char[size + 1];
            for (int i = 0; i <= size; i++) chars[i] = (char)a[i];
            return new string(chars);
        }

        private static void AddHex(byte[] a, byte[] b, int size)
        {
            int c = 0;
            for (int i = size; i >= 0; i--)
            {
                c += a[i] + b[i];
                a[i] = (byte)(c & 255);
                c >>= 8;
            }
        }

        private static void IncHex(byte[] a, int size)
        {
            int c = 1;
            for (int i = size; i >= 0 && c > 0; i--)
            {
                c += a[i];
                a[i] = (byte)(c & 255);
                c >>= 8;
            }
        }

        private sealed class BinaryCMapStream : Core.Stream
        {
            private readonly byte[] _tmpBuf = new byte[MaxEncodedNumSize];

            public BinaryCMapStream(byte[] data) : base(data, 0, data.Length, null) { }

            public int ReadNumber()
            {
                int n = 0;
                bool last;
                do
                {
                    int b = GetByte();
                    if (b < 0) throw new FormatError("unexpected EOF in bcmap");
                    last = (b & 0x80) == 0;
                    n = unchecked((n << 7) | (b & 0x7f));
                } while (!last);
                return n;
            }

            public int ReadSigned()
            {
                int n = ReadNumber();
                return (n & 1) != 0 ? ~(int)((uint)n >> 1) : (int)((uint)n >> 1);
            }

            public void ReadHex(byte[] num, int size)
            {
                byte[] bytes = GetBytes(size + 1);
                Array.Copy(bytes, num, bytes.Length);
            }

            public void ReadHexNumber(byte[] num, int size)
            {
                bool last;
                byte[] stack = _tmpBuf;
                int sp = 0;
                do
                {
                    int b = GetByte();
                    if (b < 0) throw new FormatError("unexpected EOF in bcmap");
                    last = (b & 0x80) == 0;
                    if (sp >= stack.Length) throw new IndexOutOfRangeException("bcmap number too long");
                    stack[sp++] = (byte)(b & 0x7f);
                } while (!last);
                int i = size, buffer = 0, bufferSize = 0;
                while (i >= 0)
                {
                    while (bufferSize < 8)
                    {
                        // JS reads undefined (-> 0) once the stack is exhausted.
                        int v = sp > 0 ? stack[--sp] : 0;
                        buffer |= v << bufferSize;
                        bufferSize += 7;
                    }
                    num[i] = (byte)(buffer & 255);
                    i--;
                    buffer >>= 8;
                    bufferSize -= 8;
                }
            }

            public void ReadHexSigned(byte[] num, int size)
            {
                ReadHexNumber(num, size);
                int sign = (num[size] & 1) != 0 ? 255 : 0;
                int c = 0;
                for (int i = 0; i <= size; i++)
                {
                    c = ((c & 1) << 8) | num[i];
                    num[i] = (byte)((c >> 1) ^ sign);
                }
            }

            public string ReadString(bool skip = false)
            {
                int ii = ReadNumber();
                if (skip)
                {
                    for (int i = 0; i < ii; i++) ReadNumber();
                    return null;
                }
                var sb = new StringBuilder();
                for (int i = 0; i < ii; i++) sb.Append((char)(ushort)ReadNumber());
                return sb.ToString();
            }
        }

        /// <summary>Reads <paramref name="data"/> into <paramref name="cMap"/>; <paramref name="extend"/> is called with the usecmap name, if any.</summary>
        public CMap Process(byte[] data, CMap cMap, Func<string, CMap> extend)
        {
            var stream = new BinaryCMapStream(data);
            int header = stream.GetByte();
            cMap.Vertical = (header & 1) != 0;

            string useCMap = null;
            var start = new byte[MaxNumSize];
            var end = new byte[MaxNumSize];
            var ch = new byte[MaxNumSize];
            var charCode = new byte[MaxNumSize];
            var tmp = new byte[MaxNumSize];
            int code;

            int b;
            while ((b = stream.GetByte()) >= 0)
            {
                int type = b >> 5;
                if (type == 7)
                {
                    // metadata, e.g. comment or usecmap
                    switch (b & 0x1f)
                    {
                        case 0:
                            stream.ReadString(true); // skipping comment
                            break;
                        case 1:
                            useCMap = stream.ReadString();
                            break;
                    }
                    continue;
                }
                bool sequence = (b & 0x10) != 0;
                int dataSize = b & 15;

                if (dataSize + 1 > MaxNumSize)
                {
                    throw new PdfException("BinaryCMapReader.process: Invalid dataSize.");
                }

                const int ucs2DataSize = 1;
                int subitemsCount = stream.ReadNumber();
                switch (type)
                {
                    case 0: // codespacerange
                        stream.ReadHex(start, dataSize);
                        stream.ReadHexNumber(end, dataSize);
                        AddHex(end, start, dataSize);
                        cMap.AddCodespaceRange(dataSize + 1, HexToInt(start, dataSize), HexToInt(end, dataSize));
                        for (int i = 1; i < subitemsCount; i++)
                        {
                            IncHex(end, dataSize);
                            stream.ReadHexNumber(start, dataSize);
                            AddHex(start, end, dataSize);
                            stream.ReadHexNumber(end, dataSize);
                            AddHex(end, start, dataSize);
                            cMap.AddCodespaceRange(dataSize + 1, HexToInt(start, dataSize), HexToInt(end, dataSize));
                        }
                        break;
                    case 1: // notdefrange
                        stream.ReadHex(start, dataSize);
                        stream.ReadHexNumber(end, dataSize);
                        AddHex(end, start, dataSize);
                        stream.ReadNumber(); // code
                        // undefined range, skipping
                        for (int i = 1; i < subitemsCount; i++)
                        {
                            IncHex(end, dataSize);
                            stream.ReadHexNumber(start, dataSize);
                            AddHex(start, end, dataSize);
                            stream.ReadHexNumber(end, dataSize);
                            AddHex(end, start, dataSize);
                            stream.ReadNumber(); // code
                        }
                        break;
                    case 2: // cidchar
                        stream.ReadHex(ch, dataSize);
                        code = stream.ReadNumber();
                        cMap.MapOne(HexToInt(ch, dataSize), code);
                        for (int i = 1; i < subitemsCount; i++)
                        {
                            IncHex(ch, dataSize);
                            if (!sequence)
                            {
                                stream.ReadHexNumber(tmp, dataSize);
                                AddHex(ch, tmp, dataSize);
                            }
                            code = stream.ReadSigned() + (code + 1);
                            cMap.MapOne(HexToInt(ch, dataSize), code);
                        }
                        break;
                    case 3: // cidrange
                        stream.ReadHex(start, dataSize);
                        stream.ReadHexNumber(end, dataSize);
                        AddHex(end, start, dataSize);
                        code = stream.ReadNumber();
                        cMap.MapCidRange(HexToInt(start, dataSize), HexToInt(end, dataSize), code);
                        for (int i = 1; i < subitemsCount; i++)
                        {
                            IncHex(end, dataSize);
                            if (!sequence)
                            {
                                stream.ReadHexNumber(start, dataSize);
                                AddHex(start, end, dataSize);
                            }
                            else
                            {
                                Array.Copy(end, start, MaxNumSize);
                            }
                            stream.ReadHexNumber(end, dataSize);
                            AddHex(end, start, dataSize);
                            code = stream.ReadNumber();
                            cMap.MapCidRange(HexToInt(start, dataSize), HexToInt(end, dataSize), code);
                        }
                        break;
                    case 4: // bfchar
                        stream.ReadHex(ch, ucs2DataSize);
                        stream.ReadHex(charCode, dataSize);
                        cMap.MapOne(HexToInt(ch, ucs2DataSize), HexToStr(charCode, dataSize));
                        for (int i = 1; i < subitemsCount; i++)
                        {
                            IncHex(ch, ucs2DataSize);
                            if (!sequence)
                            {
                                stream.ReadHexNumber(tmp, ucs2DataSize);
                                AddHex(ch, tmp, ucs2DataSize);
                            }
                            IncHex(charCode, dataSize);
                            stream.ReadHexSigned(tmp, dataSize);
                            AddHex(charCode, tmp, dataSize);
                            cMap.MapOne(HexToInt(ch, ucs2DataSize), HexToStr(charCode, dataSize));
                        }
                        break;
                    case 5: // bfrange
                        stream.ReadHex(start, ucs2DataSize);
                        stream.ReadHexNumber(end, ucs2DataSize);
                        AddHex(end, start, ucs2DataSize);
                        stream.ReadHex(charCode, dataSize);
                        cMap.MapBfRange(HexToInt(start, ucs2DataSize), HexToInt(end, ucs2DataSize), HexToStr(charCode, dataSize));
                        for (int i = 1; i < subitemsCount; i++)
                        {
                            IncHex(end, ucs2DataSize);
                            if (!sequence)
                            {
                                stream.ReadHexNumber(start, ucs2DataSize);
                                AddHex(start, end, ucs2DataSize);
                            }
                            else
                            {
                                Array.Copy(end, start, MaxNumSize);
                            }
                            stream.ReadHexNumber(end, ucs2DataSize);
                            AddHex(end, start, ucs2DataSize);
                            stream.ReadHex(charCode, dataSize);
                            cMap.MapBfRange(HexToInt(start, ucs2DataSize), HexToInt(end, ucs2DataSize), HexToStr(charCode, dataSize));
                        }
                        break;
                    default:
                        throw new PdfException("BinaryCMapReader.process - unknown type: " + type);
                }
            }

            return useCMap != null && useCMap.Length > 0 ? extend(useCMap) : cMap;
        }
    }
}
