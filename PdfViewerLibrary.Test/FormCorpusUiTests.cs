using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Windows.Forms;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Enums;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// A <c>Theory</c> that is skipped, with a message, when the pdf.js corpus (PDFENGINE_PDFJS_DIR, or the
    /// PdfEngine/external/pdf.js submodule) or PdfEngine/corpus/forms.json is not available.
    /// </summary>
    public sealed class CorpusTheoryAttribute : TheoryAttribute
    {
        /// <summary>Initializes a new instance of the <see cref="CorpusTheoryAttribute" /> class.</summary>
        public CorpusTheoryAttribute()
        {
            if (FormCorpus.PdfsDir == null)
            {
                Skip = "The pdf.js corpus was not found: set PDFENGINE_PDFJS_DIR to a pdf.js checkout containing test/pdfs, "
                    + "or run \"git submodule update --init\".";
            }
            else if (FormCorpus.FormsJson == null)
            {
                Skip = "PdfEngine/corpus/forms.json was not found above " + AppContext.BaseDirectory + ".";
            }
        }
    }

    /// <summary>Where the form corpus of the engine is.</summary>
    internal static class FormCorpus
    {
        public static readonly string PdfsDir = FindPdfs();

        public static readonly string FormsJson = FindFormsJson();

        private static string FindPdfs()
        {
            var dir = Environment.GetEnvironmentVariable("PDFENGINE_PDFJS_DIR");
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(Path.Combine(dir, "test", "pdfs")))
            {
                return Path.Combine(dir, "test", "pdfs");
            }

            var engine = FindEngine();
            var sub = engine == null ? null : Path.Combine(engine, "external", "pdf.js", "test", "pdfs");
            return sub != null && Directory.Exists(sub) && Directory.EnumerateFiles(sub, "*.pdf").Any() ? sub : null;
        }

        private static string FindFormsJson()
        {
            var engine = FindEngine();
            var file = engine == null ? null : Path.Combine(engine, "corpus", "forms.json");
            return file != null && File.Exists(file) ? file : null;
        }

        private static string FindEngine()
        {
            var dir = AppContext.BaseDirectory;
            while (!string.IsNullOrEmpty(dir))
            {
                var candidate = Path.Combine(dir, "PdfEngine");
                if (File.Exists(Path.Combine(candidate, "corpus", "forms.json")))
                {
                    return candidate;
                }

                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
            }

            return null;
        }

        /// <summary>The name of the corpus form with the most fields.</summary>
        public static string Largest()
        {
            using (var document = JsonDocument.Parse(File.ReadAllText(FormsJson)))
            {
                return document.RootElement.GetProperty("files").EnumerateArray()
                    .OrderByDescending(f => f.GetProperty("fieldCount").GetInt32())
                    .First().GetProperty("name").GetString();
            }
        }

        public static int FieldCount(string name)
        {
            using (var document = JsonDocument.Parse(File.ReadAllText(FormsJson)))
            {
                return document.RootElement.GetProperty("files").EnumerateArray()
                    .First(f => f.GetProperty("name").GetString() == name).GetProperty("fieldCount").GetInt32();
            }
        }
    }

    /// <summary>
    /// Opens real corpus forms in a <see cref="PdfViewerControl" />, off-screen, and drives them: enumerating fields,
    /// hit-testing every widget, editing a text and a choice field through the editor, the Tab order, the rendering
    /// before and after a change, and a save followed by a reload.
    /// </summary>
    public class FormCorpusUiTests
    {
        private readonly ITestOutputHelper _output;

        /// <summary>Initializes a new instance of the <see cref="FormCorpusUiTests" /> class.</summary>
        public FormCorpusUiTests(ITestOutputHelper output)
        {
            _output = output;
        }

        /// <summary>The corpus files that are opened; <c>*</c> is the form with the most fields in forms.json.</summary>
        public static IEnumerable<object[]> Files()
        {
            yield return new object[] { "annotation-text-widget.pdf" };
            yield return new object[] { "annotation-choice-widget.pdf" };
            yield return new object[] { "*" };
        }

        private static void Raise(Control control, string method, EventArgs args)
        {
            typeof(Control).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(control, new object[] { args });
        }

        private static void Click(Control control, Point point)
        {
            Raise(control, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0));
            Raise(control, "OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0));
            Raise(control, "OnMouseClick", new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0));
        }

        private static void Settle(PdfViewerControl viewer)
        {
            var document = viewer.PdfDocument;
            if (document != null)
            {
                Ui.PumpUntil(() => !document.IsBusy);
            }

            Ui.Pump();
        }

        private static Bitmap Snapshot(PageViewer page)
        {
            Ui.Pump();
#if GTK
            return Ui.Capture(page);
#else
            var bitmap = new Bitmap(page.Width, page.Height);
            page.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            return bitmap;
#endif
        }

        // The pixels that differ between two bitmaps of the same size.
        private static List<Point> Differences(Bitmap a, Bitmap b)
        {
            var rectangle = new Rectangle(Point.Empty, a.Size);
            var da = a.LockBits(rectangle, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var db = b.LockBits(rectangle, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var result = new List<Point>();
                var rowA = new byte[da.Stride];
                var rowB = new byte[db.Stride];
                for (var y = 0; y < a.Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(da.Scan0 + y * da.Stride, rowA, 0, da.Stride);
                    System.Runtime.InteropServices.Marshal.Copy(db.Scan0 + y * db.Stride, rowB, 0, db.Stride);
                    for (var x = 0; x < a.Width; x++)
                    {
                        var i = x * 4;
                        if (rowA[i] != rowB[i] || rowA[i + 1] != rowB[i + 1] || rowA[i + 2] != rowB[i + 2])
                        {
                            result.Add(new Point(x, y));
                        }
                    }
                }

                return result;
            }
            finally
            {
                a.UnlockBits(da);
                b.UnlockBits(db);
            }
        }

        private static string Describe(IPdfFormField field)
        {
            switch (field.Kind)
            {
                case PdfFormFieldKind.ListBox:
                    return string.Join("|", (field.Values ?? new List<string>()).ToArray());
                case PdfFormFieldKind.CheckBox:
                    return field.Checked ? "on" : "off";
                default:
                    return field.Value ?? string.Empty;
            }
        }

        private static Dictionary<string, string> Values(IPdfForm form)
        {
            var result = new Dictionary<string, string>();
            foreach (var field in form.Fields)
            {
                if (!result.ContainsKey(field.FullName))
                {
                    result[field.FullName] = Describe(field);
                }
            }

            return result;
        }

        private static string NewText(FormWidgetInfo info, string wanted)
        {
            var max = info.Field.MaxLength;
            var text = max > 0 && wanted.Length > max ? wanted.Substring(0, max) : wanted;
            if (text == (info.Field.Value ?? string.Empty))
            {
                text = max > 0 && max < 2 ? (text == "X" ? "Y" : "X") : text + "!";
            }

            return text;
        }

        // The option that the field does not have now.
        private static int OtherOption(IPdfFormField field)
        {
            var current = Describe(field);
            for (var i = field.Options.Count - 1; i >= 0; i--)
            {
                if (field.Options[i].ExportValue != current)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Opens a corpus form and checks fields, hit testing, editing, Tab, rendering, saving and reloading.</summary>
        [CorpusTheory]
        [MemberData(nameof(Files))]
        public void CorpusForm_CanBeExploredEditedSavedAndReloaded(string name)
        {
            if (name == "*")
            {
                name = FormCorpus.Largest();
            }

            var source = Path.Combine(FormCorpus.PdfsDir, name);
            Assert.True(File.Exists(source), source + " is missing from the corpus.");
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var path = files.PathFor("corpus.pdf");
                    File.Copy(source, path);
                    var viewer = new PdfViewerControl();
                    var form = Ui.Host(viewer);
                    viewer.OpenVisible = false;
                    viewer.PromptToSaveOnClose = false;
                    var result = false;
                    viewer.LoadPdf(path, true, ref result);
                    Assert.True(result, "The viewer could not load " + name);
                    Ui.Pump();
                    try
                    {
                        Explore(name, viewer, Ui.Find<PageViewer>(viewer, "pageViewControl1"), files, path);
                    }
                    finally
                    {
                        if (!form.IsDisposed)
                        {
                            Settle(viewer);
                            form.Close();
                        }
                    }
                }
            });
        }

        private void Explore(string name, PdfViewerControl viewer, PageViewer page, TestFiles files, string path)
        {
            var fill = viewer.FormFill;
            var form = viewer.Form;

            // ---- fields ----
            Assert.True(form.HasForm, name + " has no form");
            var expectedFields = FormCorpus.FieldCount(name);
            _output.WriteLine(name + ": " + form.Fields.Count + " fields shown (forms.json lists " + expectedFields + " terminal fields), "
                + viewer.PdfDocument.PageCount + " pages, " + string.Join(",", form.Fields.Select(f => f.Kind).Distinct()));
            Assert.NotEmpty(form.Fields);
            Assert.True(form.Fields.Count <= expectedFields, "More fields than the engine corpus lists.");

            // ---- hit testing the centre of every visible widget of page 1 ----
            Settle(viewer);
            var widgets = fill.PageWidgets.Where(w => w.IsVisible).ToList();
            Assert.True(widgets.Count > 0, "No visible widget on page 1 of " + name);
            var overlapped = 0;
            var checkedWidgets = 0;
            foreach (var widget in widgets)
            {
                fill.EnsureVisible(widget);
                var tester = new FormHitTester(viewer.PdfDocument.PointUserToDev);
                var bounds = FormHitTester.DeviceToClient(page, tester.ToDevice(widget));
                var centre = new Point((int) (bounds.Left + bounds.Width / 2), (int) (bounds.Top + bounds.Height / 2));
                var containing = widgets.Where(w => FormHitTester.DeviceToClient(page, tester.ToDevice(w)).Contains(centre)).ToList();
                var hit = fill.HitTest(centre);
                Assert.True(hit != null, "Nothing at the centre of " + widget.Field.FullName);
                if (containing.Count > 1)
                {
                    overlapped++;
                    Assert.Contains(containing, w => w.Is(hit.Widget));
                }
                else
                {
                    Assert.True(hit.Is(widget.Widget), "The centre of " + widget.Field.FullName + " maps to " + hit.Field.FullName);
                }

                checkedWidgets++;
            }

            _output.WriteLine(name + ": hit-tested " + checkedWidgets + " widgets (" + overlapped + " overlapped by another)");

            var text = widgets.FirstOrDefault(w => w.Kind == PdfFormFieldKind.Text && w.IsEditable);
            var choice = widgets.FirstOrDefault(w => (w.Kind == PdfFormFieldKind.ComboBox || w.Kind == PdfFormFieldKind.ListBox) && w.IsEditable && w.Field.Options.Count > 1);
            var types = form.Fields.Select(f => f.Kind).ToList();
            if (types.Contains(PdfFormFieldKind.Text))
            {
                _output.WriteLine(name + ": editable text field on page 1: " + (text == null ? "none" : text.Field.FullName));
            }

            // ---- editing through the editor ----
            var expected = Values(form);
            if (text != null)
            {
                var info = text;
                fill.EnsureVisible(info);
                var tester = new FormHitTester(viewer.PdfDocument.PointUserToDev);
                var bounds = FormHitTester.DeviceToClient(page, tester.ToDevice(info));
                Click(page, new Point((int) (bounds.Left + bounds.Width / 2), (int) (bounds.Top + bounds.Height / 2)));
                Ui.Pump();
                Assert.True(fill.Editor.IsOpen, "The editor did not open on " + info.Field.FullName);
                var box = Assert.IsType<TextBox>(fill.Editor.EditControl);
                var typed = NewText(info, "Corpus text");
                box.Text = typed;
                Assert.True(fill.Editor.Commit());
                Ui.Pump();
                Assert.Equal(typed.Replace("\r\n", "\n"), (viewer.Form.GetField(info.Field.FullName).Value ?? string.Empty).Replace("\r\n", "\n"));
                expected[info.Field.FullName] = Describe(viewer.Form.GetField(info.Field.FullName));
                Assert.True(viewer.IsFormModified);
            }

            if (choice != null)
            {
                var info = choice;
                fill.EnsureVisible(info);
                var tester = new FormHitTester(viewer.PdfDocument.PointUserToDev);
                var bounds = FormHitTester.DeviceToClient(page, tester.ToDevice(info));
                Click(page, new Point((int) (bounds.Left + bounds.Width / 2), (int) (bounds.Top + bounds.Height / 2)));
                Ui.Pump();
                Assert.True(fill.Editor.IsOpen, "The editor did not open on " + info.Field.FullName);
                var index = OtherOption(info.Field);
                Assert.True(index >= 0);
                var combo = fill.Editor.EditControl as ComboBox;
                var list = fill.Editor.EditControl as ListBox;
                if (combo != null)
                {
                    combo.SelectedIndex = index;
                }
                else
                {
                    list.ClearSelected();
                    list.SetSelected(index, true);
                }

                Assert.True(fill.Editor.Commit());
                Ui.Pump();
                Assert.Equal(info.Field.Options[index].ExportValue, Describe(viewer.Form.GetField(info.Field.FullName)));
                expected[info.Field.FullName] = Describe(viewer.Form.GetField(info.Field.FullName));
            }

            _output.WriteLine(name + ": edited " + (text == null ? "no text field" : text.Field.FullName) + " and "
                + (choice == null ? "no choice field" : choice.Field.FullName));

            // ---- rendering before and after a change: only the changed widgets differ ----
            Key(page, Keys.Escape);
            foreach (var target in new[] { text, choice }.Where(t => t != null))
            {
                var field = viewer.Form.GetField(target.Field.FullName);
                fill.EnsureVisible(target);
                Settle(viewer);
                Key(page, Keys.Escape);
                using (var before = Snapshot(page))
                {
                    if (target.Kind == PdfFormFieldKind.Text)
                    {
                        field.Value = NewText(target, "Second value");
                    }
                    else
                    {
                        var index = OtherOption(field);
                        if (field.Kind == PdfFormFieldKind.ListBox)
                        {
                            field.Values = new List<string> { field.Options[index].ExportValue };
                        }
                        else
                        {
                            field.Value = field.Options[index].ExportValue;
                        }
                    }

                    Settle(viewer);
                    Ui.Pump();
                    using (var after = Snapshot(page))
                    {
                        var tester = new FormHitTester(viewer.PdfDocument.PointUserToDev);
                        var regions = fill.PageWidgets.Where(w => w.Field.FullName == target.Field.FullName)
                            .Select(w => Rectangle.Inflate(Rectangle.Round(FormHitTester.DeviceToClient(page, tester.ToDevice(w))), 3, 3)).ToList();
                        var differences = Differences(before, after);
                        var outside = differences.Where(p => !regions.Any(r => r.Contains(p))).ToList();
#if GTK
                        // The scroll bar of the capture is drawn differently while the pointer is over the window (its trough
                        // edge changes): only the page area counts.
                        outside = outside.Where(p => p.X < page.Width - 20).ToList();
#endif
                        Assert.True(differences.Count > 0, "Changing " + target.Field.FullName + " did not change the rendering");
                        Assert.True(outside.Count == 0, outside.Count + " pixels changed outside " + target.Field.FullName + ", first at " + outside.FirstOrDefault());
                        _output.WriteLine(name + ": " + target.Field.FullName + " changed " + differences.Count + " pixels, all in its widgets");
                    }
                }

                expected[target.Field.FullName] = Describe(viewer.Form.GetField(target.Field.FullName));
            }

            // ---- Tab through the fields of page 1 ----
            var interactive = fill.PageWidgets.Where(w => w.IsInteractive).ToList();
            fill.Editor.Cancel();
            var visited = new List<FormWidgetInfo>();
            var first = viewer.PdfDocument.CurrentPage;
            for (var i = 0; i < interactive.Count + 2; i++)
            {
                if (!fill.MoveFocus(false) || viewer.PdfDocument.CurrentPage != first)
                {
                    break;
                }

                Assert.NotNull(fill.FocusedWidget);
                visited.Add(fill.FocusedWidget);
            }

            fill.Editor.Commit();
            Ui.Pump();
            _output.WriteLine(name + ": Tab visited " + visited.Count + " of " + interactive.Count + " interactive widgets of page " + first);
            Assert.Equal(interactive.Count, visited.Count);
            Assert.Equal(interactive.Select(w => w.Field.FullName + w.UserRectangle).OrderBy(x => x),
                visited.Select(w => w.Field.FullName + w.UserRectangle).OrderBy(x => x));
            if (viewer.PdfDocument.CurrentPage != first)
            {
                viewer.PdfDocument.CurrentPage = first;
            }

            // ---- save, reload and compare ----
            foreach (var pair in Values(viewer.Form))
            {
                expected[pair.Key] = pair.Value;
            }

            var saved = files.PathFor("saved.pdf");
            Assert.True(viewer.SaveFormAs(saved, null), "Saving failed: " + viewer.LastFormSaveError);
            Assert.False(viewer.IsFormModified);
            Settle(viewer);
            var reopened = Values(((IPdfFormDocument) TestFiles.Open(saved)).Form);
            Assert.Equal(expected.Keys.OrderBy(k => k), reopened.Keys.OrderBy(k => k));
            foreach (var pair in expected)
            {
                Assert.True(pair.Value == reopened[pair.Key], pair.Key + ": saved \"" + pair.Value + "\" but reloaded \"" + reopened[pair.Key] + "\"");
            }

            _output.WriteLine(name + ": saved and reloaded " + reopened.Count + " field values unchanged");
        }

        private static void Key(Control control, Keys key)
        {
            Raise(control, "OnKeyDown", new KeyEventArgs(key));
        }
    }
}
