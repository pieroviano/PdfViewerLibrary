// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 06-18-2019
// ***********************************************************************
// <copyright file="StringUtilityExtension.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Text;
using ConfigurationLibrary.Arguments;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    /// Class StringUtilityExtension.
    /// </summary>
    public static class StringUtilityExtension
    {
        /// <summary>
        /// Replaces the tabs with spaces.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>System.String.</returns>
        public static string ReplaceTabsWithSpaces(this string text)
        {
            var lines = text.Replace(Encoding.ASCII.GetString(new []{(byte)13, (byte)10 }), Encoding.ASCII.GetString(new []{(byte)10 })).Split(Encoding.ASCII.GetString(new []{(byte)10 })[0]);
            var tabSize = ArgumentGetter.Instance.GetIntegerFromArguments("TabSize") ?? 8;
            for (var index = 0; index < lines.Length; index++)
            {
                var line = lines[index];
                for (var i = 0; i < line.Length; i++)
                {
                    var character = line[i];
                    if (character == Encoding.ASCII.GetString(new []{(byte) 9})[0])
                    {
                        var module = i % tabSize;
                        string substring = "";
                        if (i + 1 < line.Length)
                        {
                            substring = line.Substring(i + 1);
                        }

                        line = line.Substring(0, i).PadRight(module) + substring;
                        lines[index] = line;
                    }
                }
            }

            text = string.Join(Encoding.ASCII.GetString(new []{(byte)13, (byte)10 }), lines);
            return text;
        }

    }
}
