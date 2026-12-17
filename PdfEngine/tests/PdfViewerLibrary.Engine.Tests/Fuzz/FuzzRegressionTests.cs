using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fuzz
{
    /// <summary>
    /// Every input in Fuzz/Regressions crashed, hung or exhausted memory before the hardening fixes. Each must now finish
    /// within the time limit with nothing but the engine's own exception types (see FuzzClassifier).
    /// </summary>
    public class FuzzRegressionTests
    {
        private const int TimeLimitMs = 20000;

        private static string RegressionDir
        {
            get
            {
                string here = Path.GetDirectoryName(typeof(FuzzRegressionTests).Assembly.Location);
                return Path.Combine(here, "Fuzz", "Regressions");
            }
        }

        public static IEnumerable<object[]> Files()
        {
            string dir = RegressionDir;
            if (!Directory.Exists(dir)) yield break;
            foreach (string f in Directory.GetFiles(dir).OrderBy(x => x, StringComparer.Ordinal))
            {
                if (f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".bcmap", StringComparison.OrdinalIgnoreCase))
                {
                    yield return new object[] { Path.GetFileName(f) };
                }
            }
        }

        [Fact]
        public void RegressionFilesArePresent()
        {
            Assert.True(Files().Any(), "No regression files in " + RegressionDir);
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void RegressionInput_FinishesWithOnlyEngineExceptions(string name)
        {
            string path = Path.Combine(RegressionDir, name);
            byte[] data = File.ReadAllBytes(path);
            List<FuzzFailure> failures;
            using (FuzzLimits.Apply())
            {
                bool finished = FuzzRunner.RunWithDeadline(data, FuzzRunner.KindOfFile(path), TimeLimitMs, out failures);
                Assert.True(finished, name + " did not finish within " + TimeLimitMs + " ms");
            }
            List<FuzzFailure> bugs = FuzzDriver.Bugs(failures);
            Assert.True(bugs.Count == 0, name + ": " + string.Join("; ", bugs.Select(b => b.ToString()).ToArray()));
        }

        [Fact]
        public void Mutator_IsDeterministic()
        {
            byte[] seed = new byte[600];
            for (int i = 0; i < seed.Length; i++) seed[i] = (byte)("<< /Type /Page /Count 12 >> ".ToCharArray()[i % 28]);
            for (ulong index = 0; index < 50; index++)
            {
                string d1, d2;
                byte[] a = FuzzMutator.Mutate(seed, new FuzzRng(7, index), out d1);
                byte[] b = FuzzMutator.Mutate(seed, new FuzzRng(7, index), out d2);
                Assert.Equal(d1, d2);
                Assert.Equal(a, b);
            }
        }

        [Fact]
        public void Mutator_ChangesTheInput()
        {
            byte[] seed = new byte[400];
            for (int i = 0; i < seed.Length; i++) seed[i] = (byte)("<< /Width 12 /Height 7 >> ".ToCharArray()[i % 26]);
            int changed = 0;
            for (ulong index = 0; index < 100; index++)
            {
                string d;
                byte[] m = FuzzMutator.Mutate(seed, new FuzzRng(1, index), out d);
                if (!m.SequenceEqual(seed)) changed++;
            }
            Assert.True(changed > 90, "only " + changed + " of 100 mutations changed the input");
        }

        // A few hundred generated cases on every test run: the full campaign is the Fuzz tool (see ACCEPTANCE.md).
        [Fact]
        public void GeneratedCases_FromTheCorpus_RaiseOnlyEngineExceptions()
        {
            string dir = SeedSet.DefaultCorpusDir;
            if (!Directory.Exists(dir)) return; // The corpus is optional (PDFENGINE_FUZZ_CORPUS).
            SeedSet seeds = SeedSet.Load(dir);
            var problems = new List<string>();
            using (FuzzLimits.Apply())
            {
                for (long index = 0; index < 400; index++)
                {
                    FuzzCase c = FuzzRunner.Generate(seeds, 424242UL, index);
                    List<FuzzFailure> failures;
                    bool finished = FuzzRunner.RunWithDeadline(c.Data, c.Kind, TimeLimitMs, out failures);
                    if (!finished) problems.Add("case " + index + " (" + c.SeedName + "): timeout");
                    foreach (FuzzFailure f in FuzzDriver.Bugs(failures)) problems.Add("case " + index + " (" + c.SeedName + " " + c.Mutations + "): " + f);
                }
            }
            Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.ToArray()));
        }
    }
}
