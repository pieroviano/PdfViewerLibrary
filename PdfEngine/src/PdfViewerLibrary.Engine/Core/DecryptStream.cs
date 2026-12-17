// Ported from pdf.js src/core/decrypt_stream.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>Decrypts <paramref name="str"/> chunk by chunk; the last chunk is flagged so ciphers can strip padding.</summary>
    public sealed class DecryptStream : DecodeStream
    {
        private const int ChunkSize = 512;

        private readonly BaseStream _stream;
        private readonly Func<byte[], bool, byte[]> _decrypt;
        private byte[] _nextChunk;

        public DecryptStream(BaseStream str, int maybeLength, Func<byte[], bool, byte[]> decrypt)
            : base(maybeLength)
        {
            _stream = str;
            Dict = str.Dict;
            _decrypt = decrypt;
        }

        public override List<BaseStream> GetBaseStreams() { return _stream.GetBaseStreams(); }

        public override void ReadBlock()
        {
            byte[] chunk = _nextChunk ?? _stream.GetBytes(ChunkSize);
            if (chunk.Length == 0)
            {
                Eof = true;
                return;
            }
            _nextChunk = _stream.GetBytes(ChunkSize);
            bool hasMoreData = _nextChunk.Length > 0;

            chunk = _decrypt(chunk, !hasMoreData);

            int bufferLength = BufferLength;
            int newLength = bufferLength + chunk.Length;
            byte[] buffer = EnsureBuffer(newLength);
            System.Buffer.BlockCopy(chunk, 0, buffer, bufferLength, chunk.Length);
            BufferLength = newLength;
        }
    }
}
