// Ported from pdf.js src/core/writer.js (writeObject, writeDict, writeStream, writeArray, writeValue, numberToPDFString)
// and src/core/core_utils.js (escapePDFName, escapeString) (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
//
// Differences from pdf.js:
//  - writeStream works on a clone of the stream dictionary, so serializing never changes the loaded document
//    (pdf.js sets /Filter and /Length on the live dictionary).
//  - Compression uses System.IO.Compression.DeflateStream wrapped in a zlib container (pdf.js: CompressionStream).
//  - Non-finite numbers are written as 0 (pdf.js would write "NaN"/"Infinity", which is not valid PDF).
//  - Not ported: XFA / NeedAppearances handling (updateAcroform, updateXFA), browser-only paths.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Writing
{
    /// <summary>
    /// Serializes engine values (null, bool, int/long/double, string as Latin-1 bytes, <see cref="Name"/>, <see cref="Ref"/>,
    /// <see cref="Dict"/>, <c>List&lt;object&gt;</c>/arrays and <see cref="BaseStream"/>) to PDF syntax. The output is a
    /// string with one char per byte.
    /// </summary>
    public static class PdfSerializer
    {
        // If the data is too small there is no real benefit in compressing it.
        private const int MinLengthForCompressing = 256;

        /// <summary>Writes "num gen obj ... endobj". The object is encrypted with its own key unless it is the /Encrypt dictionary.</summary>
        /// <param name="encrypt">The document's cipher factory, or null for an unencrypted document.</param>
        /// <param name="encryptRef">The reference of the /Encrypt dictionary, which must not be encrypted; may be null.</param>
        public static void WriteObject(Ref r, object obj, StringBuilder buffer, ICipherTransformFactory encrypt = null, Ref encryptRef = null)
        {
            if (r == null) throw new ArgumentNullException("r");
            if (buffer == null) throw new ArgumentNullException("buffer");
            ICipherTransform transform = encrypt != null && !ReferenceEquals(encryptRef, r)
                ? encrypt.CreateCipherTransform(r.Num, r.Gen)
                : null;
            buffer.Append(r.Num.ToString(CultureInfo.InvariantCulture)).Append(' ')
                .Append(r.Gen.ToString(CultureInfo.InvariantCulture)).Append(" obj\n");
            WriteValue(obj, buffer, transform);
            buffer.Append("\nendobj\n");
        }

        public static void WriteDict(Dict dict, StringBuilder buffer, ICipherTransform transform)
        {
            buffer.Append("<<");
            foreach (KeyValuePair<string, object> kv in dict.GetRawEntries())
            {
                buffer.Append(" /").Append(EscapePdfName(kv.Key)).Append(' ');
                WriteValue(kv.Value, buffer, transform);
            }
            buffer.Append(">>");
        }

        public static void WriteStream(BaseStream stream, StringBuilder buffer, ICipherTransform transform)
        {
            stream = stream.GetOriginalStream();
            stream.Reset();
            byte[] bytes = stream.GetBytes();
            Dict dict = stream.Dict != null ? stream.Dict.Clone() : new Dict(null);
            IXRef xref = dict.Xref;

            object filter = dict.Get("Filter");
            object parms = dict.Get("DecodeParms");
            var filters = new List<object>();
            var filterList = filter as List<object>;
            if (filterList != null)
            {
                foreach (object f in filterList) filters.Add(xref != null ? xref.FetchIfRef(f) : f);
            }
            else
            {
                filters.Add(filter);
            }

            // /Crypt overrides the stream defaults (ISO 32000-1, 7.6.5).
            Name cryptFilterName = null;
            int cryptFilterIndex = -1;
            for (int i = 0; i < filters.Count; i++)
            {
                if (Primitives.IsName(filters[i], "Crypt"))
                {
                    cryptFilterIndex = i;
                    break;
                }
            }
            if (cryptFilterIndex != -1)
            {
                if (transform != null)
                {
                    var parmsList = parms as List<object>;
                    object cryptParams = parmsList != null
                        ? (cryptFilterIndex < parmsList.Count
                            ? (xref != null ? xref.FetchIfRef(parmsList[cryptFilterIndex]) : parmsList[cryptFilterIndex])
                            : null)
                        : parms;
                    var cryptDict = cryptParams as Dict;
                    cryptFilterName = (cryptDict != null ? cryptDict.Get("Name") as Name : null) ?? Name.Get("Identity");
                }
                else
                {
                    // Drop /Crypt: the original stream holds decrypted bytes.
                    filters.RemoveAt(cryptFilterIndex);
                    if (filters.Count == 0)
                    {
                        filter = parms = null;
                        dict.Delete("Filter");
                        dict.Delete("DecodeParms");
                    }
                    else
                    {
                        var newFilter = filterList != null ? new List<object>(filterList) : new List<object> { filter };
                        newFilter.RemoveAt(cryptFilterIndex);
                        filter = newFilter;
                        dict.Set("Filter", newFilter);
                        var parmsList = parms as List<object>;
                        if (parmsList != null)
                        {
                            var newParams = new List<object>(parmsList);
                            if (cryptFilterIndex < newParams.Count) newParams.RemoveAt(cryptFilterIndex);
                            parms = newParams;
                            dict.Set("DecodeParms", newParams);
                        }
                    }
                }
            }

            object filterZero = filters.Count > 0 ? filters[0] : null;
            bool isFilterZeroFlateDecode = Primitives.IsName(filterZero, "FlateDecode");

            // These filters already compress the data, so we shouldn't try to compress it again.
            bool isFilterZeroCompressedObject = isFilterZeroFlateDecode ||
                Primitives.IsName(filterZero, "DCTDecode") ||
                Primitives.IsName(filterZero, "JPXDecode") ||
                Primitives.IsName(filterZero, "JBIG2Decode") ||
                Primitives.IsName(filterZero, "CCITTFaxDecode") ||
                Primitives.IsName(filterZero, "LZWDecode") ||
                Primitives.IsName(filterZero, "BrotliDecode");

            if (!isFilterZeroCompressedObject &&
                // /Crypt must come first (ISO 32000-1, 7.4.10).
                cryptFilterName == null &&
                // Preserve plaintext metadata (ISO 32000-1, 14.3.2, note 2).
                !Primitives.IsDict(dict, "Metadata") &&
                bytes.Length >= MinLengthForCompressing)
            {
                try
                {
                    bytes = ZlibCompressor.Compress(bytes);
                    if (filter == null)
                    {
                        dict.Set("Filter", Name.Get("FlateDecode"));
                    }
                    else
                    {
                        var newFilter = new List<object> { Name.Get("FlateDecode") };
                        var existing = filter as List<object>;
                        if (existing != null) newFilter.AddRange(existing); else newFilter.Add(filter);
                        dict.Set("Filter", newFilter);
                        if (parms != null)
                        {
                            var newParams = new List<object> { null };
                            var existingParams = parms as List<object>;
                            if (existingParams != null) newParams.AddRange(existingParams); else newParams.Add(parms);
                            dict.Set("DecodeParms", newParams);
                        }
                    }
                }
                catch (Exception ex)
                {
                    PdfLog.Information("writeStream - cannot compress data: \"" + ex.Message + "\".");
                }
            }

            string str = CoreUtils.BytesToString(bytes);
            if (transform != null) str = transform.EncryptStream(str, dict, cryptFilterName);

            dict.Set("Length", str.Length);
            WriteDict(dict, buffer, transform);
            buffer.Append(" stream\n").Append(str).Append("\nendstream");
        }

        private static void WriteArray(IList array, StringBuilder buffer, ICipherTransform transform)
        {
            buffer.Append('[');
            for (int i = 0, ii = array.Count; i < ii; i++)
            {
                WriteValue(array[i], buffer, transform);
                if (i < ii - 1) buffer.Append(' ');
            }
            buffer.Append(']');
        }

        public static void WriteValue(object value, StringBuilder buffer, ICipherTransform transform)
        {
            if (value == null)
            {
                buffer.Append("null");
                return;
            }
            var name = value as Name;
            if (name != null)
            {
                buffer.Append('/').Append(EscapePdfName(name.Value));
                return;
            }
            var r = value as Ref;
            if (r != null)
            {
                buffer.Append(r.Num.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(r.Gen.ToString(CultureInfo.InvariantCulture)).Append(" R");
                return;
            }
            var str = value as string;
            if (str != null)
            {
                if (transform != null) str = transform.EncryptString(str);
                buffer.Append('(').Append(EscapeString(str)).Append(')');
                return;
            }
            if (value is bool)
            {
                buffer.Append((bool)value ? "true" : "false");
                return;
            }
            var dict = value as Dict;
            if (dict != null)
            {
                WriteDict(dict, buffer, transform);
                return;
            }
            var stream = value as BaseStream;
            if (stream != null)
            {
                WriteStream(stream, buffer, transform);
                return;
            }
            var list = value as IList;
            if (list != null && !(value is byte[]))
            {
                WriteArray(list, buffer, transform);
                return;
            }
            if (value is byte[])
            {
                WriteArray((byte[])value, buffer, transform);
                return;
            }
            if (value is int || value is long || value is short || value is byte || value is sbyte || value is ushort || value is uint || value is ulong)
            {
                buffer.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            }
            if (value is double || value is float || value is decimal)
            {
                // Don't try to round numbers in general, it could lead to degenerate matrices (e.g. [0.000008 0 0 0.000008 0 0]).
                buffer.Append(NumberToPdfString(Convert.ToDouble(value, CultureInfo.InvariantCulture)));
                return;
            }
            // Keep the output well formed (a dictionary key or an array element without a value shifts every later token).
            PdfLog.Warn("Unhandled value in writer: " + value.GetType().Name + ", please file a bug.");
            buffer.Append("null");
        }

        private static void WriteArray(byte[] array, StringBuilder buffer, ICipherTransform transform)
        {
            buffer.Append('[');
            for (int i = 0; i < array.Length; i++)
            {
                if (i > 0) buffer.Append(' ');
                buffer.Append(array[i].ToString(CultureInfo.InvariantCulture));
            }
            buffer.Append(']');
        }

        /// <summary>
        /// A number with all its digits: never the exponential notation, at most 10 decimals, no trailing zeros.
        /// </summary>
        public static string NumberToPdfString(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "0";
            // Mirrors JS toFixed, which switches to the exponential notation from 1e21 on: such a number is an
            // integer and is written with the exact digits of the double.
            if (Math.Abs(value) >= 1e21) return new BigInteger(value).ToString(CultureInfo.InvariantCulture);

            string str = ToFixed10(value);
            int end = str.Length;
            while (str[end - 1] == '0') end--;
            if (str[end - 1] == '.') end--;
            return str.Substring(0, end);
        }

        // JS Number.prototype.toFixed(10) for |value| < 1e21: the exact decimal expansion rounded half up.
        private static string ToFixed10(double value)
        {
            bool negative = value < 0;
            long bits = BitConverter.DoubleToInt64Bits(Math.Abs(value));
            int exp = (int)((bits >> 52) & 0x7ff);
            long man = bits & 0xfffffffffffffL;
            if (exp == 0) exp = 1; else man |= 1L << 52;
            int e = exp - 1075; // |value| = man * 2^e
            BigInteger scale = BigInteger.Pow(10, 10);
            BigInteger n;
            if (e >= 0)
            {
                n = (new BigInteger(man) << e) * scale;
            }
            else
            {
                BigInteger num = new BigInteger(man) * scale;
                BigInteger den = BigInteger.One << -e;
                n = (num * 2 + den) / (den * 2);
            }
            string digits = n.ToString(CultureInfo.InvariantCulture);
            if (digits.Length < 11) digits = new string('0', 11 - digits.Length) + digits;
            string result = digits.Substring(0, digits.Length - 10) + "." + digits.Substring(digits.Length - 10);
            return negative ? "-" + result : result;
        }

        /// <summary>Escapes whitespace, delimiters, "#" and non-printable chars of a name as "#xx" (pdf.js <c>escapePDFName</c>).</summary>
        public static string EscapePdfName(string str)
        {
            StringBuilder buffer = null;
            int start = 0;
            for (int i = 0, ii = str.Length; i < ii; i++)
            {
                int ch = str[i];
                // Whitespace or delimiters aren't regular chars, so escape them.
                if (ch < 0x21 || ch > 0x7e || ch == 0x23 || ch == 0x28 || ch == 0x29 || ch == 0x3c || ch == 0x3e ||
                    ch == 0x5b || ch == 0x5d || ch == 0x7b || ch == 0x7d || ch == 0x2f || ch == 0x25)
                {
                    if (buffer == null) buffer = new StringBuilder(str.Length + 8);
                    if (start < i) buffer.Append(str, start, i - start);
                    string hex = ch.ToString("x", CultureInfo.InvariantCulture);
                    buffer.Append('#');
                    if (hex.Length < 2) buffer.Append('0');
                    buffer.Append(hex);
                    start = i + 1;
                }
            }
            if (buffer == null) return str;
            if (start < str.Length) buffer.Append(str, start, str.Length - start);
            return buffer.ToString();
        }

        /// <summary>Replaces "(", ")", LF, CR and "\" by "\(", "\)", "\n", "\r" and "\\" (pdf.js <c>escapeString</c>).</summary>
        public static string EscapeString(string str)
        {
            StringBuilder sb = null;
            int start = 0;
            for (int i = 0; i < str.Length; i++)
            {
                char c = str[i];
                if (c != '(' && c != ')' && c != '\\' && c != '\n' && c != '\r') continue;
                if (sb == null) sb = new StringBuilder(str.Length + 8);
                sb.Append(str, start, i - start);
                sb.Append('\\').Append(c == '\n' ? 'n' : c == '\r' ? 'r' : c);
                start = i + 1;
            }
            if (sb == null) return str;
            sb.Append(str, start, str.Length - start);
            return sb.ToString();
        }
    }
}
