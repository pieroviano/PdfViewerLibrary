// Ported from pdf.js src/core/string_utils.js (stringToPDFString) and src/shared/util.js (stringToUTF8String)
// (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Document
{
    /// <summary>Text-string decoding (PDFDocEncoding, UTF-16BE/LE and UTF-8 with BOM) for PDF strings.</summary>
    public static class PdfStringUtils
    {
        // PDFDocEncoding code points that differ from Latin-1 (0 = same as the char code).
        private static readonly int[] TranslateTable = BuildTable();

        private static int[] BuildTable()
        {
            var t = new int[256];
            int[] low = { 0x2d8, 0x2c7, 0x2c6, 0x2d9, 0x2dd, 0x2db, 0x2da, 0x2dc };
            for (int i = 0; i < low.Length; i++) t[24 + i] = low[i];
            int[] high =
            {
                0x2022, 0x2020, 0x2021, 0x2026, 0x2014, 0x2013, 0x192, 0x2044, 0x2039, 0x203a, 0x2212, 0x2030,
                0x201e, 0x201c, 0x201d, 0x2018, 0x2019, 0x201a, 0x2122, 0xfb01, 0xfb02, 0x141, 0x152, 0x160,
                0x178, 0x17d, 0x131, 0x142, 0x153, 0x161, 0x17e, 0, 0x20ac
            };
            for (int i = 0; i < high.Length; i++) t[128 + i] = high[i];
            return t;
        }

        /// <summary>
        /// Decodes a PDF text string (one byte per char). <paramref name="keepEscapeSequence"/> keeps the
        /// language-code escapes bracketed by 0x1b.
        /// </summary>
        public static string StringToPdfString(string str, bool keepEscapeSequence = false)
        {
            if (str == null) throw new ArgumentNullException("str");
            if (str.Length > 0 && str[0] >= '\u00EF')
            {
                Encoding encoding = null;
                if (str[0] == '\u00FE' && str.Length > 1 && str[1] == '\u00FF')
                {
                    encoding = new UnicodeEncoding(true, false, true);
                    if (str.Length % 2 == 1) str = str.Substring(0, str.Length - 1);
                }
                else if (str[0] == '\u00FF' && str.Length > 1 && str[1] == '\u00FE')
                {
                    encoding = new UnicodeEncoding(false, false, true);
                    if (str.Length % 2 == 1) str = str.Substring(0, str.Length - 1);
                }
                else if (str[0] == '\u00EF' && str.Length > 2 && str[1] == '\u00BB' && str[2] == '\u00BF')
                {
                    encoding = new UTF8Encoding(false, true);
                }

                if (encoding != null)
                {
                    try
                    {
                        byte[] buffer = CoreUtils.StringToBytes(str);
                        string decoded = encoding.GetString(buffer);
                        // TextDecoder drops a leading BOM.
                        if (decoded.Length > 0 && decoded[0] == '\uFEFF') decoded = decoded.Substring(1);
                        if (keepEscapeSequence || decoded.IndexOf('\u001b') < 0) return decoded;
                        return StripEscapes(decoded);
                    }
                    catch (ArgumentException ex)
                    {
                        PdfLog.Warn("stringToPDFString: \"" + ex.Message + "\".");
                    }
                }
            }

            // PDFDocEncoding (Latin-1 with some replacements).
            var sb = new StringBuilder(str.Length);
            for (int i = 0; i < str.Length; i++)
            {
                char c = str[i];
                if (!keepEscapeSequence && c == '\u001b')
                {
                    while (++i < str.Length && str[i] != '\u001b') { }
                    continue;
                }
                int code = c < 256 ? TranslateTable[c] : 0;
                sb.Append(code != 0 ? (char)code : c);
            }
            return sb.ToString();
        }

        // Equivalent of replaceAll(/\x1b[^\x1b]*(?:\x1b|$)/g, "").
        private static string StripEscapes(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\u001b')
                {
                    while (++i < s.Length && s[i] != '\u001b') { }
                    continue;
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        /// <summary>
        /// pdf.js <c>stringToUTF8String</c> (<c>decodeURIComponent(escape(str))</c>): reinterprets a byte string
        /// as UTF-8. Throws <see cref="FormatException"/> when it is not valid UTF-8.
        /// </summary>
        public static string StringToUtf8String(string str)
        {
            for (int i = 0; i < str.Length; i++)
            {
                if (str[i] > 0xff) throw new FormatException("URI malformed");
            }
            try
            {
                return new UTF8Encoding(false, true).GetString(CoreUtils.StringToBytes(str));
            }
            catch (ArgumentException)
            {
                throw new FormatException("URI malformed");
            }
        }
    }
}
