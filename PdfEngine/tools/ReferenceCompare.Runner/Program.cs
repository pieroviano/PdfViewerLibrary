// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PdfEngine.ReferenceCompare;

namespace PdfEngine.ReferenceCompare.Runner
{
    static class Program
    {
        const string Usage = @"ReferenceCompare - compares an engine with the recorded reference outputs.

  ReferenceCompare [run] [options]        run the corpus through the managed engine and write report.html/json
  ReferenceCompare validate [options]     validate the image metrics on the reference set itself

Options:
  --manifest FILE        default: PdfEngine/corpus/manifest.json found above the exe
  --pdfs DIR             default: C:\CommonLibrary\_PortCorpus\pdfs
  --reference DIR        default: C:\CommonLibrary\_PortCorpus\reference
  --out DIR              default: C:\CommonLibrary\_PortCorpus\compare
  --filter TEXT          only documents whose file name contains TEXT; alternatives separated by |
  --max-pages N          pages per document (default 10)
  --pixel-tolerance N    per-channel tolerance 0..255 (default 16)
  --max-over-percent P   max % of pixels over tolerance (default 0.5)
  --min-ssim S           minimum SSIM (default 0.98)
  --ssim-window W        uniform8 | gaussian11 (default uniform8)
  --page-size-tolerance  points (default 0.5)
  --normalize-text       compare text with whitespace normalisation
  --no-known-defect ID   count the known defect ID as a failure (repeatable)
  --jobs N               parallel images for validate (default 4)
Exit code: 0 when nothing failed, 1 on failures, 2 on usage errors.";

        static int Main(string[] args)
        {
            try { return Run(args); }
            catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); Console.Error.WriteLine(Usage); return 2; }
        }

        static int Run(string[] args)
        {
            if (args.Length > 0 && args[0] == "render") return RenderOne(args);
            if (args.Length > 0 && args[0] == "shiftscan") return ShiftScan(args);
            if (args.Length > 0 && args[0] == "imgscan") return ImgScan(args);
            if (args.Length > 0 && args[0] == "cmpcrop") return CmpCrop(args);
            if (args.Length > 0 && args[0] == "textdump") return TextDump(args);
            if (args.Length > 0 && args[0] == "textitems") return TextItems(args);
            string mode = "run";
            int i = 0;
            if (args.Length > 0 && !args[0].StartsWith("--", StringComparison.Ordinal)) { mode = args[0]; i = 1; }
            if (mode == "help" || mode == "-h") { Console.WriteLine(Usage); return 0; }

            var config = new RunConfig { ManifestPath = FindManifest() };
            int jobs = 4;
            for (; i < args.Length; i++)
            {
                string a = args[i];
                Func<string> next = () =>
                {
                    if (i + 1 >= args.Length) throw new ArgumentException("Missing value for " + a);
                    return args[++i];
                };
                var o = config.Options;
                switch (a)
                {
                    case "--manifest": config.ManifestPath = next(); break;
                    case "--pdfs": config.PdfsDir = next(); break;
                    case "--reference": config.ReferenceDir = next(); break;
                    case "--out": config.OutDir = next(); break;
                    case "--filter": config.Filter = next(); break;
                    case "--max-pages": config.MaxPages = int.Parse(next(), CultureInfo.InvariantCulture); break;
                    case "--pixel-tolerance": o.PixelTolerance = int.Parse(next(), CultureInfo.InvariantCulture); break;
                    case "--max-over-percent": o.MaxOverTolerancePercent = double.Parse(next(), CultureInfo.InvariantCulture); break;
                    case "--min-ssim": o.MinSsim = double.Parse(next(), CultureInfo.InvariantCulture); break;
                    case "--page-size-tolerance": o.PageSizeTolerancePoints = double.Parse(next(), CultureInfo.InvariantCulture); break;
                    case "--ssim-window":
                        string w = next().ToLowerInvariant();
                        if (w == "uniform8") o.SsimWindow = SsimWindow.Uniform8;
                        else if (w == "gaussian11") o.SsimWindow = SsimWindow.Gaussian11;
                        else throw new ArgumentException("Unknown SSIM window " + w);
                        break;
                    case "--normalize-text": o.NormalizeText = true; break;
                    case "--no-known-defect": o.EnabledKnownDefects.Remove(next()); break;
                    case "--jobs": jobs = int.Parse(next(), CultureInfo.InvariantCulture); break;
                    default: throw new ArgumentException("Unknown option " + a);
                }
            }

            if (mode == "validate") return Validate(config, jobs);
            if (mode != "run") throw new ArgumentException("Unknown command " + mode);
            return RunCompare(config);
        }

        // render <pdf> <page> <dpi> <aa|noaa> <out.png> [password]: writes our render of one page (debugging aid).
        static int RenderOne(string[] a)
        {
            if (a.Length < 6) throw new ArgumentException("render <pdf> <page> <dpi> <aa|noaa> <out.png> [password]");
            using (var engine = new ManagedEngine())
            {
                engine.Load(File.ReadAllBytes(a[1]), a.Length > 6 ? a[6] : null);
                PixelImage img = engine.RenderPage(int.Parse(a[2], CultureInfo.InvariantCulture), int.Parse(a[3], CultureInfo.InvariantCulture), a[4] == "aa");
                img.SavePng(a[5]);
            }
            return 0;
        }

        // shiftscan <pdf> <page> <dpi> <aa|noaa> <ref.png>: mean absolute difference for page translations (debugging aid).
        static int ShiftScan(string[] a)
        {
            double[] steps = { -0.75, -0.625, -0.5, -0.375, -0.25, -0.125, 0 };
            PixelImage reference = PixelImage.Load(a[5]);
            using (var engine = new ManagedEngine())
            {
                engine.Load(File.ReadAllBytes(a[1]), null);
                foreach (double dy in steps)
                    foreach (double dx in steps)
                    {
                        engine.Shift = new[] { dx, dy };
                        PixelImage img = engine.RenderPage(int.Parse(a[2], CultureInfo.InvariantCulture), int.Parse(a[3], CultureInfo.InvariantCulture), a[4] == "aa");
                        if (img.Width != reference.Width || img.Height != reference.Height) { Console.WriteLine("size differs"); return 1; }
                        double sum = 0;
                        for (int i = 0; i < img.Rgb.Length; i++) sum += Math.Abs(img.Rgb[i] - reference.Rgb[i]);
                        Console.WriteLine("dx {0,5} dy {1,5}: mean abs diff {2:F4}", dx, dy, sum / img.Rgb.Length);
                    }
            }
            return 0;
        }

        // cmpcrop <pdf> <page> <dpi> <aa|noaa> <ref.png> <x> <y> <w> <h> <scale> <out.png>: our render above the reference, cropped and enlarged.
        static int CmpCrop(string[] a)
        {
            int x0 = int.Parse(a[6]), y0 = int.Parse(a[7]), w = int.Parse(a[8]), h = int.Parse(a[9]), k = int.Parse(a[10]);
            PixelImage reference = PixelImage.Load(a[5]);
            PixelImage ours;
            using (var engine = new ManagedEngine())
            {
                engine.Load(File.ReadAllBytes(a[1]), null);
                ours = engine.RenderPage(int.Parse(a[2]), int.Parse(a[3]), a[4] == "aa");
            }
            if (x0 < 0)
            {
                // auto: the top left corner of the first differing pixel
                int bx = 0, by = 0; bool found = false;
                for (int y = 0; y < Math.Min(ours.Height, reference.Height) && !found; y++)
                    for (int x = 0; x < Math.Min(ours.Width, reference.Width); x++)
                    {
                        int i = (y * ours.Width + x) * 3, j = (y * reference.Width + x) * 3;
                        if (Math.Abs(ours.Rgb[i] - reference.Rgb[j]) > 40) { bx = x; by = y; found = true; break; }
                    }
                x0 = Math.Max(0, bx - 10); y0 = Math.Max(0, by - 6);
                Console.WriteLine("first difference at " + bx + "," + by);
            }
            int W = w * k, H = h * k * 2 + 4;
            var rgb = new byte[W * H * 3];
            for (int i = 0; i < rgb.Length; i += 3) { rgb[i] = 255; }
            for (int pass = 0; pass < 2; pass++)
            {
                PixelImage img = pass == 0 ? ours : reference;
                for (int y = 0; y < h * k; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int sx = x0 + x / k, sy = y0 + y / k;
                        if (sx >= img.Width || sy >= img.Height) continue;
                        int s = (sy * img.Width + sx) * 3, d = ((y + pass * (h * k + 4)) * W + x) * 3;
                        rgb[d] = img.Rgb[s]; rgb[d + 1] = img.Rgb[s + 1]; rgb[d + 2] = img.Rgb[s + 2];
                    }
            }
            new PixelImage(W, H, rgb).SavePng(a[11]);
            return 0;
        }

        // imgscan <filter> <maxPages> <variants,..> <spec> [<spec> ...]: image metrics of one or more glyph option specs
        // ("base" = the defaults, "off=1" = the outline path); per file mean SSIM / over-tolerance % / passes, then totals (measurement aid).
        static int ImgScan(string[] a)
        {
            string filter = a[1] == "*" ? null : a[1];
            int maxPages = int.Parse(a[2], CultureInfo.InvariantCulture);
            string[] variants = a[3].Split(',');
            var specs = new List<string>();
            for (int i = 4; i < a.Length; i++) specs.Add(a[i]);
            var o = new ComparisonOptions();
            string root = @"C:\CommonLibrary\_PortCorpus\";
            var docs = new List<string>();
            foreach (string dir in Directory.GetDirectories(root + "reference"))
            {
                string name = Path.GetFileName(dir);
                if (filter != null && !CompareRunner.MatchesFilter(name + ".pdf", filter)) continue;
                if (File.Exists(root + @"pdfs\" + name + ".pdf")) docs.Add(name);
            }
            docs.Sort(StringComparer.Ordinal);
            int n = docs.Count * variants.Length * specs.Count;
            // rows[doc, variant, spec] = {ssim sum, over sum, pass count, page count}
            var rows = new double[docs.Count, variants.Length, specs.Count, 4];
            System.Threading.Tasks.Parallel.For(0, docs.Count, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = int.Parse(Environment.GetEnvironmentVariable("SCAN_JOBS") ?? "4") }, di =>
            {
                string name = docs[di];
                try
                {
                    byte[] pdf = File.ReadAllBytes(root + @"pdfs\" + name + ".pdf");
                    for (int si = 0; si < specs.Count; si++)
                    {
                        using (var engine = new ManagedEngine())
                        {
                            engine.GlyphSpec = specs[si] == "base" ? "" : specs[si];
                            engine.Load(pdf, null);
                            int pages = Math.Min(maxPages, engine.GetPageCount());
                            for (int p = 1; p <= pages; p++)
                                for (int vi = 0; vi < variants.Length; vi++)
                                {
                                    string refFile = root + @"reference\" + name + @"\render-" + p.ToString("000") + "-" + variants[vi] + ".png";
                                    if (!File.Exists(refFile)) continue;
                                    string[] parts = variants[vi].Split('-');
                                    try
                                    {
                                        PixelImage act = engine.RenderPage(p, int.Parse(parts[0]), parts[1] == "aa");
                                        var r = ImageComparer.Compare(PixelImage.Load(refFile), act, o);
                                        if (!r.SizeMatches) continue;
                                        rows[di, vi, si, 0] += r.Ssim; rows[di, vi, si, 1] += r.OverTolerancePercent;
                                        rows[di, vi, si, 2] += r.Passed ? 1 : 0; rows[di, vi, si, 3] += 1;
                                    }
                                    catch (Exception) { }
                                }
                        }
                    }
                }
                catch (Exception ex) { Console.Error.WriteLine(name + ": " + ex.Message); }
            });
            bool perFile = Environment.GetEnvironmentVariable("SCAN_QUIET") == null;
            for (int vi = 0; vi < variants.Length; vi++)
            {
                Console.WriteLine("== " + variants[vi]);
                var tot = new double[specs.Count, 4];
                for (int di = 0; di < docs.Count; di++)
                {
                    if (rows[di, vi, 0, 3] == 0) continue;
                    var sb = new System.Text.StringBuilder();
                    sb.Append(docs[di].PadRight(44));
                    for (int si = 0; si < specs.Count; si++)
                    {
                        double c = rows[di, vi, si, 3];
                        sb.Append(string.Format(CultureInfo.InvariantCulture, " | {0:F4} {1,6:F2}% {2}/{3}", rows[di, vi, si, 0] / c, rows[di, vi, si, 1] / c, rows[di, vi, si, 2], c));
                        for (int k = 0; k < 4; k++) tot[si, k] += rows[di, vi, si, k];
                    }
                    if (perFile) Console.WriteLine(sb.ToString());
                }
                for (int si = 0; si < specs.Count; si++)
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "TOTAL [{0}] mean SSIM {1:F4} mean over {2:F3}% pass {3}/{4}", specs[si], tot[si, 0] / tot[si, 3], tot[si, 1] / tot[si, 3], tot[si, 2], tot[si, 3]));
            }
            return 0;
        }

        // textdump <pdfsDir> <outDir> [filter]: writes our page text, words and exports per document (debugging aid).
        static int TextDump(string[] a)
        {
            string filter = a.Length > 3 ? a[3] : null;
            foreach (string pdf in Directory.GetFiles(a[1], "*.pdf"))
            {
                string name = Path.GetFileNameWithoutExtension(pdf);
                if (filter != null && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                string dir = Path.Combine(a[2], name);
                Directory.CreateDirectory(dir);
                try
                {
                    using (var engine = new ManagedEngine())
                    {
                        string pw = name.StartsWith("issue", StringComparison.Ordinal) ? null : null;
                        engine.Load(File.ReadAllBytes(pdf), pw);
                        int n = engine.GetPageCount();
                        for (int p = 1; p <= n && p <= 10; p++)
                        {
                            File.WriteAllText(Path.Combine(dir, "page-" + p.ToString("000") + ".txt"), engine.GetPageText(p));
                            File.WriteAllText(Path.Combine(dir, "chars-" + p.ToString("000") + ".txt"), engine.DumpChars(p));
                            var sb = new System.Text.StringBuilder();
                            foreach (var w in engine.GetWords(p))
                                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3}|{4}|{5}|{6}", w.Text, w.X, w.Y, w.Width, w.Height, w.FontName, w.FontSize));
                            File.WriteAllText(Path.Combine(dir, "words-" + p.ToString("000") + ".txt"), sb.ToString());
                        }
                        File.WriteAllText(Path.Combine(dir, "export-text.txt"), engine.GetExportText(false));
                        File.WriteAllText(Path.Combine(dir, "export-text-physlayout.txt"), engine.GetExportText(true));
                    }
                }
                catch (Exception ex) { File.WriteAllText(Path.Combine(dir, "error.txt"), ex.ToString()); }
            }
            return 0;
        }

        // textitems <pdf> <page> [password]: lists the raw text items of the evaluator (debugging aid).
        static int TextItems(string[] a)
        {
            var file = PdfViewerLibrary.Engine.Core.PdfFile.Open(File.ReadAllBytes(a[1]), a.Length > 3 ? a[3] : null);
            var page = file.Catalog.GetPage(int.Parse(a[2], CultureInfo.InvariantCulture) - 1);
            var content = page.GetTextContent(new PdfViewerLibrary.Engine.Evaluator.TextContentOptions { DisableNormalization = true });
            foreach (object o in content.Items)
            {
                var it = o as PdfViewerLibrary.Engine.Evaluator.TextItem;
                if (it == null) continue;
                var cps = new System.Text.StringBuilder();
                foreach (char c in it.Str) cps.Append(((int)c).ToString("X4")).Append(' ');
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "[{0}] {1} dir={2} w={3:F2} h={4:F2} t={5} eol={6}\n    {7}", it.FontName, it.Str, it.Dir, it.Width, it.Height, string.Join(",", Array.ConvertAll(it.Transform, x => x.ToString("F2", CultureInfo.InvariantCulture))), it.HasEOL, cps));
            }
            foreach (var kv in page.Objects.Fonts)
            {
                var f = kv.Value.Font as PdfViewerLibrary.Engine.Fonts.Font;
                if (f == null) { Console.WriteLine("FONT " + kv.Key + " (error/none)"); continue; }
                double sumW = 0; int nW = 0, nPos = 0; double sumPos = 0;
                if (f.Widths != null) foreach (var wv in f.Widths) { sumW += wv.Value; nW++; if (wv.Value > 0) { sumPos += wv.Value; nPos++; } }
                Console.WriteLine("WIDTHS " + kv.Key + " n=" + nW + " mean=" + (nW > 0 ? sumW / nW : 0) + " meanPos=" + (nPos > 0 ? sumPos / nPos : 0) + " default=" + f.DefaultWidth);
                Console.WriteLine(string.Format("FONT {0}: name={1} type={2} sub={3} composite={4} type3={5} symbolic={6} baseEnc={7} diffs={8} toUni={9} missing={10} std={11} cidEnc={12}",
                    kv.Key, f.Name, f.Type, f.Subtype, f.Composite, f.IsType3Font, f.IsSymbolicFont, f.BaseEncodingName, f.Differences == null ? 0 : f.Differences.Count, f.ToUnicode != null, f.MissingFile, f.StandardFontName, f.CidEncoding));
            }
            return 0;
        }

        static int RunCompare(RunConfig config)
        {
            RunReport report = CompareRunner.Run(config, () => new ManagedEngine(), Console.WriteLine);
            ReportWriter.Write(report, config.OutDir);
            Console.WriteLine();
            foreach (string d in report.Distributions) Console.WriteLine(d);
            Console.WriteLine("Documents: {0} pass, {1} fail, {2} skip. Checks: {3} pass, {4} fail, {5} skip.",
                report.CountDocuments(CheckStatus.Pass), report.CountDocuments(CheckStatus.Fail), report.CountDocuments(CheckStatus.Skip),
                report.Count(CheckStatus.Pass), report.Count(CheckStatus.Fail), report.Count(CheckStatus.Skip));
            Console.WriteLine("Report: " + Path.Combine(config.OutDir, "report.html"));
            return report.Count(CheckStatus.Fail) > 0 ? 1 : 0;
        }

        static int Validate(RunConfig config, int jobs)
        {
            var rows = ReferenceValidator.Run(config.ReferenceDir, config.Options, config.Filter, config.MaxPages, jobs);
            var dists = new Dictionary<string, Dictionary<string, Distribution>>();
            int identityFailures = 0;
            foreach (var row in rows)
            {
                if (!dists.ContainsKey(row.Case)) dists[row.Case] = CompareRunner.NewDistributions();
                CompareRunner.AddToDistributions(dists[row.Case], row.Result);
                if (row.Case.StartsWith("identity", StringComparison.Ordinal) && !row.Result.Passed) identityFailures++;
            }
            Directory.CreateDirectory(config.OutDir);
            using (var w = new StreamWriter(Path.Combine(config.OutDir, "validate.csv")))
            {
                w.WriteLine("document,page,case,sizeMatches,overTolerancePercent,ssim,maxChannelDifference,passed");
                foreach (var r in rows)
                    w.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7}", r.Document, r.Page, r.Case,
                        r.Result.SizeMatches, r.Result.OverTolerancePercent, r.Result.Ssim, r.Result.MaxChannelDifference, r.Result.Passed));
            }
            foreach (var kv in dists)
            {
                int total = 0, passed = 0;
                foreach (var r in rows) if (r.Case == kv.Key) { total++; if (r.Result.Passed) passed++; }
                Console.WriteLine("{0}: {1} pages, {2} pass the rules", kv.Key, total, passed);
                foreach (var d in kv.Value.Values) Console.WriteLine("  " + d);
            }
            Console.WriteLine("Identity failures: " + identityFailures);
            return identityFailures > 0 ? 1 : 0;
        }

        static string FindManifest()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            while (!string.IsNullOrEmpty(dir))
            {
                string candidate = Path.Combine(dir, "corpus", "manifest.json");
                if (File.Exists(candidate)) return candidate;
                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
            }
            return "manifest.json";
        }
    }
}
