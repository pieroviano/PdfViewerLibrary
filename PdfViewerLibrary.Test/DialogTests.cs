using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using NSubstitute;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.Forms;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of the dialogs: search, password, about, current view and JPEG export.
    /// </summary>
    public class DialogTests
    {
        [Fact]
        public void Search_SendsTheOptionsOfTheDialogToTheCallback()
        {
            Ui.Run(() =>
            {
                var calls = new List<SearchArgs>();
                using (var search = new Search((s, e) =>
                       {
                           calls.Add(e);
                           e.ReturnValue = 1;
                       }))
                {
                    Ui.ShowOffScreen(search);
                    Ui.Find<TextBox>(search, "txtSearch").Text = "alpha";
                    Ui.Find<CheckBox>(search, "chkMatchCase").Checked = true;
                    Ui.Find<CheckBox>(search, "chkFullSearch").Checked = false;
                    Ui.Find<CheckBox>(search, "chkSearchUp").Checked = true;
                    Ui.Find<CheckBox>(search, "chkWholeWord").Checked = true;

                    Ui.Find<Button>(search, "btnSearch").PerformClick();
                    Ui.Find<Button>(search, "btnSearchNext").PerformClick();
                    Ui.Find<Button>(search, "btnSearchNext").PerformClick();

                    Assert.Equal(3, calls.Count);
                    var first = calls[0];
                    Assert.Equal("alpha", first.Text);
                    Assert.True(first.FromBegin);
                    Assert.True(first.Exact);
                    Assert.False(first.WholeDoc);
                    Assert.False(first.FindNext);
                    Assert.True(first.Up);
                    Assert.True(first.WholeWord);
                    // The first "next" still starts from the beginning; the following ones continue.
                    Assert.True(calls[1].FindNext);
                    Assert.True(calls[1].FromBegin);
                    Assert.False(calls[2].FromBegin);
                }
            });
        }

        [Fact]
        public void Search_EnterAndF3_SearchAndSearchNext()
        {
            Ui.Run(() =>
            {
                var calls = new List<SearchArgs>();
                using (var search = new Search((s, e) =>
                       {
                           calls.Add(e);
                           e.ReturnValue = 1;
                       }))
                {
                    Ui.ShowOffScreen(search);

                    search.HookManager_KeyUp(search, new KeyEventArgs(Keys.Return));
                    search.HookManager_KeyUp(search, new KeyEventArgs(Keys.F3));
                    search.HookManager_KeyUp(search, new KeyEventArgs(Keys.A));

                    Assert.Equal(2, calls.Count);
                    Assert.False(calls[0].FindNext);
                    Assert.True(calls[1].FindNext);
                    search.Close();
                }
            });
        }

        [Fact]
        public void Password_AcceptReturnsTheTypedPasswords()
        {
            Ui.Run(() =>
            {
                using (var password = new Password())
                {
                    // Shown modally, as the viewer does: closing a modeless form would dispose its text boxes.
                    var seen = Ui.WhenShown<Password>(dialog =>
                    {
                        Ui.Find<TextBox>(dialog, "txtUserPwd").Text = "user";
                        Ui.Find<TextBox>(dialog, "txtOwnPwd").Text = "owner";
                        Ui.Find<Button>(dialog, "cmdAccept").PerformClick();
                    });

                    Assert.Equal(DialogResult.OK, password.ShowDialog());
                    Assert.True(seen());
                    Assert.Equal("user", password.UserPassword);
                    Assert.Equal("owner", password.OwnerPassword);
                }
            });
        }

        [Fact]
        public void About_ShowsTheAssemblyInformation()
        {
            Ui.Run(() =>
            {
                using (var about = new About())
                {
                    var assembly = typeof(About).Assembly;
                    Ui.ShowOffScreen(about);

                    Assert.Equal("Version " + assembly.GetName().Version, Ui.Find<Label>(about, "labelVersion").Text);
                    Assert.Equal(about.AssemblyProduct, Ui.Find<Label>(about, "labelProductName").Text);
                    Assert.Equal(about.AssemblyCompany, Ui.Find<Label>(about, "labelCompanyName").Text);
                    Assert.Equal(about.AssemblyCopyright, Ui.Find<Label>(about, "labelCopyright").Text);
                    Assert.Equal(about.AssemblyDescription, Ui.Find<TextBox>(about, "textBoxDescription").Text);
                    Assert.EndsWith(about.AssemblyTitle, about.Text);
                    Assert.False(string.IsNullOrEmpty(about.AssemblyTitle));
                }
            });
        }

        [Fact]
        public void CurrentView_DrawsTheViewRectangleScaledToThePicture()
        {
            Ui.Run(() =>
            {
                using (var view = new CurrentViewForm())
                {
                    Ui.ShowOffScreen(view);

                    // Regression: the scale stayed 0, so the picture collapsed to nothing.
                    view.FormSize = new Size(200, 100);
                    view.CurrentView = new Rectangle(10, 20, 50, 30);

                    var picture = Ui.Find<PictureBox>(view, "pictureBox");
                    Assert.Equal(new Size(200, 100), picture.Size);
                    Assert.Equal(2f, view.Factor);
                    Assert.Equal(new Rectangle(10, 20, 50, 30), view.CurrentView);
                    var image = (Bitmap)picture.Image;
                    Assert.Equal(Color.Blue.ToArgb(), image.GetPixel(10, 25).ToArgb());
                    Assert.Equal(Color.White.ToArgb(), image.GetPixel(30, 35).ToArgb());
                }
            });
        }

        [Fact]
        public void CurrentView_ResizingKeepsTheAspectRatio()
        {
            Ui.Run(() =>
            {
                using (var view = new CurrentViewForm())
                {
                    Ui.ShowOffScreen(view);
                    view.FormSize = new Size(200, 100);
                    var picture = Ui.Find<PictureBox>(view, "pictureBox");

                    view.Width += 100;

                    Assert.Equal(picture.Width / 2, picture.Height);
                }
            });
        }

        [Fact]
        public void ExportJpg_LimitsThePageRangeToTheDocument()
        {
            WithExportDialog(3, (dialog, document) =>
            {
                Assert.Equal(3, Ui.Find<NumericUpDown>(dialog, "udTopage").Maximum);
                Assert.Equal(3, Ui.Find<NumericUpDown>(dialog, "udTopage").Value);
                Assert.Equal(2, Ui.Find<NumericUpDown>(dialog, "udFromPage").Maximum);
                Assert.Equal(@"c:\out\page.jpg", Ui.Find<TextBox>(dialog, "txtFileName").Text);
            });
        }

        [Fact]
        public void ExportJpg_AllPages_ExportsTheWholeDocumentWithAPagePattern()
        {
            WithExportDialog(3, (dialog, document) =>
            {
                Ui.Find<NumericUpDown>(dialog, "udResolution").Value = 100;
                Ui.Find<NumericUpDown>(dialog, "udQuality").Value = 70;

                Ui.Find<Button>(dialog, "btnExport").PerformClick();

                document.Received().ExportJpg(@"c:\out\page-page%d.jpg", 1, 3, 100d, 70);
                Assert.False(Ui.Find<Button>(dialog, "btnExport").Enabled);
            });
        }

        [Fact]
        public void ExportJpg_PageRange_ExportsTheChosenPages()
        {
            WithExportDialog(3, (dialog, document) =>
            {
                Ui.Find<RadioButton>(dialog, "optFromPage").Checked = true;
                Assert.True(Ui.Find<NumericUpDown>(dialog, "udFromPage").Enabled);
                Ui.Find<NumericUpDown>(dialog, "udFromPage").Value = 2;
                Ui.Find<NumericUpDown>(dialog, "udTopage").Value = 3;

                Ui.Find<Button>(dialog, "btnExport").PerformClick();

                document.Received().ExportJpg(@"c:\out\page-page%d.jpg", 2, 3,
                    Arg.Any<double>(), Arg.Any<int>());
            });
        }

        [Fact]
        public void ExportJpg_CurrentPage_ExportsOnlyTheCurrentPage()
        {
            WithExportDialog(3, (dialog, document) =>
            {
                document.CurrentPage.Returns(2);
                Ui.Find<RadioButton>(dialog, "optPrintCurrent").Checked = true;
                Assert.False(Ui.Find<NumericUpDown>(dialog, "udFromPage").Enabled);

                Ui.Find<Button>(dialog, "btnExport").PerformClick();

                document.Received().ExportJpg(@"c:\out\page-page%d.jpg", 2, 2,
                    Arg.Any<double>(), Arg.Any<int>(), -1);
            });
        }

        [Fact]
        public void ExportJpg_ReportsProgressAndClosesWhenCancelled()
        {
            WithExportDialog(4, (dialog, document) =>
            {
                Ui.Find<Button>(dialog, "btnExport").PerformClick();
                var progress = new ExportJpgProgressArgs(4, 3);

                document.ExportJpgProgress += Raise.EventWith(document, progress);

                Assert.True(progress.ReturnValue);
                Assert.Equal(4, Ui.Find<ProgressBar>(dialog, "pgBar").Maximum);
                Assert.Equal(3, Ui.Find<ProgressBar>(dialog, "pgBar").Value);

                Ui.Find<Button>(dialog, "btnCancel").PerformClick();
                document.Received().CancelJpgExport();
                Assert.False(Ui.Find<Button>(dialog, "btnCancel").Enabled);

                document.ExportJpgFinished += Raise.Event();

                Assert.True(dialog.IsDisposed || !dialog.Visible);
            });
        }

        [Fact]
        public void ExportJpg_CancelBeforeExporting_ClosesTheDialog()
        {
            WithExportDialog(2, (dialog, document) =>
            {
                Ui.Find<Button>(dialog, "btnCancel").PerformClick();

                Assert.True(dialog.IsDisposed || !dialog.Visible);
                document.DidNotReceive().CancelJpgExport();
            });
        }

        private static void WithExportDialog(int pageCount, Action<ExportJpg, IPdfWrapper> test)
        {
            Ui.Run(() =>
            {
                var document = Substitute.For<IPdfWrapper>();
                document.PageCount.Returns(pageCount);
                using (var dialog = new ExportJpg(document, @"c:\out\page.jpg"))
                {
                    Ui.ShowOffScreen(dialog);
                    test(dialog, document);
                }
            });
        }
    }

    /// <summary>
    /// Functional tests of the <see cref="PdfViewer" /> form, which wraps <see cref="Controls.PdfViewerControl" />.
    /// </summary>
    public class PdfViewerFormTests
    {
        [Fact]
        public void LoadPdf_ExposesTheDocumentThroughTheForm()
        {
            WithViewerForm((viewer, files) =>
            {
                var loaded = 0;
                viewer.PdfLoadCompeted += (s, e) => loaded++;
                var result = false;

                viewer.LoadPdf(files.PdfPath, true, ref result);

                Assert.True(result);
                Assert.Equal(1, loaded);
                Assert.Equal(2, viewer.PdfDocument.PageCount);
                Assert.Equal(files.PdfPath, viewer.PdfFullPath);
                Assert.Equal(2, viewer.PdfToText().Length);
                viewer.CurrentTab = viewer.Instance.TabPages.IndexOfKey("tpvText");
                Assert.Contains(TestPdfBuilder.Page1Line1, viewer.UpdateText(1));
                Assert.Contains(TestPdfBuilder.Page1Line1, viewer.PageText);
            });
        }

        [Fact]
        public void LoadPdf_ByFileName_ReturnsTheLoadedFile()
        {
            WithViewerForm((viewer, files) =>
            {
                var result = false;

                Assert.Equal(files.PdfPath, viewer.LoadPdf(ref result, files.PdfPath));
                Assert.True(result);
            });
        }

        [Fact]
        public void Streams_AreLoadedAndShown()
        {
            WithViewerForm((viewer, files) =>
            {
                using (var stream = new MemoryStream(File.ReadAllBytes(files.PdfPath)))
                {
                    Assert.True(viewer.LoadStream(stream));
                }

                using (var stream = new MemoryStream(File.ReadAllBytes(files.PdfPath)))
                {
                    Assert.True(viewer.ShowStream(stream));
                }
            });
        }

        [Fact]
        public void SavePdfAsText_WritesTheFile()
        {
            WithViewerForm((viewer, files) =>
            {
                var result = false;
                viewer.LoadPdf(files.PdfPath, true, ref result);
                viewer.PageSeparator = "#";
                var fileName = files.PathFor("form.txt");

                var text = viewer.SavePdfAsText(ref fileName);

                Assert.Equal(text, File.ReadAllText(fileName));
                Assert.Contains("#", text);
            });
        }

        [Fact]
        public void SavePdfAsText_WithoutAFileName_UsesTheSaveDirectory()
        {
            WithViewerForm((viewer, files) =>
            {
                var result = false;
                viewer.LoadPdf(files.PdfPath, true, ref result);
                viewer.SaveTextInitialDirectory = files.Directory;

                viewer.SavePdfAsText();

                Assert.True(File.Exists(files.PathFor("test.txt")));
                Assert.Equal(files.Directory, viewer.SaveTextInitialDirectory);
            });
        }

        [Fact]
        public void Properties_AreForwardedToTheViewerControl()
        {
            WithViewerForm((viewer, files) =>
            {
                var entryAssembly = viewer.EntryAssembly;
                var instance = viewer.Hinstance;
                try
                {
                    viewer.StatusStripVisible = false;
                    viewer.PdfFileName = "a.pdf";
                    viewer.PdfFullPath = @"c:\a.pdf";
                    viewer.PageSeparator = "*";
                    viewer.EntryAssembly = typeof(PdfViewerFormTests).Assembly;
                    viewer.Hinstance = new IntPtr(1234);

                    Assert.False(viewer.StatusStripVisible);
                    Assert.False(viewer.OpenVisible);
                    Assert.Equal("a.pdf", viewer.PdfFileName);
                    Assert.Equal(@"c:\a.pdf", viewer.PdfFullPath);
                    Assert.Equal("*", viewer.PageSeparator);
                    Assert.Equal(typeof(PdfViewerFormTests).Assembly, viewer.EntryAssembly);
                    Assert.Equal(new IntPtr(1234), viewer.Hinstance);
                }
                finally
                {
                    viewer.EntryAssembly = entryAssembly;
                    viewer.Hinstance = instance;
                }
            });
        }

        [Fact]
        public void PdfInitialDirectory_IsForwardedToTheViewerControl()
        {
            // Regression: the setter wrote the page separator instead.
            WithViewerForm((viewer, files) =>
            {
                var separator = viewer.PageSeparator;

                viewer.PdfInitialDirectory = files.Directory;

                Assert.Equal(files.Directory, viewer.PdfInitialDirectory);
                Assert.Equal(separator, viewer.PageSeparator);
            });
        }

        private static void WithViewerForm(Action<PdfViewer, TestFiles> test)
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                using (var viewer = new PdfViewer())
                {
                    Ui.ShowOffScreen(viewer);
                    // The open button installs global mouse hooks; keep them out of the tests.
                    viewer.OpenVisible = false;
                    test(viewer, files);
                }
            });
        }
    }
}
