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
        private const string NotSupportedMessage = "Not yet supported by the managed engine";

        [Fact]
        public void Engine_IsNativeUnlessAssigned()
        {
            PdfWrapperCreator.ResetEngine();

            Assert.Equal(PdfEngineKind.Native, PdfWrapperCreator.Engine);
        }

        [Theory]
        [InlineData("Managed", PdfEngineKind.Managed)]
        [InlineData("managed", PdfEngineKind.Managed)]
        [InlineData("Native", PdfEngineKind.Native)]
        [InlineData(" Managed ", PdfEngineKind.Managed)]
        [InlineData("7", PdfEngineKind.Native)]
        [InlineData("1", PdfEngineKind.Native)]
        [InlineData("+1", PdfEngineKind.Native)]
        [InlineData(" +1", PdfEngineKind.Native)]
        [InlineData("", PdfEngineKind.Native)]
        [InlineData(null, PdfEngineKind.Native)]
        public void ParseEngineSetting_AcceptsTheEngineNamesAndFallsBackToNative(string setting, PdfEngineKind expected)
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
                Assert.Equal(1240, wrapper.PageWidth);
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
        public void ManagedWrapper_UnsupportedMembers_ThrowNotSupportedException()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                var page = wrapper.Pages[1];
                var calls = new Action[]
                {
                    () => wrapper.RenderPage(IntPtr.Zero),
                    () => wrapper.RenderPage(IntPtr.Zero, true),
                    () => wrapper.RenderPage(IntPtr.Zero, true, false),
                    () => wrapper.RenderPageThread(IntPtr.Zero, true),
                    () => wrapper.DrawPageHdc(IntPtr.Zero),
                    () => wrapper.FitToWidth(IntPtr.Zero),
                    () => wrapper.FitToHeight(IntPtr.Zero),
                    () => wrapper.PointUserToDev(new System.Drawing.PointF(1, 1)),
                    () => wrapper.PointDevToUser(new System.Drawing.PointF(1, 1)),
                    () => wrapper.FindText("a", 1, PdfSearchOrder.PdfSearchFromBegin, false, false, false, true),
                    () => wrapper.FindFirst("a", PdfSearchOrder.PdfSearchFromBegin, false, false),
                    () => wrapper.FindNext("a"),
                    () => wrapper.FindPrevious("a"),
                    () => wrapper.ExportText(files.PathFor("a.txt"), 1, 1, false, false),
                    () => wrapper.ExportJpg(files.PathFor("a.jpg"), 50),
                    () => wrapper.ExportHtml(files.PathFor("a.html"), 1, 1, null),
                    () => wrapper.PrintToFile(files.PathFor("a.ps"), 1, 1),
                    () => wrapper.PerfomLinkAction(IntPtr.Zero),
                    () => { var unused = page.Text; },
                    () => { var unused = page.TextStream; },
                    () => { var unused = page.WordList; },
                    () => { var unused = page.ImagesCount; },
                    () => page.ExtractText(new System.Drawing.Rectangle(0, 0, 10, 10)),
                    () => page.GetBitmap(72),
                    () => page.GetBitmap(72, true),
                    () => page.GetBitmap(10, 10),
                    () => page.GetBitmap(10, 10, true),
                    () => page.GetImage(0),
                    () => page.HasText(1, 1),
                    () => page.LoadThumbnail(10, 10)
                };

                foreach (var call in calls)
                {
                    var exception = Assert.Throws<NotSupportedException>(call);
                    Assert.Equal(NotSupportedMessage, exception.Message);
                }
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
