// Registration of the basic stream decoders, following Parser.makeFilter in pdf.js src/core/parser.js
// (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using PdfViewerLibrary.Engine.Filters;

namespace PdfViewerLibrary.Engine.Core
{
    internal static partial class BuiltIns
    {
        /// <summary>Registers the five basic decoders (also used by tests to restore them).</summary>
        internal static void RegisterBasicFilters()
        {
            RegisterFlate();
            RegisterLzw();
            RegisterAscii85();
            RegisterAsciiHex();
            RegisterRunLength();
        }

        static partial void RegisterFlate()
        {
            FilterFactory.Register("FlateDecode", ctx =>
            {
                int length = ctx.MaybeLength ?? 0;
                // Like pdf.js, any params dictionary goes through PredictorStream (which may return the stream as is).
                BaseStream flate = new FlateStream(ctx.Stream, length);
                return ctx.Params != null ? PredictorStream.Create(flate, length, ctx.Params) : flate;
            });
        }

        static partial void RegisterLzw()
        {
            FilterFactory.Register("LZWDecode", ctx =>
            {
                int length = ctx.MaybeLength ?? 0;
                int earlyChange = 1;
                if (ctx.Params != null)
                {
                    if (ctx.Params.Has("EarlyChange"))
                    {
                        object value = ctx.Params.Get("EarlyChange");
                        earlyChange = PdfNumber.IsNumber(value) ? PdfNumber.ToInt(value) : 0;
                    }
                    return PredictorStream.Create(new LzwStream(ctx.Stream, length, earlyChange), length, ctx.Params);
                }
                return new LzwStream(ctx.Stream, length, earlyChange);
            });
        }

        static partial void RegisterAscii85()
        {
            FilterFactory.Register("ASCII85Decode", ctx => new Ascii85Stream(ctx.Stream, ctx.MaybeLength ?? 0));
        }

        static partial void RegisterAsciiHex()
        {
            FilterFactory.Register("ASCIIHexDecode", ctx => new AsciiHexStream(ctx.Stream, ctx.MaybeLength ?? 0));
        }

        static partial void RegisterRunLength()
        {
            FilterFactory.Register("RunLengthDecode", ctx => new RunLengthStream(ctx.Stream, ctx.MaybeLength ?? 0));
        }
    }
}
