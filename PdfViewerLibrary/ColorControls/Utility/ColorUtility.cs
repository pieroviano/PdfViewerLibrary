using System;
using System.ComponentModel;

namespace PdfViewerLibrary.ColorControls.Utility
{
    /// <summary>
    /// Utility class.
    /// </summary>
    public static class ColorUtility
    {
        /// <summary>
        /// Check that the supplied enum value belongs to the supplied System.Type.<br></br>
        /// If not throw an InvalidEnumArgumentException.
        /// </summary>
        /// <param name="argumentName">The name of the argument.</param>
        /// <param name="enumValue">The enum value.</param>
        /// <param name="enumClass">The type of the enum that 'enumValue' should belong to.</param>
        /// <exception cref="InvalidEnumArgumentException"></exception>
        public static void CheckValidEnumValue(string argumentName, object enumValue, Type enumClass)
        {
            if (!Enum.IsDefined(enumClass, enumValue))
            {
                throw new InvalidEnumArgumentException(argumentName, (int) enumValue, enumClass);
            }
        }
    }
}