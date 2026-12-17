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
            // The manifest files are the pdf.js test PDFs.
            string shared = Path.Combine(Corpus.PdfsDir(), e.File);
            byte[] bytes = File.Exists(shared) ? Corpus.ReadPdf(e.File) : File.ReadAllBytes(Path.Combine(CorpusDir(), e.File));
            return PdfFile.Open(bytes, e.Password);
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
                            int depth = 0, marked = 0;
                            foreach (int fn in list.FnArray)
                            {
                                if (fn == Ops.Save) depth++;
                                if (fn == Ops.Restore) depth--;
                                Assert.True(depth >= 0, entry.File + " page " + i + ": restore without save");
                                if (fn == Ops.BeginMarkedContent || fn == Ops.BeginMarkedContentProps) marked++;
                                if (fn == Ops.EndMarkedContent) marked--;
                                Assert.True(marked >= 0, entry.File + " page " + i + ": EMC without BMC/BDC");
                            }
                            // ClosePendingRestoreOps and the marked content closing guarantee balanced lists.
                            Assert.True(depth == 0, entry.File + " page " + i + ": unbalanced save/restore " + depth);
                            Assert.True(marked == 0, entry.File + " page " + i + ": unbalanced marked content " + marked);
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

        [Theory]
        [MemberData(nameof(PinnedPages))]
        public void OperatorListOfAStablePageIsPinned(string file, int pageIndex, int count, string firstOps)
        {
            Page page = PdfFile.Open(Corpus.ReadPdf(file), null).Catalog.GetPage(pageIndex);
            OperatorList list = page.GetOperatorList();
            var names = new List<string>();
            for (int i = 0; i < Math.Min(8, list.FnArray.Count); i++) names.Add(OpName(list.FnArray[i]));
            _output.WriteLine(file + " " + pageIndex + " " + list.FnArray.Count + " " + string.Join(",", names));
            Assert.Equal(count, list.FnArray.Count);
            Assert.Equal(firstOps, string.Join(",", names));
        }

        private static string OpName(int fn)
        {
            foreach (System.Reflection.FieldInfo f in typeof(Ops).GetFields())
            {
                if (f.IsLiteral && f.FieldType == typeof(int) && (int)f.GetRawConstantValue() == fn) return f.Name;
            }
            return fn.ToString();
        }

        public static IEnumerable<object[]> PinnedPages()
        {
            yield return new object[] { "tracemonkey.pdf", 0, 401, "BeginText,Dependency,SetFont,MoveText,ShowText,MoveText,ShowText,Dependency" };
            yield return new object[] { "basicapi.pdf", 0, 235, "SetLineWidth,SetLineCap,SetLineJoin,SetDash,SetStrokeRGBColor,SetFillRGBColor,BeginText,Dependency" };
            yield return new object[] { "alphatrans.pdf", 0, 153, "SetLineWidth,SetLineCap,SetLineJoin,SetDash,SetStrokeRGBColor,SetFillRGBColor,BeginText,Dependency" };
        }
    }
}
