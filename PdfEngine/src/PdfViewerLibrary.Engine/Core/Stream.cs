// Ported from pdf.js src/core/stream.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>A stream over a byte array range.</summary>
    public class Stream : BaseStream
    {
        private readonly byte[] _bytes;
        private int _start;
        private int _end;
        private int _pos;

        /// <param name="bytes">Backing array (not copied).</param>
        /// <param name="length">Number of bytes from <paramref name="start"/>; negative means up to the end of the array.</param>
        public Stream(byte[] bytes, int start = 0, int length = -1, Dict dict = null)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            _bytes = bytes;
            _start = start < 0 ? 0 : start;
            _pos = _start;
            long end = length < 0 ? bytes.Length : (long)_start + length;
            _end = (int)Math.Min(end, bytes.Length);
            Dict = dict;
        }

        public byte[] Bytes { get { return _bytes; } }
        public int Start { get { return _start; } }

        public override int End { get { return _end; } }
        public override int Length { get { return _end - _start; } }
        public override bool IsEmpty { get { return Length == 0; } }

        public override int Pos
        {
            get { return _pos; }
            set { _pos = value; }
        }

        public override int GetByte()
        {
            return _pos >= _end || _pos < 0 ? -1 : _bytes[_pos++];
        }

        public override ArraySegment<byte> GetBytesSegment(int length = 0)
        {
            int pos = _pos;
            int endPos = length == 0 ? _end : (int)Math.Min((long)pos + length, _end);
            _pos = endPos;
            if (pos < 0) pos = 0;
            if (endPos <= pos) return new ArraySegment<byte>(_bytes, 0, 0);
            return new ArraySegment<byte>(_bytes, pos, endPos - pos);
        }

        public override byte[] GetByteRange(int begin, int end)
        {
            if (begin < 0) begin = 0;
            if (end > _end) end = _end;
            if (end <= begin) return new byte[0];
            var copy = new byte[end - begin];
            Buffer.BlockCopy(_bytes, begin, copy, 0, copy.Length);
            return copy;
        }

        public override void Reset() { _pos = _start; }
        public override void MoveStart() { _start = _pos; }

        public override BaseStream MakeSubStream(int start, int length = -1, Dict dict = null)
        {
            return new Stream(_bytes, start, length, dict);
        }

        public override BaseStream Clone()
        {
            return new Stream(_bytes, _start, Length, Dict != null ? Dict.Clone() : null);
        }
    }

    /// <summary>A stream over a string whose chars are bytes (Latin-1).</summary>
    public class StringStream : Stream
    {
        public StringStream(string str, Dict dict = null) : base(CoreUtils.StringToBytes(str), 0, -1, dict) { }
    }

    public class NullStream : Stream
    {
        public NullStream() : base(new byte[0]) { }
    }
}
