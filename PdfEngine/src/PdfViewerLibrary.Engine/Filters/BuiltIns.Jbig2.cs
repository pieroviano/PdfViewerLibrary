// Registration of the JBIG2 filter (decoder ported from pdf.js v3.11.174, commit ce871674), Apache-2.0.
using PdfViewerLibrary.Engine.Filters;

namespace PdfViewerLibrary.Engine.Core
{
    internal static partial class BuiltIns
    {
        static partial void RegisterJbig2()
        {
            FilterFactory.Register("JBIG2Decode",
                ctx => new Jbig2Stream(ctx.Stream, ctx.MaybeLength, ctx.Params));
        }
    }
}
