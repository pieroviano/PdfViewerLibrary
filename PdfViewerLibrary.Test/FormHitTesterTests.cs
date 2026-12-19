using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NSubstitute;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Enums;
using PdfViewerLibrary.Wrapping.Managed;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>The geometry of the form filling: user space to device space, hit testing and the tab order.</summary>
    public class FormHitTesterTests : IDisposable
    {
        private readonly TestFiles _files = new TestFiles();
        private readonly List<IPdfWrapper> _open = new List<IPdfWrapper>();

        public void Dispose()
        {
            foreach (var wrapper in _open)
            {
                wrapper.Dispose();
            }

            _files.Dispose();
        }

        private IPdfWrapper Open(int rotate, double zoom, string tabs = null)
        {
            var data = TestPdfBuilder.BuildForm(objects =>
            {
                var page = objects[2].Replace("/Type /Page ", "/Type /Page /Rotate " + rotate + (tabs == null ? string.Empty : " /Tabs /" + tabs) + " ");
                objects[2] = page;
            });
            var path = _files.PathFor("form" + rotate + ".pdf");
            File.WriteAllBytes(path, data);
            var wrapper = new PdfWrapperCreator().GetPdfWrapper();
            Assert.True(wrapper.LoadPdf(path));
            wrapper.Zoom = zoom;
            _open.Add(wrapper);
            return wrapper;
        }

        private static FormWidgetInfo Info(string name, PdfFormFieldKind kind, RectangleF rect, bool hidden = false, bool readOnly = false)
        {
            var field = Substitute.For<IPdfFormField>();
            field.FullName.Returns(name);
            field.Kind.Returns(kind);
            field.IsReadOnly.Returns(readOnly);
            var widget = Substitute.For<IPdfFormWidget>();
            widget.Field.Returns(field);
            widget.Rectangle.Returns(rect);
            widget.IsHidden.Returns(hidden);
            return new FormWidgetInfo(widget);
        }

        // The text field of the fixture is (72, 680)-(272, 704) on a 612 x 792 page.
        public static IEnumerable<object[]> TextFieldRectangles()
        {
            // rotation, zoom, expected device x, y, width, height
            yield return new object[] { 0, 72.0, 72f, 88f, 200f, 24f };
            yield return new object[] { 0, 144.0, 144f, 176f, 400f, 48f };
            yield return new object[] { 90, 72.0, 680f, 72f, 24f, 200f };
            yield return new object[] { 90, 144.0, 1360f, 144f, 48f, 400f };
            yield return new object[] { 180, 72.0, 340f, 680f, 200f, 24f };
            yield return new object[] { 180, 144.0, 680f, 1360f, 400f, 48f };
            yield return new object[] { 270, 72.0, 88f, 340f, 24f, 200f };
            yield return new object[] { 270, 144.0, 176f, 680f, 48f, 400f };
        }

        [Theory]
        [MemberData(nameof(TextFieldRectangles))]
        public void ToDevice_GivesTheExactUprightRectangleForEveryRotationAndZoom(int rotate, double zoom, float x, float y, float width, float height)
        {
            var wrapper = Open(rotate, zoom);
            var form = ((IPdfFormDocument) wrapper).Form;
            var widget = new FormWidgetInfo(form.GetField("text").Widgets.Single());
            var tester = new FormHitTester(wrapper.PointUserToDev);

            var rectangle = tester.ToDevice(widget);

            Assert.Equal(new RectangleF(x, y, width, height), rectangle);
        }

        [Theory]
        [MemberData(nameof(TextFieldRectangles))]
        public void HitTest_FindsTheWidgetInsideItsDeviceRectangleOnly(int rotate, double zoom, float x, float y, float width, float height)
        {
            var wrapper = Open(rotate, zoom);
            var form = ((IPdfFormDocument) wrapper).Form;
            var widgets = form.GetWidgets(1).Select(w => new FormWidgetInfo(w)).ToList();
            var tester = new FormHitTester(wrapper.PointUserToDev);

            var inside = tester.HitTest(widgets, new PointF(x + width / 2, y + height / 2));
            var corner = tester.HitTest(widgets, new PointF(x + 0.5f, y + 0.5f));
            var outside = tester.HitTest(widgets, new PointF(x - 1, y + height / 2));
            var below = tester.HitTest(widgets, new PointF(x + width / 2, y + height + 1));

            Assert.Equal("text", inside.Field.FullName);
            Assert.Equal("text", corner.Field.FullName);
            Assert.Null(outside);
            Assert.Null(below);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(90)]
        [InlineData(180)]
        [InlineData(270)]
        public void HitTest_OfEveryWidgetOfThePage_FindsItsOwnWidgetAtItsCentre(int rotate)
        {
            var wrapper = Open(rotate, 96);
            var form = ((IPdfFormDocument) wrapper).Form;
            var widgets = form.GetWidgets(1).Select(w => new FormWidgetInfo(w)).ToList();
            var tester = new FormHitTester(wrapper.PointUserToDev);

            foreach (var widget in widgets)
            {
                var rectangle = tester.ToDevice(widget);
                var hit = tester.HitTest(widgets, new PointF(rectangle.X + rectangle.Width / 2, rectangle.Y + rectangle.Height / 2));
                Assert.Same(widget.Widget, hit.Widget);
            }

            Assert.Equal(8, widgets.Count);
        }

        [Fact]
        public void HitTest_ReturnsTheTopmostWidgetAndSkipsHiddenOnes()
        {
            var bottom = Info("bottom", PdfFormFieldKind.Text, new RectangleF(0, 0, 100, 100));
            var middle = Info("middle", PdfFormFieldKind.Text, new RectangleF(20, 20, 100, 100));
            var hiddenTop = Info("hidden", PdfFormFieldKind.Text, new RectangleF(0, 0, 200, 200), hidden: true);
            var tester = new FormHitTester(p => p);
            var widgets = new List<FormWidgetInfo> { bottom, middle, hiddenTop };

            Assert.Equal("middle", tester.HitTest(widgets, new PointF(50, 50)).Field.FullName);
            Assert.Equal("bottom", tester.HitTest(widgets, new PointF(10, 10)).Field.FullName);
            Assert.Null(tester.HitTest(widgets, new PointF(150, 150)));
            Assert.Null(tester.HitTest(null, new PointF(1, 1)));
        }

        [Fact]
        public void ClientAndDeviceCoordinates_AreInverseOfEachOther_WhenTheViewIsScrolled()
        {
            Ui.Run(() =>
            {
                var viewer = new PageViewer { PageSize = new Size(1224, 1584) };
                Ui.Host(viewer, new Size(400, 300));
                foreach (var scroll in new[] { new Point(0, 0), new Point(100, 200), new Point(300, 700) })
                {
                    viewer.ScrollPosition = scroll;
                    foreach (var client in new[] { new Point(30, 40), new Point(200, 150), new Point(111, 7) })
                    {
                        var device = FormHitTester.ClientToDevice(viewer, client);
                        var back = FormHitTester.DeviceToClient(viewer, new RectangleF(device.X, device.Y, 10, 5));
                        Assert.Equal(client.X, back.X);
                        Assert.Equal(client.Y, back.Y);
                        Assert.Equal(new SizeF(10, 5), back.Size);
                    }
                }
            });
        }

        // ---- tab order ----

        private static List<FormWidgetInfo> Grid()
        {
            // /Annots order D, A, B, C; the identity transform makes the user rectangles the device rectangles.
            return new List<FormWidgetInfo>
            {
                Info("D", PdfFormFieldKind.Text, new RectangleF(100, 51, 40, 20)),
                Info("A", PdfFormFieldKind.Text, new RectangleF(0, 0, 40, 20)),
                Info("B", PdfFormFieldKind.Text, new RectangleF(100, 1, 40, 20)),
                Info("C", PdfFormFieldKind.Text, new RectangleF(0, 50, 40, 20))
            };
        }

        private static string Names(IEnumerable<FormWidgetInfo> widgets)
        {
            return string.Concat(widgets.Select(w => w.Field.FullName));
        }

        [Theory]
        [InlineData(null, "DABC")]
        [InlineData("S", "DABC")]
        [InlineData("R", "ABCD")]
        [InlineData("C", "ACBD")]
        public void TabOrder_FollowsThePageTabsEntry(string tabs, string expected)
        {
            var order = FormTabOrder.Order(Grid(), tabs, new FormHitTester(p => p));

            Assert.Equal(expected, Names(order));
        }

        [Fact]
        public void PageTabOrder_ReadsTheTabsEntryOfThePage()
        {
            foreach (var tabs in new[] { "R", "C", "S" })
            {
                var form = (ManagedForm) ((IPdfFormDocument) Open(0, 72, tabs)).Form;
                Assert.Equal(tabs, form.GetPageTabOrder(1));
                Assert.Null(form.GetPageTabOrder(2));
                Assert.Null(form.GetPageTabOrder(0));
            }

            var plain = (ManagedForm) ((IPdfFormDocument) Open(0, 72)).Form;
            Assert.Null(plain.GetPageTabOrder(1));
        }

        [Fact]
        public void WidgetInfo_ClassifiesWhatCanBeFilled()
        {
            var rect = new RectangleF(0, 0, 10, 10);
            Assert.True(Info("t", PdfFormFieldKind.Text, rect).IsEditable);
            Assert.True(Info("c", PdfFormFieldKind.ComboBox, rect).IsEditable);
            Assert.True(Info("l", PdfFormFieldKind.ListBox, rect).IsEditable);
            Assert.False(Info("t", PdfFormFieldKind.Text, rect, readOnly: true).IsInteractive);
            Assert.False(Info("t", PdfFormFieldKind.Text, rect, hidden: true).IsInteractive);
            Assert.False(Info("s", PdfFormFieldKind.Signature, rect).IsInteractive);
            Assert.True(Info("b", PdfFormFieldKind.CheckBox, rect).IsToggle);
            Assert.True(Info("r", PdfFormFieldKind.RadioGroup, rect).IsToggle);
            Assert.True(Info("p", PdfFormFieldKind.PushButton, rect).IsPushButton);
            Assert.False(Info("p", PdfFormFieldKind.PushButton, rect).IsFillable);
        }
    }
}
