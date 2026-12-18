using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>Skips a test when the corpus outputs of the native engine are not on this machine.</summary>
    public sealed class CorpusFactAttribute : FactAttribute
    {
        public CorpusFactAttribute()
        {
            if (!CorpusReference.IsAvailable)
            {
                Skip = "The corpus or its reference outputs are not available (see PdfEngine/corpus/ACCEPTANCE.md).";
            }
        }
    }

    internal static class CorpusReference
    {
        public static string ReferenceDir =>
            Environment.GetEnvironmentVariable("PDFENGINE_REFERENCE_DIR") is string dir && dir.Length > 0
                ? dir
                : @"C:\CommonLibrary\_PortCorpus\reference";

        public static string PdfsDir => @"C:\CommonLibrary\_PortCorpus\pdfs";

        public static bool IsAvailable => Directory.Exists(ReferenceDir) && Directory.Exists(PdfsDir);

        public static IEnumerable<JObject> Documents()
        {
            foreach (var directory in Directory.GetDirectories(ReferenceDir).OrderBy(d => d, StringComparer.Ordinal))
            {
                var path = Path.Combine(directory, "document.json");
                if (File.Exists(path))
                {
                    using (var reader = new JsonTextReader(new StringReader(File.ReadAllText(path, Encoding.UTF8)))
                    { DateParseHandling = DateParseHandling.None })
                {
                    yield return JObject.Load(reader);
                }
                }
            }
        }

        public static string FindManifestPassword(string file)
        {
            var directory = AppDomain.CurrentDomain.BaseDirectory;
            while (directory != null && !File.Exists(Path.Combine(directory, "PdfEngine", "corpus", "manifest.json")))
            {
                directory = Path.GetDirectoryName(directory);
            }

            if (directory == null)
            {
                return null;
            }

            var manifest = JObject.Parse(File.ReadAllText(Path.Combine(directory, "PdfEngine", "corpus", "manifest.json")));
            var entry = ((JArray) manifest["files"]).FirstOrDefault(f => (string) f["file"] == file);
            return (string) entry?["password"];
        }
    }

    /// <summary>
    /// Compares the managed engine with what the native engine reported for the corpus
    /// (<c>PdfEngine/corpus/ACCEPTANCE.md</c>): metadata, page geometry, links, outline and destinations.
    /// </summary>
    public class CorpusReferenceTests
    {
        [CorpusFact]
        public void ManagedEngine_MatchesTheNativeReferenceOutputs()
        {
            var differences = new List<string>();
            var compared = 0;
            foreach (var reference in CorpusReference.Documents())
            {
                var file = (string) reference["file"];
                if (file == "_testpdfbuilder.pdf" || !(bool) reference["loaded"])
                {
                    continue;
                }

                var path = Path.Combine(CorpusReference.PdfsDir, file);
                if (!File.Exists(path))
                {
                    continue;
                }

                compared++;
                using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(PdfEngineKind.Managed))
                {
                    var password = CorpusReference.FindManifestPassword(file);
                    wrapper.UserPassword = password;
                    wrapper.OwnerPassword = password;
                    try
                    {
                        wrapper.LoadPdf(path);
                        Compare(file, reference, wrapper, differences);
                    }
                    catch (Exception ex)
                    {
                        differences.Add(file + ": " + ex.GetType().Name + ": " + ex.Message);
                    }
                }
            }

            Assert.True(compared > 50, "Too few corpus documents were compared: " + compared);
            Assert.True(differences.Count == 0, differences.Count + " differences:\n" + string.Join("\n", differences));
        }

        private static void Compare(string file, JObject reference, IPdfWrapper wrapper, List<string> differences)
        {
            void Check<T>(string what, T expected, T actual)
            {
                if (!EqualityComparer<T>.Default.Equals(expected, actual))
                {
                    differences.Add(file + ": " + what + ": expected " + expected + ", got " + actual);
                }
            }

            Check("pageCount", (int) reference["pageCount"], wrapper.PageCount);

            var metadata = (JObject) reference["metadata"];
            if (metadata != null)
            {
                CheckText("title", metadata, wrapper.Title, Check);
                CheckText("author", metadata, wrapper.Author, Check);
                CheckText("subject", metadata, wrapper.Subject, Check);
                CheckText("keywords", metadata, wrapper.Keywords, Check);
                CheckText("creator", metadata, wrapper.Creator, Check);
                CheckText("producer", metadata, wrapper.Producer, Check);
                CheckDate("creationDate", metadata, wrapper.CreationDate, Check);
                CheckDate("lastModifiedDate", metadata, wrapper.LastModifiedDate, Check);
            }

            var pages = wrapper.Pages;
            foreach (JObject page in (JArray) reference["pages"])
            {
                var number = (int) page["index"];
                var actual = pages[number];
                var tolerance = 0.5 * 254 / 72;
                if (Math.Abs(actual.Width - (double) page["rawWidth"]) > tolerance ||
                    Math.Abs(actual.Height - (double) page["rawHeight"]) > tolerance)
                {
                    differences.Add(file + ": page " + number + " size: expected " + page["rawWidth"] + "x" +
                                    page["rawHeight"] + ", got " + actual.Width + "x" + actual.Height);
                }

                Check("page " + number + " rotation", (int) page["rotation"], actual.Rotation);
                Check("page " + number + " isoName", (string) page["isoName"], actual.IsoaName);

                // Native GetLinks never returns the links of the last page (known defect, see the GetLinks row
                // of PdfEngine/corpus/ACCEPTANCE.md), so that page is not compared.
                if (number == wrapper.PageCount)
                {
                    continue;
                }

                var links = wrapper.GetLinks(number);
                var expectedLinks = (JArray) page["links"];
                Check("page " + number + " link count", expectedLinks.Count, links.Count);
                for (var i = 0; i < Math.Min(links.Count, expectedLinks.Count); i++)
                {
                    var b = expectedLinks[i]["bounds"];
                    var expectedBounds = new System.Drawing.Rectangle((int) b["x"], (int) b["y"], (int) b["width"],
                        (int) b["height"]);
                    Check("page " + number + " link " + i + " bounds", expectedBounds, links[i].Bounds);
                    Check("page " + number + " link " + i + " kind", (string) expectedLinks[i]["kind"],
                        links[i].Action.Kind.ToString());
                }
            }

            CompareOutline(file, (JArray) reference["outline"], wrapper.Outline, "outline", differences);
        }

        private static void CheckText(string name, JObject metadata, string actual, Action<string, string, string> check)
        {
            if (metadata[name] != null && metadata[name].Type != JTokenType.Null)
            {
                // The native engine leaves the byte order mark of UTF-16 strings in front of the text (known defect).
                check(name, ((string) metadata[name]).TrimStart('\uFEFF'), actual);
            }
        }

        private static void CheckDate(string name, JObject metadata, DateTime actual, Action<string, string, string> check)
        {
            if (metadata[name] != null && metadata[name].Type != JTokenType.Null)
            {
                check(name, (string) metadata[name], actual.ToString("s"));
            }
        }

        private static void CompareOutline(string file, JArray expected, IList<IOutlineItem> actual, string path,
            List<string> differences)
        {
            if (expected.Count != actual.Count)
            {
                differences.Add(file + ": " + path + " count: expected " + expected.Count + ", got " + actual.Count);
                return;
            }

            for (var i = 0; i < expected.Count; i++)
            {
                var e = (JObject) expected[i];
                var a = actual[i];
                var where = path + "[" + i + "]";
                if ((string) e["title"] != a.Title)
                {
                    differences.Add(file + ": " + where + " title: expected '" + e["title"] + "', got '" + a.Title + "'");
                }

                // A native item without an action reports the invalid kind -1 and page 1; the managed engine says
                // ActionUnknown and page 0 (known native defect).
                var nativeHasNoAction = (string) e["kind"] == "-1";
                if (nativeHasNoAction)
                {
                    if (a.GetKind() != LinkActionKind.ActionUnknown || a.Destination.Page != 0)
                    {
                        differences.Add(file + ": " + where + " expected no action, got " + a.GetKind());
                    }
                }
                else if ((string) e["kind"] != a.GetKind().ToString())
                {
                    differences.Add(file + ": " + where + " kind: expected " + e["kind"] + ", got " + a.GetKind());
                }

                var d = e["destination"] as JObject;
                if (d != null && !nativeHasNoAction)
                {
                    var dest = a.Destination;
                    var got = string.Join(",", dest.Page, dest.ChangeLeft, dest.ChangeTop, dest.ChangeZoom,
                        Num(dest.Left), Num(dest.Top), Num(dest.Right), Num(dest.Bottom), Num(dest.Zoom));
                    var want = string.Join(",", (int) d["page"], (bool) d["changeLeft"], (bool) d["changeTop"],
                        (bool) d["changeZoom"], Num((double) d["left"]), Num((double) d["top"]),
                        Num((double) d["right"]), Num((double) d["bottom"]), Num((double) d["zoom"]));
                    if (got != want)
                    {
                        differences.Add(file + ": " + where + " destination: expected " + want + ", got " + got);
                    }
                }

                CompareOutline(file, (JArray) e["children"], a.Children, where, differences);
            }
        }

        private static string Num(double value)
        {
            return Math.Round(value, 3).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
