// Ported from pdf.js src/core/core_utils.js (exception classes, isWhiteSpace) and
// src/shared/util.js (BaseException, FormatError, warn/info, bytesToString/stringToBytes)
// (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Globalization;
using System.Text;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>Base class of all PDF engine exceptions (pdf.js <c>BaseException</c>).</summary>
    public class PdfException : Exception
    {
        public PdfException(string message) : base(message) { }
        public PdfException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>The PDF data is malformed (pdf.js <c>FormatError</c>).</summary>
    public class FormatError : PdfException
    {
        public FormatError(string message) : base(message) { }
        public FormatError(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>Requested data is not (yet) available (pdf.js <c>MissingDataException</c>).</summary>
    public class MissingDataException : PdfException
    {
        public MissingDataException(int begin, int end)
            : base("Missing data [" + begin.ToString(CultureInfo.InvariantCulture) + ", " + end.ToString(CultureInfo.InvariantCulture) + ")")
        {
            Begin = begin;
            End = end;
        }

        public int Begin { get; private set; }
        public int End { get; private set; }
    }

    public class ParserEOFException : PdfException
    {
        public ParserEOFException(string message) : base(message) { }
    }

    public class XRefEntryException : PdfException
    {
        public XRefEntryException(string message) : base(message) { }
    }

    public class XRefParseException : PdfException
    {
        public XRefParseException(string message) : base(message) { }
    }

    /// <summary>Diagnostics sink replacing pdf.js <c>warn()</c>/<c>info()</c>. Silent unless handlers are attached.</summary>
    public static class PdfLog
    {
        public static event Action<string> Warning;
        public static event Action<string> Info;

        public static void Warn(string message)
        {
            var h = Warning;
            if (h != null) h(message);
        }

        public static void Information(string message)
        {
            var h = Info;
            if (h != null) h(message);
        }
    }

    /// <summary>Helpers for the numeric representation of PDF values and for byte strings.</summary>
    /// <remarks>
    /// PDF numbers: integral values that fit an <see cref="int"/> are boxed <c>int</c>, everything else is
    /// <c>double</c> (so "1.0" yields <c>int</c> 1, like <c>Number.isInteger</c> in pdf.js).
    /// PDF strings: .NET <see cref="string"/> where every char is one byte (Latin-1, 0..255), exactly like pdf.js.
    /// </remarks>
    public static class PdfNumber
    {
        /// <summary>pdf.js <c>Number.isInteger</c> for a boxed PDF value.</summary>
        public static bool IsInteger(object value)
        {
            if (value is int) return true;
            if (value is long) return true;
            if (value is double)
            {
                double d = (double)value;
                return !double.IsInfinity(d) && !double.IsNaN(d) && d == Math.Floor(d);
            }
            return false;
        }

        public static bool IsNumber(object value)
        {
            return value is int || value is double || value is long;
        }

        public static double ToDouble(object value)
        {
            if (value is int) return (int)value;
            if (value is double) return (double)value;
            if (value is long) return (long)value;
            throw new InvalidCastException("Not a PDF number.");
        }

        /// <summary>Converts an integral value to <c>int</c>, saturating at the int range.</summary>
        public static int ToInt(object value)
        {
            if (value is int) return (int)value;
            double d = ToDouble(value);
            if (d >= int.MaxValue) return int.MaxValue;
            if (d <= int.MinValue) return int.MinValue;
            return (int)d;
        }

        /// <summary>Boxes a double as <c>int</c> when integral and in range, otherwise as <c>double</c>.</summary>
        public static object Normalize(double d)
        {
            if (d == Math.Floor(d) && d >= int.MinValue && d <= int.MaxValue) return (int)d;
            return d;
        }
    }

    public static class CoreUtils
    {
        /// <summary>SPACE, TAB, CR or LF.</summary>
        public static bool IsWhiteSpace(int ch)
        {
            return ch == 0x20 || ch == 0x09 || ch == 0x0d || ch == 0x0a;
        }

        /// <summary>Latin-1 bytes to string (pdf.js <c>bytesToString</c>).</summary>
        public static string BytesToString(byte[] bytes, int offset, int count)
        {
            var chars = new char[count];
            for (int i = 0; i < count; i++) chars[i] = (char)bytes[offset + i];
            return new string(chars);
        }

        public static string BytesToString(byte[] bytes)
        {
            return BytesToString(bytes, 0, bytes.Length);
        }

        /// <summary>String to bytes keeping the low byte of each char (pdf.js <c>stringToBytes</c>).</summary>
        public static byte[] StringToBytes(string str)
        {
            var bytes = new byte[str.Length];
            for (int i = 0; i < str.Length; i++) bytes[i] = (byte)(str[i] & 0xff);
            return bytes;
        }
    }
}
