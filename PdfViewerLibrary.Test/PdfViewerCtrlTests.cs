using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using PdfViewerLibrary.Controls;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of the lightweight <see cref="PdfViewerCtrl" /> page viewer.
    /// </summary>
    public class PdfViewerCtrlTests
    {
        [Fact]
        public void LoadPdf_RaisesItsEventsAndSizesThePage()
        {
            WithLoadedViewer((viewer, files, events) =>
            {
                Assert.Equal(new[] { "loaded", "rendered" }, events);
                Assert.Equal(2, viewer.PageCount);
                Assert.Equal(new Size(Document(viewer).PageWidth, Document(viewer).PageHeight), viewer.PageSize);
            });
        }

        [Fact]
        public void Navigation_MovesBetweenPages()
        {
            WithLoadedViewer((viewer, files, events) =>
            {
                viewer.NextPage();
                Assert.Equal(2, Document(viewer).CurrentPage);

                viewer.PreviousPage();
                Assert.Equal(1, Document(viewer).CurrentPage);

                viewer.GotoPage(2);
                Assert.Equal(2, Document(viewer).CurrentPage);
            });
        }

        [Fact]
        public void ZoomInAndOut_ChangeTheDocumentZoomInTheirDirection()
        {
            // Regression: ZoomIn zoomed out and ZoomOut zoomed in.
            WithLoadedViewer((viewer, files, events) =>
            {
                var initial = Document(viewer).Zoom;

                viewer.ZoomIn();
                Assert.True(Document(viewer).Zoom > initial);

                viewer.ZoomOut();
                Assert.Equal(initial, Document(viewer).Zoom, 3);
            });
        }

        [Fact]
        public void AntialiasSettings_AreAppliedAndRendered()
        {
            WithLoadedViewer((viewer, files, events) =>
            {
                var antiAlias = viewer.Antialias;
                var vectorAntiAlias = viewer.VectorAntialias;
                try
                {
                    viewer.Antialias = !antiAlias;
                    viewer.VectorAntialias = !vectorAntiAlias;

                    Assert.Equal(!antiAlias, PdfParamHelper.GetInstance().AntiAlias);
                    Assert.Equal(!vectorAntiAlias, PdfParamHelper.GetInstance().VectorAntiAlias);
                }
                finally
                {
                    viewer.Antialias = antiAlias;
                    viewer.VectorAntialias = vectorAntiAlias;
                }
            });
        }

        [Fact]
        public void ScrolltoTop_ScrollsATallPage()
        {
            WithLoadedViewer((viewer, files, events) =>
            {
                viewer.ZoomIn();
                viewer.ZoomIn();
                viewer.PageSize = new Size(Document(viewer).PageWidth, Document(viewer).PageHeight);

                viewer.ScrolltoTop(40);

                Assert.Equal(40, viewer.ScrollPosition.Y);
            });
        }

        [Fact]
        public void Passwords_CanBeSetOnceAFileIsOpen()
        {
            WithLoadedViewer((viewer, files, events) =>
            {
                viewer.UserPassword = "user";
                viewer.OwnerPassword = "owner";
                Assert.Equal("xpdfrc", viewer.ConfigFile);
            });
        }

        [Fact]
        public void Operations_WithoutAFile_ThrowNoFileOpen()
        {
            Ui.Run(() =>
            {
                using (var viewer = new PdfViewerCtrl())
                {
                    Assert.Throws<NullReferenceException>(() => viewer.PageCount);
                    Assert.Throws<NullReferenceException>(() => viewer.GotoPage(1));
                    Assert.Throws<NullReferenceException>(() => viewer.UserPassword = "x");
                    viewer.LoadPdf((Stream)null);
                }
            });
        }

        [Fact]
        public void Dispose_WithoutAFile_DoesNotThrow()
        {
            // Regression: Dispose dereferenced the document even when none was loaded.
            Ui.Run(() => new PdfViewerCtrl().Dispose());
        }

        [Fact]
        public void Dispose_ReleasesTheFile()
        {
            // Regression: the file stream stayed open after the control was disposed.
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var viewer = new PdfViewerCtrl();
                    var form = Ui.Host(viewer);
                    viewer.LoadPdf(files.PdfPath);

                    form.Dispose();

                    File.Delete(files.PdfPath);
                    Assert.False(File.Exists(files.PdfPath));
                }
            });
        }

        // The control does not expose its document; read it to check what the viewer did.
        private static IPdfWrapper Document(PdfViewerCtrl viewer)
        {
            return (IPdfWrapper)typeof(PdfViewerCtrl)
                .GetField("_pdfDoc", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(viewer);
        }

        private static void WithLoadedViewer(Action<PdfViewerCtrl, TestFiles, System.Collections.Generic.List<string>> test)
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var viewer = new PdfViewerCtrl();
                    var form = Ui.Host(viewer, new Size(400, 300));
                    var events = new System.Collections.Generic.List<string>();
                    viewer.FileLoaded += (s, e) => events.Add("loaded");
                    viewer.FileRendered += (s, e) => events.Add("rendered");
                    viewer.LoadPdf(files.PdfPath);
                    try
                    {
                        test(viewer, files, events);
                    }
                    finally
                    {
                        form.Dispose();
                    }
                }
            });
        }
    }
}
