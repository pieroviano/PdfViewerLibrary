using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Forms;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of <see cref="PdfViewerControl" />, driven through its public API, its tool strip
    /// and its dialogs, hosted in an off-screen form.
    /// </summary>
    public class PdfViewerControlTests
    {
#if !GTK
        private const int WmKeyDown = 0x0100;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
#endif

        // Presses Enter in the text box of a tool strip item the way the window would.
        private static void PressEnter(ToolStripTextBox box)
        {
#if GTK
            // The layer's strip text box is not backed by a TextBox: GTK's Return keyval (0xff0d) goes to the handler of its entry.
            var handler = box.GetType().GetMethod("HandleEntryKeyPressed", BindingFlags.Instance | BindingFlags.NonPublic);
            handler.Invoke(box, new object[] { 0xff0du, 36u, Enum.ToObject(handler.GetParameters()[2].ParameterType, 0) });
#else
            SendMessage(box.TextBox.Handle, WmKeyDown, (IntPtr)Keys.Return, IntPtr.Zero);
#endif
        }

        // What the control shows on screen.
        private static Bitmap Snapshot(Control control)
        {
#if GTK
            return Ui.Capture(control);
#else
            var bitmap = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            return bitmap;
#endif
        }

        [Fact]
        public void LoadPdf_ShowsTheFirstPageTheOutlineAndOneThumbnailPerPage()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                Assert.Equal(1, viewer.PdfDocument.CurrentPage);
                Assert.Equal(files.PdfPath, viewer.PdfFullPath);
                Assert.Equal("test.pdf", Path.GetFileName(viewer.PdfFileName));
                Assert.Equal(files.Directory, viewer.PdfInitialDirectory);
                Assert.EndsWith(TestPdfBuilder.Title, viewer.Text);
                Assert.Equal("1/2", Ui.FindItem(viewer.ToolStrip, "txtPage").Text);

                var outline = Ui.Find<TreeView>(viewer, "tvwOutline");
                Assert.Equal(new[] { TestPdfBuilder.OutlineIntroduction, TestPdfBuilder.OutlineChapterTwo },
                    outline.Nodes.Cast<TreeNode>().Select(n => n.Text));
                // Children are loaded on demand: a placeholder marks the node as expandable.
                Assert.Equal(1, outline.Nodes[0].Nodes.Count);

                var thumbnails = Ui.Find<ListView>(viewer, "listView2");
                Assert.Equal(new[] { "1", "2" }, thumbnails.Items.Cast<ListViewItem>().Select(i => i.Text));
            });
        }

        [Fact]
        public void LoadPdf_RaisesPdfLoadCompeted()
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var viewer = NewViewer(out var form);
                    var raised = 0;
                    viewer.PdfLoadCompeted += (s, e) => raised++;
                    var result = false;

                    viewer.LoadPdf(files.PdfPath, true, ref result);

                    Assert.True(result);
                    Assert.Equal(1, raised);
                    CloseSettled(viewer, form);
                }
            });
        }

        [Fact]
        public void LoadPdf_OfAFileThatIsNotAPdf_FailsWithoutADocument()
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var viewer = NewViewer(out var form);
                    var notPdf = files.PathFor("notes.pdf");
                    File.WriteAllText(notPdf, "plain text");
                    var result = true;

                    viewer.LoadPdf(notPdf, true, ref result);

                    Assert.False(result);
                    Assert.Null(viewer.PdfDocument);
                    CloseSettled(viewer, form);
                }
            });
        }

        [Fact]
        public void LoadPdf_ByFileName_LoadsThatFile()
        {
            // Regression: the overload ignored its file name and loaded PdfFileName instead.
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var viewer = NewViewer(out var form);
                    var result = false;

                    var name = viewer.LoadPdf(ref result, files.PdfPath);

                    Assert.True(result);
                    Assert.Equal(files.PdfPath, name);
                    Assert.Equal(2, viewer.PdfDocument.PageCount);
                    CloseSettled(viewer, form);
                }
            });
        }

        [Fact]
        public void NextAndPreviousButtons_MoveBetweenPages()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                Ui.FindItem(viewer.ToolStrip, "tsbNext").PerformClick();
                Assert.Equal(2, viewer.PdfDocument.CurrentPage);
                Assert.Equal("2/2", Ui.FindItem(viewer.ToolStrip, "txtPage").Text);

                Ui.FindItem(viewer.ToolStrip, "tsbPrev").PerformClick();
                Assert.Equal(1, viewer.PdfDocument.CurrentPage);
                Assert.Equal("1/2", Ui.FindItem(viewer.ToolStrip, "txtPage").Text);
            });
        }

        [Fact]
        public void PageBox_GoesToThePageTypedWhenEnterIsPressed()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                var pageBox = (ToolStripTextBox)Ui.FindItem(viewer.ToolStrip, "txtPage");

                pageBox.Text = "2";
                PressEnter(pageBox);
                Assert.Equal(2, viewer.PdfDocument.CurrentPage);

                // A page outside the document is ignored.
                pageBox.Text = "9";
                PressEnter(pageBox);
                Assert.Equal(2, viewer.PdfDocument.CurrentPage);
            });
        }

        [Fact]
        public void ZoomButtons_ChangeTheZoom()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                var initial = viewer.PdfDocument.Zoom;

                ClickAndWaitForRender(viewer, "toolStripButton1");
                var zoomedIn = viewer.PdfDocument.Zoom;

                ClickAndWaitForRender(viewer, "toolStripButton2");

                Assert.True(zoomedIn > initial);
                Assert.Equal(initial, viewer.PdfDocument.Zoom, 3);
            });
        }

        [Fact]
        public void FitWidthButton_FitsThePageToTheView()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                ClickAndWaitForRender(viewer, "toolStripButton1");
                var zoomedIn = viewer.PdfDocument.Zoom;

                ClickAndWaitForRender(viewer, "toolStripButton3");

                Assert.True(viewer.PdfDocument.Zoom < zoomedIn);
            });
        }

        [Fact]
        public void ResizingTheForm_RefitsThePage()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                Settle(viewer);
                var before = viewer.PdfDocument.Zoom;
                var rendered = false;
                viewer.PdfDocument.RenderFinished += (s, e) => rendered = true;

                form.ClientSize = new Size(form.ClientSize.Width + 400, form.ClientSize.Height);
                Ui.PumpUntil(() => rendered && !viewer.PdfDocument.IsBusy);

                Assert.True(viewer.PdfDocument.Zoom > before);
            });
        }

        [Fact]
        public void AntialiasButtons_ToggleTheRenderingSettings()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                var parameters = PdfParamHelper.GetInstance();
                var antiAlias = parameters.AntiAlias;
                var vectorAntiAlias = parameters.VectorAntiAlias;
                try
                {
                    var antialiasButton = (ToolStripButton)Ui.FindItem(viewer.ToolStrip, "tsbAntialias");
                    var vectorButton = (ToolStripButton)Ui.FindItem(viewer.ToolStrip, "tsbVectorAntialias");
                    // The buttons are hidden on load; a hidden item ignores clicks.
                    antialiasButton.Visible = true;
                    vectorButton.Visible = true;

                    antialiasButton.PerformClick();
                    vectorButton.PerformClick();

                    Assert.Equal(!antiAlias, parameters.AntiAlias);
                    Assert.Equal(!vectorAntiAlias, parameters.VectorAntiAlias);
                    Assert.Equal(parameters.AntiAlias, antialiasButton.Checked);
                    Assert.Equal(parameters.VectorAntiAlias, vectorButton.Checked);
                }
                finally
                {
                    parameters.AntiAlias = antiAlias;
                    parameters.VectorAntiAlias = vectorAntiAlias;
                }
            });
        }

        [Fact]
        public void WordListButton_ListsTheWordsOfTheCurrentPage()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                Ui.FindItem(viewer.ToolStrip, "toolStripButton4").PerformClick();

                var words = Ui.Find<ListView>(viewer, "listView1").Items.Cast<ListViewItem>().ToList();
                var alpha = words.Single(i => i.SubItems[1].Text == "Alpha");
                Assert.Contains("Helvetica", alpha.SubItems[2].Text);
                Assert.Equal("24", alpha.SubItems[3].Text);
            });
        }

        [Fact]
        public void ImagesButton_ListsNoImagesForAPageWithoutImages()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                var images = Ui.Find<PdfImagesThumbView>(viewer, "pdfImagesThumbView1");
                images.Items.Add("stale");

                Ui.FindItem(Ui.Find<ToolStrip>(viewer, "tsImages"), "tsImagesUpdate").PerformClick();

                Assert.Empty(images.Items);
            });
        }

        [Fact]
        public void TextTab_ShowsTheTextOfTheCurrentPage()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                // The text is only extracted while the document is not busy rendering thumbnails.
                Ui.PumpUntil(() => !viewer.PdfDocument.IsBusy);
                viewer.CurrentTab = TextTabIndex(viewer);
                Ui.Pump();

                Assert.Contains(TestPdfBuilder.Page1Line1, viewer.PageText);

                Ui.PumpUntil(() => !viewer.PdfDocument.IsBusy);
                Ui.FindItem(viewer.ToolStrip, "tsbNext").PerformClick();
                Assert.Contains(TestPdfBuilder.Page2Line1, viewer.PageText);
                Assert.Contains(TestPdfBuilder.Page2Line2, viewer.UpdateText(2));
            });
        }

        [Fact]
        public void PdfToText_ReturnsTheTextOfEachPage()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                var pages = viewer.PdfToText();

                Assert.Equal(2, pages.Length);
                Assert.Contains(TestPdfBuilder.Page1Line2, pages[0]);
                Assert.Contains(TestPdfBuilder.Page2Line1, pages[1]);
            });
        }

        [Fact]
        public void SavePdfAsText_WritesThePagesJoinedByTheSeparatorAndClosesTheForm()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                var closed = false;
                form.FormClosed += (s, e) => closed = true;
                viewer.PageSeparator = "<page>";
                var fileName = files.PathFor(Path.Combine("out", "text.txt"));

                var text = viewer.SavePdfAsText(ref fileName);

                Assert.Equal(text, File.ReadAllText(fileName));
                Assert.Contains(TestPdfBuilder.Page1Line1 + "\r\n" + TestPdfBuilder.Page1Line2, text);
                Assert.Equal(2, text.Split(new[] { "<page>" }, StringSplitOptions.None).Length);
                Assert.True(closed);
            });
        }

        [Fact]
        public void SavePdfAsText_WithoutAFileName_UsesThePdfNameInTheSaveDirectory()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                viewer.SaveTextInitialDirectory = files.PathFor("texts");

                viewer.SavePdfAsText();

                Assert.True(File.Exists(Path.Combine(files.PathFor("texts"), "test.txt")));
            });
        }

        [Fact]
        public void SaveAsText_ExportsTheDocumentText()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                var fileName = files.PathFor("export.txt");

                viewer.SaveAsText(fileName);

                Assert.Contains(TestPdfBuilder.Page1Line1, File.ReadAllText(fileName));
            });
        }

        [Fact]
        public void OpenPdfAndClosePdf_RaiseTheirEvents()
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var viewer = NewViewer(out var form);
                    string opened = null;
                    var closed = 0;
                    viewer.PdfOpened += (s, e) => opened = e.FileName;
                    viewer.PdfClosed += (s, e) => closed++;

                    viewer.OpenPdf(files.PdfPath);

                    Assert.Equal(files.PdfPath, opened);
                    Assert.Equal(2, viewer.PdfDocument.PageCount);
                    Assert.Equal(TestPdfBuilder.Title + " - " + TestPdfBuilder.Author, viewer.Text);

                    viewer.ClosePdf();

                    Assert.Equal(1, closed);
                    Assert.Null(viewer.PdfDocument);
                    CloseSettled(viewer, form);
                }
            });
        }

        [Fact]
        public void OpenPdf_FromAStream_LoadsTheDocument()
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                using (var stream = new MemoryStream(File.ReadAllBytes(files.PdfPath)))
                {
                    var viewer = NewViewer(out var form);
                    string opened = null;
                    viewer.PdfOpened += (s, e) => opened = e.FileName;

                    viewer.OpenPdf(stream, "memory.pdf");

                    Assert.Equal("memory.pdf", opened);
                    Assert.Equal(new[] { "1", "2" },
                        Ui.Find<ListView>(viewer, "listView2").Items.Cast<ListViewItem>().Select(i => i.Text));
                    viewer.ClosePdf();
                    CloseSettled(viewer, form);
                }
            });
        }

        [Fact]
        public void LoadStreamAndShowStream_LoadTheDocument()
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var viewer = NewViewer(out var form);

                    using (var stream = new MemoryStream(File.ReadAllBytes(files.PdfPath)))
                    {
                        Assert.True(viewer.LoadStream(stream));
                        Assert.Equal(2, viewer.PdfDocument.PageCount);
                    }

                    using (var stream = new MemoryStream(File.ReadAllBytes(files.PdfPath)))
                    {
                        Assert.True(viewer.ShowStream(stream));
                        Assert.Equal(1, viewer.PdfDocument.CurrentPage);
                        Assert.Equal(2, Ui.Find<ListView>(viewer, "listView2").Items.Count);
                    }

                    CloseSettled(viewer, form);
                }
            });
        }

        [Fact]
        public void SearchButton_FindsTextAndGoesToItsPage()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                var seen = Ui.WhenShown<Search>(search =>
                {
                    Ui.Find<TextBox>(search, "txtSearch").Text = "gamma";
                    Ui.Find<Button>(search, "btnSearch").PerformClick();
                });

                Ui.FindItem(viewer.ToolStrip, "tsbSearch").PerformClick();

                Assert.True(seen());
                Assert.Equal(2, viewer.PdfDocument.CurrentPage);
            });
        }

        [Fact]
        public void SearchDialog_FindsAPrefixWhenWholeWordIsOff()
        {
            // Regression: the viewer always searched for whole words.
            WithLoadedViewer((viewer, form, files) =>
            {
                var seen = Ui.WhenShown<Search>(search =>
                {
                    Ui.Find<TextBox>(search, "txtSearch").Text = "gamm";
                    Ui.Find<CheckBox>(search, "chkWholeWord").Checked = false;
                    Ui.Find<CheckBox>(search, "chkFullSearch").Checked = true;
                    Ui.Find<Button>(search, "btnSearch").PerformClick();
                });

                Ui.FindItem(viewer.ToolStrip, "tsbSearch").PerformClick();

                Assert.True(seen());
                Assert.Equal(2, viewer.PdfDocument.CurrentPage);
            });
        }

        [Fact]
        public void SearchDialog_FindNextMovesToTheNextMatch()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                var seen = Ui.WhenShown<Search>(search =>
                {
                    Ui.Find<TextBox>(search, "txtSearch").Text = "Alpha";
                    Ui.Find<CheckBox>(search, "chkFullSearch").Checked = true;
                    Ui.Find<Button>(search, "btnSearch").PerformClick();
                    // The dialog's first "next" starts again from the beginning; the second one moves on.
                    Ui.Find<Button>(search, "btnSearchNext").PerformClick();
                    Ui.Find<Button>(search, "btnSearchNext").PerformClick();
                });

                Ui.FindItem(viewer.ToolStrip, "tsbSearch").PerformClick();

                Assert.True(seen());
                Assert.Equal(2, viewer.PdfDocument.CurrentPage);
            });
        }

        [Fact]
        public void AboutButton_ShowsTheLibraryVersion()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                string version = null;
                var seen = Ui.WhenShown<About>(about => version = Ui.Find<Label>(about, "labelVersion").Text);

                Ui.FindItem(viewer.ToolStrip, "tsbAbout").PerformClick();

                Assert.True(seen());
                Assert.Equal("Version " + typeof(PdfViewerControl).Assembly.GetName().Version, version);
            });
        }

        [Fact]
        public void Outline_ExpandingANodeLoadsItsChildren()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                var introduction = Ui.Find<TreeView>(viewer, "tvwOutline").Nodes[0];

                introduction.Expand();

                Assert.Equal(new[] { TestPdfBuilder.OutlineDetails },
                    introduction.Nodes.Cast<TreeNode>().Select(n => n.Text));
            });
        }

        [Fact]
        public void Outline_ClickingANodeShowsThePageTab()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                viewer.CurrentTab = TextTabIndex(viewer);
                var outlineTabs = Ui.Find<TabControl>(viewer, "tabControl1");
                outlineTabs.SelectedIndex = 0;
                var tree = Ui.Find<TreeView>(viewer, "tvwOutline");
                Ui.Pump();
                var node = tree.Nodes[1];

                // The native tree's click detection reads the real cursor, so raise the click the way the tree does.
                typeof(TreeView).GetMethod("OnNodeMouseClick", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(tree, new object[]
                    {
                        new TreeNodeMouseClickEventArgs(node, MouseButtons.Left, 1, node.Bounds.X, node.Bounds.Y)
                    });

                Assert.Equal(0, viewer.CurrentTab);
            });
        }

        [Fact]
        public void PageView_PaintsTheRenderedPage()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                var pageView = Ui.Find<PageViewer>(viewer, "pageViewControl1");
                using (var bitmap = Snapshot(pageView))
                {

                    Assert.True(ImageAssert.CountDarkPixels(bitmap, new Rectangle(Point.Empty, bitmap.Size)) > 50);
                }
            });
        }

        [Fact]
        public void Thumbnails_AreDrawnForEachPage()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                Ui.Find<TabControl>(viewer, "tabControl1").SelectedIndex = 1;
                var thumbnails = Ui.Find<ListView>(viewer, "listView2");
                Ui.Pump();
#if GTK
                // The tab page is mapped a few frames after it is selected.
                Ui.PumpUntil(() =>
                {
                    try
                    {
                        Snapshot(thumbnails).Dispose();
                        return true;
                    }
                    catch (InvalidOperationException)
                    {
                        return false;
                    }
                });
#endif

                using (var bitmap = Snapshot(thumbnails))
                {

                    var firstItem = thumbnails.Items[0].Bounds;
                    firstItem.Intersect(new Rectangle(Point.Empty, bitmap.Size));
                    Assert.False(ImageAssert.IsUniform(bitmap, firstItem, bitmap.GetPixel(firstItem.X, firstItem.Y)));
                }
            });
        }

        [Fact]
        public void CloseButton_ReleasesTheDocumentAndClosesTheForm()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                var closed = false;
                form.FormClosed += (s, e) => closed = true;
                var thumbnails = Ui.Find<ListView>(viewer, "listView2");

                Ui.FindItem(viewer.ToolStrip, "toolStripButton5").PerformClick();

                Assert.Null(viewer.PdfDocument);
                Assert.Empty(thumbnails.Items);
                Assert.True(closed);
            });
        }

        [Fact]
        public void ClosingTheForm_ReleasesTheDocument()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                form.Close();

                Assert.Null(viewer.PdfDocument);
            });
        }

        [Fact]
        public void Properties_RoundTrip()
        {
            Ui.Run(() =>
            {
                var viewer = NewViewer(out var form);

                viewer.StatusStripVisible = false;
                viewer.PrintVisible = false;
                viewer.PageSeparator = "|";
                viewer.FileName = "name.pdf";
                viewer.Name = "viewer";
                viewer.Location = new Point(3, 4);
                viewer.Dock = DockStyle.None;
                viewer.Location = new Point(3, 4);
                viewer.PdfFullPath = @"c:\docs\a.pdf";

                Assert.False(viewer.StatusStripVisible);
                Assert.False(viewer.PrintVisible);
                Assert.False(viewer.OpenVisible);
                Assert.Equal("|", viewer.PageSeparator);
                Assert.Equal("name.pdf", viewer.FileName);
                Assert.Equal("viewer", viewer.Name);
                Assert.Equal(new Point(3, 4), viewer.Location);
                Assert.Equal(@"c:\docs\a.pdf", viewer.PdfFullPath);
                Assert.True(Ui.FindItem(viewer.ToolStrip, "toolStripButtonSaveImages").Enabled);
                Assert.Equal(4, viewer.TabPages.Count);
                Assert.Null(viewer.PdfDocument);
                CloseSettled(viewer, form);
            });
        }

        [Fact]
        public void ToolbarActions_WithoutADocument_DoNothing()
        {
            Ui.Run(() =>
            {
                var viewer = NewViewer(out var form);

                foreach (var name in new[]
                         {
                             "tsbNext", "tsbPrev", "tsbSearch", "tsbPrintAs", "tsbPrint", "toolStripButton1",
                             "toolStripButton2", "toolStripButton3", "toolStripButton4"
                         })
                {
                    Ui.FindItem(viewer.ToolStrip, name).PerformClick();
                }

                Assert.Null(viewer.PdfDocument);
                CloseSettled(viewer, form);
            });
        }

        // Waits for the threaded render, including the control's Invoke back onto this thread: clicking
        // again while that Invoke is pending deadlocks the native render lock.
        private static void ClickAndWaitForRender(PdfViewerControl viewer, string button)
        {
            // Thumbnails render on their own native threads; xpdf is not thread-safe, so a page render started
            // while they run can crash the process.
            Settle(viewer);
            var rendered = false;
            EventHandler onRendered = (s, e) => rendered = true;
            viewer.PdfDocument.RenderFinished += onRendered;
            try
            {
                Ui.FindItem(viewer.ToolStrip, button).PerformClick();
                Ui.PumpUntil(() => rendered && !viewer.PdfDocument.IsBusy);
            }
            finally
            {
                viewer.PdfDocument.RenderFinished -= onRendered;
            }
        }

        // Native render and thumbnail threads call back into the control after a render finishes. Let them
        // finish before the document is disposed: a callback after the test ends crashes the test host.
        private static void Settle(PdfViewerControl viewer)
        {
            var document = viewer.PdfDocument;
            if (document == null)
            {
                return;
            }

            var lastCallback = DateTime.UtcNow;
            EventHandler onRender = (s, e) => lastCallback = DateTime.UtcNow;
            EventHandler<Args.RenderNotifyFinishedArgs> onNotify = (s, e) => lastCallback = DateTime.UtcNow;
            document.RenderFinished += onRender;
            document.RenderNotifyFinished += onNotify;
            try
            {
                Ui.PumpUntil(() => !document.IsBusy && DateTime.UtcNow - lastCallback > TimeSpan.FromMilliseconds(500));
            }
            finally
            {
                document.RenderFinished -= onRender;
                document.RenderNotifyFinished -= onNotify;
            }
        }

        private static void CloseSettled(PdfViewerControl viewer, Form form)
        {
            Settle(viewer);
            form.Close();
        }

        private static int TextTabIndex(PdfViewerControl viewer)
        {
            return viewer.TabPages.IndexOf(Ui.Find<TabPage>(viewer, "tpvText"));
        }

        private static PdfViewerControl NewViewer(out Form form)
        {
            var viewer = new PdfViewerControl();
            form = Ui.Host(viewer);
            // The open button installs global mouse hooks; keep them out of the tests.
            viewer.OpenVisible = false;
            // Tests that edit a form close the host without answering the unsaved-changes prompt.
            viewer.PromptToSaveOnClose = false;
            return viewer;
        }

        [Fact]
        public void SettingAFieldValueThroughForm_RendersTheCurrentPageAgain()
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var path = files.PathFor("form.pdf");
                    File.WriteAllBytes(path, TestPdfBuilder.BuildForm());
                    var viewer = NewViewer(out var form);
                    var result = false;
                    viewer.LoadPdf(path, true, ref result);
                    Assert.True(result);
                    Ui.Pump();
                    try
                    {
                        var pageView = Ui.Find<PageViewer>(viewer, "pageViewControl1");
                        var wrapper = (PdfViewerLibrary.Wrapping.Managed.PdfWrapper)viewer.PdfDocument;
                        Assert.Equal(viewer.PdfDocument.CurrentPage, wrapper.RenderedPageNumber);
                        Settle(viewer);
                        var before = DrawnDarkPixels(pageView);
                        Assert.True(before > 0, "the page view shows nothing before the change");

                        viewer.Form.GetField("text").Value = "Changed by the host application";
                        Settle(viewer);

                        Assert.Equal(viewer.PdfDocument.CurrentPage, wrapper.RenderedPageNumber);
                        Assert.NotEqual(before, DrawnDarkPixels(pageView));
                    }
                    finally
                    {
                        if (!form.IsDisposed)
                        {
                            Settle(viewer);
                            CloseSettled(viewer, form);
                        }
                    }
                }
            });
        }

        [Fact]
        public void ResettingTheForm_RendersTheCurrentPageOnce()
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var path = files.PathFor("form.pdf");
                    File.WriteAllBytes(path, TestPdfBuilder.BuildForm());
                    var viewer = NewViewer(out var form);
                    var result = false;
                    viewer.LoadPdf(path, true, ref result);
                    Assert.True(result);
                    Ui.Pump();
                    try
                    {
                        var pageView = Ui.Find<PageViewer>(viewer, "pageViewControl1");
                        viewer.Form.GetField("text").Value = "Changed";
                        viewer.Form.GetField("combo").Value = "one";
                        viewer.Form.GetField("check").Checked = true;
                        Settle(viewer);
                        var before = DrawnDarkPixels(pageView);
                        Assert.True(before > 0, "the page view shows nothing before the reset");

                        var renders = 0;
                        EventHandler<Args.RenderNotifyFinishedArgs> onNotify = (s, e) => renders++;
                        viewer.PdfDocument.RenderNotifyFinished += onNotify;
                        try
                        {
                            viewer.Form.Reset();
                            Ui.Pump();
                            Settle(viewer);
                        }
                        finally
                        {
                            viewer.PdfDocument.RenderNotifyFinished -= onNotify;
                        }

                        Assert.Equal(1, renders);
                        Assert.NotEqual(before, DrawnDarkPixels(pageView));
                    }
                    finally
                    {
                        if (!form.IsDisposed)
                        {
                            Settle(viewer);
                            CloseSettled(viewer, form);
                        }
                    }
                }
            });
        }

        private static int DrawnDarkPixels(Control control)
        {
            // On GTK, Control.DrawToBitmap renders the widget at an arbitrary moment and can return a blank
            // image; Snapshot captures right after a paint.
            using (var bitmap = Snapshot(control))
            {
                return ImageAssert.CountDarkPixels(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            }
        }

        [Fact]
        public void Form_IsTheFormOfTheLoadedDocument_AndEmptyWhenItHasNone()
        {
            WithLoadedViewer((viewer, form, files) =>
            {
                Assert.NotNull(viewer.Form);
                Assert.False(viewer.Form.HasForm);
                Assert.Empty(viewer.Form.Fields);
                Assert.Same(((IPdfFormDocument) viewer.PdfDocument).Form, viewer.Form);
            });
        }

        [Fact]
        public void Form_ListsTheFieldsOfALoadedFormDocument()
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var path = files.PathFor("form.pdf");
                    File.WriteAllBytes(path, TestPdfBuilder.BuildForm());
                    var viewer = NewViewer(out var form);
                    var result = false;
                    viewer.LoadPdf(path, true, ref result);
                    Assert.True(result);
                    Ui.Pump();
                    try
                    {
                        Assert.True(viewer.Form.HasForm);
                        Assert.Equal(7, viewer.Form.Fields.Count);
                        Assert.Equal(TestPdfBuilder.FormTextValue, viewer.Form.GetField("text").Value);
                    }
                    finally
                    {
                        if (!form.IsDisposed)
                        {
                            Settle(viewer);
                            CloseSettled(viewer, form);
                        }
                    }
                }
            });
        }

        private static void WithLoadedViewer(Action<PdfViewerControl, Form, TestFiles> test)
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var viewer = NewViewer(out var form);
                    var result = false;
                    viewer.LoadPdf(files.PdfPath, true, ref result);
                    Assert.True(result);
                    Ui.Pump();
                    try
                    {
                        test(viewer, form, files);
                    }
                    finally
                    {
                        if (!form.IsDisposed)
                        {
                            Settle(viewer);
                            CloseSettled(viewer, form);
                        }
                    }
                }
            });
        }
    }
}
