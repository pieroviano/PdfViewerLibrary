// Original tests (Apache-2.0): performance of the engine on a large form (600 widgets of every kind over 10 pages).
// The bounds are 5 times the 200 ms target so that a slow CI machine does not fail; the measured medians are printed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Forms;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    internal static class LargeFormFixture
    {
        public const int Pages = 10;
        public const int WidgetsPerPage = 60;

        /// <summary>
        /// 10 pages of 60 widgets: 20 text, 10 check boxes, 6 radio groups of 3, 6 combo boxes and 6 list boxes per page
        /// (600 widgets, 480 fields).
        /// </summary>
        public static FormPdfBuilder Build(FormPdfBuilder b = null)
        {
            b = b ?? new FormPdfBuilder();
            for (int p = 0; p < Pages; p++)
            {
                if (p > 0) b.AddPage();
                int slot = 0;
                Func<double[]> next = delegate
                {
                    int col = slot % 5, row = slot / 5;
                    slot++;
                    return new[] { 20.0 + col * 115, 740.0 - row * 56, 125.0 + col * 115, 756.0 - row * 56 };
                };
                for (int i = 0; i < 20; i++) b.Text("p" + p + ".t" + i, next(), "value " + i);
                for (int i = 0; i < 10; i++) b.CheckBox("p" + p + ".c" + i, next(), "Yes", i % 2 == 0);
                for (int i = 0; i < 6; i++)
                    b.RadioGroup("p" + p + ".r" + i, new[] { "A", "B", "C" }, "B", false, new[] { next(), next(), next() });
                for (int i = 0; i < 6; i++) b.ComboBox("p" + p + ".cb" + i, new object[] { "one", "two", "three" }, "two", false, next());
                for (int i = 0; i < 6; i++) b.ListBox("p" + p + ".l" + i, new object[] { "red", "green", "blue" }, new[] { "green" }, false, null, next());
            }
            return b;
        }

        /// <summary>Sets a value on every text field.</summary>
        public static void FillText(AcroForm form)
        {
            foreach (AcroFormField f in form.Fields)
                if (f.Kind == AcroFormFieldKind.Text) form.SetValue(f, "Filled " + f.FullName);
        }
    }

    public class FormPerformanceTests
    {
        private const int TargetMs = 200;
        private const int BoundMs = TargetMs * 5;
        private const int Runs = 7;

        private readonly ITestOutputHelper _out;

        public FormPerformanceTests(ITestOutputHelper output) { _out = output; }

        private static byte[] _bytes;

        private static byte[] Bytes()
        {
            return _bytes ?? (_bytes = LargeFormFixture.Build().Build());
        }

        internal static double Median(Action action, int runs = Runs)
        {
            action();
            action();
            var times = new List<double>();
            for (int i = 0; i < runs; i++)
            {
                Stopwatch sw = Stopwatch.StartNew();
                action();
                sw.Stop();
                times.Add(sw.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            return times[times.Count / 2];
        }

        private void Report(string what, double ms)
        {
            _out.WriteLine("PERF engine " + what + ": " + ms.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " ms (median of " + Runs + ", target " + TargetMs + " ms)");
            Assert.True(ms < BoundMs, what + " took " + ms + " ms, the bound is " + BoundMs + " ms");
        }

        [Fact]
        public void TheFixtureHas600WidgetsOver10Pages()
        {
            PdfFile file = PdfFile.Open(Bytes());
            Assert.Equal(10, file.Catalog.NumPages);
            AcroForm form = file.AcroForm;
            Assert.Equal(600, form.Fields.Sum(f => f.Widgets.Count));
            Assert.Equal(480, form.Fields.Count);
            for (int p = 0; p < 10; p++) Assert.Equal(60, form.Fields.Sum(f => f.Widgets.Count(w => w.PageIndex == p)));
        }

        [Fact]
        public void OpenAndEnumerateTheFields()
        {
            byte[] bytes = Bytes();
            Report("open + enumerate fields", Median(delegate
            {
                PdfFile file = PdfFile.Open(bytes);
                int n = 0;
                foreach (AcroFormField f in file.AcroForm.Fields)
                    foreach (FieldWidget w in f.Widgets) if (w.Annotation != null) n++;
                Assert.Equal(600, n);
            }));
        }

        [Fact]
        public void SetOneValueAndRegenerateItsAppearance()
        {
            PdfFile file = PdfFile.Open(Bytes());
            AcroForm form = file.AcroForm;
            WidgetAnnotation widget = form.FindField("p9.t19").Widgets[0].Annotation;
            Report("set one value + regenerate its appearance", Median(delegate
            {
                form.ClearValues();
                form.SetValue("p9.t19", "A new value for the last text field");
                AppearanceResult r = widget.GetAppearance(form.GetEntry(widget.Id), false);
                Assert.NotNull(r);
            }));
        }

        [Fact]
        public void SaveIncrementallyOneValue()
        {
            PdfFile file = PdfFile.Open(Bytes());
            AcroForm form = file.AcroForm;
            form.SetValue("p5.t3", "changed");
            Report("save incrementally (1 value)", Median(delegate { Assert.True(form.Save(file).Length > Bytes().Length); }));
        }

        [Fact]
        public void SaveIncrementallyEveryTextValue()
        {
            PdfFile file = PdfFile.Open(Bytes());
            AcroForm form = file.AcroForm;
            LargeFormFixture.FillText(form);
            Report("save incrementally (200 values)", Median(delegate { Assert.True(form.Save(file).Length > Bytes().Length); }));
        }

        [Fact]
        public void SaveFlattenedUntouched()
        {
            PdfFile file = PdfFile.Open(Bytes());
            AcroForm form = file.AcroForm;
            var options = new FormSaveOptions { Flatten = true };
            Report("save flattened (untouched form)", Median(delegate { Assert.True(form.Save(file, options).Length > Bytes().Length); }));
        }

        [Fact]
        public void SaveFlattenedEveryTextValue()
        {
            PdfFile file = PdfFile.Open(Bytes());
            AcroForm form = file.AcroForm;
            LargeFormFixture.FillText(form);
            var options = new FormSaveOptions { Flatten = true };
            Report("save flattened (200 values)", Median(delegate { Assert.True(form.Save(file, options).Length > Bytes().Length); }));
        }
    }
}
