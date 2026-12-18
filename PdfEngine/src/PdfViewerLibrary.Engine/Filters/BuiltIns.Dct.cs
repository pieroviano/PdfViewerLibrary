// Registration of the DCTDecode filter (pdf.js src/core/parser.js makeFilter, commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using PdfViewerLibrary.Engine.Filters;

namespace PdfViewerLibrary.Engine.Core
{
    internal static partial class BuiltIns
    {
        static partial void RegisterDct()
        {
            FilterFactory.Register("DCTDecode", ctx => new JpegStream(ctx.Stream, ctx.MaybeLength, ctx.Params));
        }
    }
}
