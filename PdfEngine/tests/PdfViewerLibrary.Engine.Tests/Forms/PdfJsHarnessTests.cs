// Test code; original code, no pdf.js port.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public class PdfJsHarnessTests
    {
        private static string OracleDir() { return Path.Combine(Corpus.EngineDir(), "corpus", "pdfjs-oracle"); }

        /// <summary>Fixture variants: name, xref stream, encryption.</summary>
        private static IEnumerable<KeyValuePair<string, FormPdfBuilder>> FixtureVariants()
        {
            foreach (bool stream in new[] { false, true })
            {
                foreach (FormEncryption e in new[] { FormEncryption.None, FormEncryption.Rc4_40, FormEncryption.Rc4_128, FormEncryption.Aes128, FormEncryption.Aes256 })
                {
                    var b = new FormPdfBuilder();
                    if (stream) b.XrefStream();
                    if (e != FormEncryption.None) b.Encrypt(e);
                    FormFixtures.BuildFull(b);
                    string name = "full-" + (stream ? "xrefstream" : "table") + "-" + e.ToString().ToLowerInvariant().Replace("_", "") + ".pdf";
                    yield return new KeyValuePair<string, FormPdfBuilder>(name, b);
                }
            }
        }

        /// <summary>
        /// Writes FormFixtures.BuildFull in every xref/encryption variant plus fixtures.json to the folder named by
        /// PDFENGINE_EXPORT_FORM_FIXTURES (the oracle uses PdfEngine/corpus/pdfjs-oracle/fixtures). Skipped otherwise.
        /// </summary>
        [ExportFormFixturesFact]
        public void ExportFormFixtures()
        {
            string dir = Environment.GetEnvironmentVariable("PDFENGINE_EXPORT_FORM_FIXTURES");
            Directory.CreateDirectory(dir);
            var list = new JArray();
            foreach (KeyValuePair<string, FormPdfBuilder> v in FixtureVariants())
            {
                File.WriteAllBytes(Path.Combine(dir, v.Key), v.Value.Build());
                list.Add(new JObject { { "name", v.Key }, { "password", v.Value.Password } });
            }
            File.WriteAllText(Path.Combine(dir, "fixtures.json"), new JObject { { "files", list } }.ToString(Formatting.Indented) + "\n", new UTF8Encoding(false));
        }

        [Fact]
        public void FixtureVariantsHaveDistinctNames()
        {
            var seen = new HashSet<string>();
            foreach (KeyValuePair<string, FormPdfBuilder> v in FixtureVariants()) Assert.True(seen.Add(v.Key), v.Key);
            Assert.Equal(10, seen.Count);
        }

        [PdfJsHarnessFact]
        public void CheckScriptReadsAFixtureAndReportsItsFieldValues()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "pdfjs-harness-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                var b = new FormPdfBuilder();
                FormFixtures.BuildFull(b);
                string pdf = Path.Combine(tmp, "full.pdf");
                File.WriteAllBytes(pdf, b.Build());

                HarnessResult r = PdfJsHarness.Run("check.mjs", pdf);
                Assert.True(r.ExitCode == 0, r.StdErr + r.StdOut);
                JObject json = r.Json;
                Assert.True((bool)json["ok"]);
                Assert.Equal(1, (int)json["numPages"]);
                Assert.Empty((JArray)json["errors"]);
                Assert.Empty((JArray)json["warnings"]);
                Assert.Equal("Hello", (string)json["fields"]["text"]["value"]);
                Assert.Equal("Tx", (string)json["fields"]["text"]["type"]);
                Assert.Equal("B", (string)json["fields"]["radio"]["value"]);
                Assert.Equal(3, (int)json["fields"]["radio"]["widgets"]);
                Assert.Equal("two", (string)json["fields"]["combo"]["value"][0]);
            }
            finally
            {
                Directory.Delete(tmp, true);
            }
        }

        [PdfJsHarnessFact]
        public void SaveScriptWritesValuesAndAppearancesThatCheckReadsBack()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "pdfjs-harness-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                var b = new FormPdfBuilder();
                FormFixtures.BuildFull(b);
                string pdf = Path.Combine(tmp, "full.pdf");
                File.WriteAllBytes(pdf, b.Build());
                string values = Path.Combine(tmp, "values.json");
                File.WriteAllText(values, "{ \"text\": \"Caf\\u00e9\", \"check\": false, \"radio\": \"A\" }");
                string output = Path.Combine(tmp, "out.pdf");

                HarnessResult s = PdfJsHarness.Run("save.mjs", pdf, values, output);
                Assert.True(s.ExitCode == 0, s.StdErr);

                JObject app = JObject.Parse(File.ReadAllText(output + ".appearances.json"));
                JToken text = null;
                foreach (JToken w in (JArray)app["widgets"]) if ((string)w["fieldName"] == "text") text = w;
                Assert.NotNull(text);
                Assert.True((bool)text["changed"]);
                Assert.Contains("(Caf\u00e9) Tj", (string)text["streams"][""]);

                JObject read = PdfJsHarness.Run("check.mjs", output).Json;
                Assert.True((bool)read["ok"]);
                Assert.Equal("Caf\u00e9", (string)read["fields"]["text"]["value"]);
                Assert.Equal("A", (string)read["fields"]["radio"]["value"]);
                Assert.Equal("Off", (string)read["fields"]["check"]["value"]);
            }
            finally
            {
                Directory.Delete(tmp, true);
            }
        }

        private static HarnessResult CheckModified(Func<byte[], byte[]> modify)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "pdfjs-harness-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                var b = new FormPdfBuilder();
                FormFixtures.BuildFull(b);
                string pdf = Path.Combine(tmp, "bad.pdf");
                File.WriteAllBytes(pdf, modify(b.Build()));
                return PdfJsHarness.Run("check.mjs", pdf);
            }
            finally
            {
                Directory.Delete(tmp, true);
            }
        }

        private static int LastIndexOf(byte[] data, string ascii)
        {
            byte[] needle = Encoding.ASCII.GetBytes(ascii);
            for (int i = data.Length - needle.Length; i >= 0; i--)
            {
                int j = 0;
                while (j < needle.Length && data[i + j] == needle[j]) j++;
                if (j == needle.Length) return i;
            }
            return -1;
        }

        [PdfJsHarnessFact]
        public void CheckScriptFailsOnABogusStartXref()
        {
            HarnessResult r = CheckModified(data =>
            {
                int i = LastIndexOf(data, "startxref");
                Assert.True(i > 0);
                var head = new byte[i];
                Array.Copy(data, head, i);
                byte[] tail = Encoding.ASCII.GetBytes("startxref\n123\n%%EOF\n");
                var all = new byte[head.Length + tail.Length];
                head.CopyTo(all, 0);
                tail.CopyTo(all, head.Length);
                return all;
            });
            Assert.Equal(1, r.ExitCode);
            Assert.False((bool)r.Json["ok"]);
            Assert.Contains("Indexing all PDF objects", r.Json["warnings"].ToString());
        }

        [PdfJsHarnessFact]
        public void CheckScriptFailsOnACorruptedAppearanceStream()
        {
            HarnessResult r = CheckModified(data =>
            {
                int i = LastIndexOf(data, "(Hello) Tj");
                Assert.True(i > 0, "the fixture no longer has an uncompressed '(Hello) Tj' appearance");
                var copy = (byte[])data.Clone();
                copy[i + 8] = (byte)'<';
                copy[i + 9] = (byte)'<';
                return copy;
            });
            Assert.Equal(1, r.ExitCode);
            Assert.False((bool)r.Json["ok"]);
            Assert.True(((JArray)r.Json["warnings"]).Count + ((JArray)r.Json["errors"]).Count > 0);
        }

        [PdfJsHarnessFact]
        public void CheckScriptFailsOnACorruptedChoiceAppearanceStream()
        {
            HarnessResult r = CheckModified(data =>
            {
                int i = LastIndexOf(data, "(two) Tj");
                Assert.True(i > 0, "the fixture no longer has an uncompressed '(two) Tj' combo appearance");
                var copy = (byte[])data.Clone();
                copy[i + 6] = (byte)'X';
                copy[i + 7] = (byte)'q';
                return copy;
            });
            Assert.Equal(1, r.ExitCode);
            Assert.False((bool)r.Json["ok"]);
            Assert.Contains("Unknown command", r.Json["warnings"].ToString());
        }

        [PdfJsHarnessFact]
        public void CheckScriptFailsOnAWrongStreamLength()
        {
            string changed = null;
            byte[] modified = null;
            HarnessResult r = CheckModified(data =>
            {
                // Change the last digit of a direct /Length (the byte count of the file stays the same, so the xref stays valid).
                string text = Encoding.GetEncoding(28591).GetString(data);
                Match m = Regex.Match(text, @"/Length (\d+)(?!\d)(?!\s+\d+\s+R)");
                Assert.True(m.Success, "the fixture has no stream with a direct /Length");
                Group digits = m.Groups[1];
                int last = digits.Index + digits.Length - 1;
                var copy = (byte[])data.Clone();
                copy[last] = (byte)(copy[last] == '0' ? '1' : copy[last] - 1);
                changed = m.Value;
                modified = copy;
                return copy;
            });
            Assert.Equal(1, r.ExitCode);
            Assert.False((bool)r.Json["ok"]);
            Assert.Contains("does not end at", r.Json["errors"].ToString());
            Assert.NotNull(changed);

            // The reported offset is the last startxref of the file.
            MatchCollection startXRefs = Regex.Matches(Encoding.GetEncoding(28591).GetString(modified), @"startxref\s+(\d+)");
            Assert.True(startXRefs.Count > 0);
            Assert.Equal(long.Parse(startXRefs[startXRefs.Count - 1].Groups[1].Value), (long)r.Json["lastStartXRef"]);
        }

        // An incremental file whose second revision rewrites the content stream and the indirect /Length object of it:
        // the first revision's stream is still correct for the first revision's /Length.
        private static byte[] IncrementalFileWithARedefinedLength()
        {
            var sb = new StringBuilder();
            var offsets = new Dictionary<int, int>();
            Action<int, string> obj = (num, body) =>
            {
                offsets[num] = sb.Length;
                sb.Append(num).Append(" 0 obj\n").Append(body).Append("\nendobj\n");
            };
            Func<string, int, string> stream = (content, lengthObj) => "<< /Length " + lengthObj + " 0 R >>\nstream\n" + content + "endstream";
            sb.Append("%PDF-1.4\n");
            obj(1, "<< /Type /Catalog /Pages 2 0 R >>");
            obj(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
            obj(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Contents 4 0 R >>");
            obj(4, stream("q\nQ\n\n", 5));
            obj(5, "5");
            int xref1 = sb.Length;
            sb.Append("xref\n0 6\n0000000000 65535 f \n");
            for (int n = 1; n <= 5; n++) sb.Append(offsets[n].ToString("D10")).Append(" 00000 n \n");
            sb.Append("trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n").Append(xref1).Append("\n%%EOF\n");

            obj(4, stream("q\nQ\nq\nQ\n\n", 5));
            obj(5, "9");
            int xref2 = sb.Length;
            sb.Append("xref\n4 2\n");
            for (int n = 4; n <= 5; n++) sb.Append(offsets[n].ToString("D10")).Append(" 00000 n \n");
            sb.Append("trailer\n<< /Size 6 /Root 1 0 R /Prev ").Append(xref1).Append(" >>\nstartxref\n").Append(xref2).Append("\n%%EOF\n");
            return Encoding.ASCII.GetBytes(sb.ToString());
        }

        [PdfJsHarnessFact]
        public void CheckScriptAcceptsAnIncrementalFileThatRedefinesAnIndirectLength()
        {
            HarnessResult r = CheckModified(data => IncrementalFileWithARedefinedLength());
            Assert.True(r.ExitCode == 0, r.StdOut + r.StdErr);
            Assert.True((bool)r.Json["ok"]);
            Assert.Empty((JArray)r.Json["errors"]);
            Assert.Empty((JArray)r.Json["warnings"]);
        }

        [PdfJsHarnessFact]
        public void CheckScriptStillFailsWhenTheRedefinedIndirectLengthIsWrongForItsRevision()
        {
            HarnessResult r = CheckModified(data =>
            {
                string text = Encoding.ASCII.GetString(IncrementalFileWithARedefinedLength());
                // The second revision's /Length object says 7 while its stream holds 9 bytes: same size, wrong value.
                int i = text.LastIndexOf("5 0 obj\n9\n", StringComparison.Ordinal);
                Assert.True(i > 0);
                return Encoding.ASCII.GetBytes(text.Substring(0, i) + "5 0 obj\n7\n" + text.Substring(i + "5 0 obj\n9\n".Length));
            });
            Assert.False((bool)r.Json["ok"]);
            Assert.Contains("does not end at", r.Json["errors"].ToString());
        }

        [PdfJsHarnessFact]
        public void SaveScriptSetsAStringCheckBoxValueOnlyOnTheMatchingExportValue()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "pdfjs-harness-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                var b = new FormPdfBuilder();
                FormFixtures.BuildFull(b);
                string pdf = Path.Combine(tmp, "full.pdf");
                File.WriteAllBytes(pdf, b.Build());
                foreach (string value in new[] { "Nope", "Choice1" })
                {
                    string values = Path.Combine(tmp, "values.json");
                    File.WriteAllText(values, "{ \"check\": \"" + value + "\" }");
                    string output = Path.Combine(tmp, "out-" + value + ".pdf");
                    HarnessResult s = PdfJsHarness.Run("save.mjs", pdf, values, output);
                    Assert.True(s.ExitCode == 0, s.StdErr);
                    JObject app = JObject.Parse(File.ReadAllText(output + ".appearances.json"));
                    JToken check = null;
                    foreach (JToken w in (JArray)app["widgets"]) if ((string)w["fieldName"] == "check") check = w;
                    Assert.NotNull(check);
                    Assert.Equal(value == "Nope" ? "Off" : "Choice1", (string)check["as"]);
                    JObject read = PdfJsHarness.Run("check.mjs", output).Json;
                    Assert.Equal(value == "Nope" ? "Off" : "Choice1", (string)read["fields"]["check"]["value"]);
                }
            }
            finally
            {
                Directory.Delete(tmp, true);
            }
        }

        [PdfJsHarnessFact]
        public void CheckScriptReportsAnErrorForAFileThatIsNotAPdf()
        {
            string file = Path.GetTempFileName();
            try
            {
                File.WriteAllText(file, "not a pdf");
                HarnessResult r = PdfJsHarness.Run("check.mjs", file);
                Assert.Equal(1, r.ExitCode);
                Assert.False((bool)r.Json["ok"]);
                Assert.NotEmpty((JArray)r.Json["errors"]);
            }
            finally
            {
                File.Delete(file);
            }
        }
    }
}
