// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="HexEncoding.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PdfViewerLibrary.Utility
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
        private static readonly Dictionary<int, string> Dictionary = new Dictionary<int, string>();

        /// <summary>
        /// Comprime la cadena hexadecimal usando el formato de zebra
        /// </summary>
        /// <param name="hexData">The hexadecimal data.</param>
        /// <returns>System.String.</returns>
        public static string CompressHex(string hexData)
        {
            if (Dictionary.Count == 0)
            {
                Dictionary.Add(20, "g");
                Dictionary.Add(40, "h");
                Dictionary.Add(60, "i");
                Dictionary.Add(80, "j");
                Dictionary.Add(100, "k");
                Dictionary.Add(120, "l");
                Dictionary.Add(140, "m");
                Dictionary.Add(160, "n");
                Dictionary.Add(180, "o");
                Dictionary.Add(200, "p");
                Dictionary.Add(220, "q");
                Dictionary.Add(240, "r");
                Dictionary.Add(260, "s");
                Dictionary.Add(280, "t");
                Dictionary.Add(300, "u");
                Dictionary.Add(320, "v");
                Dictionary.Add(340, "w");
                Dictionary.Add(360, "x");
                Dictionary.Add(380, "y");
                Dictionary.Add(400, "z");
            }

            var sb = new StringBuilder();
            var lastChar = hexData.Substring(0, 1);
            var countChar = 0;
            var compressed = "";
            for (var i = 1; i < hexData.Length; i++)
            {
                if (hexData.Substring(i, 1) == lastChar)
                {
                    countChar++;
                }
                else if (countChar > 0)
                {
                    if (countChar > 419)
                    {
                        var div = 2;
                        var res = countChar;
                        var num = 0;
                        while (countChar / div > 419)
                        {
                            div++;
                        }

                        do
                        {
                            if (num == 0)
                            {
                                num = countChar / div;
                                res = countChar - div;
                            }
                            else
                            {
                                if (num > res)
                                {
                                    num = res;
                                }

                                res -= num;
                            }

                            compressed += GetEncodedString(num, lastChar);
                        } while (res > 0);
                    }
                    else
                    {
                        compressed = GetEncodedString(countChar, lastChar);
                    }

                    sb.Append(compressed);
                    countChar = 0;
                    lastChar = hexData.Substring(i, 1);
                }
            }

            return sb.ToString();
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
        private static string GetEncodedString(int countChar, string lastChar)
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