// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;

namespace PdfEngine.ReferenceCompare
{
    public sealed class RunConfig
    {
        public RunConfig()
        {
            ManifestPath = "manifest.json";
            PdfsDir = @"C:\CommonLibrary\_PortCorpus\pdfs";
            ReferenceDir = @"C:\CommonLibrary\_PortCorpus\reference";
            OutDir = @"C:\CommonLibrary\_PortCorpus\compare";
            MaxPages = 10;
            Options = new ComparisonOptions();
        }

        public string ManifestPath { get; set; }
        public string PdfsDir { get; set; }
        public string ReferenceDir { get; set; }
        public string OutDir { get; set; }
        /// <summary>File name substring filter, or null.</summary>
        public string Filter { get; set; }
        /// <summary>Pages per document that are rendered and compared (the reference has at most 10).</summary>
        public int MaxPages { get; set; }
        public ComparisonOptions Options { get; set; }
    }

    /// <summary>Runs every corpus document through an engine and compares with the reference outputs.</summary>
    public static class CompareRunner
    {
        public static readonly string[] ImageVariants = { "72-aa", "150-aa", "150-noaa" };

        sealed class ManifestEntry { public string File; public string Password; }

        sealed class ReferenceStatus { public string Status; public bool MetadataCrashed; }

        public static RunReport Run(RunConfig config, Func<IEngineUnderTest> engineFactory, Action<string> log)
        {
            if (log == null) log = delegate { };
            var report = new RunReport { Generated = DateTime.Now, Options = config.Options };
            var entries = ReadManifest(config.ManifestPath, config.Filter);
            var statuses = ReadSummary(Path.Combine(config.ReferenceDir, "summary.json"));
            var dists = NewDistributions();

            foreach (var entry in entries)
            {
                var sw = Stopwatch.StartNew();
                var result = new DocumentResult { File = entry.File };
                try
                {
                    using (var engine = engineFactory())
                    {
                        report.Engine = engine.Name;
                        CompareDocument(config, entry, statuses, engine, result, dists);
                    }
                }
                catch (Exception ex)
                {
                    result.Checks.Add(new CheckResult { Kind = "document", Status = CheckStatus.Fail, Message = "harness error: " + ex.Message });
                }
                result.Seconds = sw.Elapsed.TotalSeconds;
                report.Documents.Add(result);
                log(string.Format("{0,-60} {1}", entry.File, result.Status));
            }
            foreach (var d in dists.Values) report.Distributions.Add(d.ToString());
            return report;
        }

        public static Dictionary<string, Distribution> NewDistributions()
        {
            var d = new Dictionary<string, Distribution>();
            foreach (string n in new[] { "overTolerancePercent", "ssim", "maxChannelDifference", "meanChannelDifference" })
                d[n] = new Distribution(n);
            return d;
        }

        public static void AddToDistributions(Dictionary<string, Distribution> dists, ImageCompareResult r)
        {
            if (!r.SizeMatches) return;
            dists["overTolerancePercent"].Add(r.OverTolerancePercent);
            dists["ssim"].Add(r.Ssim);
            dists["maxChannelDifference"].Add(r.MaxChannelDifference);
            dists["meanChannelDifference"].Add(r.MeanChannelDifference);
        }

        static void CompareDocument(RunConfig config, ManifestEntry entry, Dictionary<string, ReferenceStatus> statuses,
            IEngineUnderTest engine, DocumentResult result, Dictionary<string, Distribution> dists)
        {
            string name = Path.GetFileNameWithoutExtension(entry.File);
            string refDir = Path.Combine(config.ReferenceDir, name);
            string pdfPath = Path.Combine(config.PdfsDir, entry.File);
            if (!Directory.Exists(refDir)) { result.Checks.Add(Skip("open", "no reference folder " + refDir)); return; }
            if (!File.Exists(pdfPath)) { result.Checks.Add(Skip("open", "corpus file missing: " + pdfPath)); return; }

            ReferenceStatus rs;
            statuses.TryGetValue(entry.File, out rs);
            string docJson = Path.Combine(refDir, "document.json");
            DocumentData refData = File.Exists(docJson) ? DocumentData.LoadReference(docJson) : null;

            try { engine.Load(File.ReadAllBytes(pdfPath), entry.Password); }
            catch (Exception ex)
            {
                if (refData != null && !refData.Loaded && entry.Password == null)
                    result.Checks.Add(Skip("open", "neither engine could open it and the manifest has no password: " + ex.Message));
                else
                    result.Checks.Add(new CheckResult { Kind = "open", Status = CheckStatus.Fail, Message = "engine could not open the document: " + ex.Message });
                return;
            }
            var open = new CheckResult { Kind = "open", Status = CheckStatus.Pass, Message = "opened" };
            if (refData != null && !refData.Loaded)
            {
                open.Message = "opened (the reference could not open it)";
                open.KnownDefects.Add(KnownDefects.EncryptionUnsupported);
            }
            result.Checks.Add(open);

            // Document data.
            if (refData == null || !refData.Loaded)
            {
                result.Checks.Add(Skip("document", "the reference has no document data"));
                return;
            }
            result.Checks.Add(CompareData(engine, refData, rs != null && rs.MetadataCrashed, config.Options));

            int pages = Math.Min(config.MaxPages, refData.Pages.Count);
            for (int page = 1; page <= pages; page++)
            {
                result.Checks.Add(CompareText(engine, refDir, page, config.Options));
                result.Checks.Add(CompareWords(engine, refDir, page));
                foreach (string variant in ImageVariants)
                    result.Checks.Add(CompareImage(engine, refDir, name, page, variant, config, dists));
            }
            result.Checks.Add(CompareExport(engine, refDir, false, config.Options));
            result.Checks.Add(CompareExport(engine, refDir, true, config.Options));
        }

        static CheckResult CompareData(IEngineUnderTest engine, DocumentData refData, bool metadataCrashed, ComparisonOptions options)
        {
            var c = new CheckResult { Kind = "document" };
            try
            {
                var diffs = DocumentComparer.Compare(refData, engine.GetDocumentData(), options, metadataCrashed);
                var failures = Difference.Failures(diffs, options);
                foreach (var d in diffs)
                {
                    c.Details.Add(d.ToString());
                    if (d.KnownDefectId != null && !c.KnownDefects.Contains(d.KnownDefectId)) c.KnownDefects.Add(d.KnownDefectId);
                }
                c.Status = failures.Count == 0 ? CheckStatus.Pass : CheckStatus.Fail;
                c.Message = failures.Count == 0 ? "document data matches" : failures.Count + " difference(s)";
            }
            catch (EngineFeatureNotSupportedException ex) { c.Status = CheckStatus.Skip; c.Message = ex.Message; }
            catch (Exception ex) { c.Status = CheckStatus.Fail; c.Message = "document data failed: " + ex.Message; }
            return c;
        }

        static CheckResult CompareText(IEngineUnderTest engine, string refDir, int page, ComparisonOptions options)
        {
            var c = new CheckResult { Kind = "text", Page = page };
            string refFile = Path.Combine(refDir, "page-" + page.ToString("000") + ".txt");
            if (!File.Exists(refFile)) { c.Status = CheckStatus.Skip; c.Message = "no reference text"; return c; }
            try
            {
                string actual = engine.GetPageText(page);
                var r = TextComparer.Compare(File.ReadAllText(refFile, Encoding.UTF8), actual, options.NormalizeText,
                    "reference/page-" + page.ToString("000") + ".txt", "actual");
                c.Status = r.Equal ? CheckStatus.Pass : CheckStatus.Fail;
                c.Message = r.Equal ? "text matches" : string.Format("{0} line(s) removed, {1} added", r.RemovedLines, r.AddedLines);
                if (!r.Equal) c.Details.Add(r.UnifiedDiff);
            }
            catch (EngineFeatureNotSupportedException ex) { c.Status = CheckStatus.Skip; c.Message = ex.Message; }
            catch (Exception ex) { c.Status = CheckStatus.Fail; c.Message = "text extraction failed: " + ex.Message; }
            return c;
        }

        static CheckResult CompareImage(IEngineUnderTest engine, string refDir, string docName, int page, string variant,
            RunConfig config, Dictionary<string, Distribution> dists)
        {
            var c = new CheckResult { Kind = "image", Page = page, Variant = variant };
            string refFile = Path.Combine(refDir, "render-" + page.ToString("000") + "-" + variant + ".png");
            if (!File.Exists(refFile)) { c.Status = CheckStatus.Skip; c.Message = "no reference image"; return c; }
            string[] parts = variant.Split('-');
            try
            {
                PixelImage actual = engine.RenderPage(page, int.Parse(parts[0]), parts[1] == "aa");
                PixelImage reference = PixelImage.Load(refFile);
                var r = ImageComparer.Compare(reference, actual, config.Options);
                c.Status = r.Passed ? CheckStatus.Pass : CheckStatus.Fail;
                c.Message = r.Passed ? "image matches" : r.Reason;
                if (r.SizeMatches)
                {
                    c.Metrics["overTolerancePercent"] = r.OverTolerancePercent;
                    c.Metrics["ssim"] = r.Ssim;
                    c.Metrics["maxChannelDifference"] = r.MaxChannelDifference;
                    c.Metrics["meanChannelDifference"] = r.MeanChannelDifference;
                    AddToDistributions(dists, r);
                    if (!r.Passed)
                    {
                        string rel = Path.Combine("diff", docName, "render-" + page.ToString("000") + "-" + variant + "-diff.png");
                        ImageComparer.CreateDiffImage(reference, actual, config.Options.PixelTolerance).SavePng(Path.Combine(config.OutDir, rel));
                        c.DiffImage = rel.Replace('\\', '/');
                    }
                }
            }
            catch (EngineFeatureNotSupportedException ex) { c.Status = CheckStatus.Skip; c.Message = ex.Message; }
            catch (Exception ex) { c.Status = CheckStatus.Fail; c.Message = "render failed: " + ex.Message; }
            return c;
        }

        static string StripSubset(string font)
        {
            if (font != null && font.Length > 7 && font[6] == '+') return font.Substring(7);
            return font;
        }

        // Rules of ACCEPTANCE.md: the reference lacks the first word of the page and ends with an empty word. The words the
        // reference returns must match in text and order, bounds within 2 px, font size within 0.1. Font names are
        // compared without the subset prefix and reported in the metrics (fontNameMismatches), they do not fail the check.
        static CheckResult CompareWords(IEngineUnderTest engine, string refDir, int page)
        {
            var c = new CheckResult { Kind = "words", Page = page };
            string refFile = Path.Combine(refDir, "words-" + page.ToString("000") + ".json");
            var textEngine = engine as ITextEngineUnderTest;
            if (!File.Exists(refFile)) { c.Status = CheckStatus.Skip; c.Message = "no reference words"; return c; }
            if (textEngine == null) { c.Status = CheckStatus.Skip; c.Message = "word lists are not supported yet"; return c; }
            try
            {
                var expected = new List<JToken>();
                foreach (JToken t in JArray.Parse(File.ReadAllText(refFile, Encoding.UTF8).TrimStart('\uFEFF')))
                    if (!string.IsNullOrEmpty((string)t["text"])) expected.Add(t);
                IList<WordData> all = textEngine.GetWords(page);
                var actual = new List<WordData>();
                foreach (WordData w in all) if (!string.IsNullOrEmpty(w.Text)) actual.Add(w);
                bool skippedFirst = false;
                if (actual.Count == expected.Count + 1) { actual.RemoveAt(0); skippedFirst = true; }
                if (actual.Count != expected.Count)
                {
                    c.Status = CheckStatus.Fail;
                    c.Message = string.Format("{0} word(s), the reference has {1}", actual.Count, expected.Count);
                    AddWordDiff(c, expected, actual);
                    return c;
                }
                int bad = 0, fonts = 0;
                for (int i = 0; i < expected.Count; i++)
                {
                    JToken e = expected[i];
                    WordData a = actual[i];
                    JToken b = e["bounds"];
                    bool ok = (string)e["text"] == a.Text
                        && Math.Abs((double)b["x"] - a.X) <= 2 && Math.Abs((double)b["y"] - a.Y) <= 2
                        && Math.Abs((double)b["width"] - a.Width) <= 2 && Math.Abs((double)b["height"] - a.Height) <= 2
                        && Math.Abs((double)e["fontSize"] - a.FontSize) <= 0.1;
                    if (!ok)
                    {
                        bad++;
                        if (c.Details.Count < 8)
                            c.Details.Add(string.Format(CultureInfo.InvariantCulture, "word {0}: expected '{1}' [{2},{3},{4},{5}] size {6}, got '{7}' [{8:F1},{9:F1},{10:F1},{11:F1}] size {12:F1}",
                                i, (string)e["text"], (double)b["x"], (double)b["y"], (double)b["width"], (double)b["height"], (double)e["fontSize"],
                                a.Text, a.X, a.Y, a.Width, a.Height, a.FontSize));
                    }
                    if (StripSubset((string)e["fontName"]) != StripSubset(a.FontName)) fonts++;
                }
                c.Metrics["fontNameMismatches"] = fonts;
                c.Status = bad == 0 ? CheckStatus.Pass : CheckStatus.Fail;
                c.Message = bad == 0 ? "words match" + (skippedFirst ? " (first word skipped)" : "") : bad + " of " + expected.Count + " word(s) differ";
            }
            catch (EngineFeatureNotSupportedException ex) { c.Status = CheckStatus.Skip; c.Message = ex.Message; }
            catch (Exception ex) { c.Status = CheckStatus.Fail; c.Message = "word extraction failed: " + ex.Message; }
            return c;
        }

        static void AddWordDiff(CheckResult c, List<JToken> expected, List<WordData> actual)
        {
            int n = Math.Min(expected.Count, actual.Count);
            for (int i = 0; i < n && c.Details.Count < 8; i++)
                if ((string)expected[i]["text"] != actual[i].Text)
                    c.Details.Add("word " + i + ": expected '" + (string)expected[i]["text"] + "', got '" + actual[i].Text + "'");
        }

        static CheckResult CompareExport(IEngineUnderTest engine, string refDir, bool physical, ComparisonOptions options)
        {
            var c = new CheckResult { Kind = "export", Variant = physical ? "physlayout" : "reading" };
            string refFile = Path.Combine(refDir, physical ? "export-text-physlayout.txt" : "export-text.txt");
            var textEngine = engine as ITextEngineUnderTest;
            if (!File.Exists(refFile)) { c.Status = CheckStatus.Skip; c.Message = "no reference export"; return c; }
            if (textEngine == null) { c.Status = CheckStatus.Skip; c.Message = "export text is not supported yet"; return c; }
            try
            {
                string actual = textEngine.GetExportText(physical);
                var r = TextComparer.Compare(File.ReadAllText(refFile, Encoding.UTF8), actual, options.NormalizeText,
                    "reference/" + Path.GetFileName(refFile), "actual");
                c.Status = r.Equal ? CheckStatus.Pass : CheckStatus.Fail;
                c.Message = r.Equal ? "export text matches" : string.Format("{0} line(s) removed, {1} added", r.RemovedLines, r.AddedLines);
                if (!r.Equal) c.Details.Add(r.UnifiedDiff);
            }
            catch (EngineFeatureNotSupportedException ex) { c.Status = CheckStatus.Skip; c.Message = ex.Message; }
            catch (Exception ex) { c.Status = CheckStatus.Fail; c.Message = "export text failed: " + ex.Message; }
            return c;
        }

        static CheckResult Skip(string kind, string message)
        {
            return new CheckResult { Kind = kind, Status = CheckStatus.Skip, Message = message };
        }

        /// <summary>The filter is a case-insensitive substring; several alternatives are separated by '|'.</summary>
        public static bool MatchesFilter(string file, string filter)
        {
            foreach (string part in filter.Split('|'))
            {
                if (part.Length > 0 && file.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        static List<ManifestEntry> ReadManifest(string path, string filter)
        {
            var list = new List<ManifestEntry>();
            JObject root = JObject.Parse(File.ReadAllText(path, Encoding.UTF8).TrimStart('\uFEFF'));
            foreach (JObject f in (JArray)root["files"])
            {
                string file = (string)f["file"];
                if (!string.IsNullOrEmpty(filter) && !MatchesFilter(file, filter)) continue;
                list.Add(new ManifestEntry { File = file, Password = (string)f["password"] });
            }
            return list;
        }

        static Dictionary<string, ReferenceStatus> ReadSummary(string path)
        {
            var map = new Dictionary<string, ReferenceStatus>();
            if (!File.Exists(path)) return map;
            JObject root = JObject.Parse(File.ReadAllText(path, Encoding.UTF8).TrimStart('\uFEFF'));
            var docs = root["documents"] as JArray;
            if (docs == null) return map;
            foreach (JObject d in docs)
            {
                var rs = new ReferenceStatus { Status = (string)d["status"] };
                var crashed = d["crashedSteps"] as JArray;
                if (crashed != null)
                    foreach (JToken t in crashed)
                        if (((string)t ?? "").StartsWith("metadata", StringComparison.Ordinal)) rs.MetadataCrashed = true;
                map[(string)d["file"]] = rs;
            }
            return map;
        }
    }
}
