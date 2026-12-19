using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PdfViewerLibrary.Engine.Tests.Forms;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fuzz
{
    public sealed class FormFuzzCampaignFactAttribute : FactAttribute
    {
        public FormFuzzCampaignFactAttribute()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PDFENGINE_FUZZ_FORM_ITERATIONS")))
            {
                Skip = "The form fuzz campaign runs only when PDFENGINE_FUZZ_FORM_ITERATIONS is set (optionally PDFENGINE_FUZZ_FORM_SEED, PDFENGINE_FUZZ_FORM_OUT).";
            }
        }
    }

    public class FormFuzzTests
    {
        private const int TimeLimitMs = 20000;

        private static List<FuzzFailure> Strict(List<FuzzFailure> all)
        {
            List<FuzzFailure> list = FuzzDriver.Bugs(all);
            foreach (FuzzFailure f in all)
            {
                if (f.Exception is PdfViewerLibrary.Engine.Core.CodecError && !list.Contains(f)) list.Add(f);
            }
            return list;
        }

        [Fact]
        public void TheFormSeedsCoverEveryFixtureVariantAndSavedOutputs()
        {
            SeedSet seeds = SeedSet.Load(new string[0]);
            List<FuzzSeed> forms = seeds.ByKind[SeedKind.Form];
            string[] names = forms.Select(s => s.Name).ToArray();
            foreach (string x in new[] { "classic", "xrefstream", "objstm" })
                foreach (FormEncryption e in Enum.GetValues(typeof(FormEncryption)))
                    Assert.Contains("form-" + x + "-" + e, names);
            Assert.Contains("form-classic-None-saved", names);
            Assert.Contains("form-classic-None-flat", names);
            Assert.Contains("form-classic-None-saved2", names);
            Assert.Contains("form-objstm-Aes256-saved", names);
            Assert.Contains("form-objstm-Aes256-flat", names);
        }

        [Fact]
        public void TheUnmutatedFormSeedsFillResetSaveAndReopen()
        {
            SeedSet seeds = SeedSet.Load(SeedSet.DefaultCorpusFiles());
            var problems = new List<string>();
            foreach (FuzzSeed s in seeds.ByKind[SeedKind.Form])
            {
                foreach (FuzzFailure f in Strict(FormFuzz.Run(s.Data))) problems.Add(s.Name + ": " + f);
            }
            Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.ToArray()));
        }

        [Fact]
        public void GeneratedFormCases_RaiseOnlyEngineExceptions()
        {
            SeedSet seeds = FormOnly(SeedSet.Load(SeedSet.DefaultCorpusFiles()));
            string report = RunCases(seeds, 777UL, 0, 250, null);
            Assert.True(report.Length == 0, report);
        }

        // The full campaign: PDFENGINE_FUZZ_FORM_ITERATIONS cases of the form seeds; every distinct failure is written to
        // PDFENGINE_FUZZ_FORM_OUT (default: a "form-fuzz" folder next to the test assembly) for Fuzz/Regressions.
        [FormFuzzCampaignFact]
        public void FormFuzzCampaign()
        {
            long iterations = long.Parse(Environment.GetEnvironmentVariable("PDFENGINE_FUZZ_FORM_ITERATIONS"));
            string seedText = Environment.GetEnvironmentVariable("PDFENGINE_FUZZ_FORM_SEED");
            ulong master = string.IsNullOrEmpty(seedText) ? 20260101UL : ulong.Parse(seedText);
            string outDir = Environment.GetEnvironmentVariable("PDFENGINE_FUZZ_FORM_OUT");
            if (string.IsNullOrEmpty(outDir)) outDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "form-fuzz");
            Directory.CreateDirectory(outDir);
            SeedSet seeds = FormOnly(SeedSet.Load(SeedSet.DefaultCorpusFiles()));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string report = RunCases(seeds, master, 0, iterations, outDir);
            File.WriteAllText(Path.Combine(outDir, "report.txt"), iterations + " iterations in " + sw.Elapsed + Environment.NewLine + report);
            Assert.True(report.Length == 0, report);
        }

        private static SeedSet FormOnly(SeedSet all)
        {
            var only = new SeedSet();
            only.ByKind[SeedKind.Form] = all.ByKind[SeedKind.Form];
            return only;
        }

        private static string RunCases(SeedSet seeds, ulong master, long from, long count, string outDir)
        {
            var report = new StringBuilder();
            var seen = new HashSet<string>();
            using (FuzzLimits.Apply())
            {
                for (long index = from; index < from + count; index++)
                {
                    FuzzCase c = FuzzRunner.Generate(seeds, master, index);
                    if (c.Kind != SeedKind.Form) continue;
                    List<FuzzFailure> failures;
                    bool finished = FuzzRunner.RunWithDeadline(c.Data, c.Kind, TimeLimitMs, out failures);
                    var bugs = finished ? Strict(failures) : failures;
                    foreach (FuzzFailure f in bugs)
                    {
                        string sig = f.Step.Split(' ')[0] + "|" + f.Signature;
                        if (!seen.Add(sig) && outDir != null) continue;
                        report.AppendLine("case " + index + " (" + c.SeedName + " " + c.Mutations + "): " + f);
                        if (outDir != null)
                        {
                            string name = "form-" + Sanitize(f.Signature) + "-" + index + ".pdf";
                            File.WriteAllBytes(Path.Combine(outDir, name), c.Data);
                        }
                    }
                }
            }
            return report.ToString();
        }

        private static string Sanitize(string s)
        {
            var sb = new StringBuilder();
            foreach (char ch in s) sb.Append(char.IsLetterOrDigit(ch) || ch == '.' || ch == '-' ? ch : '_');
            return sb.ToString();
        }
    }
}
