// Ported from pdf.js src/core/decode_stream.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
// The async decompression helpers are omitted.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>Base class of the decoding streams; decoders implement <see cref="ReadBlock"/>.</summary>
    public abstract class DecodeStream : BaseStream
    {
        // Shared empty buffer for streams whose buffer is never used.
        private static readonly byte[] EmptyBuffer = new byte[0];

        private int _pos;

        protected DecodeStream(int maybeMinBufferLength = 0)
        {
            Buffer = EmptyBuffer;
            MinBufferLength = 512;
            RawMinBufferLength = maybeMinBufferLength;
            if (maybeMinBufferLength > 0)
            {
                // First power of two that is as big as maybeMinBufferLength.
                while (MinBufferLength < maybeMinBufferLength && MinBufferLength < (1 << 30)) MinBufferLength *= 2;
            }
        }

        /// <summary>Decoded data produced so far (pdf.js <c>buffer</c>).</summary>
        public byte[] Buffer { get; protected set; }

        public int BufferLength { get; protected set; }
        public bool Eof { get; protected set; }
        public int MinBufferLength { get; protected set; }
        public int RawMinBufferLength { get; private set; }

        /// <summary>Decodes the next block into the buffer; must set <see cref="Eof"/> at the end of the data.</summary>
        public abstract void ReadBlock();

        public override bool IsEmpty
        {
            get
            {
                while (!Eof && BufferLength == 0) ReadBlock();
                return BufferLength == 0;
            }
        }

        /// <summary>Reads the whole stream and returns the decoded length (undefined in pdf.js).</summary>
        public override int Length
        {
            get
            {
                while (!Eof) ReadBlock();
                return BufferLength;
            }
        }

        public override int Pos
        {
            get { return _pos; }
            set { _pos = value; }
        }

        protected virtual byte[] EnsureBuffer(int requested)
        {
            byte[] buffer = Buffer;
            if (requested <= buffer.Length) return buffer;
            // A negative request is an int overflow of the caller's arithmetic; both cases are malformed data.
            if (requested < 0 || requested > PdfLimits.MaxDecodedStreamSize)
            {
                throw new FormatError("The decoded stream exceeds the size limit.");
            }
            long size = MinBufferLength;
            while (size < requested) size *= 2;
            var buffer2 = new byte[size];
            System.Buffer.BlockCopy(buffer, 0, buffer2, 0, buffer.Length);
            Buffer = buffer2;
            return buffer2;
        }

        public override int GetByte()
        {
            int pos = _pos;
            while (BufferLength <= pos)
            {
                if (Eof) return -1;
                ReadBlock();
            }
            return Buffer[_pos++];
        }

        public override ArraySegment<byte> GetBytesSegment(int length = 0)
        {
            int pos = _pos;
            int end;
            if (length > 0)
            {
                end = (int)Math.Min((long)pos + length, int.MaxValue - 1);
                EnsureBuffer(end);
                while (!Eof && BufferLength < end) ReadBlock();
                int bufEnd = BufferLength;
                if (end > bufEnd) end = bufEnd;
            }
            else
            {
                while (!Eof) ReadBlock();
                end = BufferLength;
            }
            _pos = end;
            if (pos < 0) pos = 0;
            if (end <= pos) return new ArraySegment<byte>(Buffer, 0, 0);
            return new ArraySegment<byte>(Buffer, pos, end - pos);
        }

        public override byte[] GetByteRange(int begin, int end)
        {
            while (!Eof) ReadBlock();
            if (begin < 0) begin = 0;
            if (end > BufferLength) end = BufferLength;
            if (end <= begin) return new byte[0];
            var copy = new byte[end - begin];
            System.Buffer.BlockCopy(Buffer, begin, copy, 0, copy.Length);
            return copy;
        }

        public override void Reset() { _pos = 0; }

        public override void MoveStart() { throw new NotSupportedException("Abstract method `MoveStart` called"); }

        public override BaseStream MakeSubStream(int start, int length = -1, Dict dict = null)
        {
            if (length < 0)
            {
                while (!Eof) ReadBlock();
            }
            else
            {
                long end = (long)start + length;
                while (BufferLength <= end && !Eof) ReadBlock();
            }
            return new Stream(Buffer, start, length, dict);
        }

        public override BaseStream Clone()
        {
            while (!Eof) ReadBlock();
            return new Stream(Buffer, 0, BufferLength, Dict != null ? Dict.Clone() : null);
        }

        public override List<BaseStream> GetBaseStreams()
        {
            BaseStream src = Source;
            return src != null ? src.GetBaseStreams() : null;
        }
    }

    /// <summary>Concatenates several streams, separating them with a line feed.</summary>
    public class StreamsSequenceStream : DecodeStream
    {
        private readonly List<BaseStream> _streams;
        private readonly Action<Exception, string> _onError;

        public StreamsSequenceStream(IEnumerable<BaseStream> streams, Action<Exception, string> onError = null)
            : this(Filter(streams), onError, true)
        {
        }

        private StreamsSequenceStream(List<BaseStream> streams, Action<Exception, string> onError, bool marker)
            : base(MaybeLength(streams))
        {
            _streams = streams;
            _onError = onError;
        }

        private static List<BaseStream> Filter(IEnumerable<BaseStream> streams)
        {
            var list = new List<BaseStream>();
            foreach (BaseStream s in streams)
            {
                if (s != null && !s.IsImageStream) list.Add(s);
            }
            return list;
        }

        private static int MaybeLength(List<BaseStream> streams)
        {
            long total = 0;
            foreach (BaseStream s in streams)
            {
                var d = s as DecodeStream;
                total += d != null ? d.RawMinBufferLength : s.Length;
            }
            return (int)Math.Min(total, 1 << 30);
        }

        public override void ReadBlock()
        {
            if (_streams.Count == 0)
            {
                Eof = true;
                return;
            }
            BaseStream stream = _streams[0];
            _streams.RemoveAt(0);
            ArraySegment<byte> chunk;
            try
            {
                chunk = stream.GetBytesSegment();
            }
            catch (Exception reason)
            {
                if (_onError != null)
                {
                    _onError(reason, stream.Dict != null ? stream.Dict.ObjId : null);
                    return;
                }
                throw;
            }
            int bufferLength = BufferLength;
            // A line feed after each stream keeps a token or comment from continuing into the next one.
            int newLength = bufferLength + chunk.Count + 1;
            byte[] buffer = EnsureBuffer(newLength);
            if (chunk.Count > 0) System.Buffer.BlockCopy(chunk.Array, chunk.Offset, buffer, bufferLength, chunk.Count);
            buffer[newLength - 1] = 0x0a;
            BufferLength = newLength;
        }

        public override List<BaseStream> GetBaseStreams()
        {
            var buf = new List<BaseStream>();
            foreach (BaseStream stream in _streams)
            {
                List<BaseStream> baseStreams = stream.GetBaseStreams();
                if (baseStreams != null) buf.AddRange(baseStreams);
            }
            return buf.Count > 0 ? buf : null;
        }
    }
}
