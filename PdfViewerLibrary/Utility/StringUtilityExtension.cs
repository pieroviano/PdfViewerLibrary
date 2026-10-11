using System.Text;
using ConfigurationLibrary.Arguments;

namespace PdfViewerLibrary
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
            var tabSize = ArgumentGetter.Instance.IntegerFromArguments["TabSize", 8];
            if (tabSize < 1)
            {
                tabSize = 1; // a non-positive tab size would make the modulo below meaningless
            }

            for (var index = 0; index < lines.Length; index++)
            {
                var line = lines[index];
                for (var i = 0; i < line.Length; i++)
                {
                    var character = line[i];
                    if (character == Encoding.ASCII.GetString(new []{(byte) 9})[0])
                    {
                        // a tab advances to the next multiple of tabSize; PadRight takes the
                        // total width of the result, not the number of spaces to add
                        var tabStop = i + (tabSize - i % tabSize);
                        line = line.Substring(0, i).PadRight(tabStop) + line.Substring(i + 1);
                        lines[index] = line;
                        i = tabStop - 1; // resume after the inserted spaces, not inside them
                    }
                }
            }

            text = string.Join(Encoding.ASCII.GetString(new []{(byte)13, (byte)10 }), lines);
            return text;
        }

    }
}
