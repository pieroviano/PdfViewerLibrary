using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PdfViewerLibrary.Enums;
using Xunit.Sdk;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The engines the functional tests run against. When the managed engine learns a capability, add it to the
    /// matching list below (or to <see cref="All" />) and the theories pick it up.
    /// </summary>
    public static class TestEngines
    {
        /// <summary>Engines that implement loading, metadata, page sizes, outline, links and navigation state.</summary>
        public static readonly PdfEngineKind[] All = { PdfEngineKind.Native, PdfEngineKind.Managed };

        /// <summary>Engines that can render, extract text, search and export text and JPEG.</summary>
        public static readonly PdfEngineKind[] Rendering = { PdfEngineKind.Native, PdfEngineKind.Managed };
    }

    /// <summary>Runs a theory once per engine of <see cref="TestEngines.All" />.</summary>
    public sealed class AllEnginesAttribute : DataAttribute
    {
        public override IEnumerable<object[]> GetData(MethodInfo testMethod)
        {
            return TestEngines.All.Select(engine => new object[] { engine });
        }
    }

    /// <summary>Runs a theory once per engine of <see cref="TestEngines.Rendering" />.</summary>
    public sealed class RenderingEnginesAttribute : DataAttribute
    {
        public override IEnumerable<object[]> GetData(MethodInfo testMethod)
        {
            return TestEngines.Rendering.Select(engine => new object[] { engine });
        }
    }
}
