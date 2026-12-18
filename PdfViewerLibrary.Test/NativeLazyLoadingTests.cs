#pragma warning disable CS0618 // exercises the deprecated native loader
using System;
using System.Linq;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The native assemblies are only extracted and loaded when the native engine is used. The check runs in a fresh
    /// AppDomain, because other tests of the process legitimately load the native engine.
    /// </summary>
    public class NativeLazyLoadingTests
    {
        [Fact]
        public void ManagedEngine_NeverLoadsTheNativeAssemblies()
        {
            var domain = AppDomain.CreateDomain("ManagedOnly", null, AppDomain.CurrentDomain.SetupInformation);
            try
            {
                var probe = (Probe) domain.CreateInstanceAndUnwrap(typeof(Probe).Assembly.FullName, typeof(Probe).FullName);
                var result = probe.UseDefaultEngine();

                Assert.Equal(nameof(PdfEngineKind.Managed), result.Engine);
                Assert.Equal(1, result.FirstPageWidthIsPositive);
                Assert.False(result.LoaderLoaded);
                Assert.DoesNotContain(result.Assemblies, IsNativeEngineAssembly);
            }
            finally
            {
                AppDomain.Unload(domain);
            }
        }

        [Fact]
        public void NativeEngine_LoadsTheNativeAssembliesOnDemand()
        {
            var domain = AppDomain.CreateDomain("NativeOnDemand", null, AppDomain.CurrentDomain.SetupInformation);
            try
            {
                var probe = (Probe) domain.CreateInstanceAndUnwrap(typeof(Probe).Assembly.FullName, typeof(Probe).FullName);
                var result = probe.UseNativeEngine();

                Assert.False(result.LoadedBefore);
                Assert.True(result.LoaderLoaded);
                Assert.Contains(result.Assemblies, IsNativeEngineAssembly);
            }
            finally
            {
                AppDomain.Unload(domain);
            }
        }

        // PdfLibNetLibrary is a plain managed dependency; the native engine assemblies are PdfLibNet32/64[.NetCore].
        private static bool IsNativeEngineAssembly(string name)
        {
            return name.StartsWith("PdfLibNet32", StringComparison.OrdinalIgnoreCase)
                   || name.StartsWith("PdfLibNet64", StringComparison.OrdinalIgnoreCase);
        }

        [Serializable]
        public sealed class ProbeResult
        {
            public string Engine;
            public int FirstPageWidthIsPositive;
            public bool LoadedBefore;
            public bool LoaderLoaded;
            public string[] Assemblies;
        }

        public sealed class Probe : MarshalByRefObject
        {
            public ProbeResult UseDefaultEngine()
            {
                PdfWrapperCreator.ResetEngine();
                var result = new ProbeResult { Engine = PdfWrapperCreator.Engine.ToString() };
                using (var files = new TestFiles())
                using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
                {
                    Assert.True(wrapper.LoadPdf(files.PdfPath));
                    result.FirstPageWidthIsPositive = wrapper.Pages[1].Width > 0 ? 1 : 0;
                    PdfParamHelper.GetInstance();
                    ExportHtmlParamsHelper.GetInstance();
                }

                return Fill(result);
            }

            public ProbeResult UseNativeEngine()
            {
                var result = new ProbeResult { LoadedBefore = AssemblyLoader.IsLoaded };
                using (var files = new TestFiles())
                using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(PdfEngineKind.Native))
                {
                    Assert.True(wrapper.LoadPdf(files.PdfPath));
                }

                return Fill(result);
            }

            private static ProbeResult Fill(ProbeResult result)
            {
                result.LoaderLoaded = AssemblyLoader.IsLoaded;
                result.Assemblies = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).ToArray();
                return result;
            }
        }
    }
}
