using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PdfViewerLibrary
{
    /// <summary>
    /// Class HexEncoding.
    /// </summary>
    internal class HexEncoding
    {
        /// <summary>
        /// The encode
        /// </summary>
        private static readonly string[] Encode =
            {"G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y"};

        /// <summary>
        /// The dictionary
        /// </summary>
        private static readonly Dictionary<int, string> Dictionary = new Dictionary<int, string>
        {
            {20, "g"}, {40, "h"}, {60, "i"}, {80, "j"}, {100, "k"},
            {120, "l"}, {140, "m"}, {160, "n"}, {180, "o"}, {200, "p"},
            {220, "q"}, {240, "r"}, {260, "s"}, {280, "t"}, {300, "u"},
            {320, "v"}, {340, "w"}, {360, "x"}, {380, "y"}, {400, "z"}
        };

        /// <summary>
        /// Comprime la cadena hexadecimal usando el formato de zebra
        /// </summary>
        /// <param name="hexData">The hexadecimal data.</param>
        /// <returns>System.String.</returns>
        public static string CompressHex(string hexData)
        {
            if (string.IsNullOrEmpty(hexData))
            {
                return "";
            }

            var sb = new StringBuilder();
            var runChar = hexData[0];
            var runLength = 1;
            // i == hexData.Length closes the final run, so no run is left unemitted
            for (var i = 1; i <= hexData.Length; i++)
            {
                if (i < hexData.Length && hexData[i] == runChar)
                {
                    runLength++;
                    continue;
                }

                AppendRun(sb, runLength, runChar);
                if (i < hexData.Length)
                {
                    runChar = hexData[i];
                    runLength = 1;
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Appends one run of equal characters, split into chunks no larger than a single
        /// count can express (400 from <see cref="Dictionary" /> plus 19 from <see cref="Encode" />).
        /// </summary>
        /// <param name="sb">The builder to append to.</param>
        /// <param name="runLength">The number of times the character repeats.</param>
        /// <param name="runChar">The repeated character.</param>
        private static void AppendRun(StringBuilder sb, int runLength, char runChar)
        {
            const int maxEncodable = 419;
            while (runLength > 0)
            {
                var chunk = runLength > maxEncodable ? 400 : runLength;
                sb.Append(GetEncodedString(chunk, runChar));
                runLength -= chunk;
            }
        }

        /// <summary>
        /// Gets the byte count.
        /// </summary>
        /// <param name="hexString">The hexadecimal string.</param>
        /// <returns>System.Int32.</returns>
        public static int GetByteCount(string hexString)
        {
            var numHexChars = 0;
            char c;
            // remove all none A-F, 0-9, characters
            for (var i = 0; i < hexString.Length; i++)
            {
                c = hexString[i];
                if (IsHexDigit(c))
                {
                    numHexChars++;
                }
            }

            // if odd number of characters, discard last character
            if (numHexChars % 2 != 0)
            {
                numHexChars--;
            }

            return numHexChars / 2; // 2 characters per byte
        }

        /// <summary>
        /// Creates a byte array from the hexadecimal string. Each two characters are combined
        /// to create one byte. First two hexadecimal characters become first byte in returned array.
        /// Non-hexadecimal characters are ignored.
        /// </summary>
        /// <param name="hexString">string to convert to byte array</param>
        /// <param name="discarded">number of characters in string ignored</param>
        /// <returns>byte array, in the same left-to-right order as the hexString</returns>
        public static byte[] GetBytes(string hexString, out int discarded)
        {
            discarded = 0;
            var newString = "";
            char c;
            // remove all none A-F, 0-9, characters
            for (var i = 0; i < hexString.Length; i++)
            {
                c = hexString[i];
                if (IsHexDigit(c))
                {
                    newString += c;
                }
                else
                {
                    discarded++;
                }
            }

            // if odd number of characters, discard last character
            if (newString.Length % 2 != 0)
            {
                discarded++;
                newString = newString.Substring(0, newString.Length - 1);
            }

            var byteLength = newString.Length / 2;
            var bytes = new byte[byteLength];
            string hex;
            var j = 0;
            for (var i = 0; i < bytes.Length; i++)
            {
                hex = new string(new[] {newString[j], newString[j + 1]});
                bytes[i] = HexToByte(hex);
                j = j + 2;
            }

            return bytes;
        }

        /// <summary>
        /// Determines if given string is in proper hexadecimal string format
        /// </summary>
        /// <param name="hexString">The hexadecimal string.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public static bool InHexFormat(string hexString)
        {
            var hexFormat = true;

            foreach (var digit in hexString)
            {
                if (!IsHexDigit(digit))
                {
                    hexFormat = false;
                    break;
                }
            }

            return hexFormat;
        }

        /// <summary>
        /// Returns true is c is a hexadecimal digit (A-F, a-f, 0-9)
        /// </summary>
        /// <param name="c">Character to test</param>
        /// <returns>true if hex digit, false if not</returns>
        public static bool IsHexDigit(char c)
        {
            int numChar;
            var numA = Convert.ToInt32('A');
            var num1 = Convert.ToInt32('0');
            c = char.ToUpper(c);
            numChar = Convert.ToInt32(c);
            if (numChar >= numA && numChar < numA + 6)
            {
                return true;
            }

            if (numChar >= num1 && numChar < num1 + 10)
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Returns a <see cref="System.String" /> that represents this instance.
        /// </summary>
        /// <param name="bytes">The bytes.</param>
        /// <returns>A <see cref="System.String" /> that represents this instance.</returns>
        public static string ToString(byte[] bytes)
        {
            var sb = new StringBuilder();
            for (var i = 0; i < bytes.Length; i++)
            {
                sb.Append(bytes[i].ToString("X2"));
            }

            return sb.ToString();
        }

        /// <summary>
        /// Gets the encoded string.
        /// </summary>
        /// <param name="countChar">The count character.</param>
        /// <param name="lastChar">The last character.</param>
        /// <returns>System.String.</returns>
        private static string GetEncodedString(int countChar, char lastChar)
        {
            var compressed = "";
            var modCount = countChar % 20;
            if (countChar - modCount > 0)
            {
                compressed = Dictionary[countChar - modCount];
            }

            if (modCount > 0)
            {
                compressed += Encode[modCount - 1];
            }

            compressed += lastChar;
            return compressed;
        }

        /// <summary>
        /// Converts 1 or 2 character string into equivalant byte value
        /// </summary>
        /// <param name="hex">1 or 2 character string</param>
        /// <returns>byte</returns>
        /// <exception cref="System.ArgumentException">hex must be 1 or 2 characters in length</exception>
        private static byte HexToByte(string hex)
        {
            if (hex.Length > 2 || hex.Length <= 0)
            {
                throw new ArgumentException("hex must be 1 or 2 characters in length");
            }

            var newByte = byte.Parse(hex, NumberStyles.HexNumber);
            return newByte;
        }
    }
}