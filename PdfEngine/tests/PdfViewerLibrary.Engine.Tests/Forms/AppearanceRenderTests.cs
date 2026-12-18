// Test tooling for the AcroForm appearance work; original code, no pdf.js port. Renders pages after values were set
// through the engine API and checks that the pixels inside the widget rectangles changed, and only there.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public class AppearanceRenderTests
    {
        private sealed class Shot
        {
            public byte[] Bgra;
            public int Width, Height;

            // The pixel box of a PDF rectangle (page at 72 dpi, origin bottom left).
            public int[] Box(double[] rect)
            {
                int x0 = (int)Math.Floor(rect[0]), x1 = (int)Math.Ceiling(rect[2]);
                int y0 = (int)Math.Floor(Height - rect[3]), y1 = (int)Math.Ceiling(Height - rect[1]);
                return new[] { Math.Max(x0, 0), Math.Max(y0, 0), Math.Min(x1, Width), Math.Min(y1, Height) };
            }

            // Pixels inside the box that are not the white of the page.
            public int Ink(int[] box)
            {
                int n = 0;
                for (int y = box[1]; y < box[3]; y++)
                    for (int x = box[0]; x < box[2]; x++)
                    {
                        int i = (y * Width + x) * 4;
                        if (Bgra[i] != 255 || Bgra[i + 1] != 255 || Bgra[i + 2] != 255) n++;
                    }
                return n;
            }

            public bool SameInside(Shot other, int[] box)
            {
                for (int y = box[1]; y < box[3]; y++)
                    for (int x = box[0]; x < box[2]; x++)
                    {
                        int i = (y * Width + x) * 4;
                        for (int k = 0; k < 4; k++) if (Bgra[i + k] != other.Bgra[i + k]) return false;
                    }
                return true;
            }

            // Pixels that differ from the other shot outside every given box (with a margin of 1 pixel).
            public int DifferencesOutside(Shot other, IEnumerable<int[]> boxes)
            {
                var list = boxes.ToList();
                int n = 0;
                for (int y = 0; y < Height; y++)
                    for (int x = 0; x < Width; x++)
                    {
                        bool inside = false;
                        foreach (int[] b in list) if (x >= b[0] - 1 && x < b[2] + 1 && y >= b[1] - 1 && y < b[3] + 1) { inside = true; break; }
                        if (inside) continue;
                        int i = (y * Width + x) * 4;
                        for (int k = 0; k < 4; k++) if (Bgra[i + k] != other.Bgra[i + k]) { n++; break; }
                    }
                return n;
            }
        }

        private static Shot Render(PdfFile file, RenderingIntent intent = RenderingIntent.Display)
        {
            DibBitmap bmp = PageRenderer.Render(file, 0, new PageRenderOptions { Dpi = 72, AntiAlias = true, Intent = intent, GlyphHinting = new GlyphHintingOptions { SystemFonts = false } });
            return new Shot { Bgra = bmp.ToBgraBytes(), Width = bmp.Width, Height = bmp.Height };
        }

        private static PdfFile FullFixture()
        {
            FormPdfBuilder b = FormFixtures.BuildFull();
            return PdfFile.Open(b.Build(), b.Password);
        }

        private static WidgetAnnotation Widget(AcroForm form, string name, int index = 0)
        {
            return form.Fields.First(f => f.FullName == name).Widgets[index].Annotation;
        }

        [Theory]
        [InlineData(RenderingIntent.Display)]
        [InlineData(RenderingIntent.Print)]
        public void ATextValueIsDrawnInsideTheFieldAndTheOldOneIsGone(RenderingIntent intent)
        {
            PdfFile file = FullFixture();
            Shot original = Render(file, intent);
            WidgetAnnotation w = Widget(file.AcroForm, "text");
            int[] box = original.Box(w.Rect);
            int originalInk = original.Ink(box);
            Assert.True(originalInk > 0, "the fixture draws Hello");

            file.AcroForm.SetValue("text", "");
            Shot empty = Render(file, intent);
            Assert.True(empty.Ink(box) < originalInk, "Hello is not drawn any more");
            Assert.Equal(0, original.DifferencesOutside(empty, new[] { box }));

            file.AcroForm.SetValue("text", "WWWWWWWWWW");
            Shot wide = Render(file, intent);
            Assert.True(wide.Ink(box) > originalInk, "the longer text has more ink");
            Assert.False(wide.SameInside(original, box));
            Assert.Equal(0, original.DifferencesOutside(wide, new[] { box }));

            // Setting the value back to the document's one restores the stored appearance.
            file.AcroForm.SetValue("text", "Hello");
            Assert.False(file.AcroForm.IsFieldModified("text"));
            Assert.True(Render(file, intent).SameInside(original, box));
        }

        // Fields of the full fixture whose widgets draw nothing: no appearance, or not shown.
        private static readonly string[] DrawNothing = { "noAp", "hidden", "noView", "sigEmpty" };

        [Fact]
        public void AUntouchedFieldKeepsItsStoredAppearance()
        {
            PdfFile file = FullFixture();
            Shot before = Render(file);
            file.AcroForm.SetValue("text", "Changed");
            Shot after = Render(file);
            var boxes = new List<int[]>();
            foreach (string name in FormFixtures.FullFieldNames)
            {
                AcroFormField field = file.AcroForm.Fields.First(f => f.FullName == name);
                int ink = 0;
                foreach (FieldWidget fw in field.Widgets)
                {
                    int[] box = before.Box(fw.Annotation.Rect);
                    // Every widget is on the page.
                    Assert.True(box[2] > box[0] && box[3] > box[1], name + " is off the page: " + string.Join(",", fw.Annotation.Rect));
                    boxes.Add(box);
                    if (name == "text") continue;
                    Assert.True(before.SameInside(after, box), name + " was redrawn");
                    ink += before.Ink(box);
                }
                // Some widgets of a group are off and draw nothing: the field as a whole does draw.
                if (name == "text") continue;
                if (Array.IndexOf(DrawNothing, name) < 0) Assert.True(ink > 0, name + " draws nothing");
                else Assert.True(ink == 0, name + " draws " + ink + " pixels");
            }
            // The widgets do not overlap, so the pixel checks above are about one field each.
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                    Assert.False(boxes[i][0] < boxes[j][2] && boxes[j][0] < boxes[i][2] && boxes[i][1] < boxes[j][3] && boxes[j][1] < boxes[i][3], "widgets " + i + " and " + j + " overlap");
        }

        [Fact]
        public void CheckBoxAndRadioStatesChangeThePixels()
        {
            PdfFile file = FullFixture();
            AcroForm form = file.AcroForm;
            Shot original = Render(file);
            int[] check = original.Box(Widget(form, "check").Rect);
            int onInk = original.Ink(check);

            form.SetValue("check", "Off");
            Shot off = Render(file);
            Assert.NotEqual(onInk, off.Ink(check));
            Assert.False(off.SameInside(original, check));
            form.SetValue("check", "Choice1");
            Assert.True(Render(file).SameInside(original, check));

            var a = Widget(form, "radio", 0);
            var bw = Widget(form, "radio", 1);
            int[] boxA = original.Box(a.Rect), boxB = original.Box(bw.Rect);
            form.SetValue("radio", "A");
            Shot a1 = Render(file);
            Assert.False(a1.SameInside(original, boxA));
            Assert.False(a1.SameInside(original, boxB));
            Assert.Equal("A", form.GetValue("radio"));
            Assert.Equal(0, original.DifferencesOutside(a1, new[] { boxA, boxB }));
        }

        [Fact]
        public void ChoiceSelectionsAreDrawn()
        {
            var builder = new FormPdfBuilder();
            builder.ComboBox("combo", new object[] { "one", "two", "three" }, value: "two", rect: new[] { 40.0, 700, 140, 720 });
            builder.ListBox("list", new object[] { "red", "green", "blue" }, new[] { "green" }, rect: new[] { 40.0, 600, 140, 660 });
            builder.ListBox("multilist", new object[] { "a", "b", "c", "d" }, new[] { "b", "d" }, multiSelect: true, topIndex: 1, rect: new[] { 200.0, 600, 300, 660 });
            PdfFile file = PdfFile.Open(builder.Build(), builder.Password);
            AcroForm form = file.AcroForm;
            Shot original = Render(file);
            int[] combo = original.Box(Widget(form, "combo").Rect);
            int[] list = original.Box(Widget(form, "list").Rect);
            int[] multi = original.Box(Widget(form, "multilist").Rect);

            form.SetValue("combo", "three");
            form.SetValue("list", "blue");
            form.SetValue("multilist", new[] { "a", "c" });
            Shot after = Render(file);
            Assert.False(after.SameInside(original, combo));
            Assert.False(after.SameInside(original, list));
            Assert.False(after.SameInside(original, multi));
            Assert.Equal(0, original.DifferencesOutside(after, new[] { combo, list, multi }));

            form.SetValue("combo", "two");
            Assert.True(Render(file).SameInside(original, combo));
        }

        private static FormPdfBuilder NoApBuilder()
        {
            var b = new FormPdfBuilder();
            b.Text("noAp", value: "Needs drawing", rect: new[] { 40.0, 700, 240, 720 }).NoAppearance();
            return b;
        }

        [Fact]
        public void NeedAppearancesDrawsAFieldWithoutAnAppearanceFromItsValue()
        {
            FormPdfBuilder plain = NoApBuilder();
            PdfFile without = PdfFile.Open(plain.Build(), plain.Password);
            Assert.False(without.AcroForm.NeedAppearances);
            Shot a = Render(without);
            int[] box = a.Box(Widget(without.AcroForm, "noAp").Rect);
            Assert.Equal(0, a.Ink(box));

            FormPdfBuilder flagged = NoApBuilder().NeedAppearances();
            PdfFile with = PdfFile.Open(flagged.Build(), flagged.Password);
            Assert.True(with.AcroForm.NeedAppearances);
            Shot b = Render(with);
            Assert.True(b.Ink(box) > 0, "No appearance is drawn from the value");
        }

        public static IEnumerable<object[]> Corpus3()
        {
            yield return new object[] { "annotation-text-widget" };
            yield return new object[] { "annotation-choice-widget" };
            yield return new object[] { "annotation-button-widget" };
        }

        [Theory]
        [MemberData(nameof(Corpus3))]
        public void CorpusWidgetsChangeInsideTheirRectanglesOnly(string name)
        {
            string dir = Path.Combine(Corpus.EngineDir(), "corpus", "pdfjs-oracle", "save", name);
            JObject values = JObject.Parse(File.ReadAllText(Path.Combine(dir, "values.json"), Encoding.UTF8));
            JObject expected = JObject.Parse(File.ReadAllText(Path.Combine(dir, "out.pdf.appearances.json"), Encoding.UTF8));
            PdfFile file = PdfFile.Open(Corpus.ReadPdf(name + ".pdf"));
            Shot before = Render(file);
            AppearanceSaveCorpusTests.Apply(file.AcroForm, values);
            Shot after = Render(file);

            var boxes = new List<int[]>();
            int changed = 0;
            foreach (JToken wj in (JArray)expected["widgets"])
            {
                WidgetAnnotation w = AppearanceSaveCorpusTests.ById(file.AcroForm, (string)wj["id"]);
                int[] box = before.Box(w.Rect);
                boxes.Add(box);
                if (!(bool)wj["changed"]) continue;
                if (!before.SameInside(after, box)) changed++;
            }
            Assert.True(changed > 0, "no widget was redrawn");
            Assert.Equal(0, before.DifferencesOutside(after, boxes));
        }
    }
}
