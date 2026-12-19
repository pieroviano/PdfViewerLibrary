// Case generation and execution of the fuzzer: a case is fully determined by (master seed, index), runs on a worker
// thread with a deadline, and reports the exceptions that are not engine errors.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.Tests.Fuzz
{
    internal sealed class FuzzCase
    {
        public long Index;
        public string SeedName;
        public SeedKind Kind;
        public string Mutations;
        public byte[] Data;
    }

    /// <summary>Tighter limits for fuzzing, so a runaway allocation is detected in milliseconds instead of exhausting the machine.</summary>
    internal sealed class FuzzLimits : IDisposable
    {
        private readonly int _decoded = PdfLimits.MaxDecodedStreamSize;
        private readonly long _cmap = PdfLimits.MaxCMapEntries;

        private FuzzLimits()
        {
            PdfLimits.MaxDecodedStreamSize = 24 * 1024 * 1024;
            PdfLimits.MaxCMapEntries = 1L << 20;
        }

        public static IDisposable Apply()
        {
            return new FuzzLimits();
        }

        public void Dispose()
        {
            PdfLimits.MaxDecodedStreamSize = _decoded;
            PdfLimits.MaxCMapEntries = _cmap;
        }
    }

    internal static class FuzzRunner
    {
        /// <summary>Stack size of the worker threads: the default of a Windows thread, so recursion bugs show up as they would for a caller.</summary>
        public const int WorkerStackSize = 1024 * 1024;

        public static FuzzCase Generate(SeedSet seeds, ulong master, long index)
        {
            var rng = new FuzzRng(master, (ulong)index);
            FuzzSeed seed = seeds.Pick(rng);
            string desc;
            byte[] data = FuzzMutator.Mutate(seed.Data, rng, out desc);
            return new FuzzCase { Index = index, SeedName = seed.Name, Kind = seed.Kind, Mutations = desc, Data = data };
        }

        /// <summary>Runs one input. A binary CMap input is detected by the caller (<paramref name="kind"/>).</summary>
        public static List<FuzzFailure> Execute(byte[] data, SeedKind kind)
        {
            if (kind == SeedKind.BinaryCMap) return ExecuteBinaryCMap(data);
            if (kind == SeedKind.Form) return FormFuzz.Run(data);
            return FuzzDriver.Run(data);
        }

        /// <summary>Regression files: ".bcmap" is a binary CMap, "form-*" a form document, anything else a PDF.</summary>
        public static SeedKind KindOfFile(string path)
        {
            if (path.EndsWith(".bcmap", StringComparison.OrdinalIgnoreCase)) return SeedKind.BinaryCMap;
            return Path.GetFileName(path).StartsWith("form-", StringComparison.OrdinalIgnoreCase) ? SeedKind.Form : SeedKind.Raw;
        }

        private static List<FuzzFailure> ExecuteBinaryCMap(byte[] data)
        {
            var failures = new List<FuzzFailure>();
            try
            {
                new BinaryCMapReader().Process(data, new CMap(true), delegate (string name) { return null; });
            }
            catch (Exception ex)
            {
                failures.Add(new FuzzFailure { Step = "bcmap", Exception = ex });
            }
            return failures;
        }

        /// <summary>
        /// Runs <see cref="Execute"/> on a worker thread. Returns false when the deadline passed (the worker is then
        /// abandoned: a hang cannot be interrupted).
        /// </summary>
        public static bool RunWithDeadline(byte[] data, SeedKind kind, int timeoutMs, out List<FuzzFailure> failures)
        {
            List<FuzzFailure> result = null;
            Exception crash = null;
            var thread = new Thread(delegate ()
            {
                try
                {
                    result = Execute(data, kind);
                }
                catch (Exception ex)
                {
                    crash = ex;
                }
            }, WorkerStackSize);
            thread.IsBackground = true;
            thread.Start();
            if (!thread.Join(timeoutMs))
            {
                failures = new List<FuzzFailure>
                {
                    new FuzzFailure { Step = "deadline", Exception = new TimeoutException("No result within " + timeoutMs + " ms") },
                };
                return false;
            }
            failures = result ?? new List<FuzzFailure>();
            if (crash != null) failures.Add(new FuzzFailure { Step = "driver", Exception = crash });
            return true;
        }
    }
}
