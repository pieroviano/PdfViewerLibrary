// Evaluates the first pages of every file of the corpus (corpus/manifest.json) into operator lists and checks the lists
// are well formed. Original tests; the corpus files are Apache-2.0, Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Engine.Tests.Evaluator
{
    internal static class CorpusManifest
    {
        public sealed class Entry
        {
            public string File;
            public string Password;
        }

        public static string FindManifest()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null)
            {
                string candidate = Path.Combine(dir, "PdfEngine", "corpus", "manifest.json");
                if (File.Exists(candidate)) return candidate;
                candidate = Path.Combine(dir, "corpus", "manifest.json");
                if (File.Exists(candidate)) return candidate;
                dir = Path.GetDirectoryName(dir);
            }
            throw new FileNotFoundException("corpus/manifest.json was not found above " + AppContext.BaseDirectory);
        }

        public static string CorpusDir()
        {
            JObject manifest = JObject.Parse(File.ReadAllText(FindManifest()));
            return (string)manifest["corpusDir"];
        }

        public static List<Entry> Entries()
        {
            JObject manifest = JObject.Parse(File.ReadAllText(FindManifest()));
            string dir = (string)manifest["corpusDir"];
            var list = new List<Entry>();
            foreach (JToken f in manifest["files"])
            {
                string name = (string)f["file"];
                if (File.Exists(Path.Combine(dir, name)))
                {
                    string password = (string)f["password"];
                    if (password == null && name == "encrypted-attachment.pdf") password = "000000";
                    list.Add(new Entry { File = name, Password = password });
                }
            }
            return list;
        }

        public static PdfFile Open(Entry e)
        {
            return PdfFile.Open(File.ReadAllBytes(Path.Combine(CorpusDir(), e.File)), e.Password);
        }
    }

    public class EvaluatorCorpusTests
    {
        private readonly ITestOutputHelper _output;

        public EvaluatorCorpusTests(ITestOutputHelper output)
        {
            _output = output;
        }

        private const int MaxPages = 3;

        [Fact]
        public void OperatorListsOfTheFirstPagesOfEveryCorpusFileBuild()
        {
            var failures = new List<string>();
            var warnings = new Dictionary<string, int>();
            Action<string> onWarn = w =>
            {
                string key = w.Length > 70 ? w.Substring(0, 70) : w;
                int n;
                warnings.TryGetValue(key, out n);
                warnings[key] = n + 1;
            };
            int files = 0, pages = 0, ops = 0;
            PdfLog.Warning += onWarn;
            try
            {
                foreach (CorpusManifest.Entry entry in CorpusManifest.Entries())
                {
                    files++;
                    try
                    {
                        PdfFile file = CorpusManifest.Open(entry);
                        int numPages = Math.Min(MaxPages, file.Catalog.NumPages);
                        for (int i = 0; i < numPages; i++)
                        {
                            Page page = file.Catalog.GetPage(i);
                            OperatorList list = page.GetOperatorList();
                            Assert.Equal(list.FnArray.Count, list.ArgsArray.Count);
                            pages++;
                            ops += list.FnArray.Count;
                            int depth = 0;
                            foreach (int fn in list.FnArray)
                            {
                                if (fn == Ops.Save) depth++;
                                if (fn == Ops.Restore) depth--;
                                Assert.True(depth >= 0, entry.File + " page " + i + ": restore without save");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        failures.Add(entry.File + ": " + ex.GetType().Name + " " + ex.Message);
                    }
                }
            }
            finally
            {
                PdfLog.Warning -= onWarn;
            }
            _output.WriteLine("files " + files + ", pages " + pages + ", operations " + ops);
            foreach (var kv in warnings.OrderByDescending(k => k.Value).Take(40)) _output.WriteLine(kv.Value + "x " + kv.Key);
            foreach (string f in failures) _output.WriteLine("FAIL " + f);
            Assert.True(failures.Count == 0, string.Join("\n", failures));
        }
    }
}
