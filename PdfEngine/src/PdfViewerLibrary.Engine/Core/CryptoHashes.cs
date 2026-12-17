// Ported from pdf.js src/core/calculate_md5.js, calculate_sha256.js, calculate_sha_other.js and sasl_prep.js
// (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
// MD5 is ported as is; SHA-256/384/512 use System.Security.Cryptography (same results, standardised).
using System;
using System.Security.Cryptography;
using System.Text;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>Hash functions used by the PDF security handlers.</summary>
    public static class CryptoHashes
    {
        private static readonly byte[] R =
        {
            7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22, 5, 9, 14,
            20, 5, 9, 14, 20, 5, 9, 14, 20, 5, 9, 14, 20, 4, 11, 16, 23, 4, 11, 16,
            23, 4, 11, 16, 23, 4, 11, 16, 23, 6, 10, 15, 21, 6, 10, 15, 21, 6, 10,
            15, 21, 6, 10, 15, 21,
        };

        private static readonly int[] K =
        {
            -680876936, -389564586, 606105819, -1044525330, -176418897, 1200080426,
            -1473231341, -45705983, 1770035416, -1958414417, -42063, -1990404162,
            1804603682, -40341101, -1502002290, 1236535329, -165796510, -1069501632,
            643717713, -373897302, -701558691, 38016083, -660478335, -405537848,
            568446438, -1019803690, -187363961, 1163531501, -1444681467, -51403784,
            1735328473, -1926607734, -378558, -2022574463, 1839030562, -35309556,
            -1530992060, 1272893353, -155497632, -1094730640, 681279174, -358537222,
            -722521979, 76029189, -640364487, -421815835, 530742520, -995338651,
            -198630844, 1126891415, -1416354905, -57434055, 1700485571, -1894986606,
            -1051523, -2054922799, 1873313359, -30611744, -1560198380, 1309151649,
            -145523070, -1120210379, 718787259, -343485551,
        };

        /// <summary>MD5 of <paramref name="length"/> bytes of <paramref name="data"/> at <paramref name="offset"/>.</summary>
        /// <remarks>
        /// As in pdf.js, if the data is shorter than <paramref name="length"/> only the available bytes are copied but the
        /// padding still encodes <paramref name="length"/>.
        /// </remarks>
        public static byte[] CalculateMD5(byte[] data, int offset, int length)
        {
            unchecked
            {
                int h0 = 1732584193, h1 = -271733879, h2 = -1732584194, h3 = 271733878;
                int paddedLength = (length + 72) & ~63; // data + 9 extra bytes
                var padded = new byte[paddedLength];
                int i = 0, j;
                if (length > 0)
                {
                    int available = Math.Max(0, Math.Min(length, data.Length - offset));
                    Buffer.BlockCopy(data, offset, padded, 0, available);
                    i += length;
                }
                padded[i++] = 0x80;
                int n = paddedLength - 8;
                if (i < n) i = n;
                padded[i++] = (byte)(length << 3);
                padded[i++] = (byte)(length >> 5);
                padded[i++] = (byte)(length >> 13);
                padded[i++] = (byte)(length >> 21);
                padded[i++] = (byte)((uint)length >> 29);
                i += 3;
                var w = new int[16];
                for (i = 0; i < paddedLength;)
                {
                    for (j = 0; j < 16; ++j, i += 4)
                    {
                        w[j] = padded[i] | (padded[i + 1] << 8) | (padded[i + 2] << 16) | (padded[i + 3] << 24);
                    }
                    int a = h0, b = h1, c = h2, d = h3, f, g;
                    for (j = 0; j < 64; ++j)
                    {
                        if (j < 16)
                        {
                            f = (b & c) | (~b & d);
                            g = j;
                        }
                        else if (j < 32)
                        {
                            f = (d & b) | (~d & c);
                            g = (5 * j + 1) & 15;
                        }
                        else if (j < 48)
                        {
                            f = b ^ c ^ d;
                            g = (3 * j + 5) & 15;
                        }
                        else
                        {
                            f = c ^ (b | ~d);
                            g = (7 * j) & 15;
                        }
                        int tmp = d;
                        int rotateArg = a + f + K[j] + w[g];
                        int rotate = R[j];
                        d = c;
                        c = b;
                        b = b + ((rotateArg << rotate) | (int)((uint)rotateArg >> (32 - rotate)));
                        a = tmp;
                    }
                    h0 += a;
                    h1 += b;
                    h2 += c;
                    h3 += d;
                }
                return new[]
                {
                    (byte)h0, (byte)(h0 >> 8), (byte)(h0 >> 16), (byte)((uint)h0 >> 24),
                    (byte)h1, (byte)(h1 >> 8), (byte)(h1 >> 16), (byte)((uint)h1 >> 24),
                    (byte)h2, (byte)(h2 >> 8), (byte)(h2 >> 16), (byte)((uint)h2 >> 24),
                    (byte)h3, (byte)(h3 >> 8), (byte)(h3 >> 16), (byte)((uint)h3 >> 24),
                };
            }
        }

        public static byte[] CalculateSHA256(byte[] data, int offset, int length)
        {
            using (HashAlgorithm h = SHA256.Create()) return h.ComputeHash(data, offset, length);
        }

        public static byte[] CalculateSHA384(byte[] data, int offset, int length)
        {
            using (HashAlgorithm h = SHA384.Create()) return h.ComputeHash(data, offset, length);
        }

        public static byte[] CalculateSHA512(byte[] data, int offset, int length)
        {
            using (HashAlgorithm h = SHA512.Create()) return h.ComputeHash(data, offset, length);
        }

        private static readonly int[] NonAsciiSpaces =
        {
            0x00a0, 0x1680, 0x2000, 0x2001, 0x2002, 0x2003, 0x2004, 0x2005, 0x2006,
            0x2007, 0x2008, 0x2009, 0x200a, 0x200b, 0x202f, 0x205f, 0x3000,
        };

        private static readonly int[] CommonlyMappedToNothing =
        {
            0x00ad, 0x034f, 0x1806, 0x180b, 0x180c, 0x180d, 0x200b, 0x200c, 0x200d,
            0x2060, 0xfe00, 0xfe01, 0xfe02, 0xfe03, 0xfe04, 0xfe05, 0xfe06, 0xfe07,
            0xfe08, 0xfe09, 0xfe0a, 0xfe0b, 0xfe0c, 0xfe0d, 0xfe0e, 0xfe0f, 0xfeff,
        };

        /// <summary>
        /// SASLprep as pdf.js does it: space and "mapped to nothing" mapping plus NFKC; the prohibited-output and
        /// bidirectional checks are intentionally omitted (see pdf.js sasl_prep.js).
        /// </summary>
        public static string SaslPrep(string str)
        {
            var mapped = new StringBuilder(str.Length);
            for (int i = 0; i < str.Length; i++)
            {
                int code = str[i];
                int len = 1;
                if (char.IsHighSurrogate(str[i]) && i + 1 < str.Length && char.IsLowSurrogate(str[i + 1]))
                {
                    code = char.ConvertToUtf32(str[i], str[i + 1]);
                    len = 2;
                }
                if (Array.IndexOf(NonAsciiSpaces, code) >= 0) mapped.Append(' ');
                else if (Array.IndexOf(CommonlyMappedToNothing, code) < 0) mapped.Append(str, i, len);
                i += len - 1;
            }
            try
            {
                return mapped.ToString().Normalize(NormalizationForm.FormKC);
            }
            catch (ArgumentException)
            {
                // Lone surrogates: JavaScript leaves them untouched and normalizes the rest.
                return NormalizeAroundLoneSurrogates(mapped.ToString());
            }
        }

        private static string NormalizeAroundLoneSurrogates(string str)
        {
            var result = new StringBuilder(str.Length);
            int start = 0;
            for (int i = 0; i < str.Length; i++)
            {
                char c = str[i];
                bool lone = false;
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < str.Length && char.IsLowSurrogate(str[i + 1])) { i++; continue; }
                    lone = true;
                }
                else if (char.IsLowSurrogate(c)) lone = true;
                if (!lone) continue;
                result.Append(str.Substring(start, i - start).Normalize(NormalizationForm.FormKC));
                result.Append(c);
                start = i + 1;
            }
            result.Append(str.Substring(start).Normalize(NormalizationForm.FormKC));
            return result.ToString();
        }
    }
}
