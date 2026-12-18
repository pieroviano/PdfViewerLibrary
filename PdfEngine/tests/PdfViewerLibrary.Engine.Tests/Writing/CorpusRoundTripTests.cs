// Round trips of the incremental writer over unencrypted corpus files (PdfEngine/corpus/manifest.json), re-read by the engine.
using System;
using System.Collections.Generic;
using System.IO;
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

        [Fact]
        public void CorpusFilesSurviveAnIncrementalSave()
        {
            int done = 0, tables = 0, streams = 0, recovered = 0, linearized = 0, withInfo = 0;
            var failures = new List<string>();
            foreach (string path in Corpus.CorpusPdfs())
            {
                byte[] original = File.ReadAllBytes(path);
                PdfFile file;
                try
                {
                    file = PdfFile.Open(original);
                    if (file.Xref.Encrypt != null || file.Root == null || file.Catalog.NumPages < 1) continue;
                }
                catch (Exception)
                {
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
            Assert.True(done >= MinFiles, "only " + done + " corpus files were usable");
            // The sample really covers the different xref flavours.
            Assert.True(tables > 0, "no xref table file");
            Assert.True(streams > 0, "no xref stream file");
            Assert.True(withInfo > 0, "no file with an Info dictionary");
        }
    }
}
