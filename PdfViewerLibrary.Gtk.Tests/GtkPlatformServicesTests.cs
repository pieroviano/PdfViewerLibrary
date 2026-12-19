using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;
using NSubstitute;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Platform;
using PdfViewerLibrary.Platform.Gtk;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The GTK implementation of the platform seam.
    /// </summary>
    public class GtkPlatformServicesTests
    {
        [Fact]
        public void Current_DefaultsToTheGtkServices_AndCanBeReplacedAndRestored()
        {
            var original = PlatformServices.Current;
            try
            {
                Assert.IsType<GtkPlatformServices>(original);

                var substitute = Substitute.For<IPlatformServices>();
                PlatformServices.Current = substitute;
                Assert.Same(substitute, PlatformServices.Current);

                PlatformServices.Current = null;
                Assert.IsType<GtkPlatformServices>(PlatformServices.Current);
            }
            finally
            {
                PlatformServices.Current = original;
            }
        }

        [Fact]
        public void WindowHandlesAreNotSupported_AndTheHookSettingsAreKept()
        {
            var services = new GtkPlatformServices();

            Assert.False(services.SupportsWindowHandles);
            services.Hinstance = new IntPtr(1234);
            services.EntryAssembly = typeof(GtkPlatformServicesTests).Assembly;
            Assert.Equal(new IntPtr(1234), services.Hinstance);
            Assert.Same(typeof(GtkPlatformServicesTests).Assembly, services.EntryAssembly);
        }

        [Fact]
        public void IsActive_WithoutAControl_IsFalse()
        {
            Assert.False(new GtkPlatformServices().IsActive(null));
        }

        [Fact]
        public void IsActive_OfAControlWithoutAForm_IsFalse()
        {
            using (var control = new Panel())
            {
                Assert.False(new GtkPlatformServices().IsActive(control));
            }
        }

        [Fact]
        public void RubberLine_IsPaintedAsAnOverlay_UntilItEnds()
        {
            var services = new GtkPlatformServices();
            using (var control = new Panel { Size = new Size(60, 40) })
            using (var bitmap = new Bitmap(60, 40))
            {
                services.DrawRubberLine(control, Color.Red, new Point(5, 20), new Point(55, 20));
                using (var g = Graphics.FromImage(bitmap))
                {
                    g.Clear(Color.White);
                    services.PaintOverlay(control, g);
                }

                Assert.True(ImageAssert.CountDarkPixels(bitmap, new Rectangle(10, 18, 40, 5)) == 0, "A red line is not dark");
                Assert.Equal(Color.FromArgb(255, 255, 0, 0), bitmap.GetPixel(30, 20));
                Assert.Equal(Color.FromArgb(255, 255, 255, 255), bitmap.GetPixel(30, 5));

                services.EndRubberLine(control);
                using (var g = Graphics.FromImage(bitmap))
                {
                    g.Clear(Color.White);
                    services.PaintOverlay(control, g);
                }

                Assert.Equal(Color.FromArgb(255, 255, 255, 255), bitmap.GetPixel(30, 20));
            }
        }

        [Fact]
        public void MouseEvents_OfThePageViewer_ReachTheHandlersInScreenCoordinates()
        {
            var services = new GtkPlatformServices();
            using (var host = new Panel { Size = new Size(300, 300) })
            using (var viewer = new PageViewer { Size = new Size(200, 200) })
            {
                host.Controls.Add(viewer);
                Point? down = null, up = null, move = null;
                MouseEventHandler onDown = (s, e) => down = e.Location;
                MouseEventHandler onUp = (s, e) => up = e.Location;
                MouseEventHandler onMove = (s, e) => move = e.Location;

                services.SubscribeMouseEvents(host, onDown, onUp, onMove);
                Raise(viewer, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, 12, 34, 0));
                Raise(viewer, "OnMouseMove", new MouseEventArgs(MouseButtons.None, 0, 56, 78, 0));
                Raise(viewer, "OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, 90, 12, 0));

                // The handlers of PdfViewerControl convert with PointToClient: it has to give the client point back.
                Assert.Equal(new Point(12, 34), viewer.PointToClient(down.Value));
                Assert.Equal(new Point(56, 78), viewer.PointToClient(move.Value));
                Assert.Equal(new Point(90, 12), viewer.PointToClient(up.Value));

                down = up = move = null;
                services.UnsubscribeMouseEvents(host, onDown, onUp, onMove);
                Raise(viewer, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, 1, 1, 0));
                Raise(viewer, "OnMouseMove", new MouseEventArgs(MouseButtons.None, 0, 2, 2, 0));
                Raise(viewer, "OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, 3, 3, 0));
                Assert.Null(down);
                Assert.Null(move);
                Assert.Null(up);
            }
        }

        [Fact]
        public void MouseEvents_OfAPageViewerInATabPageOfASplitContainerPanel_ReachTheHandlers()
        {
            var services = new GtkPlatformServices();
            using (var host = new Panel { Size = new Size(400, 300) })
            using (var split = new SplitContainer { Dock = DockStyle.Fill })
            using (var tabs = new TabControl { Dock = DockStyle.Fill })
            using (var page = new TabPage("page"))
            using (var viewer = new PageViewer { Size = new Size(200, 200) })
            {
                page.Controls.Add(viewer);
                tabs.TabPages.Add(page);
                split.Panel2.Controls.Add(tabs);
                host.Controls.Add(split);
                var downs = 0;
                MouseEventHandler onDown = (s, e) => downs++;
                MouseEventHandler none = (s, e) => { };

                services.SubscribeMouseEvents(host, onDown, none, none);
                Raise(viewer, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, 5, 5, 0));
                Assert.Equal(1, downs);

                services.UnsubscribeMouseEvents(host, onDown, none, none);
                Raise(viewer, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, 5, 5, 0));
                Assert.Equal(1, downs);
            }
        }

        [Fact]
        public void SubscribingTwice_DeliversEachEventOnce()
        {
            var services = new GtkPlatformServices();
            using (var viewer = new PageViewer { Size = new Size(200, 200) })
            {
                var count = 0;
                MouseEventHandler onDown = (s, e) => count++;
                MouseEventHandler none = (s, e) => { };

                services.SubscribeMouseEvents(viewer, onDown, none, none);
                services.SubscribeMouseEvents(viewer, onDown, none, none);
                Raise(viewer, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, 5, 5, 0));
                services.UnsubscribeMouseEvents(viewer, onDown, none, none);

                Assert.Equal(1, count);
            }
        }

        [Fact]
        public void Print_WithoutADocument_Throws_AndAnEmptyDocumentIsNotPrinted()
        {
            var services = new GtkPlatformServices();
            Assert.Throws<ArgumentNullException>(() => services.Print(null, null, new PrinterSettings()));

            var empty = Substitute.For<IPdfWrapper>();
            empty.PageCount.Returns(0);
            Assert.False(services.Print(null, empty, new PrinterSettings()));
        }

        [Theory]
        [InlineData(0, 300)]
        [InlineData(-1, 300)]
        [InlineData(72, 150)]
        [InlineData(200, 200)]
        [InlineData(600, 300)]
        public void GetPrintDpi_ClampsThePrinterResolution(int resolution, double expected)
        {
            var settings = new PrinterSettings();
            settings.DefaultPageSettings.PrinterResolution = new PrinterResolution { Kind = PrinterResolutionKind.Custom, X = resolution, Y = resolution };

            Assert.Equal(expected, GtkPlatformServices.GetPrintDpi(settings));
        }

        [Fact]
        public void FitRectangle_CentersThePageAndKeepsItsAspectRatio()
        {
            var fitted = GtkPlatformServices.FitRectangle(new Rectangle(10, 20, 400, 300), 200, 400);

            Assert.Equal(new Rectangle(135, 20, 150, 300), fitted);
        }

        [Fact]
        public void FitRectangle_WithAnEmptySource_ReturnsTheBounds()
        {
            var bounds = new Rectangle(1, 2, 30, 40);

            Assert.Equal(bounds, GtkPlatformServices.FitRectangle(bounds, 0, 0));
        }

        [Fact]
        public void GetPrintRectangle_APortraitA4Page_PrintsAtItsPhysicalSize()
        {
            var rectangle = GtkPlatformServices.GetPrintRectangle(595, 842, new Rectangle(0, 0, 827, 1169), 0, 0);

            Assert.Equal(new Rectangle(0, 0, 826, 1169), rectangle);
            Assert.False(GtkPlatformServices.IsLandscape(595, 842));
        }

        [Fact]
        public void GetPrintRectangle_ALandscapePage_KeepsItsOrientationAndSize()
        {
            var rectangle = GtkPlatformServices.GetPrintRectangle(842, 595, new Rectangle(0, 0, 1169, 827), 0, 0);

            Assert.Equal(new Rectangle(0, 0, 1169, 826), rectangle);
            Assert.True(GtkPlatformServices.IsLandscape(842, 595));
        }

        [Fact]
        public void GetPrintRectangle_StartsAtThePageOriginMinusTheHardMargin()
        {
            var rectangle = GtkPlatformServices.GetPrintRectangle(72, 72, new Rectangle(0, 0, 827, 1169), 20, 30);

            Assert.Equal(new Rectangle(-20, -30, 100, 100), rectangle);
        }

        [Fact]
        public void GetPrintRectangle_APageLargerThanThePaper_IsShrunkToFit()
        {
            var rectangle = GtkPlatformServices.GetPrintRectangle(1440, 720, new Rectangle(0, 0, 1000, 1000), 0, 0);

            Assert.Equal(new Rectangle(0, 250, 1000, 500), rectangle);
        }

        [Fact]
        public void Padding_CanBeReadFromTheTextOfTheResources()
        {
            var converter = System.ComponentModel.TypeDescriptor.GetConverter(typeof(Padding));

            Assert.Equal(new Padding(3, 4, 5, 6), converter.ConvertFromInvariantString("3, 4, 5, 6"));
            // As in WinForms, which accepts only the four-value form.
            Assert.Throws<ArgumentException>(() => converter.ConvertFromInvariantString("7"));
            Assert.Equal("3, 4, 5, 6", converter.ConvertToInvariantString(new Padding(3, 4, 5, 6)));
        }

        [Fact]
        public void MaskPassword_UsesThePasswordCharacter_AndAcceptReturnLeavesTheBoxUnchanged()
        {
            var services = new GtkPlatformServices();
            using (var box = new TextBox { Multiline = true })
            {
                var mask = box.PasswordChar;
                services.AcceptReturnInMultiline(box);
                Assert.Equal(mask, box.PasswordChar);
                Assert.True(box.Multiline);

                services.MaskPassword(box);
                Assert.Equal('\u25CF', box.PasswordChar);
            }
        }

        [Fact]
        public void SubscribeSelectionCommitted_ReportsOnlyTheChangesAfterTheSubscription()
        {
            var services = new GtkPlatformServices();
            using (var combo = new ComboBox())
            {
                combo.Items.Add("a");
                combo.Items.Add("b");
                combo.Items.Add("c");
                combo.SelectedIndex = 0;
                var calls = 0;

                services.SubscribeSelectionCommitted(combo, (s, e) => calls++);
                Assert.Equal(0, calls);

                combo.SelectedIndex = 2;
                Assert.Equal(1, calls);
            }
        }

        [Fact]
        public void IsDroppedDown_FollowsTheDropDownEvents_OfSubscribedCombosOnly()
        {
            var services = new GtkPlatformServices();
            using (var combo = new ComboBox())
            using (var other = new ComboBox())
            {
                Assert.False(services.IsDroppedDown(combo));
                services.SubscribeSelectionCommitted(combo, (s, e) => { });
                Assert.False(services.IsDroppedDown(combo));

                RaiseCombo(combo, "OnDropDown");
                Assert.True(services.IsDroppedDown(combo));
                Assert.False(services.IsDroppedDown(other));

                RaiseCombo(combo, "OnDropDownClosed");
                Assert.False(services.IsDroppedDown(combo));
            }
        }

        [Fact]
        public void GetResizeSource_IsThePageView_AndFormsCannotBeShownOnWorkerThreads()
        {
            var services = new GtkPlatformServices();
            using (var viewer = new Panel())
            using (var page = new Panel())
            {
                Assert.Same(page, services.GetResizeSource(viewer, page));
            }

            Assert.False(services.CanShowFormsOnWorkerThreads);
        }

        [Fact]
        public void DrawImageSection_WithAClip_PaintsOnlyTheVisibleSlice()
        {
            var services = new GtkPlatformServices();
            var clip = new Rectangle(10, 10, 5, 5);
            using (var image = new Bitmap(20, 20))
            using (var clipped = new Bitmap(30, 30))
            using (var plain = new Bitmap(30, 30))
            {
                using (var g = Graphics.FromImage(image))
                {
                    g.Clear(Color.Red);
                }

                foreach (var target in new[] { clipped, plain })
                {
                    using (var g = Graphics.FromImage(target))
                    {
                        g.Clear(Color.White);
                    }
                }

                using (var g = Graphics.FromImage(clipped))
                {
                    g.SetClip(clip);
                    services.DrawImageSection(g, image, new Rectangle(5, 5, 20, 20), new Rectangle(0, 0, 20, 20));
                }

                using (var g = Graphics.FromImage(plain))
                {
                    g.DrawImage(image, new Rectangle(5, 5, 20, 20), new Rectangle(0, 0, 20, 20), GraphicsUnit.Pixel);
                }

                for (var y = 0; y < 30; y++)
                {
                    for (var x = 0; x < 30; x++)
                    {
                        var expected = clip.Contains(x, y) ? plain.GetPixel(x, y) : Color.White;
                        Assert.Equal(expected.ToArgb(), clipped.GetPixel(x, y).ToArgb());
                    }
                }

                Assert.Equal(Color.Red.ToArgb(), clipped.GetPixel(12, 12).ToArgb());
            }
        }

        [Fact]
        public void DrawImageSection_OutsideTheClip_PaintsNothing()
        {
            var services = new GtkPlatformServices();
            using (var image = new Bitmap(10, 10))
            using (var target = new Bitmap(30, 30))
            {
                using (var g = Graphics.FromImage(target))
                {
                    g.Clear(Color.White);
                    g.SetClip(new Rectangle(20, 20, 5, 5));
                    services.DrawImageSection(g, image, new Rectangle(0, 0, 10, 10), new Rectangle(0, 0, 10, 10));
                }

                Assert.Equal(Color.White.ToArgb(), target.GetPixel(5, 5).ToArgb());
            }
        }

        private static void RaiseCombo(ComboBox combo, string method)
        {
            var info = typeof(ComboBox).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(info);
            info.Invoke(combo, new object[] { EventArgs.Empty });
        }

        private static void Raise(Control control, string method, MouseEventArgs args)
        {
            var info = typeof(Control).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(info);
            info.Invoke(control, new object[] { args });
        }
    }
}
