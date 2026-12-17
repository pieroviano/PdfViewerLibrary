using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Xref
{
    /// <summary>Tests that touch the process-wide SecurityHandlers.Standard or open encrypted files must not run concurrently.</summary>
    [CollectionDefinition("SecurityHandlers", DisableParallelization = true)]
    public class SecurityHandlersCollection
    {
    }
}
