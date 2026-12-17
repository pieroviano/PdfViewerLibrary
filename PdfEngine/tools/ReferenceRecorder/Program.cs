using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ReferenceRecorder
{
    /// <summary>
    /// Parent/child recorder. <c>all</c> runs every corpus PDF in its own child process
    /// (<c>one</c>) with a timeout, so native crashes and hangs are recorded instead of aborting the run.
    /// </summary>
    internal static class Program
    {
        private const string TestPdfName = "_testpdfbuilder.pdf";

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 0 || args[0] == "-h" || args[0] == "--help")
                {
                    Console.WriteLine("ReferenceRecorder all [--pdfs DIR] [--out DIR] [--manifest FILE] [--timeout SEC] [--jobs N] [--filter TEXT]");
                    Console.WriteLine("ReferenceRecorder one <pdf> <outDir> [password]   (internal: one document, in-process)");
                    return 0;
                }

                if (args[0] == "one")
                {
                    var skipFile = Path.Combine(args[2], "skip.txt");
                    var skip = new HashSet<string>(File.Exists(skipFile) ? File.ReadAllLines(skipFile) : new string[0]);
                    return DocumentRecorder.Run(args[1], args[2], args.Length > 3 ? args[3] : null, skip);
                }

                if (args[0] == "all")
                {
                    return RunAll(args.Skip(1).ToArray());
                }

                Console.Error.WriteLine("Unknown command " + args[0]);
                return 64;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 70;
            }
        }

        private static string Opt(string[] a, string name, string def)
        {
            var i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : def;
        }

        private static string DefaultManifest()
        {
            // bin\Release\ -> ..\..\..\corpus\manifest.json (PdfEngine\corpus)
            var dir = AppDomain.CurrentDomain.BaseDirectory;
            for (var d = new DirectoryInfo(dir); d != null; d = d.Parent)
            {
                var c = Path.Combine(d.FullName, "corpus", "manifest.json");
                if (File.Exists(c)) return c;
                c = Path.Combine(d.FullName, "PdfEngine", "corpus", "manifest.json");
                if (File.Exists(c)) return c;
            }

            return "manifest.json";
        }

        private sealed class Job
        {
            public string File;
            public string Password;
        }

        private static int RunAll(string[] a)
        {
            var pdfs = Opt(a, "--pdfs", @"C:\CommonLibrary\_PortCorpus\pdfs");
            var outDir = Opt(a, "--out", @"C:\CommonLibrary\_PortCorpus\reference");
            var manifestPath = Opt(a, "--manifest", DefaultManifest());
            var timeout = int.Parse(Opt(a, "--timeout", "60"));
            var jobsN = int.Parse(Opt(a, "--jobs", "4"));
            var filter = Opt(a, "--filter", null);
            Directory.CreateDirectory(outDir);

            var testPdf = Path.Combine(pdfs, TestPdfName);
            File.WriteAllBytes(testPdf, PdfViewerLibrary.Test.TestPdfBuilder.Build());

            var manifest = JObject.Parse(File.ReadAllText(manifestPath, Encoding.UTF8));
            var jobs = ((JArray)manifest["files"]).Select(f => new Job
            {
                File = (string)f["file"],
                Password = (string)f["password"]
            }).ToList();
            jobs.Add(new Job { File = TestPdfName });
            if (filter != null) jobs = jobs.Where(j => j.File.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();

            var results = new List<JObject>();
            var queue = new Queue<Job>(jobs);
            var threads = new List<Thread>();
            for (var t = 0; t < jobsN; t++)
            {
                var th = new Thread(() =>
                {
                    while (true)
                    {
                        Job job;
                        lock (queue)
                        {
                            if (queue.Count == 0) return;
                            job = queue.Dequeue();
                        }

                        var r = RunChild(job, pdfs, outDir, timeout);
                        lock (results)
                        {
                            results.Add(r);
                            Console.WriteLine("{0,-9} {1,6:0.0}s  {2}", (string)r["status"], (double)r["seconds"], job.File);
                        }
                    }
                });
                th.Start();
                threads.Add(th);
            }

            threads.ForEach(t => t.Join());

            var ordered = results.OrderBy(r => (string)r["file"], StringComparer.OrdinalIgnoreCase).ToList();
            var counts = ordered.GroupBy(r => (string)r["status"]).ToDictionary(g => g.Key, g => g.Count());
            var summary = new JObject
            {
                ["generated"] = DateTime.Now.ToString("s"),
                ["timeoutSeconds"] = timeout,
                ["total"] = ordered.Count,
                ["counts"] = JObject.FromObject(counts),
                ["documents"] = new JArray(ordered)
            };
            File.WriteAllText(Path.Combine(outDir, "summary.json"), JsonText.Indented(summary), new UTF8Encoding(false));
            Console.WriteLine("Counts: " + string.Join(", ", counts.Select(kv => kv.Key + "=" + kv.Value)));
            return 0;
        }

        // Reruns a document whose child crashed natively with the crashing step skipped (steps are listed in progress.txt).
        private static JObject RunChild(Job job, string pdfs, string outDir, int timeoutSec)
        {
            var docDir = Path.Combine(outDir, Path.GetFileNameWithoutExtension(job.File));
            if (Directory.Exists(docDir)) Directory.Delete(docDir, true);
            Directory.CreateDirectory(docDir);
            var skip = new List<string>();
            var allLogs = new StringBuilder();
            var total = 0.0;
            JObject r;
            for (var attempt = 0; ; attempt++)
            {
                r = RunAttempt(job, pdfs, docDir, timeoutSec, allLogs);
                total += (double)r["seconds"];
                var status = (string)r["status"];
                var last = (string)r["lastStep"];
                var fatal = (string)r["fatal"] ?? string.Empty;
                if (status == "crashed" && attempt < 8 && !string.IsNullOrEmpty(last) && !skip.Contains(last) && !skip.Contains(last.Contains(".") ? last.Substring(0, last.IndexOf('.')) + ".*" : last))
                {
                    skip.Add(last.Contains(".") ? last.Substring(0, last.IndexOf('.')) + ".*" : last); // a crashed property poisons its group
                    File.WriteAllLines(Path.Combine(docDir, "skip.txt"), skip);
                    continue;
                }

                // The native loader extracts to a shared folder: parallel first loads can collide, so retry once.
                if (status == "failed" && attempt == 0 && fatal.Contains("AssemblyLoader")) continue;
                break;
            }

            r["seconds"] = Math.Round(total, 2);
            if (skip.Count > 0)
            {
                r["crashedSteps"] = new JArray(skip);
                if ((string)r["status"] != "timeout") r["status"] = "crashed";
            }

            File.WriteAllText(Path.Combine(docDir, "child.log"), allLogs.ToString(), new UTF8Encoding(false));
            return r;
        }

        private static JObject RunAttempt(Job job, string pdfs, string docDir, int timeoutSec, StringBuilder allLogs)
        {

            var psi = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            psi.Arguments = "one " + Quote(Path.Combine(pdfs, job.File)) + " " + Quote(docDir) +
                            (job.Password != null ? " " + Quote(job.Password) : string.Empty);
            var log = new StringBuilder();
            var sw = Stopwatch.StartNew();
            int exit;
            var timedOut = false;
            using (var p = new Process { StartInfo = psi })
            {
                DataReceivedEventHandler h = (s, e) => { if (e.Data != null) lock (log) { if (log.Length < 20000) log.AppendLine(e.Data); } };
                p.OutputDataReceived += h;
                p.ErrorDataReceived += h;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeoutSec * 1000))
                {
                    timedOut = true;
                    try { p.Kill(); } catch { }
                    p.WaitForExit(5000);
                }
                else
                {
                    p.WaitForExit();
                }

                exit = timedOut ? -1 : p.ExitCode;
            }

            sw.Stop();
            lock (log) allLogs.AppendLine("--- attempt ---").Append(log);

            var statusFile = Path.Combine(docDir, "status.json");
            JObject st = null;
            if (File.Exists(statusFile))
            {
                try { st = JObject.Parse(File.ReadAllText(statusFile)); } catch { }
            }

            string status;
            if (timedOut) status = "timeout";
            else if (st != null && exit == 0) status = (string)st["status"];
            else status = "crashed";

            var progress = Path.Combine(docDir, "progress.txt");
            var r = new JObject
            {
                ["file"] = job.File,
                ["status"] = status,
                ["exitCode"] = exit,
                ["seconds"] = Math.Round(sw.Elapsed.TotalSeconds, 2),
                ["pagesRecorded"] = st?["pagesRecorded"],
                ["errors"] = st?["errors"],
                ["fatal"] = st?["fatal"],
                ["lastStep"] = File.Exists(progress) ? File.ReadAllLines(progress).LastOrDefault() : null
            };
            return r;
        }

        private static string Quote(string s)
        {
            return "\"" + s.Replace("\"", "\\\"") + "\"";
        }
    }
}

namespace ReferenceRecorder
{
    internal static class JsonText
    {
        public static string Indented(Newtonsoft.Json.Linq.JToken token)
        {
            var sw = new System.IO.StringWriter();
            using (var w = new Newtonsoft.Json.JsonTextWriter(sw) { Formatting = Newtonsoft.Json.Formatting.Indented, Indentation = 2 })
            {
                token.WriteTo(w, new Newtonsoft.Json.JsonConverter[0]); // explicit: a GAC copy of Newtonsoft 13.0.0 lacks the one-argument overload
            }

            return sw.ToString();
        }
    }
}
