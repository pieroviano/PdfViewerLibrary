// Round trips of the incremental writer over unencrypted corpus files (PdfEngine/corpus/manifest.json), re-read by the engine.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Writing;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Writing.RoundTripHelpers;

namespace PdfViewerLibrary.Engine.Tests.Writing
{
    public class CorpusRoundTripTests
    {
        // Every usable (openable, unencrypted) file of the corpus; it must be at least this many.
        private const int MinFiles = 20;

        // The corpus files that are not round-tripped, with the reason; a reader regression shows up here by name.
        // All of them are protected by a password (the corpus reader opens without one).
        private static readonly string[] ExpectedSkipped =
        {
            "bug1782186.pdf: cannot be opened (PasswordException)",
            "bug900822.pdf: encrypted",
            "empty_protected.pdf: encrypted",
            "encrypted-attachment.pdf: cannot be opened (PasswordException)",
            "issue15893_reduced.pdf: cannot be opened (PasswordException)",
            "issue17215.pdf: encrypted",
            "issue21579.pdf: cannot be opened (PasswordException)",
            "issue3371.pdf: cannot be opened (PasswordException)",
            "issue6010_1.pdf: cannot be opened (PasswordException)",
            "issue6010_2.pdf: cannot be opened (PasswordException)",
            "saslprep-r6.pdf: cannot be opened (PasswordException)",
        };

        [Fact]
        public void CorpusFilesSurviveAnIncrementalSave()
        {
            int done = 0, tables = 0, streams = 0, recovered = 0, linearized = 0, withInfo = 0;
            var failures = new List<string>();
            var skipped = new List<string>();
            foreach (string path in Corpus.CorpusPdfs())
            {
                byte[] original = File.ReadAllBytes(path);
                PdfFile file;
                try
                {
                    file = PdfFile.Open(original);
                    if (file.Xref.Encrypt != null)
                    {
                        skipped.Add(Path.GetFileName(path) + ": encrypted");
                        continue;
                    }
                    if (file.Root == null || file.Catalog.NumPages < 1)
                    {
                        skipped.Add(Path.GetFileName(path) + ": no pages");
                        continue;
                    }
                }
                catch (Exception ex)
                {
                    skipped.Add(Path.GetFileName(path) + ": cannot be opened (" + ex.GetType().Name + ")");
                    continue;
                }

                string name = Path.GetFileName(path);
                try
                {
                    Ref extraRef;
                    PdfChangeSet changes = StandardChanges(file, out extraRef);
                    byte[] saved = PdfDocumentWriter.SaveIncremental(file, original, changes);

                    PdfFile reopened = PdfFile.Open(saved);
                    Assert.False(reopened.Xref.ParsedWithRecovery, "saved file needed recovery");
                    AssertStandardChanges(reopened, extraRef);
                    AssertStructure(original, saved, reopened, changes);
                    Assert.Equal(file.Catalog.NumPages, reopened.Catalog.NumPages);

                    // Everything else is read back as before: the catalog (but for /WriterTest) and the first objects.
                    foreach (string key in file.Root.GetKeys())
                    {
                        Assert.True(DeepEqual(file.Root.GetRaw(key), reopened.Root.GetRaw(key)), "catalog /" + key);
                    }
                    int infoNum = file.Trailer.GetRaw("Info") is Ref ? ((Ref)file.Trailer.GetRaw("Info")).Num : -1;
                    for (int num = 1; num <= 80 && num < file.Xref.EntryCount; num++)
                    {
                        if (changes.Contains(Ref.Get(num, 0)) || num == infoNum) continue;
                        Assert.True(DeepEqual(TryFetch(file, num), TryFetch(reopened, num)), "object " + num);
                    }

                    if (file.Xref.ParsedWithRecovery) recovered++;
                    else if (Primitives.IsDict(file.Xref.TopDict, "XRef")) streams++;
                    else tables++;
                    if (file.IsLinearized) linearized++;
                    if (infoNum >= 0) withInfo++;
                    done++;
                }
                catch (Exception ex)
                {
                    failures.Add(name + ": " + ex.Message);
                    done++;
                }
            }
            Assert.Empty(failures);
            Assert.True(ExpectedSkipped.SequenceEqual(skipped), "skipped:\n" + string.Join("\n", skipped.ToArray()));
            Assert.True(done >= MinFiles, "only " + done + " corpus files were usable");
            // The sample really covers the different xref flavours.
            Assert.True(tables > 0, "no xref table file");
            Assert.True(streams > 0, "no xref stream file");
            Assert.True(withInfo > 0, "no file with an Info dictionary");
        }
    }
}
