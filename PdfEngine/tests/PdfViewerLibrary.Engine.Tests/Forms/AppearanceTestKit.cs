// Test tooling for the AcroForm appearance work; original code, no pdf.js port. Builds widget dictionaries the way the
// pdf.js annotation_spec.js suites do (on a FakeXRef) and runs the appearance and save code on them.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Engine.Tests.Document;
using PdfViewerLibrary.Engine.Writing;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    internal static class AppearanceTestKit
    {
        public static Ref Helv(FakeXRef xref)
        {
            return xref.Add(314, xref.D("BaseFont", N("Helvetica"), "Type", N("Font"), "Subtype", N("Type1")));
        }

        // The MSGothic Type 0 font of the pdf.js spec (not embedded, UniJIS-UTF16-H).
        public static Ref Goth(FakeXRef xref)
        {
            Dict cidSysInfo = xref.D("Ordering", "Japan1", "Registry", "Adobe", "Supplement", "5");
            Dict descriptor = xref.D("FontName", N("MSGothic"), "CapHeight", "680");
            Dict descendant = xref.D("BaseFont", N("MSGothic"), "CIDSystemInfo", cidSysInfo, "Subtype", N("CIDFontType2"),
                "Type", N("Font"), "FontDescriptor", descriptor);
            Dict goth = xref.D("BaseFont", N("MSGothic"), "Type", N("Font"), "Subtype", N("Type0"), "Encoding", N("UniJIS-UTF16-H"),
                "Name", N("MSGothic"), "DescendantFonts", L(descendant));
            return xref.Add(159, goth);
        }


        /// <summary>A widget dictionary of the spec suites: /FT, /DA "/Helv 5 Tf", /DR with Helv, /Rect [0 0 32 10].</summary>
        public static Dict WidgetDict(FakeXRef xref, string ft, out Dict fonts, params object[] kv)
        {
            Ref helv = Helv(xref);
            fonts = xref.D("Helv", helv);
            Dict d = xref.D("Type", N("Annot"), "Subtype", N("Widget"), "FT", N(ft));
            d.Set("DA", "/Helv 5 Tf");
            d.Set("DR", xref.D("Font", fonts));
            d.Set("Rect", L(0, 0, 32, 10));
            for (int i = 0; i < kv.Length; i += 2) d.Set((string)kv[i], kv[i + 1]);
            return d;
        }

        /// <summary>The widget that Page.GetAnnotations makes of the dictionary, on a page of a catalog with an /AcroForm.</summary>
        public static T Build<T>(FakeXRef xref, Dict d, Dict acroForm = null, Ref widgetRef = null) where T : WidgetAnnotation
        {
            Ref pagesRef = xref.Add(900, xref.D("Type", N("Pages"), "Count", 1, "Kids", L()));
            Dict cat = xref.D("Type", N("Catalog"), "Pages", pagesRef);
            cat.Set("AcroForm", acroForm ?? xref.D("Fields", L()));
            var catalog = new Catalog(cat, xref);
            object entry = d;
            if (widgetRef != null)
            {
                xref.Add(widgetRef.Num, d);
                entry = widgetRef;
            }
            var page = new Page(catalog, xref.D("Type", N("Page"), "Annots", L(entry)), null, 0);
            IList<Annotation> annots = page.GetAnnotations();
            return (T)annots[0];
        }

        public static Dict AcroFormWithNeedAppearances(FakeXRef xref)
        {
            return xref.D("Fields", L(), "NeedAppearances", true);
        }

        /// <summary>The generated appearance content for a value in the form store, or null when the stored appearance is used.</summary>
        public static string Appearance(WidgetAnnotation w, object value, int? rotation = null, int[] indices = null, bool forSave = false)
        {
            FormValueEntry e = Entry(w, value, rotation, indices);
            AppearanceResult r = w.GetAppearance(e, forSave);
            return r == null ? null : r.Content;
        }

        public static FormValueEntry Entry(WidgetAnnotation w, object value, int? rotation = null, int[] indices = null)
        {
            var e = new FormValueEntry { Value = value, Rotation = rotation, Indices = indices };
            w.Form.SetEntry(w.Id, e);
            return e;
        }

        /// <summary>Number formatting only: every number is parsed and written with at most 6 decimals.</summary>
        public static string Norm(string s)
        {
            if (s == null) return null;
            return Regex.Replace(s, @"-?\d+(\.\d+)?", m =>
            {
                double d = double.Parse(m.Value, CultureInfo.InvariantCulture);
                string r = d.ToString("0.######", CultureInfo.InvariantCulture);
                return r == "-0" ? "0" : r;
            });
        }

        /// <summary>
        /// The object as written, with the /M date replaced by "(date)". The change set bumps its allocator past any object it receives,
        /// so the new objects are renumbered to <paramref name="firstNew"/>, firstNew + 1, ... in the order of their numbers, as the
        /// temporary references of the pdf.js mock xref are.
        /// </summary>
        public static string Serialize(PdfChangeSet changes, Ref r, int firstNew = 2, params int[] existing)
        {
            ChangeEntry e = changes.Get(r);
            var sb = new StringBuilder();
            PdfSerializer.WriteObject(r, e.Value, sb);
            string text = Regex.Replace(sb.ToString(), @"/M \(D:\d{14}\)", "/M (date)");
            var fresh = new List<int>();
            foreach (KeyValuePair<Ref, ChangeEntry> kv in changes.GetSortedItems())
            {
                if (Array.IndexOf(existing.Length == 0 ? new[] { 123 } : existing, kv.Key.Num) < 0) fresh.Add(kv.Key.Num);
            }
            return Regex.Replace(text, @"\b(\d+) 0 (R|obj)\b", m =>
            {
                int n = int.Parse(m.Groups[1].Value);
                int i = fresh.IndexOf(n);
                return i < 0 ? m.Value : (firstNew + i) + " 0 " + m.Groups[2].Value;
            });
        }

        /// <summary>Saves one widget with a fixed clock; the change set allocates references from <paramref name="firstFreeNum"/>.</summary>
        public static PdfChangeSet Save(WidgetAnnotation w, FormValueEntry entry, FakeXRef xref, int firstFreeNum = 2)
        {
            var changes = new PdfChangeSet(firstFreeNum);
            w.SaveInto(changes, entry, xref);
            return changes;
        }

        /// <summary>The widgets of a page whose /Annots are the given references, in order.</summary>
        public static IList<Annotation> BuildMany(FakeXRef xref, Dict acroForm, params Ref[] refs)
        {
            Ref pagesRef = xref.Add(900, xref.D("Type", N("Pages"), "Count", 1, "Kids", L()));
            Dict cat = xref.D("Type", N("Catalog"), "Pages", pagesRef);
            cat.Set("AcroForm", acroForm ?? xref.D("Fields", L()));
            var catalog = new Catalog(cat, xref);
            var annots = new List<object>();
            foreach (Ref r in refs) annots.Add(r);
            var page = new Page(catalog, xref.D("Type", N("Page"), "Annots", annots), null, 0);
            return page.GetAnnotations();
        }

        public static OperatorList OpList(WidgetAnnotation w, RenderingIntent intent = RenderingIntent.Print)
        {
            return w.GetOperatorList(Evaluator(w), intent);
        }

        public static List<string> MarkOf(OperatorList list)
        {
            var marks = new List<string>();
            if (list == null) return marks;
            for (int i = 0; i < list.FnArray.Count; i++)
            {
                if (list.FnArray[i] != Ops.ShowText) continue;
                foreach (object g in (System.Collections.IEnumerable)list.ArgsArray[i][0]) marks.Add(UnicodeOf(g));
                break;
            }
            return marks;
        }

        public static string UnicodeOf(object glyph)
        {
            var t = glyph.GetType();
            var p = t.GetProperty("Unicode");
            if (p != null) return (string)p.GetValue(glyph, null);
            return (string)t.GetField("Unicode").GetValue(glyph);
        }

        public static bool HasFn(OperatorList list, int fn)
        {
            return list != null && list.FnArray.Contains(fn);
        }

        /// <summary>Whether an op has the single string argument (a colour such as "#ff0000").</summary>
        public static bool HasColor(OperatorList list, string color)
        {
            if (list == null) return false;
            for (int i = 0; i < list.FnArray.Count; i++)
            {
                if (list.FnArray[i] != Ops.SetFillRGBColor && list.FnArray[i] != Ops.SetStrokeRGBColor) continue;
                object[] a = list.ArgsArray[i];
                if (a != null && a.Length == 1 && (a[0] as string) == color) return true;
            }
            return false;
        }

        public static string Json(object o)
        {
            if (o == null) return "null";
            if (o is bool) return (bool)o ? "true" : "false";
            string s = o as string;
            if (s != null) return "\"" + s + "\"";
            if (o is double) return PdfViewerLibrary.Engine.Fonts.JsNumber.ToString((double)o);
            if (o is int || o is long) return Convert.ToString(o, CultureInfo.InvariantCulture);
            var e = o as System.Collections.IEnumerable;
            if (e != null)
            {
                var parts = new List<string>();
                foreach (object x in e) parts.Add(Json(x));
                return "[" + string.Join(", ", parts.ToArray()) + "]";
            }
            return o.ToString();
        }

        public static string OpNames(OperatorList list)
        {
            var names = new List<string>();
            foreach (int fn in list.FnArray) names.Add(OpName(fn));
            return string.Join(",", names.ToArray());
        }

        private static Dictionary<int, string> _opNames;

        public static string OpName(int fn)
        {
            if (_opNames == null)
            {
                var map = new Dictionary<int, string>();
                foreach (System.Reflection.FieldInfo f in typeof(Ops).GetFields())
                {
                    if (f.IsLiteral && f.FieldType == typeof(int) && !map.ContainsKey((int)f.GetRawConstantValue())) map[(int)f.GetRawConstantValue()] = f.Name;
                }
                _opNames = map;
            }
            string name;
            return _opNames.TryGetValue(fn, out name) ? char.ToLowerInvariant(name[0]) + name.Substring(1) : fn.ToString();
        }

        public static PartialEvaluator Evaluator(WidgetAnnotation w)
        {
            return new PartialEvaluator(EvaluatorContext.For(w.Page.Catalog), w.Page.PageIndex);
        }

        public static string Repeat(string s, int n)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < n; i++) sb.Append(s);
            return sb.ToString();
        }
    }
}
