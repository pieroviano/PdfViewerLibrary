// Original code for the PdfViewerLibrary engine port (Phase 4 performance work). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfEngine.RenderProfiler
{
    /// <summary>
    /// Times and fingerprints page renders of the managed engine (net48 x64).
    ///   RenderProfiler time  [--dir D] [--files a.pdf,b.pdf|bench] [--iters N] [--dpi N] [--hashes OUT] [--check FILE]
    ///   RenderProfiler sample FILE [--dir D] [--seconds S] [--dpi N]     sampling profiler (top inclusive/exclusive frames)
    /// "time" prints evaluator and paint medians per file plus a SHA-1 of the bitmap; --hashes writes "file hash" lines and
    /// --check compares with such a file (exit 1 on a difference).
    /// </summary>
    static class Program
    {
        static readonly string[] Bench =
        {
            "tracemonkey.pdf", "TAMReview.pdf", "alphatrans.pdf", "rotation.pdf", "helloworld-bad.pdf",
            "simpletype3font.pdf", "gradientfill.pdf", "blendmode.pdf", "smaskdim.pdf", "clippath.pdf", "cmykjpeg.pdf",
            "devicen.pdf", "extgstate.pdf", "tiling-pattern-box.pdf", "shading_extend.pdf", "arial_unicode_en_cidfont.pdf",
            "ZapfDingbats.pdf", "glyph_accent.pdf", "pdfjs_wikipedia.pdf", "S2.pdf", "issue1002.pdf", "asciihexdecode.pdf",
            "colorspace_cos.pdf", "TrueType_without_cmap.pdf"
        };

        static int Main(string[] args)
        {
            string mode = args.Length > 0 ? args[0] : "time";
            var opt = new Dictionary<string, string>();
            string positional = null;
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i].StartsWith("--", StringComparison.Ordinal) && i + 1 < args.Length) { opt[args[i]] = args[++i]; }
                else positional = args[i];
            }
            string dir = Get(opt, "--dir", @"C:\CommonLibrary\_PortSources\pdf.js\test\pdfs");
            double dpi = double.Parse(Get(opt, "--dpi", "150"), CultureInfo.InvariantCulture);
            if (mode == "ops")
            {
                PdfFile f = PdfFile.Open(File.ReadAllBytes(Path.Combine(dir, positional)), null);
                OperatorList l = f.Catalog.GetPage(0).GetOperatorList();
                foreach (var g in l.FnArray.GroupBy(x => x).OrderByDescending(g => g.Count()).Take(15)) Console.WriteLine("{0} x {1}", g.Key, g.Count());
                var big = l.ArgsArray.Where(a => a != null && a.Length > 0 && a[0] is Array).Select(a => ((Array)a[0]).Length).OrderByDescending(x => x).Take(5);
                Console.WriteLine("largest path buffers: " + string.Join(",", big));
                return 0;
            }
            if (mode == "sample") return Sample(Path.Combine(dir, positional), dpi, double.Parse(Get(opt, "--seconds", "8"), CultureInfo.InvariantCulture));

            string filesArg = Get(opt, "--files", "bench");
            string[] files = filesArg == "bench" ? Bench
                : filesArg == "all" ? Directory.GetFiles(dir, "*.pdf").Select(Path.GetFileName).OrderBy(f => f, StringComparer.Ordinal).ToArray()
                : filesArg.Split(',');
            int iters = int.Parse(Get(opt, "--iters", "5"), CultureInfo.InvariantCulture);
            var hashes = new List<string>();
            double total = 0, totalEval = 0;
            Console.WriteLine("file | eval ms | paint ms | total ms | RenderToBitmap ms (adapter path) | sha1");
            foreach (string f in files)
            {
                string path = Path.Combine(dir, f);
                if (!File.Exists(path)) continue;
                try
                {
                    byte[] data = File.ReadAllBytes(path);
                    PdfFile file = PdfFile.Open(data, null);
                    var evals = new List<double>(); var paints = new List<double>(); var apis = new List<double>();
                    string hash = null;
                    for (int it = -1; it < iters; it++)
                    {
                        Page page = file.Catalog.GetPage(0);
                        var sw = Stopwatch.StartNew();
                        CanvasRenderServices services = PageRenderer.CreateServices(page);
                        OperatorList list = page.GetOperatorList();
                        double e = sw.Elapsed.TotalMilliseconds;
                        var options = new PageRenderOptions { Dpi = dpi, AntiAlias = true };
                        services.TextOffsetX = options.TextOffsetX; services.TextOffsetY = options.TextOffsetY;
                        services.TextOffsetXNoAa = options.TextOffsetXNoAa; services.TextSnapBaseline = options.TextSnapBaseline;
                        sw.Restart();
                        DibBitmap bmp = OperatorListRenderer.Render(list, page, options, services);
                        double p = sw.Elapsed.TotalMilliseconds;
                        page.CleanupObjects();
                        if (it < 0)
                        {
                            using (var sha = SHA1.Create())
                            {
                                byte[] b = bmp.ToBgraBytes();
                                hash = BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "") + ":" + bmp.Width + "x" + bmp.Height;
                            }
                            continue;
                        }
                        evals.Add(e); paints.Add(p);
                        sw.Restart();
                        using (var bm = PageRenderer.RenderToBitmap(file, 0, options)) { }
                        apis.Add(sw.Elapsed.TotalMilliseconds);
                    }
                    double me = Median(evals), mp = Median(paints), ma = Median(apis);
                    total += me + mp; totalEval += me;
                    Console.WriteLine("{0} | {1:F1} | {2:F1} | {3:F1} | api {4:F1} | {5}", f, me, mp, me + mp, ma, hash.Substring(0, 12));
                    hashes.Add(f + " " + hash);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("{0} | ERROR {1}", f, ex.GetType().Name);
                    hashes.Add(f + " ERROR");
                }
            }
            Console.WriteLine("total {0:F1} ms (evaluation {1:F1} ms) over {2} files", total, totalEval, hashes.Count);
            string outFile;
            if (opt.TryGetValue("--hashes", out outFile)) File.WriteAllLines(outFile, hashes.ToArray());
            string check;
            if (opt.TryGetValue("--check", out check))
            {
                var expected = File.ReadAllLines(check).ToDictionary(l => l.Substring(0, l.IndexOf(' ')), l => l.Substring(l.IndexOf(' ') + 1));
                int bad = 0;
                foreach (string h in hashes)
                {
                    string name = h.Substring(0, h.IndexOf(' ')), v = h.Substring(h.IndexOf(' ') + 1);
                    string ev;
                    if (expected.TryGetValue(name, out ev) && ev != v) { bad++; Console.WriteLine("CHANGED " + name); }
                }
                Console.WriteLine(bad == 0 ? "hashes identical" : bad + " renders changed");
                return bad == 0 ? 0 : 1;
            }
            return 0;
        }

        static string Get(Dictionary<string, string> o, string k, string d) { string v; return o.TryGetValue(k, out v) ? v : d; }

        static double Median(List<double> v) { var s = v.OrderBy(x => x).ToList(); return s[s.Count / 2]; }

        // Samples the stack of the render thread (Thread.Suspend + StackTrace, .NET Framework only).
        static int Sample(string path, double dpi, double seconds)
        {
            PdfFile file = PdfFile.Open(File.ReadAllBytes(path), null);
            var stop = false;
            Thread worker = new Thread(() =>
            {
                while (!stop)
                {
                    PageRenderer.Render(file, 0, new PageRenderOptions { Dpi = dpi, AntiAlias = true });
                }
            });
            worker.Start();
            Thread.Sleep(300);
            var self = new Dictionary<string, int>(); var incl = new Dictionary<string, int>();
            int n = 0; var end = DateTime.UtcNow.AddSeconds(seconds);
#pragma warning disable 618
            while (DateTime.UtcNow < end)
            {
                worker.Suspend();
                System.Diagnostics.StackTrace st;
                try { st = new System.Diagnostics.StackTrace(worker, false); } catch { worker.Resume(); continue; }
                worker.Resume();
                var frames = st.GetFrames();
                if (frames == null || frames.Length == 0) continue;
                n++;
                var seen = new HashSet<string>();
                for (int i = 0; i < frames.Length; i++)
                {
                    var m = frames[i].GetMethod();
                    string name = m == null ? "?" : (m.DeclaringType != null ? m.DeclaringType.Name : "") + "." + m.Name;
                    if (i == 0) self[name] = (self.ContainsKey(name) ? self[name] : 0) + 1;
                    if (seen.Add(name)) incl[name] = (incl.ContainsKey(name) ? incl[name] : 0) + 1;
                }
                Thread.Sleep(2);
            }
            stop = true; worker.Join();
#pragma warning restore 618
            Console.WriteLine("samples {0}", n);
            Console.WriteLine("-- exclusive");
            foreach (var kv in self.OrderByDescending(k => k.Value).Take(25)) Console.WriteLine("{0,5:F1}% {1}", 100.0 * kv.Value / n, kv.Key);
            Console.WriteLine("-- inclusive");
            foreach (var kv in incl.OrderByDescending(k => k.Value).Take(40)) Console.WriteLine("{0,5:F1}% {1}", 100.0 * kv.Value / n, kv.Key);
            return 0;
        }
    }
}
