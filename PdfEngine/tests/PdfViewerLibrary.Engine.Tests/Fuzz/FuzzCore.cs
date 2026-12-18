// Deterministic fuzzing harness (phase 7 hardening): random source, failure classification and the mutators.
// Shared by the xUnit regression tests and by the tools/Fuzz console tool (the file is linked into it).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Tests.Fuzz
{
    /// <summary>xorshift64* generator: the same sequence on every runtime, unlike System.Random.</summary>
    internal sealed class FuzzRng
    {
        private ulong _s;

        public FuzzRng(ulong a, ulong b = 0)
        {
            _s = Mix(a * 0x9E3779B97F4A7C15UL + b + 0x1234567UL);
            if (_s == 0) _s = 0x2545F4914F6CDD1DUL;
        }

        public static ulong Mix(ulong z)
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public ulong NextU64()
        {
            ulong x = _s;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            _s = x;
            return x * 0x2545F4914F6CDD1DUL;
        }

        /// <summary>A value in [0, n); n &lt;= 0 gives 0.</summary>
        public int Next(int n)
        {
            return n <= 1 ? 0 : (int)(NextU64() % (ulong)n);
        }

        public bool Chance(int percent)
        {
            return Next(100) < percent;
        }

        public T Pick<T>(IList<T> list)
        {
            return list[Next(list.Count)];
        }
    }

    /// <summary>One exception raised while driving a document.</summary>
    internal sealed class FuzzFailure
    {
        public string Step;
        public Exception Exception;

        /// <summary>Exception type plus the engine method that threw it; stable enough to group failures.</summary>
        public string Signature
        {
            get { return FuzzClassifier.Signature(Exception); }
        }

        public override string ToString()
        {
            return Step + ": " + Exception.GetType().Name + ": " + Exception.Message + " @ " + Signature;
        }
    }

    internal static class FuzzClassifier
    {
        /// <summary>
        /// The engine reports malformed input with <see cref="PdfException"/> (FormatError, XRef*, Jpeg/Jpx/Jbig2 errors,
        /// password errors, ...); callers are expected to catch that type. Anything else is a bug.
        /// </summary>
        public static bool IsAcceptable(Exception ex)
        {
            // FormatException is the documented error of the CCITT parameters and of the URI helpers.
            return ex is PdfException || ex is FormatException;
        }

        // Names a method, mapping compiler generated closures back to the method that contains them.
        private static string Readable(System.Reflection.MethodBase m)
        {
            Type type = m.DeclaringType;
            string name = m.Name;
            if (name.StartsWith("<", StringComparison.Ordinal))
            {
                int end = name.IndexOf('>');
                if (end > 1) name = name.Substring(1, end - 1);
            }
            while (type.DeclaringType != null && type.Name.StartsWith("<", StringComparison.Ordinal)) type = type.DeclaringType;
            return type.Name + "." + name;
        }

        public static string Signature(Exception ex)
        {
            Exception e = ex is FormFuzzContractException && ex.InnerException != null ? ex.InnerException : ex;
            string where = "?";
            try
            {
                var trace = new StackTrace(e, false);
                for (int i = 0; i < trace.FrameCount; i++)
                {
                    var m = trace.GetFrame(i).GetMethod();
                    if (m == null || m.DeclaringType == null) continue;
                    string ns = m.DeclaringType.FullName ?? "";
                    if (ns.StartsWith("PdfViewerLibrary.Engine", StringComparison.Ordinal) && !ns.Contains(".Tests."))
                    {
                        where = Readable(m);
                        break;
                    }
                }
                if (where == "?" && trace.FrameCount > 0)
                {
                    var m0 = trace.GetFrame(0).GetMethod();
                    if (m0 != null && m0.DeclaringType != null) where = Readable(m0);
                }
            }
            catch (Exception)
            {
            }
            return e.GetType().Name + "@" + where;
        }
    }

    internal static class FuzzMutator
    {
        private static readonly string[] Extremes =
        {
            "0", "-1", "1", "2", "3", "7", "8", "16", "255", "256", "32767", "32768", "65535", "65536", "16777216",
            "1073741823", "1073741824", "2147483647", "2147483648", "-2147483648", "-2147483649", "4294967295", "4294967296",
            "99999999999", "9999999999999999999", "0.0000001", "-0.5", "1000000", "-1000000", "123456789012345678901234567890",
            "0.1", "1e10", "-65536", "100000", "999999999",
        };

        private static readonly string[] Names =
        {
            "FlateDecode", "LZWDecode", "ASCII85Decode", "ASCIIHexDecode", "RunLengthDecode", "CCITTFaxDecode", "DCTDecode",
            "JPXDecode", "JBIG2Decode", "Crypt", "DeviceRGB", "DeviceGray", "DeviceCMYK", "Indexed", "ICCBased", "Separation",
            "DeviceN", "Pattern", "CalRGB", "Lab", "Type0", "Type1", "TrueType", "Type3", "CIDFontType0", "CIDFontType2",
            "Identity-H", "Identity", "Image", "Form", "Page", "Pages", "Font", "XObject", "Catalog", "Type", "Subtype", "Length",
            "Filter", "Width", "Height", "W", "DW", "Widths", "Encoding", "Differences", "Parent", "Kids", "Count", "Root",
            "Prev", "Size", "Index", "XRef", "ObjStm", "First", "N", "Resources", "Contents", "MediaBox", "FontDescriptor",
            "FontFile", "FontFile2", "FontFile3", "ToUnicode", "CIDToGIDMap", "DecodeParms", "Predictor", "Columns", "Colors",
            "BitsPerComponent", "ColorSpace", "Decode", "Mask", "SMask", "Function", "Functions", "Domain", "Range", "Shading",
            "ShadingType", "FunctionType", "Bounds", "Encode", "BitsPerSample", "Size",
        };

        public static byte[] Mutate(byte[] data, FuzzRng rng, out string description)
        {
            var desc = new StringBuilder();
            byte[] cur = data;
            int ops = 1 + rng.Next(4);
            if (rng.Chance(20)) ops += rng.Next(6);
            for (int i = 0; i < ops; i++)
            {
                int op = rng.Next(100);
                string name;
                byte[] next;
                if (op < 14) next = BitFlip(cur, rng, out name);
                else if (op < 22) next = ByteSet(cur, rng, out name);
                else if (op < 29) next = Insert(cur, rng, out name);
                else if (op < 37) next = Delete(cur, rng, out name);
                else if (op < 43) next = Truncate(cur, rng, out name);
                else if (op < 50) next = Duplicate(cur, rng, out name);
                else if (op < 53) next = SwapChunks(cur, rng, out name);
                else if (op < 78) next = ReplaceNumber(cur, rng, out name);
                else if (op < 88) next = DeleteKey(cur, rng, out name);
                else if (op < 95) next = ReplaceName(cur, rng, out name);
                else next = Nest(cur, rng, out name);
                if (desc.Length > 0) desc.Append(',');
                desc.Append(name);
                cur = next ?? cur;
            }
            description = desc.ToString();
            return cur;
        }

        private static byte[] BitFlip(byte[] d, FuzzRng rng, out string name)
        {
            name = "flip";
            if (d.Length == 0) return d;
            var c = (byte[])d.Clone();
            int n = 1 + rng.Next(rng.Chance(10) ? 64 : 4);
            // Often concentrate on a small window, which reaches more structure than uniform noise.
            int center = rng.Next(c.Length);
            int win = rng.Chance(50) ? 256 : c.Length;
            for (int i = 0; i < n; i++)
            {
                int p = win >= c.Length ? rng.Next(c.Length) : Math.Min(c.Length - 1, Math.Max(0, center - win / 2 + rng.Next(win)));
                c[p] ^= (byte)(1 << rng.Next(8));
            }
            return c;
        }

        private static byte[] ByteSet(byte[] d, FuzzRng rng, out string name)
        {
            name = "byte";
            if (d.Length == 0) return d;
            var c = (byte[])d.Clone();
            int n = 1 + rng.Next(8);
            byte[] interesting = { 0, 1, 0x7f, 0x80, 0xff, 0xfe, 0x20, 0x0a, (byte)'(', (byte)')', (byte)'<', (byte)'>', (byte)'/', (byte)'[', (byte)']' };
            for (int i = 0; i < n; i++)
            {
                c[rng.Next(c.Length)] = rng.Chance(60) ? interesting[rng.Next(interesting.Length)] : (byte)rng.Next(256);
            }
            return c;
        }

        private static byte[] Insert(byte[] d, FuzzRng rng, out string name)
        {
            name = "insert";
            int pos = rng.Next(d.Length + 1);
            int n = 1 + rng.Next(16);
            var r = new byte[d.Length + n];
            Buffer.BlockCopy(d, 0, r, 0, pos);
            for (int i = 0; i < n; i++) r[pos + i] = (byte)rng.Next(256);
            Buffer.BlockCopy(d, pos, r, pos + n, d.Length - pos);
            return r;
        }

        private static byte[] Delete(byte[] d, FuzzRng rng, out string name)
        {
            name = "delete";
            if (d.Length < 2) return d;
            int n = 1 + rng.Next(rng.Chance(20) ? 512 : 24);
            int pos = rng.Next(d.Length);
            n = Math.Min(n, d.Length - pos);
            return Remove(d, pos, n);
        }

        private static byte[] Remove(byte[] d, int pos, int n)
        {
            var r = new byte[d.Length - n];
            Buffer.BlockCopy(d, 0, r, 0, pos);
            Buffer.BlockCopy(d, pos + n, r, pos, d.Length - pos - n);
            return r;
        }

        private static byte[] Truncate(byte[] d, FuzzRng rng, out string name)
        {
            name = "truncate";
            if (d.Length < 2) return d;
            int len = rng.Chance(50) ? d.Length - 1 - rng.Next(Math.Min(d.Length - 1, 64)) : rng.Next(d.Length);
            var r = new byte[len];
            Buffer.BlockCopy(d, 0, r, 0, len);
            return r;
        }

        private static byte[] Duplicate(byte[] d, FuzzRng rng, out string name)
        {
            name = "dup";
            if (d.Length < 2 || d.Length > 4 * 1024 * 1024) return d;
            int n = 1 + rng.Next(Math.Min(d.Length, rng.Chance(20) ? 8192 : 256));
            int src = rng.Next(d.Length - n + 1);
            int dst = rng.Next(d.Length + 1);
            int times = 1 + rng.Next(rng.Chance(10) ? 16 : 2);
            var r = new byte[d.Length + n * times];
            Buffer.BlockCopy(d, 0, r, 0, dst);
            for (int i = 0; i < times; i++) Buffer.BlockCopy(d, src, r, dst + i * n, n);
            Buffer.BlockCopy(d, dst, r, dst + n * times, d.Length - dst);
            return r;
        }

        private static byte[] SwapChunks(byte[] d, FuzzRng rng, out string name)
        {
            name = "swap";
            if (d.Length < 8) return d;
            var c = (byte[])d.Clone();
            int n = 1 + rng.Next(Math.Min(64, d.Length / 2));
            int a = rng.Next(d.Length - n + 1), b = rng.Next(d.Length - n + 1);
            var tmp = new byte[n];
            Buffer.BlockCopy(c, a, tmp, 0, n);
            Buffer.BlockCopy(c, b, c, a, n);
            Buffer.BlockCopy(tmp, 0, c, b, n);
            return c;
        }

        // Deeply nested containers and long reference chains: the recursion limits of the parsers.
        private static byte[] Nest(byte[] d, FuzzRng rng, out string name)
        {
            name = "nest";
            string[] units = { "[", "<<", "<< /K ", "[ << /K ", "/A [ ", "<</Type/Pages/Kids[", "<< /Length ", "1 0 R " };
            string unit = units[rng.Next(units.Length)];
            int depth = rng.Chance(30) ? 5000 + rng.Next(60000) : 64 + rng.Next(2000);
            var sb = new StringBuilder(unit.Length * depth);
            for (int i = 0; i < depth; i++) sb.Append(unit);
            byte[] ins = Encoding.ASCII.GetBytes(sb.ToString());
            return Splice(d, rng.Next(d.Length + 1), 0, ins);
        }

        private static bool IsDigit(byte b) { return b >= (byte)'0' && b <= (byte)'9'; }

        private static bool IsDelimOrSpace(byte b)
        {
            return b <= 0x20 || b == '/' || b == '[' || b == ']' || b == '<' || b == '>' || b == '(' || b == ')';
        }

        // Finds the start of a random number token (digits with optional sign/point), scanning from a random point.
        private static bool FindNumber(byte[] d, FuzzRng rng, out int start, out int end)
        {
            start = end = 0;
            if (d.Length == 0) return false;
            int from = rng.Next(d.Length);
            // Examine at most 2 MB of the file to keep it cheap on big seeds.
            int scanned = 0;
            for (int p = from; scanned < d.Length && scanned < 2000000; p = (p + 1) % d.Length, scanned++)
            {
                if (!IsDigit(d[p])) continue;
                if (p > 0 && !IsDelimOrSpace(d[p - 1]) && d[p - 1] != '-' && d[p - 1] != '+' && d[p - 1] != '.') continue;
                int s = p;
                if (s > 0 && (d[s - 1] == '-' || d[s - 1] == '+')) s--;
                int e = p;
                while (e < d.Length && (IsDigit(d[e]) || d[e] == '.')) e++;
                if (e < d.Length && !IsDelimOrSpace(d[e])) continue;
                start = s;
                end = e;
                return true;
            }
            return false;
        }

        private static byte[] ReplaceNumber(byte[] d, FuzzRng rng, out string name)
        {
            name = "number";
            int s, e;
            if (!FindNumber(d, rng, out s, out e)) return d;
            string rep = Extremes[rng.Next(Extremes.Length)];
            if (rng.Chance(25))
            {
                // Perturb the original value instead.
                string orig = Encoding.ASCII.GetString(d, s, e - s);
                long v;
                if (long.TryParse(orig, out v)) rep = (v + rng.Next(5) - 2 + (rng.Chance(30) ? v : 0)).ToString();
            }
            byte[] bytes = Encoding.ASCII.GetBytes(rep);
            return Splice(d, s, e - s, bytes);
        }

        private static byte[] Splice(byte[] d, int pos, int removeLen, byte[] insert)
        {
            var r = new byte[d.Length - removeLen + insert.Length];
            Buffer.BlockCopy(d, 0, r, 0, pos);
            Buffer.BlockCopy(insert, 0, r, pos, insert.Length);
            Buffer.BlockCopy(d, pos + removeLen, r, pos + insert.Length, d.Length - pos - removeLen);
            return r;
        }

        private static bool IsNameChar(byte b)
        {
            return b > 0x20 && b != '/' && b != '[' && b != ']' && b != '<' && b != '>' && b != '(' && b != ')' && b != '%' && b < 0x7f;
        }

        // Finds a "/Name" token in a plausible dictionary position.
        private static bool FindName(byte[] d, FuzzRng rng, out int start, out int nameEnd)
        {
            start = nameEnd = 0;
            if (d.Length == 0) return false;
            int from = rng.Next(d.Length);
            int scanned = 0;
            for (int p = from; scanned < d.Length && scanned < 2000000; p = (p + 1) % d.Length, scanned++)
            {
                if (d[p] != '/') continue;
                int e = p + 1;
                while (e < d.Length && IsNameChar(d[e])) e++;
                if (e == p + 1) continue;
                start = p;
                nameEnd = e;
                return true;
            }
            return false;
        }

        // End (exclusive) of the PDF value starting at p, or -1 when it cannot be delimited cheaply.
        private static int ValueEnd(byte[] d, int p)
        {
            while (p < d.Length && d[p] <= 0x20) p++;
            if (p >= d.Length) return -1;
            byte c = d[p];
            if (c == '[' || (c == '<' && p + 1 < d.Length && d[p + 1] == '<'))
            {
                int depth = 0;
                int limit = Math.Min(d.Length, p + 20000);
                for (int i = p; i < limit; i++)
                {
                    if (d[i] == '[' ) depth++;
                    else if (d[i] == ']') { depth--; if (depth == 0 && c == '[') return i + 1; }
                    else if (d[i] == '<' && i + 1 < d.Length && d[i + 1] == '<') { depth++; i++; }
                    else if (d[i] == '>' && i + 1 < d.Length && d[i + 1] == '>') { depth--; i++; if (depth == 0 && c == '<') return i + 1; }
                }
                return -1;
            }
            if (c == '(')
            {
                int depth = 0;
                int limit = Math.Min(d.Length, p + 20000);
                for (int i = p; i < limit; i++)
                {
                    if (d[i] == '\\') { i++; continue; }
                    if (d[i] == '(') depth++;
                    else if (d[i] == ')') { depth--; if (depth == 0) return i + 1; }
                }
                return -1;
            }
            if (c == '<')
            {
                for (int i = p; i < Math.Min(d.Length, p + 20000); i++) if (d[i] == '>') return i + 1;
                return -1;
            }
            if (c == '/')
            {
                int e = p + 1;
                while (e < d.Length && IsNameChar(d[e])) e++;
                return e;
            }
            if (IsDigit(c) || c == '-' || c == '+' || c == '.')
            {
                int e = p;
                while (e < d.Length && (IsDigit(d[e]) || d[e] == '.' || d[e] == '-' || d[e] == '+')) e++;
                // "n g R" reference.
                int q = e;
                while (q < d.Length && d[q] == ' ') q++;
                int g = q;
                while (g < d.Length && IsDigit(d[g])) g++;
                int r = g;
                while (r < d.Length && d[r] == ' ') r++;
                if (g > q && r < d.Length && d[r] == 'R' && (r + 1 >= d.Length || IsDelimOrSpace(d[r + 1]))) return r + 1;
                return e;
            }
            int t = p;
            while (t < d.Length && IsNameChar(d[t])) t++;
            return t > p ? t : -1;
        }

        private static byte[] DeleteKey(byte[] d, FuzzRng rng, out string name)
        {
            name = "delkey";
            int s, e;
            if (!FindName(d, rng, out s, out e)) return d;
            int end = ValueEnd(d, e);
            if (end < 0) return d;
            return Remove(d, s, end - s);
        }

        private static byte[] ReplaceName(byte[] d, FuzzRng rng, out string name)
        {
            name = "name";
            int s, e;
            if (!FindName(d, rng, out s, out e)) return d;
            string rep = "/" + Names[rng.Next(Names.Length)];
            return Splice(d, s, e - s, Encoding.ASCII.GetBytes(rep));
        }
    }
}
