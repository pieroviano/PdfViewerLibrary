// Original tests for flattening a form on save (FormSaveOptions.Flatten); the behaviour is the one of pdf.js flattener.js.
// For every fixture variant and every case of corpus/pdfjs-oracle/save: the values of the oracle are set, the form is saved
// flattened and reopened, and the result is compared with the filled document (render, structure, pdf.js harness).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Tests.Rendering;
using PdfViewerLibrary.Engine.Tests.Writing;
using PdfViewerLibrary.Engine.Writing;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public class FormFlattenTests
    {
        public static IEnumerable<object[]> Cases()
        {
            string[] dirs = Directory.GetDirectories(AppearanceSaveCorpusTests.SaveDir);
            Array.Sort(dirs, StringComparer.Ordinal);
            foreach (string d in dirs) yield return new object[] { Path.GetFileName(d) };
        }

        private static DibBitmap Render(PdfFile file, int page)
        {
            return PageRenderer.Render(file, page, new PageRenderOptions { Dpi = 72, AntiAlias = true, Intent = RenderingIntent.Display, GlyphHinting = new GlyphHintingOptions { SystemFonts = false } });
        }

        private static bool IsSignature(Dict field)
        {
            Dict d = field;
            for (int i = 0; d != null && i < 64; i++)
            {
                var ft = d.Get("FT") as Name;
                if (ft != null) return ft.Value == "Sig";
                d = d.Get("Parent") as Dict;
            }
            return false;
        }

        // The widget annotations of every page that are not signatures.
        private static List<Dict> RemainingWidgets(PdfFile file)
        {
            var list = new List<Dict>();
            for (int p = 0; p < file.Catalog.NumPages; p++)
            {
                foreach (object o in file.Catalog.GetPage(p).Annotations)
                {
                    var d = file.Xref.FetchIfRef(o) as Dict;
                    if (d != null && Primitives.IsName(d.Get("Subtype"), "Widget") && !IsSignature(d)) list.Add(d);
                }
            }
            return list;
        }

        private static List<string> RemainingWidgetIds(PdfFile file)
        {
            var list = new List<string>();
            for (int p = 0; p < file.Catalog.NumPages; p++)
                foreach (object o in file.Catalog.GetPage(p).Annotations)
                {
                    var d = file.Xref.FetchIfRef(o) as Dict;
                    if (d != null && o is Ref && Primitives.IsName(d.Get("Subtype"), "Widget") && !IsSignature(d)) list.Add(o.ToString());
                }
            return list;
        }

        private static bool HasOtherAnnotations(PdfFile file, int page)
        {
            foreach (object o in file.Catalog.GetPage(page).Annotations)
            {
                var d = file.Xref.FetchIfRef(o) as Dict;
                if (d != null && !Primitives.IsName(d.Get("Subtype"), "Widget")) return true;
            }
            return false;
        }

        private static List<Dict> SignatureWidgets(PdfFile file)
        {
            var list = new List<Dict>();
            for (int p = 0; p < file.Catalog.NumPages; p++)
                foreach (object o in file.Catalog.GetPage(p).Annotations)
                {
                    var d = file.Xref.FetchIfRef(o) as Dict;
                    if (d != null && Primitives.IsName(d.Get("Subtype"), "Widget") && IsSignature(d)) list.Add(d);
                }
            return list;
        }

        private static void AssertSameRender(PdfFile filled, PdfFile flat, string label)
        {
            int pages = Math.Min(filled.Catalog.NumPages, 3);
            for (int p = 0; p < pages; p++)
            {
                DibBitmap a = Render(filled, p), b = Render(flat, p);
                Assert.Equal(a.Width, b.Width);
                Assert.Equal(a.Height, b.Height);
                RenderCompare.Result r = RenderCompare.Compare(RenderCompare.ToRgb(a), RenderCompare.ToRgb(b), a.Width, a.Height);
                Assert.True(r.WithinTolerance, label + " page " + p + ": " + r.DifferingPercent + "% differ, SSIM " + r.Ssim);
            }
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void AFlattenedSaveHasNoFieldsAndRendersLikeTheFilledDocument(string name)
        {
            string dir = Path.Combine(AppearanceSaveCorpusTests.SaveDir, name);
            string source, password;
            AppearanceSaveCorpusTests.Source(name, out source, out password);
            JObject values = JObject.Parse(File.ReadAllText(Path.Combine(dir, "values.json"), Encoding.UTF8));

            byte[] original = File.ReadAllBytes(source);
            PdfFile file = PdfFile.Open(original, password);
            AcroForm form = file.AcroForm;
            Assert.NotNull(form);
            AppearanceSaveCorpusTests.Apply(form, values);
            int pages = Math.Min(file.Catalog.NumPages, 3);
            var filled = new List<DibBitmap>();
            for (int p = 0; p < pages; p++) filled.Add(Render(file, p));
            int signatureCount = SignatureWidgets(file).Count;

            PdfChangeSet changes = form.CreateChangeSet(file, new FormSaveOptions { Flatten = true });
            byte[] saved = PdfDocumentWriter.SaveIncremental(file, PdfDocumentWriter.GetOriginalBytes(file), changes);
            PdfFile reopened = PdfFile.Open(saved, password);

            RoundTripHelpers.AssertStructure(original, saved, reopened, changes);
            if (password != null)
            {
                Assert.NotNull(reopened.Trailer.GetRaw("Encrypt"));
                AssertAppendedContentIsEncrypted(original.Length, saved, reopened);
            }
            // A text the font cannot encode is not drawn (pdf.js saves those with /NeedAppearances): its widget stays, with the value.
            JObject expected = JObject.Parse(File.ReadAllText(Path.Combine(dir, "out.pdf.appearances.json"), Encoding.UTF8));
            var unencodable = new List<string>();
            foreach (JToken wj in (JArray)expected["widgets"])
                if ((bool)wj["changed"] && ((JObject)wj["streams"]).Count == 0 && (string)wj["fieldType"] != "Sig") unencodable.Add((string)wj["id"]);
            unencodable.Sort(StringComparer.Ordinal);
            List<string> remaining = RemainingWidgetIds(reopened);
            remaining.Sort(StringComparer.Ordinal);
            Assert.Equal(unencodable, remaining);
            if (unencodable.Count > 0) Assert.True(reopened.AcroForm.NeedAppearances);
            Assert.Equal(signatureCount, SignatureWidgets(reopened).Count);
            AcroForm reForm = reopened.AcroForm;
            if (reForm != null && unencodable.Count == 0) Assert.All(reForm.Fields, f => Assert.Equal("Sig", f.FieldType));
            if (signatureCount == 0 && !file.AcroForm.HasSignatures && unencodable.Count == 0) Assert.Null(reForm);

            // The flattened widgets are page content now, below the annotations that stay: when one of those paints over a widget
            // (issue13003: a filled square over the whole form) the pixels differ by construction.
            bool paintedOver = name == "issue13003";
            if (paintedOver) Assert.True(HasOtherAnnotations(reopened, 0));
            for (int p = 0; p < pages && !paintedOver; p++)
            {
                DibBitmap flat = Render(reopened, p);
                Assert.Equal(filled[p].Width, flat.Width);
                RenderCompare.Result r = RenderCompare.Compare(RenderCompare.ToRgb(filled[p]), RenderCompare.ToRgb(flat), flat.Width, flat.Height);
                Assert.True(r.WithinTolerance, name + " page " + p + ": " + r.DifferingPercent + "% differ, SSIM " + r.Ssim);
            }

            if (PdfJsHarness.IsAvailable)
            {
                string tmp = Path.Combine(Path.GetTempPath(), "af-flat-" + Guid.NewGuid().ToString("N") + ".pdf");
                try
                {
                    File.WriteAllBytes(tmp, saved);
                    HarnessResult h = PdfJsHarness.Run("check.mjs", password != null ? new[] { tmp, password } : new[] { tmp });
                    Assert.True(h.ExitCode == 0, h.StdErr + h.StdOut);
                    Assert.True((bool)h.Json["ok"], h.StdOut);
                    foreach (JProperty f in ((JObject)h.Json["fields"]).Properties())
                        if (unencodable.Count == 0) Assert.Equal("Sig", (string)f.Value["type"]);
                }
                finally
                {
                    try { File.Delete(tmp); } catch (IOException) { }
                }
            }
        }

        // The appended restore content stream is encrypted in the file: its raw bytes hold no plain "FlatAnnot", its decoded text does.
        private static void AssertAppendedContentIsEncrypted(int originalLength, byte[] saved, PdfFile reopened)
        {
            string tail = Encoding.GetEncoding(28591).GetString(saved, originalLength, saved.Length - originalLength);
            bool found = false;
            for (int p = 0; p < reopened.Catalog.NumPages; p++)
            {
                var contents = reopened.Catalog.GetPage(p).PageDict.GetRaw("Contents") as List<object>;
                if (contents == null || contents.Count == 0) continue;
                var last = contents[contents.Count - 1] as Ref;
                if (last == null || reopened.Xref.FetchIfRef(last) as BaseStream == null) continue;
                string decoded = ((BaseStream)reopened.Xref.FetchIfRef(last)).GetString();
                if (decoded.IndexOf("FlatAnnot", StringComparison.Ordinal) < 0) continue;
                int at = tail.IndexOf("\n" + last.Num + " " + last.Gen + " obj", StringComparison.Ordinal);
                if (at < 0) at = tail.IndexOf(last.Num + " " + last.Gen + " obj", StringComparison.Ordinal);
                Assert.True(at >= 0, "the appended object " + last + " is in the update");
                int start = tail.IndexOf("stream", at, StringComparison.Ordinal);
                int end = tail.IndexOf("endstream", start, StringComparison.Ordinal);
                Assert.True(start > 0 && end > start);
                Assert.DoesNotContain("FlatAnnot", tail.Substring(start, end - start));
                found = true;
                break;
            }
            Assert.True(found, "no flattened content stream (a decoded last /Contents stream drawing /FlatAnnot) was found");
        }

        private static PdfFile FullFixture(FormPdfBuilder b = null)
        {
            b = FormFixtures.BuildFull(b);
            return PdfFile.Open(b.Build(), b.Password);
        }

        [Fact]
        public void SignatureFieldsAndTheirWidgetsStayUnlessIncluded()
        {
            PdfFile file = FullFixture();
            byte[] saved = file.AcroForm.Save(file, new FormSaveOptions { Flatten = true });
            PdfFile kept = PdfFile.Open(saved);
            Assert.Equal(new[] { "sigEmpty", "sigSigned" }, kept.AcroForm.Fields.Select(f => f.FullName).ToArray());
            Assert.Equal(2, SignatureWidgets(kept).Count);
            Assert.Empty(RemainingWidgets(kept));

            PdfFile again = FullFixture();
            byte[] all = again.AcroForm.Save(again, new FormSaveOptions { Flatten = true, IncludeSignatures = true });
            PdfFile gone = PdfFile.Open(all);
            Assert.Null(gone.AcroForm);
            Assert.Null(gone.Root.Get("AcroForm"));
            Assert.Empty(SignatureWidgets(gone));
            Assert.Empty(RemainingWidgets(gone));
        }

        [Fact]
        public void TheDefaultSaveStillSavesValuesOnly()
        {
            PdfFile file = FullFixture();
            file.AcroForm.SetValue("text", "Changed");
            PdfFile reopened = PdfFile.Open(file.AcroForm.Save(file));
            Assert.Equal("Changed", reopened.AcroForm.GetValue("text"));
            Assert.NotEmpty(RemainingWidgets(reopened));
            PdfFile flat = PdfFile.Open(file.AcroForm.Save(file, new FormSaveOptions()));
            Assert.Equal("Changed", flat.AcroForm.GetValue("text"));
        }

        [Fact]
        public void HiddenAndNoViewWidgetsAreRemovedWithoutDrawing()
        {
            PdfFile file = FullFixture();
            PdfFile flat = PdfFile.Open(file.AcroForm.Save(file, new FormSaveOptions { Flatten = true }));
            Assert.DoesNotContain(flat.AcroForm.Fields, f => f.FullName == "hidden" || f.FullName == "noView");
            Assert.Empty(RemainingWidgets(flat));

            // Nothing is drawn for them: their appearance streams are not among the FlatAnnot XObjects.
            var hiddenAppearances = new List<string>();
            foreach (string name in new[] { "hidden", "noView" })
            {
                Dict ap = file.AcroForm.FindField(name).Widgets[0].Dict.Get("AP") as Dict;
                Assert.NotNull(ap);
                var n = ap.GetRaw("N") as Ref;
                Assert.NotNull(n);
                hiddenAppearances.Add(n.ToString());
            }
            int drawn = 0;
            for (int p = 0; p < flat.Catalog.NumPages; p++)
            {
                var xo = flat.Catalog.GetPage(p).Resources.Get("XObject") as Dict;
                if (xo == null) continue;
                foreach (KeyValuePair<string, object> kv in xo.GetRawEntries())
                {
                    if (!kv.Key.StartsWith("FlatAnnot", StringComparison.Ordinal)) continue;
                    drawn++;
                    Assert.DoesNotContain(kv.Value.ToString(), hiddenAppearances);
                }
            }
            Assert.True(drawn > 0);
        }

        [Fact]
        public void AFormWithOnlyHiddenAndNoViewWidgetsDrawsNothingAndRendersBlank()
        {
            var b = new FormPdfBuilder();
            b.Text("hidden", value: "hidden text", rect: new[] { 40.0, 700, 240, 740 }).WidgetFlags(FormFlags.AnnotHidden);
            b.Text("noView", value: "noview text", rect: new[] { 40.0, 640, 240, 680 }).WidgetFlags(FormFlags.AnnotPrint | FormFlags.AnnotNoView);
            PdfFile file = PdfFile.Open(b.Build(), b.Password);
            DibBitmap before = Render(file, 0);
            file.AcroForm.SetValue("hidden", "changed");
            file.AcroForm.SetValue("noView", "changed");
            PdfFile flat = PdfFile.Open(file.AcroForm.Save(file, new FormSaveOptions { Flatten = true }));
            Assert.Empty(RemainingWidgets(flat));
            Page page = flat.Catalog.GetPage(0);
            var xo = page.Resources.Get("XObject") as Dict;
            Assert.True(xo == null || !xo.GetRawEntries().Any(kv => kv.Key.StartsWith("FlatAnnot", StringComparison.Ordinal)), "a hidden widget was drawn");
            var contents = page.PageDict.Get("Contents");
            var parts = contents as List<object> ?? new List<object> { contents };
            foreach (object part in parts)
            {
                var s = flat.Xref.FetchIfRef(part) as BaseStream;
                if (s != null) Assert.DoesNotContain("FlatAnnot", s.GetString());
            }
            // The pixels are those of the unfilled page: nothing was drawn.
            DibBitmap after = Render(flat, 0);
            RenderCompare.Result r = RenderCompare.Compare(RenderCompare.ToRgb(before), RenderCompare.ToRgb(after), after.Width, after.Height);
            Assert.Equal(0.0, r.DifferingPercent);
        }

        [Fact]
        public void TheNewAppearancesAreFormXObjectsWithFreshNamesAndTheContentIsIsolated()
        {
            var b = new FormPdfBuilder();
            b.PageContent("q 1 0 0 1 10 10 cm BT /F1 14 Tf (open) Tj");   // an unbalanced q and an open text object
            b.Text("t", value: "x", rect: new[] { 40.0, 700, 140, 720 });
            b.Text("u", value: "y", rect: new[] { 40.0, 660, 140, 680 });
            PdfFile file = PdfFile.Open(b.Build(), b.Password);
            file.AcroForm.SetValue("t", "Changed");
            byte[] saved = file.AcroForm.Save(file, new FormSaveOptions { Flatten = true });
            PdfFile flat = PdfFile.Open(saved);

            Page page = flat.Catalog.GetPage(0);
            var contents = Assert.IsType<List<object>>(page.PageDict.Get("Contents"));
            Assert.Equal(3, contents.Count);
            string first = ((BaseStream)flat.Xref.FetchIfRef(contents[0])).GetString();
            string last = ((BaseStream)flat.Xref.FetchIfRef(contents[2])).GetString();
            Assert.Equal("q\n", first);
            Assert.StartsWith("\nET\nQ\nQ\n", last);
            Assert.Contains("/FlatAnnot0 Do Q", last);
            Assert.Contains("/FlatAnnot1 Do Q", last);
            Assert.Equal(2, new System.Text.RegularExpressions.Regex(@"q [-\d. ]+ cm /FlatAnnot\d Do Q").Matches(last).Count);

            var xobjects = Assert.IsType<Dict>(page.Resources.Get("XObject"));
            Assert.Equal(2, xobjects.Size);
            foreach (string key in new[] { "FlatAnnot0", "FlatAnnot1" })
            {
                var xo = Assert.IsAssignableFrom<BaseStream>(xobjects.Get(key));
                Assert.Equal("Form", ((Name)xo.Dict.Get("Subtype")).Value);
                Assert.True(xo.Dict.Get("BBox") is List<object>);
            }
            // The font of the page content is still there.
            Assert.NotNull(((Dict)page.Resources.Get("Font")).Get("F1"));
            Assert.Empty(RemainingWidgets(flat));
        }

        [Fact]
        public void AFlattenedNameNeverReplacesAnExistingXObject()
        {
            PdfFile file = FullFixture();
            PdfFile first = PdfFile.Open(file.AcroForm.Save(file, new FormSaveOptions { Flatten = true }));
            var before = (Dict)first.Catalog.GetPage(0).Resources.Get("XObject");
            int count = before.Size;
            Assert.True(count > 5);

            // The signed widget is flattened by a second pass; its name is a new one.
            PdfFile second = PdfFile.Open(first.AcroForm.Save(first, new FormSaveOptions { Flatten = true, IncludeSignatures = true }));
            var after = (Dict)second.Catalog.GetPage(0).Resources.Get("XObject");
            Assert.Equal(count + 1, after.Size);
            foreach (KeyValuePair<string, object> kv in before.GetRawEntries()) Assert.Equal(kv.Value.ToString(), after.GetRaw(kv.Key).ToString());
            Assert.Null(second.AcroForm); // the signature field without an appearance went too
        }

        [Fact]
        public void APageWithARestoreWithoutASaveKeepsItsWidgets()
        {
            var b = new FormPdfBuilder();
            b.PageContent("Q BT /F1 14 Tf (x) Tj ET");
            b.Text("t", value: "x", rect: new[] { 40.0, 700, 140, 720 });
            PdfFile file = PdfFile.Open(b.Build(), b.Password);
            file.AcroForm.SetValue("t", "Changed");
            PdfFile flat = PdfFile.Open(file.AcroForm.Save(file, new FormSaveOptions { Flatten = true }));
            Assert.Single(RemainingWidgets(flat));
            Assert.Equal("Changed", flat.AcroForm.GetValue("t"));
        }

        [Fact]
        public void AFieldTheFontCannotEncodeIsKeptWithItsValueAndNeedAppearances()
        {
            var b = new FormPdfBuilder();
            b.Text("t", value: "x", rect: new[] { 40.0, 700, 140, 720 });
            b.Text("u", value: "y", rect: new[] { 40.0, 660, 140, 680 });
            PdfFile file = PdfFile.Open(b.Build(), b.Password);
            file.AcroForm.SetValue("t", "Changed");
            file.AcroForm.SetValue("u", "\u4e2d\u6587");
            PdfFile flat = PdfFile.Open(file.AcroForm.Save(file, new FormSaveOptions { Flatten = true }));
            Assert.Equal(new[] { "u" }, flat.AcroForm.Fields.Select(f => f.FullName).ToArray());
            Assert.Equal("\u4e2d\u6587", flat.AcroForm.GetValue("u"));
            Assert.True(flat.AcroForm.NeedAppearances);
            Assert.Single(RemainingWidgets(flat));
        }

        [Fact]
        public void ResetFormResetsReadOnlyFieldsToo()
        {
            var b = new FormPdfBuilder();
            b.Text("ro", value: "fixed", ff: FormFlags.ReadOnly).With("DV", "other");
            PdfFile file = PdfFile.Open(b.Build(), b.Password);
            file.AcroForm.ResetForm();
            Assert.Equal("other", file.AcroForm.GetValue("ro"));
        }

        [Fact]
        public void ATextWidgetWithoutADefaultAppearanceAndAnEmptyValueDrawsNothing()
        {
            var b = new FormPdfBuilder().DocumentDA(null).NeedAppearances();
            b.Text("t", value: null, da: null, rect: new[] { 40.0, 700, 140, 720 });
            PdfFile file = PdfFile.Open(b.Build(), b.Password);
            WidgetAnnotation w = file.AcroForm.Fields[0].Widgets[0].Annotation;
            Assert.Equal("", w.DefaultAppearance);
            var list = AppearanceTestKit.OpList(w, RenderingIntent.Display);
            Assert.NotNull(list);
            Assert.Empty(list.FnArray);

            // With a default appearance the empty-value content (the background and border) is drawn.
            var b2 = new FormPdfBuilder().NeedAppearances();
            b2.Text("t", value: null, rect: new[] { 40.0, 700, 140, 720 }).With("MK", new PDict().Set("BG", new List<object> { 1, 0, 0 }));
            PdfFile file2 = PdfFile.Open(b2.Build(), b2.Password);
            var list2 = AppearanceTestKit.OpList(file2.AcroForm.Fields[0].Widgets[0].Annotation, RenderingIntent.Display);
            Assert.True(list2.FnArray.Count > 0);
        }

        [Fact]
        public void ABarcodeWidgetStaysWithItsField()
        {
            var b = new FormPdfBuilder();
            b.Text("bar", value: "123", rect: new[] { 40.0, 700, 140, 720 }).With("PMD", new PDict());
            b.Text("t", value: "x", rect: new[] { 40.0, 660, 140, 680 });
            PdfFile file = PdfFile.Open(b.Build(), b.Password);
            file.AcroForm.SetValue("t", "Changed");
            PdfFile flat = PdfFile.Open(file.AcroForm.Save(file, new FormSaveOptions { Flatten = true }));
            Assert.NotNull(flat.AcroForm);
            Assert.Equal(new[] { "bar" }, flat.AcroForm.Fields.Select(f => f.FullName).ToArray());
            Assert.Single(RemainingWidgets(flat));
            Assert.True(RemainingWidgets(flat)[0].Has("PMD"));
        }

        [Fact]
        public void AnUntouchedFormReusesTheStoredAppearanceObjects()
        {
            var b = FormFixtures.BuildFull(null);
            PdfFile file = PdfFile.Open(b.Build(), b.Password);
            int size = PdfNumber.ToInt(file.Trailer.Get("Size"));
            PdfFile flat = PdfFile.Open(file.AcroForm.Save(file, new FormSaveOptions { Flatten = true }));
            int reused = 0, created = 0;
            for (int p = 0; p < flat.Catalog.NumPages; p++)
            {
                var xo = flat.Catalog.GetPage(p).Resources.Get("XObject") as Dict;
                if (xo == null) continue;
                foreach (KeyValuePair<string, object> kv in xo.GetRawEntries())
                {
                    if (!kv.Key.StartsWith("FlatAnnot", StringComparison.Ordinal)) continue;
                    if (((Ref)kv.Value).Num < size) reused++; else created++;
                }
            }
            Assert.Equal(20, reused);
            Assert.Equal(0, created);
        }

        [Fact]
        public void OverlappingWidgetsAreDrawnInTheOrderOfThePageAnnots()
        {
            var b = new FormPdfBuilder();
            b.Text("a", value: "x", rect: new[] { 100.0, 600, 300, 700 }).With("MK", new PDict().Set("BG", new List<object> { 1, 0, 0 }));
            b.Text("b", value: "y", rect: new[] { 100.0, 600, 300, 700 }).With("MK", new PDict().Set("BG", new List<object> { 0, 0, 1 }));
            byte[] bytes = b.Build();
            // Swap the two /Annots entries (same length): field order a, b; page order b, a.
            string text = Encoding.GetEncoding(28591).GetString(bytes);
            var m = System.Text.RegularExpressions.Regex.Match(text, @"/Annots\s*\[\s*(\d+) 0 R\s+(\d+) 0 R\s*\]");
            Assert.True(m.Success);
            string swapped = text.Substring(0, m.Index) + m.Value.Replace(m.Groups[1].Value + " 0 R", "@@").Replace(m.Groups[2].Value + " 0 R", m.Groups[1].Value + " 0 R").Replace("@@", m.Groups[2].Value + " 0 R") + text.Substring(m.Index + m.Length);
            bytes = Encoding.GetEncoding(28591).GetBytes(swapped);

            PdfFile file = PdfFile.Open(bytes, b.Password);
            file.AcroForm.SetValue("a", "one");
            file.AcroForm.SetValue("b", "two");
            DibBitmap filled = Render(file, 0);
            PdfFile flat = PdfFile.Open(file.AcroForm.Save(file, new FormSaveOptions { Flatten = true }));
            Assert.Empty(RemainingWidgets(flat));
            DibBitmap after = Render(flat, 0);
            RenderCompare.Result r = RenderCompare.Compare(RenderCompare.ToRgb(filled), RenderCompare.ToRgb(after), after.Width, after.Height);
            Assert.True(r.WithinTolerance, r.DifferingPercent + "% differ, SSIM " + r.Ssim);
        }
    }
}
