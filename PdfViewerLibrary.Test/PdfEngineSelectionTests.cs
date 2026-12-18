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
        public void GetPdfWrapper_FollowsTheAssignedEngine()
        {
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                Assert.IsType<Wrapping.Managed.PdfWrapper>(wrapper);
            }

            Assert.IsType<Wrapping.Managed.PdfParam>(PdfParamHelper.GetInstance());
            Assert.IsType<Wrapping.Managed.ExportHtmlParams>(ExportHtmlParamsHelper.GetInstance());

            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                Assert.IsNotType<Wrapping.Managed.PdfWrapper>(wrapper);
            }
        }

        [Fact]
        public void GetPdfWrapper_WithAnEngine_IgnoresTheAssignedEngine()
        {
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                Assert.IsType<Wrapping.Managed.PdfWrapper>(wrapper);
            }
        }

        [Fact]
        public void LoadPdf_OfAnEncryptedDocument_NeedsAPassword()
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                var path = WriteEncrypted(files);

                Assert.Throws<SecurityException>(() => wrapper.LoadPdf(path));
            }
        }

        [Fact]
        public void LoadPdf_WithTheUserPassword_OpensTheDocument()
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                wrapper.UserPassword = EncryptedPdfBuilder.UserPassword;

                Assert.True(wrapper.LoadPdf(WriteEncrypted(files)));

                Assert.Equal(1, wrapper.PageCount);
                Assert.Equal(EncryptedPdfBuilder.Title, wrapper.Title);
            }
        }

        [Fact]
        public void LoadPdf_WithTheOwnerPassword_OpensTheDocument()
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                wrapper.OwnerPassword = EncryptedPdfBuilder.OwnerPassword;

                Assert.True(wrapper.LoadPdf(WriteEncrypted(files)));

                Assert.Equal(EncryptedPdfBuilder.Title, wrapper.Title);
            }
        }

        [Fact]
        public void LoadPdf_WithAWrongPassword_ThrowsSecurityException()
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                wrapper.UserPassword = "wrong";
                wrapper.OwnerPassword = "also wrong";

                Assert.Throws<SecurityException>(() => wrapper.LoadPdf(WriteEncrypted(files)));
            }
        }

        [Fact]
        public void LoadPdf_FromAStream_WithAPassword_OpensTheDocument()
        {
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                wrapper.UserPassword = EncryptedPdfBuilder.UserPassword;

                Assert.True(wrapper.LoadPdf(new MemoryStream(EncryptedPdfBuilder.Build())));

                Assert.Equal(EncryptedPdfBuilder.Title, wrapper.Title);
            }
        }

        [Fact]
        public void ManagedWrapper_BeforeLoading_IsEmpty()
        {
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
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
            using (var wrapper = TestFiles.Open(files.PdfPath))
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
            using (var wrapper = TestFiles.Open(files.PdfPath))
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
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                Assert.True(wrapper.LoadPdf(stream));

                Assert.False(stream.CanRead);
            }
        }

        [Fact]
        public void ManagedWrapper_LoadPdfAgain_ReplacesTheDocumentAndGoesBackToTheFirstPage()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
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
            using (var wrapper = TestFiles.Open(files.PdfPath))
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
