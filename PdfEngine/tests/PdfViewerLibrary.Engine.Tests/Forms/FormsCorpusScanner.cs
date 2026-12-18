// Test tooling for the AcroForm work; original code, no pdf.js port.
// Scans the pdf.js test PDFs for AcroForms and writes PdfEngine/corpus/forms.json (see FormsCorpusTests.RegenerateFormsJson).
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    /// <summary>What the scanner found in one PDF.</summary>
    internal sealed class FormsCorpusEntry
    {
        public string Name;
        public string Sha256;
        public string Password;
        public int FieldCount;
        public int WidgetCount;
        public SortedDictionary<string, int> FieldTypes = new SortedDictionary<string, int>();
        public bool Encrypted;
        public string EncryptHandler;
        public int EncryptV;
        public int EncryptR;
        public string XrefKind;
        public bool HasXfa;
        public bool HasAcroForm;
        public string Error;
        public bool RawAcroForm;
        public bool RawEncrypt;
    }

    internal static class FormsCorpusScanner
    {
        /// <summary>Files that must be in the subset besides the signature, encrypted and XFA ones.</summary>
        public static readonly string[] MustInclude =
        {
            "annotation-text-widget.pdf", "annotation-button-widget.pdf", "annotation-choice-widget.pdf",
            "annotation_hidden_noview.pdf", "acroform_calculation_order.pdf",
        };

        public const int TargetSize = 40;

        public static string Sha256Of(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(path))
            {
                byte[] h = sha.ComputeHash(fs);
                var sb = new StringBuilder();
                foreach (byte b in h) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>Passwords of the pdf.js test manifest, by file name.</summary>
        public static Dictionary<string, string> ReadPasswords()
        {
            var result = new Dictionary<string, string>();
            string path = Path.Combine(Corpus.PdfJsDir(), "test", "test_manifest.json");
            JArray manifest = JArray.Parse(File.ReadAllText(path, Encoding.UTF8));
            foreach (JToken t in manifest)
            {
                string file = (string)t["file"], pw = (string)t["password"];
                if (file != null && pw != null) result[Path.GetFileName(file)] = pw;
            }
            return result;
        }

        public static FormsCorpusEntry Scan(string path, Dictionary<string, string> passwords)
        {
            var e = new FormsCorpusEntry { Name = Path.GetFileName(path) };
            string pw;
            if (passwords.TryGetValue(e.Name, out pw)) e.Password = pw;
            byte[] bytes = File.ReadAllBytes(path);
            string rawText = Encoding.GetEncoding(28591).GetString(bytes);
            e.RawAcroForm = rawText.Contains("/AcroForm");
            e.RawEncrypt = rawText.Contains("/Encrypt");
            try
            {
                PdfFile file = PdfFile.Open(bytes, e.Password);
                Dict root = file.Root;
                Dict acro = root.Get("AcroForm") as Dict;
                e.HasAcroForm = acro != null;
                Dict enc = file.Trailer.Get("Encrypt") as Dict;
                if (enc != null)
                {
                    e.Encrypted = true;
                    e.EncryptHandler = (enc.Get("Filter") as Name) != null ? ((Name)enc.Get("Filter")).Value : null;
                    e.EncryptV = enc.Get("V") is int ? (int)enc.Get("V") : 0;
                    e.EncryptR = enc.Get("R") is int ? (int)enc.Get("R") : 0;
                }
                e.XrefKind = XrefKindOf(bytes, file.StartXRef);
                if (acro == null) return e;
                e.HasXfa = acro.Has("XFA");
                foreach (ReadField f in FormFixtures.ReadFields(file))
                {
                    e.FieldCount++;
                    e.WidgetCount += f.Widgets.Count;
                    string kind = KindOf(f);
                    int n;
                    e.FieldTypes.TryGetValue(kind, out n);
                    e.FieldTypes[kind] = n + 1;
                }
            }
            catch (Exception ex)
            {
                e.Error = ex.GetType().Name + ": " + ex.Message;
            }
            return e;
        }

        public static string KindOf(ReadField f)
        {
            switch (f.FT)
            {
                case "Tx": return "text";
                case "Sig": return "signature";
                case "Ch": return (f.Ff & FormFlags.Combo) != 0 ? "combo" : "list";
                case "Btn":
                    if ((f.Ff & FormFlags.PushButton) != 0) return "push";
                    return (f.Ff & FormFlags.Radio) != 0 ? "radio" : "check";
                default: return "unknown";
            }
        }

        private static string XrefKindOf(byte[] bytes, int pos)
        {
            if (pos < 0 || pos >= bytes.Length) return "unknown";
            while (pos < bytes.Length && (bytes[pos] == ' ' || bytes[pos] == '\r' || bytes[pos] == '\n' || bytes[pos] == '\t')) pos++;
            if (pos + 4 <= bytes.Length && bytes[pos] == 'x' && bytes[pos + 1] == 'r' && bytes[pos + 2] == 'e' && bytes[pos + 3] == 'f') return "table";
            return pos < bytes.Length && bytes[pos] >= '0' && bytes[pos] <= '9' ? "stream" : "unknown";
        }

        /// <summary>The subset: must-includes, every signature, encrypted and XFA form, then diversity fillers up to <see cref="TargetSize"/>.</summary>
        public static List<FormsCorpusEntry> Select(List<FormsCorpusEntry> all)
        {
            var forms = new List<FormsCorpusEntry>();
            foreach (FormsCorpusEntry e in all) if (e.Error == null && e.HasAcroForm) forms.Add(e);
            forms.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

            var chosen = new List<FormsCorpusEntry>();
            Action<FormsCorpusEntry> add = delegate(FormsCorpusEntry e) { if (!chosen.Contains(e)) chosen.Add(e); };
            foreach (FormsCorpusEntry e in forms)
            {
                bool must = Array.IndexOf(MustInclude, e.Name) >= 0 || e.Name.StartsWith("annotation-tx", StringComparison.Ordinal);
                if (must || e.FieldTypes.ContainsKey("signature") || e.Encrypted || e.HasXfa) add(e);
            }
            // Fillers: one file per not yet covered (kind set, xref kind) combination, smallest field count first.
            var covered = new HashSet<string>();
            foreach (FormsCorpusEntry e in chosen) covered.Add(Signature(e));
            var rest = new List<FormsCorpusEntry>(forms);
            rest.Sort((a, b) => a.FieldCount != b.FieldCount ? a.FieldCount.CompareTo(b.FieldCount) : string.CompareOrdinal(a.Name, b.Name));
            foreach (FormsCorpusEntry e in rest)
            {
                if (chosen.Count >= TargetSize) break;
                if (!chosen.Contains(e) && e.FieldCount >= 1 && covered.Add(Signature(e))) add(e);
            }
            foreach (FormsCorpusEntry e in rest)
            {
                if (chosen.Count >= TargetSize) break;
                if (e.FieldCount >= 3) add(e);
            }
            chosen.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return chosen;
        }

        private static string Signature(FormsCorpusEntry e)
        {
            return string.Join(",", new List<string>(e.FieldTypes.Keys).ToArray()) + "|" + e.XrefKind;
        }

        public static JObject ToJson(FormsCorpusEntry e)
        {
            var types = new JArray();
            foreach (KeyValuePair<string, int> kv in e.FieldTypes) types.Add(kv.Key);
            var o = new JObject();
            o["name"] = e.Name;
            o["sha256"] = e.Sha256;
            o["password"] = e.Password;
            o["fieldCount"] = e.FieldCount;
            o["widgetCount"] = e.WidgetCount;
            o["fieldTypes"] = types;
            o["encrypted"] = e.Encrypted
                ? (JToken)new JObject { { "handler", e.EncryptHandler }, { "v", e.EncryptV }, { "r", e.EncryptR } }
                : JValue.CreateNull();
            o["xrefKind"] = e.XrefKind;
            o["hasXfa"] = e.HasXfa;
            return o;
        }
    }
}
