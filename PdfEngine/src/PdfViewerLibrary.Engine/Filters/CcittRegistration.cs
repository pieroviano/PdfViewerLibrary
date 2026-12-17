// Registration of the CCITTFaxDecode filter (see Filters/CcittFaxStream.cs, ported from pdf.js v3.11.174).
using PdfViewerLibrary.Engine.Filters;

namespace PdfViewerLibrary.Engine.Core
{
    internal static partial class BuiltIns
    {
        static partial void RegisterCcitt()
        {
            FilterFactory.Register("CCITTFaxDecode",
                ctx => new CcittFaxStream(ctx.Stream, ctx.MaybeLength ?? 0, ctx.Params));
        }
    }
}
