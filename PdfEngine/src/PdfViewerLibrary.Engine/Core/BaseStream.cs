// Ported from pdf.js src/core/base_stream.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
// Async members (getImageData, asyncGetBytes, ...) are intentionally omitted: the engine targets net40.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>Abstract byte stream. Reading APIs return -1 at the end, like pdf.js.</summary>
    public abstract class BaseStream
    {
        /// <summary>The stream dictionary (pdf.js <c>stream.dict</c>).</summary>
        public Dict Dict { get; set; }

        /// <summary>Key under which inline images are cached (pdf.js <c>stream.cacheKey</c>).</summary>
        public string CacheKey { get; set; }

        public abstract int Length { get; }
        public abstract bool IsEmpty { get; }

        /// <summary>Current read position (pdf.js <c>stream.pos</c>).</summary>
        public abstract int Pos { get; set; }

        /// <summary>Absolute end position of the readable range (pdf.js <c>stream.end</c>).</summary>
        public virtual int End { get { return Length; } }

        public virtual bool IsDataLoaded { get { return true; } }
        public virtual bool IsImageStream { get { return false; } }

        /// <summary>The stream this one decodes from, or null for a base stream (pdf.js <c>stream.stream</c>).</summary>
        public virtual BaseStream Source { get { return null; } }

        public abstract int GetByte();

        /// <summary>
        /// Reads up to <paramref name="length"/> bytes (all remaining bytes when 0) and returns a view on the
        /// underlying buffer (no copy), like <c>subarray</c> in pdf.js. The view is valid until the stream is read further.
        /// </summary>
        public abstract ArraySegment<byte> GetBytesSegment(int length = 0);

        /// <summary>Same as <see cref="GetBytesSegment"/> but returns a new array.</summary>
        public byte[] GetBytes(int length = 0)
        {
            ArraySegment<byte> seg = GetBytesSegment(length);
            return ToArray(seg);
        }

        /// <summary>Same as <see cref="GetBytesSegment"/> but returns a <see cref="ReadOnlySpan{T}"/> (emulated on net40/net45).</summary>
        public ReadOnlySpan<byte> GetBytesSpan(int length = 0)
        {
            ArraySegment<byte> seg = GetBytesSegment(length);
            if (seg.Count == 0 || seg.Array == null) return new ReadOnlySpan<byte>(new byte[0]);
            return new ReadOnlySpan<byte>(seg.Array, seg.Offset, seg.Count);
        }

        internal static byte[] ToArray(ArraySegment<byte> seg)
        {
            if (seg.Count == 0 || seg.Array == null) return new byte[0];
            var copy = new byte[seg.Count];
            Buffer.BlockCopy(seg.Array, seg.Offset, copy, 0, seg.Count);
            return copy;
        }

        public int PeekByte()
        {
            int b = GetByte();
            if (b != -1) Pos--;
            return b;
        }

        public ArraySegment<byte> PeekBytesSegment(int length)
        {
            ArraySegment<byte> seg = GetBytesSegment(length);
            Pos -= seg.Count;
            return seg;
        }

        public byte[] PeekBytes(int length)
        {
            return ToArray(PeekBytesSegment(length));
        }

        public int GetUint16()
        {
            int b0 = GetByte();
            int b1 = GetByte();
            return b0 == -1 || b1 == -1 ? -1 : (b0 << 8) + b1;
        }

        public int GetInt32()
        {
            int b0 = GetByte();
            int b1 = GetByte();
            int b2 = GetByte();
            int b3 = GetByte();
            return (b0 << 24) + (b1 << 16) + (b2 << 8) + b3;
        }

        public abstract byte[] GetByteRange(int begin, int end);

        /// <summary>Reads bytes as a Latin-1 string (pdf.js <c>getString</c>).</summary>
        public string GetString(int length = 0)
        {
            ArraySegment<byte> seg = GetBytesSegment(length);
            if (seg.Count == 0 || seg.Array == null) return string.Empty;
            return CoreUtils.BytesToString(seg.Array, seg.Offset, seg.Count);
        }

        /// <summary>Advances by <paramref name="n"/>; like pdf.js (<c>n || 1</c>), 0 advances by one.</summary>
        public void Skip(int n = 1)
        {
            Pos += n != 0 ? n : 1;
        }

        public abstract void Reset();
        public abstract void MoveStart();

        /// <param name="length">Sub-stream length; negative means "up to the end".</param>
        public abstract BaseStream MakeSubStream(int start, int length = -1, Dict dict = null);

        public abstract BaseStream Clone();

        public virtual List<BaseStream> GetBaseStreams() { return null; }

        public BaseStream GetOriginalStream()
        {
            BaseStream src = Source;
            return src != null ? src.GetOriginalStream() : this;
        }
    }
}
