// Form target of the fuzzer (phase 7 hardening): opens a mutated PDF, fills every settable field, resets the form,
// saves it incrementally and flattened, and reopens what it saved.
// Contract: only PdfException/FormatException (the engine's errors for malformed input) may escape the open, the field
// enumeration and the save steps; SetValue may also raise ArgumentException/InvalidOperationException (its documented
// validation errors); everything a save produced must reopen, and an incremental save must keep every field name.
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Engine.Tests.Forms;
using PdfViewerLibrary.Engine.Writing;

namespace PdfViewerLibrary.Engine.Tests.Fuzz
{
    /// <summary>A saved document that breaks the save contract (it does not reopen, or lost fields).</summary>
    internal sealed class FormFuzzContractException : Exception
    {
        public FormFuzzContractException(string message, Exception inner) : base(message, inner) { }
    }

    internal static class FormFuzz
    {
        private const int MaxFields = 120;

        private static string[] _passwords;

        private static string[] Passwords()
        {
            if (_passwords != null) return _passwords;
            var list = new List<string> { null, FormPdfBuilder.UserPassword };
            try
            {
                string path = Path.Combine(Corpus.EngineDir(), "corpus", "forms.json");
                foreach (JToken f in (JArray)JObject.Parse(File.ReadAllText(path))["files"])
                {
                    string pw = (string)f["password"];
                    if (pw != null && !list.Contains(pw)) list.Add(pw);
                }
            }
            catch (Exception)
            {
            }
            return _passwords = list.ToArray();
        }

        /// <summary>Opens with the passwords of the fixtures and of the corpus; the password error of the last one escapes.</summary>
        public static PdfFile Open(byte[] data)
        {
            PasswordException last = null;
            foreach (string pw in Passwords())
            {
                try
                {
                    return PdfFile.Open(data, pw);
                }
                catch (PasswordException ex)
                {
                    last = ex;
                }
            }
            throw last;
        }

        // The value of the given round for a field, or null when the kind has none to set.
        private static object ValueFor(AcroFormField field, int round)
        {
            switch (field.Kind)
            {
                case AcroFormFieldKind.Text:
                    switch (round % 5)
                    {
                        case 0: return "Fuzz " + round;
                        case 1: return string.Empty;
                        case 2: return new string('W', 300);
                        case 3: return "\u65E5\u672C\u8A9E \u00FCn\u00EF \u0627\u0644";
                        default: return "a\r\nb\tc";
                    }
                case AcroFormFieldKind.ComboBox:
                case AcroFormFieldKind.ListBox:
                    {
                        var choice = field.PrimaryAnnotation as ChoiceWidgetAnnotation;
                        if (choice == null || choice.Options == null || choice.Options.Count == 0) return null;
                        string v = choice.Options[round % choice.Options.Count].ExportValue;
                        if (v == null) return null;
                        return choice.MultiSelect ? (object)new[] { v } : v;
                    }
                case AcroFormFieldKind.CheckBox:
                case AcroFormFieldKind.RadioButton:
                    foreach (FieldWidget w in field.Widgets)
                    {
                        var b = w.Annotation as ButtonWidgetAnnotation;
                        if (b == null) continue;
                        string state = field.Kind == AcroFormFieldKind.CheckBox ? b.ExportValue : b.ButtonValue;
                        if (state != null && round % 2 == 0) return state;
                    }
                    return "Off";
                default:
                    return null;
            }
        }

        /// <summary>
        /// Sets a value on every settable field. The validation errors of SetValue are the documented ones and are
        /// ignored; anything else is reported through <paramref name="onBug"/>.
        /// </summary>
        public static void FillAll(AcroForm form, int round, Action<string, Exception> onBug)
        {
            int n = 0;
            foreach (AcroFormField field in form.Fields)
            {
                if (++n > MaxFields) break;
                object value = null;
                try
                {
                    value = ValueFor(field, round + n);
                }
                catch (Exception ex)
                {
                    if (onBug != null && !FuzzClassifier.IsAcceptable(ex)) onBug("value-for " + n, ex);
                    continue;
                }
                if (value == null) continue;
                try
                {
                    form.SetValue(field, value);
                }
                catch (Exception ex)
                {
                    Type t = ex.GetType();
                    // Validation errors only: the same exception types thrown by a collection (duplicate key,
                    // modified while enumerating) are bugs.
                    bool validation = (t == typeof(ArgumentException) || t == typeof(InvalidOperationException)) && ThrownByForms(ex);
                    if (validation || FuzzClassifier.IsAcceptable(ex)) continue;
                    if (onBug != null) onBug("set-value " + n, ex);
                }
            }
        }

        private static bool ThrownByForms(Exception ex)
        {
            var site = ex.TargetSite;
            Type type = site == null ? null : site.DeclaringType;
            while (type != null && type.DeclaringType != null) type = type.DeclaringType;
            return type != null && type.Namespace == "PdfViewerLibrary.Engine.Forms";
        }

        /// <summary>The sorted full names of the fields of an open document.</summary>
        public static List<string> FieldNames(PdfFile file)
        {
            var names = new List<string>();
            AcroForm form = file.AcroForm;
            if (form == null) return names;
            int n = 0;
            foreach (AcroFormField f in form.Fields)
            {
                if (++n > 5000) break;
                names.Add(f.FullName ?? string.Empty);
            }
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        public static List<FuzzFailure> Run(byte[] data)
        {
            var failures = new List<FuzzFailure>();
            Action<string, Exception> add = delegate (string step, Exception ex) { failures.Add(new FuzzFailure { Step = step, Exception = ex }); };
            PdfFile file = null;
            try
            {
                file = Open(data);
            }
            catch (Exception ex)
            {
                add("form-open", ex);
                return failures;
            }
            AcroForm form = null;
            List<string> names = null;
            try
            {
                form = file.AcroForm;
                if (form == null) return failures;
                names = FieldNames(file);
            }
            catch (Exception ex)
            {
                add("form-fields", ex);
                return failures;
            }

            bool comparable = ComparableAfterSave(file);
            FillAll(form, 0, add);
            Try(failures, "form-getvalue", delegate
            {
                int n = 0;
                foreach (AcroFormField f in form.Fields)
                {
                    if (++n > MaxFields) break;
                    GC.KeepAlive(form.GetValue(f));
                    GC.KeepAlive(form.IsFieldModified(f.FullName));
                }
            });
            SaveAndReopen(failures, file, form, names, comparable, "save-filled", false);
            SaveAndReopen(failures, file, form, names, comparable, "save-filled-flat", true);
            Try(failures, "form-reset", delegate { form.ResetForm(); });
            SaveAndReopen(failures, file, form, names, comparable, "save-reset", false);
            FillAll(form, 3, add);
            Try(failures, "form-partial-reset", delegate
            {
                var some = new List<string>();
                foreach (AcroFormField f in form.Fields) { some.Add(f.FullName); if (some.Count >= 3) break; }
                form.ResetForm(some, true);
            });
            SaveAndReopen(failures, file, form, names, comparable, "save-refilled-flat", true);
            return failures;
        }

        // Known reader limitation, not the writer's: when the xref of an encrypted file is rebuilt by scanning, the engine
        // may derive the wrong key (the objects read as garbage), while the saved file, which has a sound xref, reads right.
        // A damaged object stream is order dependent as well (objects cached before the first bad one stay readable).
        // Such a document must still reopen, or fail with an engine error: the names are not compared.
        private static bool ComparableAfterSave(PdfFile file)
        {
            return !(file.Xref.ParsedWithRecovery && file.Xref.Encrypt != null);
        }

        private static void Try(List<FuzzFailure> failures, string step, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failures.Add(new FuzzFailure { Step = step, Exception = ex });
            }
        }

        private static void SaveAndReopen(List<FuzzFailure> failures, PdfFile file, AcroForm form, List<string> names, bool comparable, string step, bool flatten)
        {
            byte[] saved = null;
            try
            {
                saved = form.Save(file, flatten ? new FormSaveOptions { Flatten = true } : null);
            }
            catch (Exception ex)
            {
                // A save of a malformed document may be refused with the engine's own errors.
                failures.Add(new FuzzFailure { Step = step, Exception = ex });
                return;
            }
            try
            {
                PdfFile reopened = Open(saved);
                List<string> after = FieldNames(reopened);
                if (!flatten && comparable)
                {
                    // Every field must survive. A save may add fields: appended bytes can complete an unterminated object
                    // of a damaged source, so the field it was meant to be shows up.
                    var left = new Dictionary<string, int>();
                    foreach (string n in after) { int c; left.TryGetValue(n, out c); left[n] = c + 1; }
                    foreach (string n in names)
                    {
                        int c;
                        if (!left.TryGetValue(n, out c) || c == 0) throw new FormatException("Field \"" + n + "\" is lost");
                        left[n] = c - 1;
                    }
                }
            }
            catch (Exception ex)
            {
                // For a document the reader itself handled differently (see ComparableAfterSave) only a crash counts.
                if (!comparable && FuzzClassifier.IsAcceptable(ex)) return;
                failures.Add(new FuzzFailure { Step = step + "-reopen", Exception = new FormFuzzContractException("The saved document does not reopen as expected: " + ex.Message, ex) });
            }
        }
    }

    /// <summary>The seed documents of the form target.</summary>
    internal static class FormFuzzSeeds
    {
        private static readonly string[] CorpusForms =
        {
            "annotation-button-widget.pdf", "annotation-choice-widget.pdf", "annotation-text-widget.pdf", "evaljs.pdf",
            "issue14023.pdf", "listbox_actions.pdf", "opt_demo.pdf", "resetform_parent.pdf", "issue9972-1.pdf",
            "crypt_filters.pdf", "bug1815476.pdf", "acroform_calculation_order.pdf",
        };

        public static List<KeyValuePair<string, byte[]>> Build()
        {
            var list = new List<KeyValuePair<string, byte[]>>();
            string[] xrefNames = { "classic", "xrefstream", "objstm" };
            foreach (FormEncryption enc in new[] { FormEncryption.None, FormEncryption.Rc4_40, FormEncryption.Rc4_128, FormEncryption.Aes128, FormEncryption.Aes256 })
            {
                for (int x = 0; x < 3; x++)
                {
                    byte[] data = Fixture(x, enc);
                    string name = "form-" + xrefNames[x] + "-" + enc;
                    list.Add(new KeyValuePair<string, byte[]>(name, data));
                    if (enc == FormEncryption.None || enc == FormEncryption.Aes256 || (enc == FormEncryption.Rc4_128 && x == 0))
                    {
                        AddSaved(list, name, data);
                    }
                }
            }
            try
            {
                foreach (string f in CorpusForms)
                {
                    byte[] data = Corpus.ReadPdf(f);
                    if (data.Length > 600 * 1024) continue;
                    list.Add(new KeyValuePair<string, byte[]>("form-corpus-" + f, data));
                    if (f == "annotation-text-widget.pdf" || f == "opt_demo.pdf" || f == "resetform_parent.pdf") AddSaved(list, "form-corpus-" + f, data);
                }
            }
            catch (Exception)
            {
                // The pdf.js corpus is optional for the fixture seeds.
            }
            return list;
        }

        private static byte[] Fixture(int xref, FormEncryption enc)
        {
            FormPdfBuilder b = new FormPdfBuilder();
            if (xref > 0) b.XrefStream(xref == 2);
            if (enc != FormEncryption.None) b.Encrypt(enc);
            return FormFixtures.BuildFull(b).Build();
        }

        // The seed filled and saved, incrementally and flattened, so the mutations reach appended sections.
        private static void AddSaved(List<KeyValuePair<string, byte[]>> list, string name, byte[] data)
        {
            try
            {
                PdfFile file = FormFuzz.Open(data);
                AcroForm form = file.AcroForm;
                FormFuzz.FillAll(form, 1, null);
                list.Add(new KeyValuePair<string, byte[]>(name + "-saved", form.Save(file)));
                list.Add(new KeyValuePair<string, byte[]>(name + "-flat", form.Save(file, new FormSaveOptions { Flatten = true })));
                // A second incremental section on top of the first.
                PdfFile again = FormFuzz.Open(list[list.Count - 2].Value);
                FormFuzz.FillAll(again.AcroForm, 2, null);
                list.Add(new KeyValuePair<string, byte[]>(name + "-saved2", again.AcroForm.Save(again)));
            }
            catch (Exception)
            {
            }
        }
    }
}
