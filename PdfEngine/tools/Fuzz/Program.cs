// Mutation fuzzer of the PDF engine parsing layers (hardening phase). Commands:
//   run     --cases N [--seed S] [--jobs J] [--start K] [--out DIR] [--timeout MS] [--corpus DIR]   supervised parallel run
//   replay  FILE [--kind bcmap]                                                                   run one input, print failures
//   min     FILE [--out FILE]                                                                     shrink a failing input
//   case    INDEX [--seed S] [--out FILE]                                                          write the input of one case
//   seeds                                                                                          seed statistics
//   stack   FILE                                                                                   (net48) stack of a hanging input
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Tests.Fuzz;

namespace PdfEngine.Fuzz
{
    internal static class Program
    {
        private const ulong DefaultSeed = 20260101;

        private static int Main(string[] args)
        {
            if (args.Length == 0) return Usage();
            var opts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var pos = new List<string>();
            opts.Clear();
            pos.Clear();
            for (int i = 1; i < args.Length; i++)
            {
                string a = args[i];
                if (a.StartsWith("--", StringComparison.Ordinal))
                {
                    string v = "1";
                    if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)) v = args[++i];
                    opts[a.Substring(2)] = v;
                }
                else pos.Add(a);
            }
            switch (args[0])
            {
                case "run": return Run(opts);
                case "child": return Child(opts);
                case "replay": return Replay(pos, opts);
                case "min": return Minimize(pos, opts);
                case "case": return WriteCase(pos, opts);
                case "seeds": return Seeds(opts);
                case "baseline": return Baseline(opts);
                case "stack": return Stack(pos);
                default: return Usage();
            }
        }

        private static int Usage()
        {
            Console.WriteLine("Fuzz run|replay|min|case|seeds|stack ... (see the header of Program.cs)");
            return 2;
        }

        private static string Opt(Dictionary<string, string> o, string key, string def)
        {
            string v;
            return o.TryGetValue(key, out v) ? v : def;
        }

        private static ulong Seed(Dictionary<string, string> o)
        {
            return ulong.Parse(Opt(o, "seed", DefaultSeed.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------------------------------------ supervisor

        private static int Run(Dictionary<string, string> o)
        {
            long cases = long.Parse(Opt(o, "cases", "10000"), CultureInfo.InvariantCulture);
            long start = long.Parse(Opt(o, "start", "0"), CultureInfo.InvariantCulture);
            int jobs = int.Parse(Opt(o, "jobs", Math.Max(1, Environment.ProcessorCount - 2).ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
            string outDir = Path.GetFullPath(Opt(o, "out", "fuzz-out"));
            string corpus = Opt(o, "corpus", SeedSet.DefaultCorpusDir);
            string timeout = Opt(o, "timeout", "10000");
            ulong seed = Seed(o);
            long end = start + cases;
            Directory.CreateDirectory(outDir);
            foreach (string sub in new[] { "fail", "crash", "stats", "cur" }) Directory.CreateDirectory(Path.Combine(outDir, sub));
            var sw = Stopwatch.StartNew();
            Console.WriteLine("Loading seeds from " + corpus + " ...");
            SeedSet seeds = SeedSet.Load(corpus);
            Console.WriteLine("Seeds: " + string.Join(", ", seeds.ByKind.Select(kv => kv.Key + "=" + kv.Value.Count)) + " (" + sw.Elapsed.TotalSeconds.ToString("0.0") + " s)");

            var threads = new List<Thread>();
            int crashes = 0;
            object sync = new object();
            for (int j = 0; j < jobs; j++)
            {
                int job = j;
                var t = new Thread(delegate ()
                {
                    long first = start + job;
                    int spawn = 0;
                    while (first < end)
                    {
                        string cur = Path.Combine(outDir, "cur", "job" + job + ".txt");
                        File.WriteAllText(cur, first.ToString(CultureInfo.InvariantCulture));
                        var psi = new ProcessStartInfo
                        {
                            FileName = Process.GetCurrentProcess().MainModule.FileName,
                            UseShellExecute = false,
                            CreateNoWindow = true,
                        };
                        string self = Environment.GetCommandLineArgs()[0];
                        bool viaDotnet = psi.FileName.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase);
                        string childArgs = "child --seed " + seed + " --first " + first + " --step " + jobs + " --end " + end + " --job " + job + " --spawn " + spawn
                            + " --out \"" + outDir + "\" --corpus \"" + corpus + "\" --timeout " + timeout;
                        psi.Arguments = (viaDotnet ? "\"" + Path.ChangeExtension(self, ".dll") + "\" " : "") + childArgs;
                        // A hard heap limit turns runaway allocation into OutOfMemoryException instead of paging the machine.
                        psi.EnvironmentVariables["DOTNET_GCHeapHardLimit"] = "0x60000000";
                        psi.EnvironmentVariables["DOTNET_gcServer"] = "0";
                        int code;
                        using (Process p = Process.Start(psi))
                        {
                            p.WaitForExit();
                            code = p.ExitCode;
                        }
                        spawn++;
                        if (code == 0) break;
                        long idx = long.Parse(File.ReadAllText(cur).Trim(), CultureInfo.InvariantCulture);
                        string why = code == 3 ? "hang" : code == 4 ? "memory" : "crash" + code.ToString("x");
                        lock (sync) crashes++;
                        Console.WriteLine("job " + job + ": case " + idx + " ended the process (" + why + ")");
                        SaveCrash(seeds, seed, idx, outDir, why);
                        first = idx + jobs;
                    }
                });
                t.Start();
                threads.Add(t);
            }
            foreach (Thread t in threads) t.Join();
            Summarize(outDir, cases, sw.Elapsed);
            return 0;
        }

        private static readonly object CrashLock = new object();

        private static void SaveCrash(SeedSet seeds, ulong seed, long idx, string outDir, string why)
        {
            FuzzCase c = FuzzRunner.Generate(seeds, seed, idx);
            string ext = c.Kind == SeedKind.BinaryCMap ? ".bcmap" : ".pdf";
            File.WriteAllBytes(Path.Combine(outDir, "crash", idx + "-" + why + ext), c.Data);
            lock (CrashLock) File.AppendAllText(Path.Combine(outDir, "crash", "log.txt"), idx + "\t" + why + "\t" + c.Kind + "\t" + c.SeedName + "\t" + c.Mutations + Environment.NewLine);
        }

        private static void Summarize(string outDir, long requested, TimeSpan elapsed)
        {
            long done = 0;
            var acceptable = new SortedDictionary<string, long>();
            var bugs = new SortedDictionary<string, long>();
            var kinds = new SortedDictionary<string, long>();
            var guarded = new SortedDictionary<string, long>();
            foreach (string f in Directory.GetFiles(Path.Combine(outDir, "stats"), "*.txt"))
            {
                foreach (string line in File.ReadAllLines(f))
                {
                    string[] p = line.Split('\t');
                    if (p.Length < 3) continue;
                    long n = long.Parse(p[2], CultureInfo.InvariantCulture);
                    if (p[0] == "done") done += n;
                    else if (p[0] == "ok") Add(acceptable, p[1], n);
                    else if (p[0] == "bug") Add(bugs, p[1], n);
                    else if (p[0] == "kind") Add(kinds, p[1], n);
                    else if (p[0] == "guard") Add(guarded, p[1], n);
                }
            }
            string crashLog = Path.Combine(outDir, "crash", "log.txt");
            int crashes = File.Exists(crashLog) ? File.ReadAllLines(crashLog).Length : 0;
            Console.WriteLine();
            Console.WriteLine("Cases completed: " + done + " of " + requested + " in " + elapsed.TotalMinutes.ToString("0.0") + " min; process-ending cases: " + crashes);
            Console.WriteLine("By seed kind: " + string.Join(", ", kinds.Select(kv => kv.Key + "=" + kv.Value)));
            Console.WriteLine("Acceptable (engine exceptions): " + acceptable.Values.Sum() + " (" + acceptable.Count + " signatures)");
            foreach (var kv in acceptable.OrderByDescending(k => k.Value).Take(15)) Console.WriteLine("    " + kv.Value + "  " + kv.Key);
            Console.WriteLine("Internal errors converted to CodecError by the codec guard: " + guarded.Values.Sum() + " (" + guarded.Count + " signatures)");
            foreach (var kv in guarded.OrderByDescending(k => k.Value).Take(25)) Console.WriteLine("    " + kv.Value + "  " + kv.Key);
            Console.WriteLine("BUGS: " + bugs.Values.Sum() + " (" + bugs.Count + " signatures)");
            foreach (var kv in bugs.OrderByDescending(k => k.Value)) Console.WriteLine("    " + kv.Value + "  " + kv.Key);
            File.WriteAllText(Path.Combine(outDir, "summary.txt"), "done=" + done + " bugsignatures=" + bugs.Count + " crashes=" + crashes + Environment.NewLine);
        }

        private static void Add(SortedDictionary<string, long> d, string k, long n)
        {
            long v;
            d.TryGetValue(k, out v);
            d[k] = v + n;
        }

        // ------------------------------------------------------------------------------------------------ worker

        private static long _curIndex;
        private static byte[] _curData;
        private static SeedKind _curKind;
        private static string _outDir;
        private static int _job;

        private static int Child(Dictionary<string, string> o)
        {
            FuzzLimits.Apply();
            ulong seed = Seed(o);
            long first = long.Parse(Opt(o, "first", "0"), CultureInfo.InvariantCulture);
            long step = long.Parse(Opt(o, "step", "1"), CultureInfo.InvariantCulture);
            long end = long.Parse(Opt(o, "end", "1000"), CultureInfo.InvariantCulture);
            _job = int.Parse(Opt(o, "job", "0"), CultureInfo.InvariantCulture);
            int spawn = int.Parse(Opt(o, "spawn", "0"), CultureInfo.InvariantCulture);
            _outDir = Opt(o, "out", "fuzz-out");
            int timeout = int.Parse(Opt(o, "timeout", "10000"), CultureInfo.InvariantCulture);
            SeedSet seeds = SeedSet.Load(Opt(o, "corpus", SeedSet.DefaultCorpusDir));
            string cur = Path.Combine(_outDir, "cur", "job" + _job + ".txt");
            string statsFile = Path.Combine(_outDir, "stats", "job" + _job + "_" + spawn + ".txt");

            long done = 0;
            var ok = new Dictionary<string, long>();
            var bugs = new Dictionary<string, long>();
            var kinds = new Dictionary<string, long>();
            var guarded = new Dictionary<string, long>();
            var saved = new Dictionary<string, int>();
            // Memory watchdog: the hard heap limit usually raises OutOfMemoryException first; this catches the rest.
            var watchdog = new Thread(delegate ()
            {
                while (true)
                {
                    Thread.Sleep(100);
                    if (Process.GetCurrentProcess().PrivateMemorySize64 > 3000L * 1024 * 1024)
                    {
                        Environment.Exit(4);
                    }
                }
            });
            watchdog.IsBackground = true;
            watchdog.Start();

            for (long i = first; i < end; i += step)
            {
                File.WriteAllText(cur, i.ToString(CultureInfo.InvariantCulture));
                FuzzCase c = FuzzRunner.Generate(seeds, seed, i);
                _curIndex = i;
                _curData = c.Data;
                _curKind = c.Kind;
                List<FuzzFailure> failures;
                bool finished = FuzzRunner.RunWithDeadline(c.Data, c.Kind, timeout, out failures);
                if (!finished)
                {
                    Flush(statsFile, done, ok, bugs, kinds, guarded);
                    Environment.Exit(3);
                }
                done++;
                Count(kinds, c.Kind.ToString());
                var seen = new HashSet<string>();
                foreach (FuzzFailure f in failures)
                {
                    string sig = f.Signature;
                    if (FuzzClassifier.IsAcceptable(f.Exception))
                    {
                        Count(ok, sig);
                        var ce = f.Exception as CodecError;
                        if (ce != null && ce.InnerException != null)
                        {
                            string gsig = "guard-" + FuzzClassifier.Signature(ce.InnerException);
                            Count(guarded, FuzzClassifier.Signature(ce.InnerException));
                            int gn;
                            saved.TryGetValue(gsig, out gn);
                            if (gn < 2)
                            {
                                saved[gsig] = gn + 1;
                                SaveFailure(c, new FuzzFailure { Step = f.Step, Exception = ce.InnerException }, gsig);
                            }
                        }
                        continue;
                    }
                    if (!seen.Add(sig)) continue;
                    Count(bugs, sig);
                    int n;
                    saved.TryGetValue(sig, out n);
                    if (n < 3)
                    {
                        saved[sig] = n + 1;
                        SaveFailure(c, f, sig);
                    }
                }
                if (done % 500 == 0) Flush(statsFile, done, ok, bugs, kinds, guarded);
            }
            Flush(statsFile, done, ok, bugs, kinds, guarded);
            return 0;
        }

        private static void Count(Dictionary<string, long> d, string k)
        {
            long v;
            d.TryGetValue(k, out v);
            d[k] = v + 1;
        }

        private static void Flush(string file, long done, Dictionary<string, long> ok, Dictionary<string, long> bugs, Dictionary<string, long> kinds, Dictionary<string, long> guarded)
        {
            var sb = new StringBuilder();
            sb.Append("done\t-\t").Append(done).AppendLine();
            foreach (var kv in ok) sb.Append("ok\t").Append(kv.Key).Append('\t').Append(kv.Value).AppendLine();
            foreach (var kv in bugs) sb.Append("bug\t").Append(kv.Key).Append('\t').Append(kv.Value).AppendLine();
            foreach (var kv in guarded) sb.Append("guard\t").Append(kv.Key).Append('\t').Append(kv.Value).AppendLine();
            foreach (var kv in kinds) sb.Append("kind\t").Append(kv.Key).Append('\t').Append(kv.Value).AppendLine();
            File.WriteAllText(file, sb.ToString());
        }

        private static void SaveFailure(FuzzCase c, FuzzFailure f, string sig)
        {
            string safe = new string(sig.Select(ch => char.IsLetterOrDigit(ch) || ch == '.' || ch == '@' ? ch : '_').ToArray());
            string dir = Path.Combine(_outDir, "fail", safe);
            Directory.CreateDirectory(dir);
            string ext = c.Kind == SeedKind.BinaryCMap ? ".bcmap" : ".pdf";
            File.WriteAllBytes(Path.Combine(dir, c.Index + ext), c.Data);
            File.WriteAllText(Path.Combine(dir, c.Index + ".txt"),
                "seed: " + c.SeedName + " (" + c.Kind + ")\nmutations: " + c.Mutations + "\nstep: " + f.Step + "\n" + f.Exception + "\n");
        }

        // ------------------------------------------------------------------------------------------------ utilities

        private static int Replay(List<string> pos, Dictionary<string, string> o)
        {
            FuzzLimits.Apply();
            byte[] data = File.ReadAllBytes(pos[0]);
            SeedKind kind = FuzzRunner.KindOfFile(pos[0]);
            List<FuzzFailure> failures;
            var sw = Stopwatch.StartNew();
            bool finished = FuzzRunner.RunWithDeadline(data, kind, int.Parse(Opt(o, "timeout", "20000")), out failures);
            Console.WriteLine((finished ? "finished" : "TIMED OUT") + " in " + sw.ElapsedMilliseconds + " ms; " + failures.Count + " exceptions");
            foreach (FuzzFailure f in failures)
            {
                Console.WriteLine((FuzzClassifier.IsAcceptable(f.Exception) ? "  ok   " : "  BUG  ") + f);
                if (!FuzzClassifier.IsAcceptable(f.Exception)) Console.WriteLine(f.Exception.StackTrace);
                var ce = f.Exception as CodecError;
                if (ce != null) Console.WriteLine("    inner: " + ce.InnerException);
            }
            return failures.Any(f => !FuzzClassifier.IsAcceptable(f.Exception)) ? 1 : 0;
        }

        private static bool Fails(byte[] data, SeedKind kind, string signature, int timeout)
        {
            List<FuzzFailure> failures;
            bool finished = FuzzRunner.RunWithDeadline(data, kind, timeout, out failures);
            return failures.Any(f => !FuzzClassifier.IsAcceptable(f.Exception) && (signature == null || f.Signature == signature));
        }

        // Delta debugging on bytes, keeping the first failure's signature.
        private static int Minimize(List<string> pos, Dictionary<string, string> o)
        {
            FuzzLimits.Apply();
            byte[] data = File.ReadAllBytes(pos[0]);
            SeedKind kind = FuzzRunner.KindOfFile(pos[0]);
            int timeout = int.Parse(Opt(o, "timeout", "3000"));
            List<FuzzFailure> failures;
            FuzzRunner.RunWithDeadline(data, kind, timeout, out failures);
            FuzzFailure first = failures.FirstOrDefault(f => !FuzzClassifier.IsAcceptable(f.Exception));
            if (first == null) { Console.WriteLine("The input does not fail."); return 1; }
            string sig = first.Signature;
            Console.WriteLine("Minimising for " + sig + " (" + data.Length + " bytes)");
            int chunk = Math.Max(1, data.Length / 2);
            while (chunk >= 1)
            {
                bool progress = false;
                for (int p = 0; p < data.Length;)
                {
                    int n = Math.Min(chunk, data.Length - p);
                    var cand = new byte[data.Length - n];
                    Buffer.BlockCopy(data, 0, cand, 0, p);
                    Buffer.BlockCopy(data, p + n, cand, p, data.Length - p - n);
                    if (Fails(cand, kind, sig, timeout)) { data = cand; progress = true; }
                    else p += n;
                }
                if (!progress || chunk == 1) chunk /= 2;
                if (data.Length > 0 && chunk == 0) break;
            }
            // Second pass: blank digits and letters to simpler bytes to make the file readable.
            for (int i = 0; i < data.Length; i++)
            {
                byte old = data[i];
                if (old == (byte)' ' || old == (byte)'0') continue;
                data[i] = (byte)(old >= (byte)'0' && old <= (byte)'9' ? '0' : ' ');
                if (!Fails(data, kind, sig, timeout)) data[i] = old;
            }
            string outFile = Opt(o, "out", Path.ChangeExtension(pos[0], ".min" + Path.GetExtension(pos[0])));
            File.WriteAllBytes(outFile, data);
            Console.WriteLine("Wrote " + outFile + " (" + data.Length + " bytes)");
            return 0;
        }

        private static int WriteCase(List<string> pos, Dictionary<string, string> o)
        {
            SeedSet seeds = SeedSet.Load(Opt(o, "corpus", SeedSet.DefaultCorpusDir));
            FuzzCase c = FuzzRunner.Generate(seeds, Seed(o), long.Parse(pos[0], CultureInfo.InvariantCulture));
            string ext = c.Kind == SeedKind.BinaryCMap ? ".bcmap" : ".pdf";
            string file = Opt(o, "out", "case-" + c.Index + ext);
            File.WriteAllBytes(file, c.Data);
            Console.WriteLine(file + ": " + c.Kind + " " + c.SeedName + " [" + c.Mutations + "] " + c.Data.Length + " bytes");
            return 0;
        }

        private static int Seeds(Dictionary<string, string> o)
        {
            SeedSet seeds = SeedSet.Load(Opt(o, "corpus", SeedSet.DefaultCorpusDir));
            foreach (var kv in seeds.ByKind)
            {
                Console.WriteLine(kv.Key + ": " + kv.Value.Count + " seeds, " + kv.Value.Sum(s => (long)s.Data.Length) / 1024 + " KiB");
            }
            return 0;
        }

        // Runs every unmutated seed: failures here are bugs of the corpus handling or of the driver itself.
        private static int Baseline(Dictionary<string, string> o)
        {
            SeedSet seeds = SeedSet.Load(Opt(o, "corpus", SeedSet.DefaultCorpusDir));
            int bad = 0, total = 0;
            foreach (var kv in seeds.ByKind)
            {
                foreach (FuzzSeed s in kv.Value)
                {
                    List<FuzzFailure> failures;
                    var sw = Stopwatch.StartNew();
                    bool finished = FuzzRunner.RunWithDeadline(s.Data, s.Kind, 20000, out failures);
                    total++;
                    foreach (FuzzFailure f in failures.Where(x => !FuzzClassifier.IsAcceptable(x.Exception)))
                    {
                        bad++;
                        Console.WriteLine(s.Kind + " " + s.Name + ": " + f);
                    }
                    if (sw.ElapsedMilliseconds > 3000) Console.WriteLine("slow: " + s.Kind + " " + s.Name + " " + sw.ElapsedMilliseconds + " ms");
                    if (!finished) Console.WriteLine("TIMEOUT " + s.Name);
                }
            }
            Console.WriteLine(total + " seeds, " + bad + " bug exceptions");
            return bad == 0 ? 0 : 1;
        }

        private static int Stack(List<string> pos)
        {
#if NET48
            byte[] data = File.ReadAllBytes(pos[0]);
            SeedKind kind = FuzzRunner.KindOfFile(pos[0]);
            Thread worker = new Thread(delegate () { try { FuzzRunner.Execute(data, kind); } catch (Exception) { } }, FuzzRunner.WorkerStackSize);
            worker.IsBackground = true;
            worker.Start();
            if (worker.Join(8000)) { Console.WriteLine("The input finished."); return 0; }
#pragma warning disable 618
            worker.Suspend();
            Console.WriteLine(new StackTrace(worker, false));
            worker.Resume();
#pragma warning restore 618
            return 1;
#else
            Console.WriteLine("The stack command needs the net48 build (Thread.Suspend).");
            return 2;
#endif
        }
    }
}
