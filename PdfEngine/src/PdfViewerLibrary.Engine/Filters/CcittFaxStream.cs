// Ported from pdf.js v3.11.174 src/core/ccitt_stream.js (commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>The CCITTFaxDecode filter.</summary>
    public sealed class CcittFaxStream : DecodeStream
    {
        private readonly BaseStream _str;
        private readonly CcittFaxDecoder _decoder;

        public CcittFaxStream(BaseStream str, int maybeLength, Dict @params)
            : base(maybeLength)
        {
            _str = str;
            Dict = str.Dict;

            var options = new CcittFaxOptions();
            if (@params != null)
            {
                options.K = IntOr(@params.Get("K"), 0);
                options.EndOfLine = Truthy(@params.Get("EndOfLine"));
                options.EncodedByteAlign = Truthy(@params.Get("EncodedByteAlign"));
                options.Columns = IntOr(@params.Get("Columns"), 1728);
                options.Rows = IntOr(@params.Get("Rows"), 0);
                object eob = @params.Get("EndOfBlock");
                options.EndOfBlock = eob == null || Truthy(eob);
                options.BlackIs1 = Truthy(@params.Get("BlackIs1"));
            }
            _decoder = new CcittFaxDecoder(() => _str.GetByte(), options);
        }

        public override BaseStream Source { get { return _str; } }

        // JS "options.X || default" for a number; non-numbers fall back to the default.
        private static int IntOr(object value, int fallback)
        {
            return PdfNumber.IsNumber(value) ? PdfNumber.ToInt(value) : fallback;
        }

        // JS truthiness of a parameter value.
        private static bool Truthy(object value)
        {
            if (value == null) return false;
            if (value is bool) return (bool)value;
            if (PdfNumber.IsNumber(value))
            {
                double d = PdfNumber.ToDouble(value);
                return d != 0 && !double.IsNaN(d);
            }
            string s = value as string;
            if (s != null) return s.Length > 0;
            return true;
        }

        public override void ReadBlock()
        {
            while (!Eof)
            {
                int c = _decoder.ReadNextChar();
                if (c == -1)
                {
                    Eof = true;
                    return;
                }
                byte[] buffer = EnsureBuffer(BufferLength + 1);
                buffer[BufferLength++] = (byte)c;
            }
        }
    }
}
