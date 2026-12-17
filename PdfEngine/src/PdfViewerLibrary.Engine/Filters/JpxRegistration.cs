// Registers the JPXDecode filter. See JpxStream.cs for the port notes.
using PdfViewerLibrary.Engine.Filters;

namespace PdfViewerLibrary.Engine.Core
{
    internal static partial class BuiltIns
    {
        static partial void RegisterJpx()
        {
            FilterFactory.Register("JPXDecode", ctx => new JpxStream(ctx.Stream, ctx.MaybeLength ?? 0, ctx.Params));
        }
    }
}
