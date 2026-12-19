// Saving flow after pdf.js src/core/worker.js (saveDocument: newXrefInfo, useXrefStream, newRefs) (commit 79cabe36),
// Apache-2.0. Copyright Mozilla Foundation.
//
// The engine keeps the whole document in memory (PdfFile.Open(byte[]) keeps the array, PdfFile.Open(Stream) copies the
// stream to memory and does not close it), so a document can be saved over the file it was opened from.
using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;

namespace PdfViewerLibrary.Engine.Writing
{
    /// <summary>Incremental saves of a <see cref="PdfFile"/>: the original bytes stay an unchanged prefix.</summary>
    public static class PdfDocumentWriter
    {
        /// <summary>A new change set whose reference allocator starts after the objects of <paramref name="file"/>.</summary>
        public static PdfChangeSet CreateChangeSet(PdfFile file)
        {
            return new PdfChangeSet(file);
        }

        /// <summary>
        /// The bytes <see cref="PdfFile"/> was opened from, when it was opened from memory (<c>Open(byte[])</c> or
        /// <c>Open(Stream)</c>); throws otherwise.
        /// </summary>
        public static byte[] GetOriginalBytes(PdfFile file)
        {
            if (file == null) throw new ArgumentNullException("file");
            var s = file.Stream as Core.Stream;
            if (s == null) throw new InvalidOperationException("The original bytes are only available for a file opened from memory.");
            if (s.End == s.Bytes.Length) return s.Bytes;
            var copy = new byte[s.End];
            Buffer.BlockCopy(s.Bytes, 0, copy, 0, s.End);
            return copy;
        }

        /// <summary>
        /// Writes the original bytes followed by the update to <paramref name="output"/>. With no changes the original
        /// bytes are written unchanged.
        /// </summary>
        public static void SaveIncremental(PdfFile file, byte[] originalBytes, PdfChangeSet changes, System.IO.Stream output)
        {
            if (output == null) throw new ArgumentNullException("output");
            byte[] tail = BuildUpdate(file, originalBytes, changes);
            output.Write(originalBytes, 0, originalBytes.Length);
            output.Write(tail, 0, tail.Length);
        }

        /// <summary>As <see cref="SaveIncremental(PdfFile, byte[], PdfChangeSet, System.IO.Stream)"/>, with <c>changes</c> as (reference, value) pairs.</summary>
        public static void SaveIncremental(PdfFile file, byte[] originalBytes, IEnumerable<KeyValuePair<Ref, object>> changes, System.IO.Stream output)
        {
            SaveIncremental(file, originalBytes, ToChangeSet(file, changes), output);
        }

        /// <summary>The original bytes followed by the update.</summary>
        public static byte[] SaveIncremental(PdfFile file, byte[] originalBytes, PdfChangeSet changes)
        {
            using (var ms = new MemoryStream())
            {
                SaveIncremental(file, originalBytes, changes, ms);
                return ms.ToArray();
            }
        }

        /// <summary>
        /// Saves to <paramref name="path"/> through a temporary file in the same folder that then replaces the target
        /// (<see cref="File.Replace(string,string,string)"/>, or a move when the target does not exist), so a failure
        /// leaves the target untouched. The target may be the file <paramref name="file"/> was opened from, as long as the
        /// caller holds no handle on it.
        /// </summary>
        public static void SaveToFile(PdfFile file, byte[] originalBytes, PdfChangeSet changes, string path)
        {
            if (path == null) throw new ArgumentNullException("path");
            string full = Path.GetFullPath(path);
            string dir = Path.GetDirectoryName(full);
            string temp = Path.Combine(dir, Path.GetFileName(full) + "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    SaveIncremental(file, originalBytes, changes, fs);
                    fs.Flush();
                }
                if (File.Exists(full)) File.Replace(temp, full, null);
                else File.Move(temp, full);
            }
            catch
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                throw;
            }
        }

        /// <summary>Saves over a file opened from memory, using <see cref="GetOriginalBytes"/>.</summary>
        public static void SaveToFile(PdfFile file, PdfChangeSet changes, string path)
        {
            SaveToFile(file, GetOriginalBytes(file), changes, path);
        }

        private static PdfChangeSet ToChangeSet(PdfFile file, IEnumerable<KeyValuePair<Ref, object>> changes)
        {
            if (changes == null) throw new ArgumentNullException("changes");
            var set = new PdfChangeSet(file);
            foreach (KeyValuePair<Ref, object> kv in changes) set.Put(kv.Key, kv.Value);
            return set;
        }

        // A damaged reference may name another generation than the one of the xref entry ("34 8 R" for object 34 of
        // generation 0, which the reader resolves anyway). The update must use the generation the file has, once per
        // object number: otherwise the new xref entry no longer matches the references to the object.
        private static PdfChangeSet WithStoredGenerations(XRef xref, PdfChangeSet changes)
        {
            List<KeyValuePair<Ref, ChangeEntry>> items = changes.GetSortedItems();
            bool differs = false;
            var targets = new List<Ref>(items.Count);
            foreach (KeyValuePair<Ref, ChangeEntry> kv in items)
            {
                Ref r = kv.Key;
                XRefEntry e = kv.Value.IsDeleted ? null : xref.GetEntry(r.Num);
                if (e != null && e.Uncompressed && !e.Free && e.Gen != r.Gen && e.Gen >= 0 && e.Gen <= 65535)
                {
                    r = Ref.Get(r.Num, e.Gen);
                    differs = true;
                }
                targets.Add(r);
            }
            if (!differs) return changes;
            var result = new PdfChangeSet(changes.NextNum);
            for (int i = 0; i < items.Count; i++) result.Add(targets[i], items[i].Value);
            return result;
        }

        /// <summary>The bytes appended to <paramref name="originalBytes"/> (empty when there are no changes).</summary>
        public static byte[] BuildUpdate(PdfFile file, byte[] originalBytes, PdfChangeSet changes)
        {
            if (file == null) throw new ArgumentNullException("file");
            if (originalBytes == null) throw new ArgumentNullException("originalBytes");
            if (changes == null) throw new ArgumentNullException("changes");
            if (changes.Count == 0) return new byte[0];

            XRef xref = file.Xref;
            changes = WithStoredGenerations(xref, changes);
            Dict trailer = xref.Trailer;
            bool recovered = xref.ParsedWithRecovery;
            Dict top = xref.TopDict ?? trailer;
            bool useXrefStream = Primitives.IsDict(top, "XRef");

            var info = new XRefInfo
            {
                RootRef = trailer.GetRaw("Root"),
                InfoRef = trailer.GetRaw("Info"),
                EncryptRef = trailer.GetRaw("Encrypt"),
                HeaderOffset = (file.Stream as Core.Stream) != null ? ((Core.Stream)file.Stream).Start : 0,
                Filename = "",
            };
            var ids = trailer.Get("ID") as List<object>;
            if (ids != null) info.FileIds = ids;

            var infoDict = trailer.Get("Info") as Dict;
            if (infoDict != null)
            {
                foreach (KeyValuePair<string, object> kv in infoDict)
                {
                    var s = kv.Value as string;
                    if (s != null) info.InfoValues.Add(PdfStringUtils.StringToPdfString(s));
                }
            }

            if (recovered)
            {
                // The source's xref was rebuilt by scanning, so its startxref/Prev chain cannot be trusted: write one
                // self-contained section listing every object the engine found.
                var entries = new List<BaseXRefEntry>();
                foreach (KeyValuePair<int, XRefEntry> kv in xref.GetAllEntries())
                {
                    XRefEntry e = kv.Value;
                    if (!e.Free && e.Offset == 0) continue;
                    entries.Add(new BaseXRefEntry
                    {
                        Num = kv.Key,
                        Gen = e.Gen,
                        Free = e.Free,
                        Compressed = !e.Free && !e.Uncompressed,
                        Offset = (long)e.Offset,
                    });
                    if (!e.Free && !e.Uncompressed) useXrefStream = true;
                }
                info.BaseEntries = entries;
            }
            else
            {
                info.StartXRef = file.StartXRef;
            }

            // The new xref stream (or the number that sizes the table) takes the number after every changed object.
            // A rebuilt xref may list objects numbered above /Size and the allocator: the new section must follow all of them.
            long newNum = changes.NextNum;
            if (info.BaseEntries != null)
            {
                foreach (BaseXRefEntry e in info.BaseEntries) if (e.Num >= newNum) newNum = (long)e.Num + 1;
            }
            if (newNum <= 0 || newNum >= int.MaxValue) throw new FormatError("No object number is left for the new cross-reference section.");
            info.NewRef = Ref.Get((int)newNum, 0);
            return IncrementalUpdate.BuildTail(originalBytes, info, changes, xref.Encrypt, useXrefStream);
        }
    }
}
