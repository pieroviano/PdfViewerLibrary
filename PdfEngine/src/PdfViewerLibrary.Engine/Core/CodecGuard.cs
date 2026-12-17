// Exception boundary of the image codecs (JBIG2, JPX, DCT, CCITT). The decoders are ports of pdf.js code that runs in a
// language where an out-of-range read yields undefined and any resulting failure ends in a caught exception; a hostile
// bitstream can still drive such code to an index, null or arithmetic error deep inside. The streams convert those into
// a documented PdfException so callers that handle PdfException (as they must for FormatError) are not surprised.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>A codec failed on its input with an unexpected internal error (<see cref="Exception.InnerException"/>).</summary>
    public sealed class CodecError : FormatError
    {
        public CodecError(string codec, Exception inner)
            : base(codec + " data is corrupt: " + inner.GetType().Name + ": " + inner.Message)
        {
            Inner = inner;
        }

        /// <summary>The internal error that was converted (also exposed because <c>PdfException</c> has no inner-exception constructor for FormatError).</summary>
        public Exception Inner { get; private set; }
    }

    internal static class CodecGuard
    {
        /// <summary>True for the exceptions a decoder raises when it follows corrupt data out of its tables.</summary>
        public static bool IsInternalFailure(Exception ex)
        {
            return ex is IndexOutOfRangeException || ex is ArgumentException || ex is NullReferenceException
                || ex is InvalidCastException || ex is ArithmeticException || ex is KeyNotFoundException
                || ex is InvalidOperationException || ex is NotSupportedException;
        }

        /// <summary>Runs a decoding step; internal failures become <see cref="CodecError"/>.</summary>
        public static void Run(string codec, Action step)
        {
            try
            {
                step();
            }
            catch (Exception ex)
            {
                if (ex is PdfException || !IsInternalFailure(ex)) throw;
                throw new CodecError(codec, ex);
            }
        }
    }
}
