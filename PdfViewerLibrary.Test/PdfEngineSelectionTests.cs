using System;
using System.IO;
using System.Security;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Engine selection (<see cref="PdfWrapperCreator.Engine" /> and the application setting), password handling
    /// on every engine, and the members the managed engine does not support yet.
    /// </summary>
    public class PdfEngineSelectionTests
    {

        [Fact]
        public void Engine_IsManagedUnlessAssigned()
        {
            PdfWrapperCreator.ResetEngine();

            Assert.Equal(PdfEngineKind.Managed, PdfWrapperCreator.Engine);
        }

        [Fact]
        public void GetPdfWrapper_ByDefault_ReturnsTheManagedWrapper()
        {
            PdfWrapperCreator.ResetEngine();

            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                Assert.IsType<Wrapping.Managed.PdfWrapper>(wrapper);
            }

            Assert.IsType<Wrapping.Managed.PdfParam>(PdfParamHelper.GetInstance());
            Assert.IsType<Wrapping.Managed.ExportHtmlParams>(ExportHtmlParamsHelper.GetInstance());
        }

        [Fact]
        public void Engine_AssignedNative_WinsOverTheDefault()
        {
            try
            {
                PdfWrapperCreator.Engine = PdfEngineKind.Native;

                Assert.Equal(PdfEngineKind.Native, PdfWrapperCreator.Engine);
            }
            finally
            {
                PdfWrapperCreator.ResetEngine();
            }
        }

        [Theory]
        [InlineData("Managed", PdfEngineKind.Managed)]
        [InlineData("managed", PdfEngineKind.Managed)]
        [InlineData("Native", PdfEngineKind.Native)]
        [InlineData(" Managed ", PdfEngineKind.Managed)]
        [InlineData("7", PdfEngineKind.Managed)]
        [InlineData("1", PdfEngineKind.Managed)]
        [InlineData("+1", PdfEngineKind.Managed)]
        [InlineData(" +1", PdfEngineKind.Managed)]
        [InlineData("", PdfEngineKind.Managed)]
        [InlineData(null, PdfEngineKind.Managed)]
        public void ParseEngineSetting_AcceptsTheEngineNamesAndFallsBackToManaged(string setting, PdfEngineKind expected)
        {
            Assert.Equal(expected, PdfWrapperCreator.ParseEngineSetting(setting));
        }

        [Fact]
        public void GetPdfWrapper_FollowsTheAssignedEngine()
        {
            try
            {
                PdfWrapperCreator.Engine = PdfEngineKind.Managed;
                using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
                {
                    Assert.IsType<Wrapping.Managed.PdfWrapper>(wrapper);
                }

                Assert.IsType<Wrapping.Managed.PdfParam>(PdfParamHelper.GetInstance());
                Assert.IsType<Wrapping.Managed.ExportHtmlParams>(ExportHtmlParamsHelper.GetInstance());

                PdfWrapperCreator.Engine = PdfEngineKind.Native;
                using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
                {
                    Assert.IsNotType<Wrapping.Managed.PdfWrapper>(wrapper);
                }
            }
            finally
            {
                PdfWrapperCreator.ResetEngine();
            }
        }

        [Fact]
        public void GetPdfWrapper_WithAnEngine_IgnoresTheAssignedEngine()
        {
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(PdfEngineKind.Managed))
            {
                Assert.IsType<Wrapping.Managed.PdfWrapper>(wrapper);
            }
        }

        [Theory]
        [AllEngines]
        public void LoadPdf_OfAnEncryptedDocument_NeedsAPassword(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(engine))
            {
                var path = WriteEncrypted(files);

                Assert.Throws<SecurityException>(() => wrapper.LoadPdf(path));
            }
        }

        [Theory]
        [AllEngines]
        public void LoadPdf_WithTheUserPassword_OpensTheDocument(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(engine))
            {
                wrapper.UserPassword = EncryptedPdfBuilder.UserPassword;

                Assert.True(wrapper.LoadPdf(WriteEncrypted(files)));

                Assert.Equal(1, wrapper.PageCount);
                Assert.Equal(EncryptedPdfBuilder.Title, wrapper.Title);
            }
        }

        [Theory]
        [AllEngines]
        public void LoadPdf_WithTheOwnerPassword_OpensTheDocument(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(engine))
            {
                wrapper.OwnerPassword = EncryptedPdfBuilder.OwnerPassword;

                Assert.True(wrapper.LoadPdf(WriteEncrypted(files)));

                Assert.Equal(EncryptedPdfBuilder.Title, wrapper.Title);
            }
        }

        [Theory]
        [AllEngines]
        public void LoadPdf_WithAWrongPassword_ThrowsSecurityException(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(engine))
            {
                wrapper.UserPassword = "wrong";
                wrapper.OwnerPassword = "also wrong";

                Assert.Throws<SecurityException>(() => wrapper.LoadPdf(WriteEncrypted(files)));
            }
        }

        [Theory]
        [AllEngines]
        public void LoadPdf_FromAStream_WithAPassword_OpensTheDocument(PdfEngineKind engine)
        {
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(engine))
            {
                wrapper.UserPassword = EncryptedPdfBuilder.UserPassword;

                Assert.True(wrapper.LoadPdf(new MemoryStream(EncryptedPdfBuilder.Build())));

                Assert.Equal(EncryptedPdfBuilder.Title, wrapper.Title);
            }
        }

        [Fact]
        public void ManagedWrapper_BeforeLoading_IsEmpty()
        {
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(PdfEngineKind.Managed))
            {
                Assert.Equal(0, wrapper.PageCount);
                Assert.Equal(0, wrapper.CurrentPage);
                Assert.Empty(wrapper.Pages);
                Assert.Empty(wrapper.Outline);
                Assert.Empty(wrapper.GetLinks(1));
                Assert.Equal("", wrapper.Title);
                Assert.Equal(default(DateTime), wrapper.CreationDate);
                Assert.Equal(0, wrapper.FindDestination("x").Page);
            }
        }

        [Fact]
        public void ManagedWrapper_ClampsTheCurrentPageToTheDocument()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                wrapper.CurrentPage = 99;
                Assert.Equal(2, wrapper.CurrentPage);
                wrapper.NextPage();
                Assert.Equal(2, wrapper.CurrentPage);
                wrapper.CurrentPage = -3;
                Assert.Equal(1, wrapper.CurrentPage);
                wrapper.PreviousPage();
                Assert.Equal(1, wrapper.CurrentPage);
            }
        }

        [Fact]
        public void ManagedWrapper_PageSizeFollowsTheZoomAndTheCurrentPage()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                wrapper.Zoom = 150;
                Assert.Equal(1275, wrapper.PageWidth);
                Assert.Equal(1650, wrapper.PageHeight);

                // Page 2 is 595 x 842 points; the /Rotate of the page is not applied.
                wrapper.CurrentPage = 2;
                Assert.Equal(1239, wrapper.PageWidth);
                Assert.Equal(1754, wrapper.PageHeight);
            }
        }

        [Fact]
        public void ManagedWrapper_LoadPdfFromAStream_ClosesTheStream()
        {
            var stream = new MemoryStream(TestPdfBuilder.Build());
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(PdfEngineKind.Managed))
            {
                Assert.True(wrapper.LoadPdf(stream));

                Assert.False(stream.CanRead);
            }
        }

        [Fact]
        public void ManagedWrapper_LoadPdfAgain_ReplacesTheDocumentAndGoesBackToTheFirstPage()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                wrapper.CurrentPage = 2;
                wrapper.UserPassword = EncryptedPdfBuilder.UserPassword;
                wrapper.LoadPdf(new MemoryStream(EncryptedPdfBuilder.Build()));

                Assert.Equal(1, wrapper.PageCount);
                Assert.Equal(1, wrapper.CurrentPage);
                Assert.Equal(EncryptedPdfBuilder.Title, wrapper.Title);
            }
        }

        [Fact]
        public void ManagedWrapper_ExportMembers_AreImplemented()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                Assert.Equal(0, wrapper.PerfomLinkAction(IntPtr.Zero));
                Assert.Equal(0, wrapper.PrintToFile(files.PathFor("a.ps"), 1, 1));
                Assert.True(File.Exists(files.PathFor("a.ps")));
                Assert.Throws<ArgumentNullException>(() => wrapper.ExportHtml(files.PathFor("a.html"), 1, 1, null));
                Assert.Null(wrapper.Pages[1].GetImage(0));
            }
        }

        private static string WriteEncrypted(TestFiles files)
        {
            var path = files.PathFor("encrypted.pdf");
            File.WriteAllBytes(path, EncryptedPdfBuilder.Build());
            return path;
        }
    }
}
