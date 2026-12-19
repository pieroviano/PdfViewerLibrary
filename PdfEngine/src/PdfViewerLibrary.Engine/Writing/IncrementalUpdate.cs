// Ported from pdf.js src/core/writer.js (incrementalUpdate, writeChanges, getXRefTable, getXRefStreamTable, getIndexes,
// computeIDs, computeMD5, getTrailerDict) (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
//
// Not ported: the AcroForm/XFA updates (updateAcroform, updateXFA), which the forms code does by putting the changed
// AcroForm dictionary into the change set. Added over pdf.js: the xref offsets are relative to the file header, and a
// self-contained section (XRefInfo.BaseEntries) for sources whose xref had to be rebuilt.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Writing
{
    /// <summary>Builds the bytes appended to a PDF file by an incremental update.</summary>
    public static class IncrementalUpdate
    {
        private enum EntryKind { Used, UsedAt, Free, Compressed }

        private sealed class NewRef
        {
            public Ref Ref;
            public EntryKind Kind;
            public string Data;          // Used: the serialized object
            public long Offset;          // UsedAt: fixed offset; Compressed: object stream number
            public int Gen;              // Free: written generation; Compressed: index
        }

        /// <summary>The original bytes followed by the update (pdf.js <c>incrementalUpdate</c>).</summary>
        public static byte[] Run(byte[] originalData, XRefInfo xrefInfo, PdfChangeSet changes, ICipherTransformFactory encrypt, bool useXrefStream)
        {
            byte[] tail = BuildTail(originalData, xrefInfo, changes, encrypt, useXrefStream);
            var result = new byte[originalData.Length + tail.Length];
            Buffer.BlockCopy(originalData, 0, result, 0, originalData.Length);
            Buffer.BlockCopy(tail, 0, result, originalData.Length, tail.Length);
            return result;
        }

        /// <summary>Only the bytes to append: the objects, the new xref section, the trailer, startxref and %%EOF.</summary>
        public static byte[] BuildTail(byte[] originalData, XRefInfo xrefInfo, PdfChangeSet changes, ICipherTransformFactory encrypt, bool useXrefStream)
        {
            if (originalData == null) throw new ArgumentNullException("originalData");
            if (xrefInfo == null) throw new ArgumentNullException("xrefInfo");
            if (changes == null) throw new ArgumentNullException("changes");
            if (xrefInfo.NewRef == null) throw new ArgumentException("XRefInfo.NewRef is required.", "xrefInfo");

            var buffer = new StringBuilder();
            List<NewRef> newRefs = WriteChanges(changes, xrefInfo, encrypt, buffer);
            long baseOffset = originalData.Length - xrefInfo.HeaderOffset;
            string objects = buffer.ToString();
            buffer.Length = 0;

            if (originalData.Length > 0 ? originalData[originalData.Length - 1] != 0x0a && originalData[originalData.Length - 1] != 0x0d : true)
            {
                // Avoid to concatenate %%EOF with an object definition.
                buffer.Append('\n');
                baseOffset += 1;
            }
            buffer.Append(objects);

            if (useXrefStream)
            {
                var newXref = GetTrailerDict(xrefInfo, true);
                AppendXRefStream(xrefInfo, baseOffset, newRefs, newXref, buffer);
            }
            else
            {
                var newXref = GetTrailerDict(xrefInfo, false);
                AppendXRefTable(xrefInfo, baseOffset, newRefs, newXref, buffer);
            }
            return StringToBytes(buffer);
        }

        private static byte[] StringToBytes(StringBuilder sb)
        {
            var bytes = new byte[sb.Length];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)(sb[i] & 0xff);
            return bytes;
        }

        private static Dict GetTrailerDict(XRefInfo info, bool useXrefStream)
        {
            var newXref = new Dict(null);
            if (info.StartXRef.HasValue) newXref.Set("Prev", info.StartXRef.Value);
            if (useXrefStream)
            {
                newXref.Set("Size", info.NewRef.Num + 1);
                newXref.Set("Type", Name.Get("XRef"));
            }
            else
            {
                newXref.Set("Size", info.NewRef.Num);
            }
            newXref.SetIfDefined("Root", info.RootRef);
            newXref.SetIfDefined("Info", info.InfoRef);
            newXref.SetIfDefined("Encrypt", info.EncryptRef);
            return newXref;
        }

        // Serializes the changed objects into `buffer` (in object number order) and lists every xref entry of the new section.
        private static List<NewRef> WriteChanges(PdfChangeSet changes, XRefInfo info, ICipherTransformFactory encrypt, StringBuilder buffer)
        {
            Ref encryptRef = info.EncryptRef as Ref;
            var byNum = new SortedDictionary<int, NewRef>();
            if (info.BaseEntries != null)
            {
                foreach (BaseXRefEntry e in info.BaseEntries)
                {
                    NewRef n = new NewRef { Ref = Ref.Get(e.Num, e.Gen) };
                    if (e.Free) { n.Kind = EntryKind.Free; n.Gen = e.Gen; }
                    else if (e.Compressed) { n.Kind = EntryKind.Compressed; n.Offset = e.Offset; n.Gen = e.Gen; }
                    else { n.Kind = EntryKind.UsedAt; n.Offset = e.Offset; }
                    byNum[e.Num] = n;
                }
                if (!byNum.ContainsKey(0)) byNum[0] = new NewRef { Ref = Ref.Get(0, 0), Kind = EntryKind.Free, Gen = 0xffff };
            }

            var written = new SortedDictionary<int, NewRef>();
            foreach (KeyValuePair<Ref, ChangeEntry> kv in changes.GetSortedItems())
            {
                Ref r = kv.Key;
                ChangeEntry c = kv.Value;
                NewRef n = new NewRef { Ref = r };
                if (c.ObjStreamRef != null)
                {
                    n.Kind = EntryKind.Compressed;
                    n.Offset = c.ObjStreamRef.Num;
                    n.Gen = c.Index;
                }
                else if (c.IsDeleted)
                {
                    n.Kind = EntryKind.Free;
                    n.Gen = Math.Min(r.Gen + 1, 0xffff);
                }
                else if (c.RawData != null)
                {
                    n.Kind = EntryKind.Used;
                    n.Data = c.RawData;
                }
                else
                {
                    var sb = new StringBuilder();
                    PdfSerializer.WriteObject(r, c.Value, sb, encrypt, encryptRef);
                    n.Kind = EntryKind.Used;
                    n.Data = sb.ToString();
                }
                // Equal numbers with different generations: the last one wins.
                byNum[r.Num] = n;
                written[r.Num] = n;
            }
            foreach (NewRef n in written.Values)
            {
                if (n.Kind == EntryKind.Used) buffer.Append(n.Data);
            }
            return new List<NewRef>(byNum.Values);
        }

        private static string Pad(long value, int width)
        {
            return value.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0');
        }

        private static void AppendXRefTable(XRefInfo info, long baseOffset, List<NewRef> newRefs, Dict newXref, StringBuilder buffer)
        {
            buffer.Append("xref\n");
            List<int> indexes = GetIndexes(newRefs);
            int indexesPosition = 0;
            foreach (NewRef n in newRefs)
            {
                if (n.Kind == EntryKind.Compressed)
                {
                    throw new ArgumentException("An object stream entry needs an xref stream, not an xref table.");
                }
                if (indexesPosition < indexes.Count && n.Ref.Num == indexes[indexesPosition])
                {
                    buffer.Append(indexes[indexesPosition].ToString(CultureInfo.InvariantCulture)).Append(' ')
                        .Append(indexes[indexesPosition + 1].ToString(CultureInfo.InvariantCulture)).Append('\n');
                    indexesPosition += 2;
                }
                // The EOL is \r\n to make sure that every entry is exactly 20 bytes long (7.5.4 - Cross-Reference Table).
                if (n.Kind == EntryKind.Used)
                {
                    buffer.Append(Pad(baseOffset, 10)).Append(' ').Append(Pad(Math.Min(n.Ref.Gen, 0xffff), 5)).Append(" n\r\n");
                    baseOffset += n.Data.Length;
                }
                else if (n.Kind == EntryKind.UsedAt)
                {
                    buffer.Append(Pad(n.Offset, 10)).Append(' ').Append(Pad(Math.Min(n.Ref.Gen, 0xffff), 5)).Append(" n\r\n");
                }
                else
                {
                    buffer.Append("0000000000 ").Append(Pad(n.Gen, 5)).Append(" f\r\n");
                }
            }
            ComputeIds(baseOffset, info, newXref);
            buffer.Append("trailer\n");
            PdfSerializer.WriteDict(newXref, buffer, null);
            buffer.Append("\nstartxref\n").Append(baseOffset.ToString(CultureInfo.InvariantCulture)).Append("\n%%EOF\n");
        }

        private static List<int> GetIndexes(List<NewRef> newRefs)
        {
            var indexes = new List<int>();
            foreach (NewRef n in newRefs)
            {
                int num = n.Ref.Num;
                if (indexes.Count >= 2 && num == indexes[indexes.Count - 2] + indexes[indexes.Count - 1])
                {
                    indexes[indexes.Count - 1] += 1;
                }
                else
                {
                    indexes.Add(num);
                    indexes.Add(1);
                }
            }
            return indexes;
        }

        private static void AppendXRefStream(XRefInfo info, long baseOffset, List<NewRef> newRefs, Dict newXref, StringBuilder buffer)
        {
            // The new xref stream is an entry of its own, so it must be the last object written.
            foreach (NewRef n in newRefs)
            {
                if (n.Ref.Num >= info.NewRef.Num)
                {
                    throw new ArgumentException("XRefInfo.NewRef must be greater than every changed object number.");
                }
            }
            newRefs.Add(new NewRef { Ref = info.NewRef, Kind = EntryKind.Used, Data = "" });

            var xrefTableData = new List<long[]>();
            long maxOffset = 0;
            long maxGen = 0;
            foreach (NewRef n in newRefs)
            {
                long gen;
                maxOffset = Math.Max(maxOffset, baseOffset);
                // The first number in each entry is the type (7.5.8.3): 0 free, 1 in use, 2 compressed.
                if (n.Kind == EntryKind.Compressed)
                {
                    gen = n.Gen;
                    maxOffset = Math.Max(maxOffset, n.Offset);
                    xrefTableData.Add(new[] { 2L, n.Offset, gen });
                }
                else if (n.Kind == EntryKind.Used)
                {
                    gen = Math.Min(n.Ref.Gen, 0xffff);
                    xrefTableData.Add(new[] { 1L, baseOffset, gen });
                    baseOffset += n.Data.Length;
                }
                else if (n.Kind == EntryKind.UsedAt)
                {
                    gen = Math.Min(n.Ref.Gen, 0xffff);
                    maxOffset = Math.Max(maxOffset, n.Offset);
                    xrefTableData.Add(new[] { 1L, n.Offset, gen });
                }
                else
                {
                    gen = n.Gen;
                    xrefTableData.Add(new[] { 0L, 0L, gen });
                }
                maxGen = Math.Max(maxGen, gen);
            }
            var index = new List<object>();
            foreach (int i in GetIndexes(newRefs)) index.Add(i);
            newXref.Set("Index", index);
            int offsetSize = GetSizeInBytes(maxOffset);
            int maxGenSize = GetSizeInBytes(maxGen);
            int[] sizes = { 1, offsetSize, maxGenSize };
            newXref.Set("W", new List<object> { sizes[0], sizes[1], sizes[2] });
            ComputeIds(baseOffset, info, newXref);

            int structSize = sizes[0] + sizes[1] + sizes[2];
            var data = new byte[structSize * xrefTableData.Count];
            int offset = 0;
            foreach (long[] entry in xrefTableData)
            {
                offset = WriteInt(entry[0], sizes[0], offset, data);
                offset = WriteInt(entry[1], sizes[1], offset, data);
                offset = WriteInt(entry[2], sizes[2], offset, data);
            }
            var stream = new Core.Stream(data, 0, -1, newXref);

            PdfSerializer.WriteObject(info.NewRef, stream, buffer);
            buffer.Append("startxref\n").Append(baseOffset.ToString(CultureInfo.InvariantCulture)).Append("\n%%EOF\n");
        }

        // Bytes needed to hold x: ceil(ceil(log2(1 + x)) / 8), i.e. 0 for 0.
        internal static int GetSizeInBytes(long x)
        {
            int bits = 0;
            while (x > 0)
            {
                bits++;
                x >>= 1;
            }
            return (bits + 7) / 8;
        }

        private static int WriteInt(long number, int size, int offset, byte[] buffer)
        {
            for (int i = size + offset - 1; i > offset - 1; i--)
            {
                buffer[i] = (byte)(number & 0xff);
                number >>= 8;
            }
            return offset + size;
        }

        private static void ComputeIds(long baseOffset, XRefInfo info, Dict newXref)
        {
            if (info.FileIds != null && info.FileIds.Count > 0)
            {
                string md5 = ComputeMd5(baseOffset, info);
                object first = info.FileIds[0];
                var firstStr = first as string;
                if (first == null || (firstStr != null && firstStr.Length == 0)) first = md5;
                newXref.Set("ID", new List<object> { first, md5 });
            }
        }

        private static string ComputeMd5(long filesize, XRefInfo info)
        {
            long time = info.UnixTime ?? (long)Math.Floor((DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds);
            var sb = new StringBuilder();
            sb.Append(time.ToString(CultureInfo.InvariantCulture));
            sb.Append(info.Filename ?? "");
            sb.Append(filesize.ToString(CultureInfo.InvariantCulture));
            foreach (string v in info.InfoValues) sb.Append(v);
            byte[] array = StringToBytes(sb);
            return CoreUtils.BytesToString(CryptoHashes.CalculateMD5(array, 0, array.Length));
        }
    }
}
