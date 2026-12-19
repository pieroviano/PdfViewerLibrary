using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Wrapping.Managed;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The form APIs of the viewer on a form of 600 widgets over 10 pages (the busiest page has 60). Each operation must be
    /// well under 200 ms; the bound here is 5 times that so that a slow machine does not fail the run. The medians are printed.
    /// </summary>
    public class FormPerformanceTests : IDisposable
    {
        private const int TargetMs = 200;
        private const int BoundMs = TargetMs * 5;
        private const int Pages = 10;
        private const int WidgetsPerPage = 60;

        private readonly TestFiles _files = new TestFiles();
        private readonly ITestOutputHelper _output;
        private IPdfWrapper _wrapper;

        public FormPerformanceTests(ITestOutputHelper output)
        {
            _output = output;
        }

        public void Dispose()
        {
            _wrapper?.Dispose();
            _files.Dispose();
        }

        private static string Widget(int page, int index, int slot, string extra, string pageObject)
        {
            var col = slot % 5;
            var row = slot / 5;
            var x = 20 + col * 115;
            var y = 700 - row * 50;
            return "<< /Type /Annot /Subtype /Widget /Rect [" + x + " " + y + " " + (x + 100) + " " + (y + 20) + "] /F 4 /P " + pageObject + " /T (w" + page + "_" + index + ") " + extra + " >>";
        }

        /// <summary>The form fixture with 10 pages of 60 widgets, mixed kinds; the first page keeps the 8 widgets of the base fixture.</summary>
        private static byte[] BuildLargeForm()
        {
            return TestPdfBuilder.BuildForm(objects =>
            {
                var fieldRefs = new StringBuilder("8 0 R 9 0 R 10 0 R 13 0 R 14 0 R 15 0 R 16 0 R");
                var pageRefs = new StringBuilder("3 0 R");
                var pageAnnots = new List<StringBuilder>();
                var firstPageAnnots = new StringBuilder("8 0 R 9 0 R 11 0 R 12 0 R 13 0 R 14 0 R 15 0 R 16 0 R");
                var next = objects.Count + 1;

                // One object number per new page first, then the widgets.
                var pageNumbers = new List<int> { 3 };
                for (var p = 1; p < Pages; p++)
                {
                    pageNumbers.Add(next++);
                    pageRefs.Append(' ').Append(pageNumbers[p]).Append(" 0 R");
                }

                for (var p = 0; p < Pages; p++)
                {
                    var annots = p == 0 ? firstPageAnnots : new StringBuilder();
                    pageAnnots.Add(annots);
                }

                var widgets = new List<string>();
                for (var p = 0; p < Pages; p++)
                {
                    var existing = p == 0 ? 8 : 0;
                    for (var i = 0; i < WidgetsPerPage - existing; i++)
                    {
                        var number = next + widgets.Count;
                        string extra;
                        switch (i % 5)
                        {
                            case 0:
                            case 1:
                                extra = "/FT /Tx /V (value) /DA (/Helv 12 Tf 0 g) /AP << /N 17 0 R >>";
                                break;
                            case 2:
                                extra = "/FT /Btn /V /Off /AS /Off /DA (/ZaDb 0 Tf 0 g) /AP << /N << /Yes 18 0 R /Off 19 0 R >> >>";
                                break;
                            case 3:
                                extra = "/FT /Ch /Ff 131072 /Opt [(one) (two) (three)] /V (two) /DA (/Helv 12 Tf 0 g) /AP << /N 20 0 R >>";
                                break;
                            default:
                                extra = "/FT /Ch /Opt [(red) (green) (blue)] /V (green) /DA (/Helv 12 Tf 0 g) /AP << /N 21 0 R >>";
                                break;
                        }

                        widgets.Add(Widget(p, i, i, extra, pageNumbers[p] + " 0 R"));
                        fieldRefs.Append(' ').Append(number).Append(" 0 R");
                        pageAnnots[p].Append(' ').Append(number).Append(" 0 R");
                    }
                }

                objects[1] = "<< /Type /Pages /Kids [" + pageRefs + "] /Count " + Pages + " >>";
                objects[2] = "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 7 0 R /Annots [" + pageAnnots[0].ToString().Trim() + "] >>";
                objects[4] = "<< /Fields [" + fieldRefs + "] /DA (/Helv 0 Tf 0 g) /DR << /Font << /Helv 4 0 R /ZaDb 6 0 R >> >> >>";
                for (var p = 1; p < Pages; p++)
                {
                    objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Annots [" + pageAnnots[p].ToString().Trim() + "] >>");
                }

                foreach (var widget in widgets)
                {
                    objects.Add(widget);
                }
            });
        }

        private IPdfWrapper Open()
        {
            var path = _files.PathFor("large-form.pdf");
            File.WriteAllBytes(path, BuildLargeForm());
            var wrapper = new PdfWrapperCreator().GetPdfWrapper();
            Assert.True(wrapper.LoadPdf(path));
            wrapper.Zoom = 72;
            _wrapper = wrapper;
            return wrapper;
        }

        private static double Median(Action action)
        {
            action();
            action();
            var times = new List<double>();
            for (var i = 0; i < 7; i++)
            {
                var watch = Stopwatch.StartNew();
                action();
                watch.Stop();
                times.Add(watch.Elapsed.TotalMilliseconds);
            }

            times.Sort();
            return times[times.Count / 2];
        }

        private void Report(string what, double ms)
        {
            _output.WriteLine("PERF library " + what + ": " + ms.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " ms (median of 7, target " + TargetMs + " ms)");
            Assert.True(ms < BoundMs, what + " took " + ms + " ms, the bound is " + BoundMs + " ms");
        }

        [Fact]
        public void TheFixtureHas600WidgetsAnd60OnTheBusiestPage()
        {
            var form = ((IPdfFormDocument) Open()).Form;
            Assert.Equal(Pages, _wrapper.PageCount);
            var total = 0;
            for (var page = 1; page <= Pages; page++)
            {
                var count = form.GetWidgets(page).Count;
                Assert.Equal(WidgetsPerPage, count);
                total += count;
            }

            Assert.Equal(600, total);
        }

        [Fact]
        public void GetWidgetsOfTheBusiestPage()
        {
            var form = ((IPdfFormDocument) Open()).Form;
            Report("IPdfForm.GetWidgets (60 widgets)", Median(() => Assert.Equal(WidgetsPerPage, form.GetWidgets(1).Count)));
        }

        [Fact]
        public void GetWidgetsAndWrapThemForHitTesting()
        {
            var form = ((IPdfFormDocument) Open()).Form;
            Report("GetWidgets + FormWidgetInfo (60 widgets)", Median(() => Assert.Equal(WidgetsPerPage, form.GetWidgets(1).Select(w => new FormWidgetInfo(w)).ToList().Count)));
        }

        [Fact]
        public void HitTestOnTheBusiestPage()
        {
            var wrapper = Open();
            var form = ((IPdfFormDocument) wrapper).Form;
            var widgets = form.GetWidgets(1).Select(w => new FormWidgetInfo(w)).ToList();
            var tester = new FormHitTester(wrapper.PointUserToDev);
            var points = new[] { new PointF(30, 100), new PointF(300, 300), new PointF(590, 760), new PointF(5, 5) };
            Report("FormHitTester.HitTest x 100 (60 widgets)", Median(() =>
            {
                for (var i = 0; i < 25; i++)
                {
                    foreach (var point in points)
                    {
                        tester.HitTest(widgets, point);
                    }
                }
            }));
        }
    }
}
