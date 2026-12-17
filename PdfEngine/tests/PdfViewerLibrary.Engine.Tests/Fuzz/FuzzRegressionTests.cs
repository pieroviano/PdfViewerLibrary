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
                // The assembly may be shadow-copied by the runner: also try the application base directory.
                string[] roots = { Path.GetDirectoryName(typeof(FuzzRegressionTests).Assembly.Location), AppDomain.CurrentDomain.BaseDirectory };
                foreach (string root in roots)
                {
                    if (string.IsNullOrEmpty(root)) continue;
                    string candidate = Path.Combine(root, "Fuzz", "Regressions");
                    if (Directory.Exists(candidate)) return candidate;
                }
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Fuzz", "Regressions");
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
            List<FuzzFailure> bugs = Strict(failures);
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

        // Generated rather than stored: 200k nested brackets or dictionaries overflowed the stack of the parser.
        [Theory]
        [InlineData("[", "")]
        [InlineData("<< /K ", "")]
        [InlineData("[ << /K ", "")]
        public void DeeplyNestedObjects_AreRejectedWithoutOverflowingTheStack(string unit, string tail)
        {
            var sb = new System.Text.StringBuilder("%PDF-1.4\n1 0 obj\n");
            for (int i = 0; i < 200000; i++) sb.Append(unit);
            sb.Append(tail).Append("\nendobj\ntrailer\n<< /Root 1 0 R /Size 2 >>\n%%EOF\n");
            byte[] data = System.Text.Encoding.ASCII.GetBytes(sb.ToString());
            List<FuzzFailure> failures;
            bool finished = FuzzRunner.RunWithDeadline(data, SeedKind.Raw, TimeLimitMs, out failures);
            Assert.True(finished, "timeout");
            Assert.Empty(Strict(failures));
        }

        [Fact]
        public void Limits_RejectOversizedRasters()
        {
            Assert.Throws<FormatError>(() => PdfLimits.CheckedRaster(PdfLimits.MaxImageDimension + 1L, 1, 1, 1, "x"));
            Assert.Throws<FormatError>(() => PdfLimits.CheckedRaster(-1, 5, 1, 1, "x"));
            // Each side is valid but the decoded bytes (3 components, 8 bits) are not.
            Assert.Throws<FormatError>(() => PdfLimits.CheckedRaster(PdfLimits.MaxImageDimension, PdfLimits.MaxImageDimension, 3, 8, "x"));
            Assert.Equal(12L, PdfLimits.CheckedRaster(3, 4, 1, 8, "x"));
            // A large 1-bit raster is fine (an A0 scan at 600 dpi is about 19800 x 28000): no pixel count limit, only bytes.
            Assert.Equal(69300000L, PdfLimits.CheckedRaster(19800, 28000, 1, 1, "x"));
        }

        [Fact]
        public void CodecGuard_ConvertsInternalErrorsToCodecError()
        {
            var ex = Assert.Throws<CodecError>(() => CodecGuard.Run("TEST", () => { var a = new int[1]; a[CodecGuardIndex] = 1; }));
            Assert.IsType<IndexOutOfRangeException>(ex.InnerException);
            // Misuse errors are not data errors and pass through.
            Assert.Throws<InvalidOperationException>(() => CodecGuard.Run("TEST", () => { throw new InvalidOperationException(); }));
            Assert.Throws<FormatError>(() => CodecGuard.Run("TEST", () => { throw new FormatError("x"); }));
        }

        private static int CodecGuardIndex = 5;

        // A CodecError means a codec hit an unexpected internal error: the tool counts it separately, the tests fail on it,
        // so a reverted codec fix cannot stay green behind the guard.
        private static List<FuzzFailure> Strict(List<FuzzFailure> all)
        {
            List<FuzzFailure> list = FuzzDriver.Bugs(all);
            foreach (FuzzFailure f in all)
            {
                if (f.Exception is CodecError && !list.Contains(f)) list.Add(f);
            }
            return list;
        }

        [Fact]
        public void AnImageWhoseDecodedBytesExceedTheLimit_IsRejectedWhenBuilt()
        {
            int saved = PdfLimits.MaxDecodedStreamSize;
            try
            {
                PdfLimits.MaxDecodedStreamSize = 1000;
                var kit = new PdfViewerLibrary.Engine.Tests.Images.ImageTestKit();
                Assert.Throws<FormatError>(() => kit.Create(100, 100, new byte[10000], Name.Get("DeviceGray")));
                Assert.NotNull(kit.Create(100, 10, new byte[1000], Name.Get("DeviceGray")));
            }
            finally
            {
                PdfLimits.MaxDecodedStreamSize = saved;
            }
        }

        // A few hundred generated cases on every test run: the full campaign is the Fuzz tool (see ACCEPTANCE.md).
        [Fact]
        public void GeneratedCases_FromTheCorpus_RaiseOnlyEngineExceptions()
        {
            string dir = SeedSet.DefaultCorpusDir;
            // Without the corpus (PDFENGINE_FUZZ_CORPUS) the seed set is the synthetic documents and the built-in CMaps.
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
                    foreach (FuzzFailure f in Strict(failures)) problems.Add("case " + index + " (" + c.SeedName + " " + c.Mutations + "): " + f);
                }
            }
            Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.ToArray()));
        }
    }
}
