// Test fixture code for the AcroForm work; original code, no pdf.js port.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    /// <summary>One terminal field read back with its inherited attributes.</summary>
    internal sealed class ReadField
    {
        public string FullName;
        public string FT;
        public int Ff;
        public object V;
        public string DA;
        public Dict Dict;
        public List<Dict> Widgets = new List<Dict>();
    }

    internal static class FormFixtures
    {
        /// <summary>The name of every field of <see cref="BuildFull"/>, in document order.</summary>
        public static readonly string[] FullFieldNames =
        {
            "text", "multiline", "password", "comb", "centered", "right", "auto",
            "check", "radio", "unison", "push",
            "combo", "comboEdit", "list", "multilist",
            "sigEmpty", "sigSigned",
            "inh.child", "separate", "noAp", "hidden", "noView",
        };

        /// <summary>One field of every kind and shape, on one page.</summary>
        public static FormPdfBuilder BuildFull(FormPdfBuilder b = null)
        {
            b = b ?? new FormPdfBuilder();
            b.Text("text", value: "Hello");
            b.Text("multiline", value: "Line 1\rLine 2", ff: FormFlags.Multiline, rect: new[] { 40.0, 500, 240, 560 });
            b.Text("password", value: "secret", ff: FormFlags.Password);
            b.Text("comb", value: "12345", ff: FormFlags.Comb, maxLen: 8);
            b.Text("centered", value: "Mid", q: 1);
            b.Text("right", value: "Right", q: 2);
            b.Text("auto", value: "Auto size", da: "/Helv 0 Tf 0 g");
            b.CheckBox("check", onState: "Choice1", on: true);
            b.RadioGroup("radio", new[] { "A", "B", "C" }, selected: "B");
            b.RadioGroup("unison", new[] { "Yes", "Yes" }, selected: "Yes", unison: true);
            b.PushButton("push", caption: "Reset");
            b.ComboBox("combo", new object[] { "one", "two", "three" }, value: "two");
            b.ComboBox("comboEdit", new object[] { new[] { "e1", "First" }, new[] { "e2", "Second" } }, value: "e2", editable: true);
            b.ListBox("list", new object[] { "red", "green", "blue" }, new[] { "green" });
            b.ListBox("multilist", new object[] { "a", "b", "c", "d" }, new[] { "b", "d" }, multiSelect: true, topIndex: 1);
            b.Signature("sigEmpty");
            b.Signature("sigSigned", signed: true);

            FormField inh = b.Group("inh");
            FormField child = b.Text("child", value: "Inherited", ff: FormFlags.Multiline);
            inh.AddKid(child);
            child.Hoist("FT", "Ff", "DA", "V");

            b.Text("separate", value: "Kid widget", merged: false);
            b.Text("noAp", value: "No appearance").NoAppearance();
            b.Text("hidden", value: "h").WidgetFlags(FormFlags.AnnotHidden);
            b.Text("noView", value: "n").WidgetFlags(FormFlags.AnnotPrint | FormFlags.AnnotNoView);
            return b;
        }

        /// <summary>Reads the terminal fields of an open document, resolving inheritance like pdf.js does.</summary>
        public static List<ReadField> ReadFields(PdfFile file)
        {
            var result = new List<ReadField>();
            Dict acro = file.Root.Get("AcroForm") as Dict;
            if (acro == null) return result;
            var top = acro.GetArray("Fields") as List<object>;
            if (top == null) return result;
            foreach (object o in top) Walk(file.Xref, o, null, "", result, new RefSet());
            return result;
        }

        private static void Walk(IXRef xref, object o, ReadField inherited, string prefix, List<ReadField> result, RefSet seen)
        {
            Ref r = o as Ref;
            if (r != null)
            {
                if (seen.Has(r)) return;
                seen.Put(r);
            }
            Dict d = xref.FetchIfRef(o) as Dict;
            if (d == null) return;

            var cur = new ReadField { Dict = d };
            cur.FT = inherited != null ? inherited.FT : null;
            cur.Ff = inherited != null ? inherited.Ff : 0;
            cur.V = inherited != null ? inherited.V : null;
            cur.DA = inherited != null ? inherited.DA : null;
            if (d.Get("FT") is Name) cur.FT = ((Name)d.Get("FT")).Value;
            if (d.Has("Ff")) cur.Ff = (int)d.Get("Ff");
            if (d.Has("V")) cur.V = d.Get("V");
            if (d.Get("DA") is string) cur.DA = (string)d.Get("DA");
            string t = d.Get("T") as string;
            cur.FullName = t != null ? (prefix.Length > 0 ? prefix + "." + t : t) : prefix;

            var kids = d.GetArray("Kids") as List<object>;
            bool hasFieldKids = false;
            if (kids != null)
            {
                foreach (object k in kids)
                {
                    Dict kd = xref.FetchIfRef(k) as Dict;
                    if (kd != null && kd.Has("T")) hasFieldKids = true;
                }
            }
            if (hasFieldKids)
            {
                foreach (object k in kids) Walk(xref, k, cur, cur.FullName, result, seen);
                return;
            }
            if (kids != null)
            {
                foreach (object k in kids)
                {
                    Dict kd = xref.FetchIfRef(k) as Dict;
                    if (kd != null) cur.Widgets.Add(kd);
                }
            }
            else if (Primitives.IsName(d.Get("Subtype"), "Widget")) cur.Widgets.Add(d);
            result.Add(cur);
        }
    }
}
